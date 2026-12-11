using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Infrastructure.Persistence.Cms;

/// <summary>
/// Runs record queries. On PostgreSQL the checked filter is compiled to parameterised SQL over the jsonb columns, so
/// filtering, sorting and paging happen in the database. Every value is a parameter; field names only reach SQL as
/// parameter values (jsonb paths), never as SQL text. Other providers (the in-memory demo and tests) evaluate the same
/// filter in memory with <see cref="CmsQuery"/>.
/// </summary>
public sealed class CmsRecordQueryExecutor : ICmsRecordQueryExecutor
{
    private readonly ArabicDiracoDbContext _db;

    public CmsRecordQueryExecutor(ArabicDiracoDbContext db) => _db = db;

    public Task<(List<CmsRecord> Items, int Total)> QueryAsync(CmsRecordQuery query, CancellationToken ct) =>
        CmsMigrator.IsPostgres(_db) ? QuerySqlAsync(query, ct) : QueryMemoryAsync(query, ct);

    // ------------------------------------------------------------------ In memory

    private async Task<(List<CmsRecord>, int)> QueryMemoryAsync(CmsRecordQuery query, CancellationToken ct)
    {
        var records = await _db.CmsRecords.AsNoTracking().Where(r => r.CollectionId == query.CollectionId).ToListAsync(ct);
        var matching = new List<(CmsRecord Record, JsonObject Data)>();
        foreach (var r in records)
        {
            if (query.ExcludeId is { } exclude && r.Id == exclude) continue;
            if (query.UsePublished && (r.PublishedJson is null || r.Status == CmsRecordStatus.Archived)) continue;
            if (query.NotExpiredAt is { } at && r.ExpiresAtUtc is { } expires && expires <= at) continue;
            var data = CmsJson.ParseObject(query.UsePublished ? r.PublishedJson : r.DataJson);
            if (!CmsQuery.Matches(query.Filter, r, data)) continue;
            if (!CmsQuery.MatchesSearch(r, data, query.Search, query.SearchPaths)) continue;
            matching.Add((r, data));
        }
        var page = CmsQuery.Sort(matching, query.Sort).Skip(query.Skip).Take(query.Take).Select(i => i.Record).ToList();
        return (page, matching.Count);
    }

    // ------------------------------------------------------------------ PostgreSQL

    private async Task<(List<CmsRecord>, int)> QuerySqlAsync(CmsRecordQuery query, CancellationToken ct)
    {
        var sql = new SqlBuilder(query.UsePublished ? "r.\"PublishedJson\"" : "r.\"DataJson\"");
        var where = sql.Where(query);
        var from = $"FROM \"CmsRecords\" r WHERE {where}";

        var countParameters = sql.Parameters.Select(p => p.Clone()).ToArray();
        // The SQL text holds only fixed fragments and parameter names built above; every value is a parameter.
        var countSql = $"SELECT count(*)::int AS \"Value\" {from}";
        var total = await _db.Database.SqlQueryRaw<int>(countSql, countParameters).SingleAsync(ct);
        if (total == 0 || query.Skip >= total) return (new List<CmsRecord>(), total);

        var order = sql.OrderBy(query.Sort);
        var take = sql.Add(NpgsqlDbType.Integer, query.Take);
        var skip = sql.Add(NpgsqlDbType.Integer, query.Skip);
        var pageSql = $"SELECT r.\"Id\" AS \"Value\" {from} ORDER BY {order} LIMIT {take} OFFSET {skip}";
        var ids = await _db.Database.SqlQueryRaw<Guid>(pageSql, sql.Parameters.ToArray()).ToListAsync(ct);

        var loaded = await _db.CmsRecords.AsNoTracking().Where(r => ids.Contains(r.Id)).ToDictionaryAsync(r => r.Id, ct);
        return (ids.Where(loaded.ContainsKey).Select(id => loaded[id]).ToList(), total);
    }

    private sealed class SqlBuilder
    {
        private readonly string _data;
        public List<NpgsqlParameter> Parameters { get; } = new();

        public SqlBuilder(string dataColumn) => _data = dataColumn;

        public string Add(NpgsqlDbType type, object value)
        {
            var name = $"@cms{Parameters.Count}";
            Parameters.Add(new NpgsqlParameter(name, type) { Value = value });
            return name;
        }

        private string Json(JsonNode? value) => $"{Add(NpgsqlDbType.Jsonb, value?.ToJsonString(CmsJson.Options) ?? "null")}";

        private static string Like(string term) =>
            "%" + term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

        public string Where(CmsRecordQuery q)
        {
            var parts = new List<string>
            {
                $"r.\"CollectionId\" = {Add(NpgsqlDbType.Uuid, q.CollectionId)}",
                "r.\"IsDeleted\" = false"
            };
            if (q.UsePublished) parts.Add($"r.\"PublishedJson\" IS NOT NULL AND r.\"Status\" <> {(int)CmsRecordStatus.Archived}");
            if (q.NotExpiredAt is { } at) parts.Add($"(r.\"ExpiresAtUtc\" IS NULL OR r.\"ExpiresAtUtc\" > {Add(NpgsqlDbType.TimestampTz, Utc(at))})");
            if (q.ExcludeId is { } exclude) parts.Add($"r.\"Id\" <> {Add(NpgsqlDbType.Uuid, exclude)}");
            if (!string.IsNullOrWhiteSpace(q.Search))
            {
                var pattern = Add(NpgsqlDbType.Text, Like(q.Search.Trim()));
                var search = new List<string> { $"r.\"Title\" ILIKE {pattern} ESCAPE '\\'" };
                foreach (var path in q.SearchPaths)
                    search.Add($"({_data} #>> {Path(path)}) ILIKE {pattern} ESCAPE '\\'");
                parts.Add("(" + string.Join(" OR ", search) + ")");
            }
            parts.Add(Filter(q.Filter));
            return string.Join(" AND ", parts);
        }

        private string Path(string[] path) => Add(NpgsqlDbType.Array | NpgsqlDbType.Text, path);

        private string Filter(CmsResolvedFilter f) => f.Kind switch
        {
            "true" => "TRUE",
            "false" => "FALSE",
            "and" => "(" + string.Join(" AND ", f.Children.Select(Filter)) + ")",
            "or" => "(" + string.Join(" OR ", f.Children.Select(Filter)) + ")",
            _ => f.Condition is null ? "FALSE" : f.Condition.System is not null ? SystemCondition(f.Condition) : DataCondition(f.Condition)
        };

        // ---------------------------------------------------------- Data fields

        private string DataCondition(CmsResolvedCondition c)
        {
            var node = $"({_data} #> {Path(c.Path)})";
            var present = $"({node} IS NOT NULL AND jsonb_typeof({node}) <> 'null')";
            var missing = $"({node} IS NULL OR jsonb_typeof({node}) = 'null')";
            switch (c.Op)
            {
                case "exists":
                    return CmsJson.TryBool(c.Value, out var wanted) && !wanted ? missing : present;
                case "equals":
                    return c.HasMany ? $"({node} @> jsonb_build_array({Json(c.Value)}))" : $"({node} = {Json(c.Value)})";
                case "contains" when c.HasMany:
                    return $"({node} @> jsonb_build_array({Json(c.Value)}))";
                case "not_equals":
                    return $"({missing} OR {node} <> {Json(c.Value)})";
                case "in":
                    var list = Json(c.Value);
                    return c.HasMany
                        ? $"(jsonb_typeof({node}) = 'array' AND EXISTS (SELECT 1 FROM jsonb_array_elements({node}) e WHERE {list} @> jsonb_build_array(e)))"
                        : $"({present} AND {list} @> jsonb_build_array({node}))";
                case "not_in":
                    return $"({missing} OR NOT ({Json(c.Value)} @> jsonb_build_array({node})))";
                case "contains":
                    return $"(jsonb_typeof({node}) = 'string' AND ({_data} #>> {Path(c.Path)}) ILIKE {Add(NpgsqlDbType.Text, Like(CmsJson.AsString(c.Value) ?? string.Empty))} ESCAPE '\\')";
                default:
                    var op = Comparison(c.Op);
                    if (c.FieldType == CmsFieldTypes.Number)
                    {
                        if (!CmsJson.TryNumber(c.Value, out var n)) return "FALSE";
                        return $"(jsonb_typeof({node}) = 'number' AND ({node})::float8 {op} {Add(NpgsqlDbType.Double, n)})";
                    }
                    var text = CmsJson.AsString(c.Value);
                    if (text is null) return "FALSE";
                    return $"(jsonb_typeof({node}) = 'string' AND ({_data} #>> {Path(c.Path)}) COLLATE \"C\" {op} {Add(NpgsqlDbType.Text, text)} COLLATE \"C\")";
            }
        }

        private static string Comparison(string op) => op switch { "gt" => ">", "gte" => ">=", "lt" => "<", "lte" => "<=", _ => "=" };

        // ---------------------------------------------------------- System fields

        private static string Column(string name) => name switch
        {
            "id" => "r.\"Id\"",
            "status" => "r.\"Status\"",
            "title" => "r.\"Title\"",
            "slug" => "r.\"Slug\"",
            "createdAt" => "r.\"CreatedAtUtc\"",
            "updatedAt" => "COALESCE(r.\"UpdatedAtUtc\", r.\"CreatedAtUtc\")",
            "publishedAt" => "r.\"PublishedAtUtc\"",
            "expiresAt" => "r.\"ExpiresAtUtc\"",
            "scheduledAt" => "r.\"ScheduledPublishAtUtc\"",
            "ownerId" => "r.\"OwnerId\"",
            "createdById" => "r.\"CreatedById\"",
            "sortOrder" => "r.\"SortOrder\"",
            _ => throw new InvalidOperationException($"Unknown system field {name}.")
        };

        private (NpgsqlDbType Type, object Value)? SystemValue(string kind, JsonNode? value)
        {
            var s = CmsJson.AsString(value);
            switch (kind)
            {
                case "guid": return Guid.TryParse(s, out var g) ? (NpgsqlDbType.Uuid, g) : null;
                case "status": return CmsQuery.TryParseStatus(s, out var st) ? (NpgsqlDbType.Integer, (int)st) : null;
                case "datetime":
                    return DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d)
                        ? (NpgsqlDbType.TimestampTz, d.UtcDateTime) : null;
                case "number": return CmsJson.TryNumber(value, out var n) ? (NpgsqlDbType.Double, n) : null;
                default: return s is null ? null : (NpgsqlDbType.Text, s);
            }
        }

        private string SystemCondition(CmsResolvedCondition c)
        {
            var kind = CmsQuery.SystemFields[c.System!];
            var column = Column(c.System!);
            var text = kind == "text";
            var collate = text ? " COLLATE \"C\"" : string.Empty;
            switch (c.Op)
            {
                case "exists":
                    return CmsJson.TryBool(c.Value, out var wanted) && !wanted ? $"({column} IS NULL)" : $"({column} IS NOT NULL)";
                case "contains":
                    return $"({column} ILIKE {Add(NpgsqlDbType.Text, Like(CmsJson.AsString(c.Value) ?? string.Empty))} ESCAPE '\\')";
                case "in":
                case "not_in":
                    var values = ((c.Value as JsonArray) ?? new JsonArray()).Select(v => SystemValue(kind, v)).Where(v => v is not null).Select(v => v!.Value).ToList();
                    if (values.Count == 0) return c.Op == "in" ? "FALSE" : "TRUE";
                    var items = string.Join(", ", values.Select(v => Add(v.Type, v.Value) + collate));
                    return c.Op == "in" ? $"({column}{collate} IN ({items}))" : $"({column} IS NULL OR {column}{collate} NOT IN ({items}))";
                default:
                    var parsed = SystemValue(kind, c.Value);
                    if (parsed is null) return "FALSE";
                    var parameter = Add(parsed.Value.Type, parsed.Value.Value) + collate;
                    return c.Op switch
                    {
                        "equals" => $"({column}{collate} = {parameter})",
                        "not_equals" => $"({column} IS NULL OR {column}{collate} <> {parameter})",
                        _ => $"({column}{collate} {Comparison(c.Op)} {parameter})"
                    };
            }
        }

        // ---------------------------------------------------------- Order

        public string OrderBy(CmsResolvedSort sort)
        {
            var direction = sort.Descending ? "DESC" : "ASC";
            string expression;
            if (sort.System is not null)
            {
                expression = sort.System switch
                {
                    "title" => "lower(r.\"Title\") COLLATE \"C\"",
                    "status" => "r.\"Status\"",
                    "sortOrder" => "r.\"SortOrder\"",
                    _ => Column(sort.System)
                };
            }
            else
            {
                var node = $"({_data} #> {Path(sort.Path)})";
                expression = sort.FieldType switch
                {
                    CmsFieldTypes.Number => $"(CASE WHEN jsonb_typeof({node}) = 'number' THEN ({node})::float8 END)",
                    CmsFieldTypes.Boolean => $"(CASE WHEN jsonb_typeof({node}) = 'boolean' THEN ({node})::boolean END)",
                    _ => $"(CASE WHEN jsonb_typeof({node}) = 'string' THEN lower({_data} #>> {Path(sort.Path)}) END) COLLATE \"C\""
                };
            }
            return $"{expression} {direction} NULLS LAST, r.\"Id\" ASC";
        }

        private static DateTime Utc(DateTime value) => value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }
}
