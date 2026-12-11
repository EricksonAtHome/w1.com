using System.Globalization;
using System.Text.Json.Nodes;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Cms;

/// <summary>
/// A filter as sent by callers: either a condition (<c>field</c>, <c>op</c>, <c>value</c>) or a group (<c>and</c> / <c>or</c>).
/// Example: <c>{"and":[{"field":"monthlyPrice","op":"lte","value":50},{"field":"status","op":"equals","value":"published"}]}</c>.
/// </summary>
public sealed class CmsFilter
{
    public string? Field { get; set; }
    public string? Op { get; set; }
    public JsonNode? Value { get; set; }
    public List<CmsFilter>? And { get; set; }
    public List<CmsFilter>? Or { get; set; }
}

public sealed class CmsResolvedCondition
{
    public string Op { get; init; } = "equals";
    public JsonNode? Value { get; init; }
    /// <summary>System property (see <see cref="CmsQuery.SystemFields"/>), or null for a data field.</summary>
    public string? System { get; init; }
    public string[] Path { get; init; } = Array.Empty<string>();
    public string FieldType { get; init; } = CmsFieldTypes.Text;
    public bool HasMany { get; init; }
}

/// <summary>A checked filter: every field exists, every operator fits its field and every value has the right type.</summary>
public sealed class CmsResolvedFilter
{
    public string Kind { get; init; } = "true"; // and, or, cond, true, false
    public List<CmsResolvedFilter> Children { get; init; } = new();
    public CmsResolvedCondition? Condition { get; init; }

    public static readonly CmsResolvedFilter True = new() { Kind = "true" };
    public static readonly CmsResolvedFilter False = new() { Kind = "false" };

    public static CmsResolvedFilter All(params CmsResolvedFilter?[] parts)
    {
        var list = parts.Where(p => p is not null && p.Kind != "true").Cast<CmsResolvedFilter>().ToList();
        if (list.Any(p => p.Kind == "false")) return False;
        return list.Count switch { 0 => True, 1 => list[0], _ => new CmsResolvedFilter { Kind = "and", Children = list } };
    }

    public static CmsResolvedFilter Any(IEnumerable<CmsResolvedFilter> parts)
    {
        var list = parts.Where(p => p.Kind != "false").ToList();
        if (list.Any(p => p.Kind == "true")) return True;
        return list.Count switch { 0 => False, 1 => list[0], _ => new CmsResolvedFilter { Kind = "or", Children = list } };
    }
}

public sealed class CmsResolvedSort
{
    public string? System { get; init; }
    public string[] Path { get; init; } = Array.Empty<string>();
    public string FieldType { get; init; } = CmsFieldTypes.Text;
    public bool Descending { get; init; }
}

/// <summary>Parses and checks filters and sorts against a collection's fields, and evaluates them in memory.</summary>
public static class CmsQuery
{
    public const int MaxConditions = 50;
    public const int MaxDepth = 5;
    public const int MaxListValues = 100;

    /// <summary>Record properties that can be filtered: name → kind (guid, status, text, datetime, number).</summary>
    public static readonly Dictionary<string, string> SystemFields = new(StringComparer.Ordinal)
    {
        ["id"] = "guid", ["status"] = "status", ["title"] = "text", ["slug"] = "text",
        ["createdAt"] = "datetime", ["updatedAt"] = "datetime", ["publishedAt"] = "datetime", ["expiresAt"] = "datetime", ["scheduledAt"] = "datetime",
        ["ownerId"] = "guid", ["createdById"] = "guid", ["sortOrder"] = "number"
    };

    public static readonly HashSet<string> SystemSortFields = new(StringComparer.Ordinal)
    {
        "title", "createdAt", "updatedAt", "publishedAt", "status", "sortOrder", "expiresAt"
    };

    public static readonly HashSet<string> Operators = new(StringComparer.Ordinal)
    {
        "equals", "not_equals", "in", "not_in", "contains", "gt", "gte", "lt", "lte", "exists"
    };

    private static readonly Dictionary<string, CmsRecordStatus> StatusNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["draft"] = CmsRecordStatus.Draft, ["published"] = CmsRecordStatus.Published,
        ["changed"] = CmsRecordStatus.Changed, ["archived"] = CmsRecordStatus.Archived
    };

    public static string StatusName(CmsRecordStatus status) => status.ToString().ToLowerInvariant();

    public static bool TryParseStatus(string? value, out CmsRecordStatus status) =>
        StatusNames.TryGetValue(value ?? string.Empty, out status);

    // ------------------------------------------------------------------ Resolve

    public static CmsResolvedFilter Resolve(CmsFilter? filter, IReadOnlyList<CmsField> fields)
    {
        if (filter is null) return CmsResolvedFilter.True;
        var count = 0;
        return ResolveNode(filter, fields, 0, ref count);
    }

    private static CmsResolvedFilter ResolveNode(CmsFilter node, IReadOnlyList<CmsField> fields, int depth, ref int count)
    {
        if (depth > MaxDepth) throw CmsException.Invalid($"Filters can be nested at most {MaxDepth} levels deep.");
        if (node.And is { Count: > 0 } || node.Or is { Count: > 0 })
        {
            var children = new List<CmsResolvedFilter>();
            foreach (var child in (node.And ?? node.Or)!)
                children.Add(ResolveNode(child, fields, depth + 1, ref count));
            return node.And is { Count: > 0 } ? CmsResolvedFilter.All(children.ToArray()) : CmsResolvedFilter.Any(children);
        }
        if (string.IsNullOrWhiteSpace(node.Field)) return CmsResolvedFilter.True;
        if (++count > MaxConditions) throw CmsException.Invalid($"A filter can have at most {MaxConditions} conditions.");
        return new CmsResolvedFilter { Kind = "cond", Condition = ResolveCondition(node.Field!, node.Op ?? "equals", node.Value, fields) };
    }

    public static CmsResolvedCondition ResolveCondition(string fieldName, string op, JsonNode? value, IReadOnlyList<CmsField> fields)
    {
        if (!Operators.Contains(op)) throw CmsException.Invalid($"Unknown filter operator '{op}'.");

        if (SystemFields.TryGetValue(fieldName, out var kind))
            return new CmsResolvedCondition { System = fieldName, Op = CheckOp(fieldName, kind, false, op), Value = NormalizeSystemValue(fieldName, kind, op, value) };

        var path = fieldName.Split('.');
        CmsField? field = null;
        IReadOnlyList<CmsField>? level = fields;
        for (var i = 0; i < path.Length; i++)
        {
            field = level?.FirstOrDefault(f => f.Name == path[i]);
            if (field is null) throw CmsException.Invalid($"'{fieldName}' is not a field of this collection.");
            if (i < path.Length - 1)
            {
                if (field.Type != CmsFieldTypes.Group) throw CmsException.Invalid($"'{fieldName}' can't be filtered: only groups can be filtered inside.");
                level = field.Fields;
            }
        }

        var type = field!.Type;
        CheckOp(fieldName, type, field.HasMany, op);
        return new CmsResolvedCondition { Path = path, FieldType = type, HasMany = field.HasMany, Op = op, Value = NormalizeDataValue(field, op, value) };
    }

    private static string CheckOp(string name, string type, bool hasMany, string op)
    {
        HashSet<string> allowed = type switch
        {
            "guid" => new() { "equals", "not_equals", "in", "not_in", "exists" },
            "status" => new() { "equals", "not_equals", "in", "not_in" },
            "datetime" or CmsFieldTypes.Date or CmsFieldTypes.DateTime or "number" or CmsFieldTypes.Number =>
                new() { "equals", "not_equals", "in", "not_in", "gt", "gte", "lt", "lte", "exists" },
            CmsFieldTypes.Boolean => new() { "equals", "not_equals", "exists" },
            CmsFieldTypes.Json or CmsFieldTypes.Group or CmsFieldTypes.Array => new() { "exists" },
            _ when hasMany => new() { "equals", "contains", "in", "exists" },
            CmsFieldTypes.Select or CmsFieldTypes.Relationship => new() { "equals", "not_equals", "in", "not_in", "exists" },
            _ => new() { "equals", "not_equals", "in", "not_in", "contains", "gt", "gte", "lt", "lte", "exists" }
        };
        if (!allowed.Contains(op)) throw CmsException.Invalid($"'{op}' can't be used on '{name}'.");
        return op;
    }

    private static JsonNode? NormalizeSystemValue(string name, string kind, string op, JsonNode? value)
    {
        if (op == "exists") return JsonValue.Create(!CmsJson.TryBool(value, out var b) || b);
        if (op is "in" or "not_in") return NormalizeList(value, v => NormalizeSystemValue(name, kind, "equals", v));
        var s = CmsJson.TryNumber(value, out var dn) ? dn.ToString(CultureInfo.InvariantCulture) : CmsJson.AsString(value);
        switch (kind)
        {
            case "guid":
                if (Guid.TryParse(s, out var g)) return JsonValue.Create(g.ToString());
                throw CmsException.Invalid($"'{name}' must be an id.");
            case "status":
                if (TryParseStatus(s, out var st)) return JsonValue.Create(StatusName(st));
                throw CmsException.Invalid("Status must be draft, published, changed or archived.");
            case "datetime":
                if (s is not null && DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
                    return JsonValue.Create(dto.UtcDateTime.ToString("o", CultureInfo.InvariantCulture));
                throw CmsException.Invalid($"'{name}' must be a date and time.");
            case "number":
                if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) return JsonValue.Create(n);
                throw CmsException.Invalid($"'{name}' must be a number.");
            default:
                return JsonValue.Create(s ?? string.Empty);
        }
    }

    private static JsonNode? NormalizeDataValue(CmsField field, string op, JsonNode? value)
    {
        if (op == "exists") return JsonValue.Create(!CmsJson.TryBool(value, out var b) || b);
        if (op is "in" or "not_in") return NormalizeList(value, v => NormalizeDataValue(field, "equals", v));
        if (op == "contains" && !field.HasMany) return JsonValue.Create(CmsJson.AsString(value) ?? value?.ToJsonString() ?? string.Empty);

        // Validate the value like a stored value of the field (without its required/limit rules).
        var probe = new CmsField
        {
            Name = field.Name, Label = field.Label, Type = field.Type, Options = field.Options, RelationTo = field.RelationTo, Integer = null
        };
        var errors = new CmsValidationErrors();
        var normalized = CmsDataValidator.ValidateValue(probe, value?.DeepClone(), field.Name, errors, new CmsDataValidator.Collected(), skipRequired: true);
        if (errors.Count > 0 || normalized is null)
            throw CmsException.Invalid($"Filter value for '{field.DisplayLabel}': {(errors.Count > 0 ? errors.Values.First() : "a value is needed.")}");
        return normalized;
    }

    private static JsonArray NormalizeList(JsonNode? value, Func<JsonNode?, JsonNode?> normalize)
    {
        if (value is not JsonArray items || items.Count == 0) throw CmsException.Invalid("'in' filters need a list of values.");
        if (items.Count > MaxListValues) throw CmsException.Invalid($"'in' filters can have at most {MaxListValues} values.");
        var list = new JsonArray();
        foreach (var item in items) list.Add(normalize(item));
        return list;
    }

    public static CmsResolvedSort ResolveSort(string? sort, IReadOnlyList<CmsField> fields, string fallback = "-updatedAt")
    {
        var value = string.IsNullOrWhiteSpace(sort) ? fallback : sort.Trim();
        var descending = value.StartsWith('-');
        var name = value.TrimStart('-', '+');
        if (SystemSortFields.Contains(name)) return new CmsResolvedSort { System = name, Descending = descending };
        var field = fields.FirstOrDefault(f => f.Name == name);
        if (field is null || field.HasMany || field.Type is CmsFieldTypes.Json or CmsFieldTypes.Group or CmsFieldTypes.Array)
            throw CmsException.Invalid($"'{name}' can't be used to sort.");
        return new CmsResolvedSort { Path = new[] { name }, FieldType = field.Type, Descending = descending };
    }

    /// <summary>The paths searched by the q parameter: text fields marked searchable.</summary>
    public static List<string[]> SearchPaths(IReadOnlyList<CmsField> fields) =>
        fields.Where(f => !f.HasMany && CmsFieldTypes.IsSearchable(f)).Select(f => new[] { f.Name }).Take(20).ToList();

    // ------------------------------------------------------------------ Evaluate in memory

    public static bool Matches(CmsResolvedFilter filter, CmsRecord record, JsonObject data) => filter.Kind switch
    {
        "true" => true,
        "false" => false,
        "and" => filter.Children.All(c => Matches(c, record, data)),
        "or" => filter.Children.Any(c => Matches(c, record, data)),
        _ => filter.Condition is not null && MatchesCondition(filter.Condition, record, data)
    };

    public static bool MatchesSearch(CmsRecord record, JsonObject data, string? q, IReadOnlyList<string[]> paths)
    {
        if (string.IsNullOrWhiteSpace(q)) return true;
        var term = q.Trim();
        if (record.Title.Contains(term, StringComparison.OrdinalIgnoreCase)) return true;
        return paths.Any(p => CmsJson.AsString(CmsJson.At(data, p)) is { } s && s.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    public static JsonNode? SystemValue(CmsRecord r, string name) => name switch
    {
        "id" => JsonValue.Create(r.Id.ToString()),
        "status" => JsonValue.Create(StatusName(r.Status)),
        "title" => JsonValue.Create(r.Title),
        "slug" => r.Slug is null ? null : JsonValue.Create(r.Slug),
        "createdAt" => JsonValue.Create(r.CreatedAtUtc.ToString("o", CultureInfo.InvariantCulture)),
        "updatedAt" => r.UpdatedAtUtc is { } u ? JsonValue.Create(u.ToString("o", CultureInfo.InvariantCulture)) : JsonValue.Create(r.CreatedAtUtc.ToString("o", CultureInfo.InvariantCulture)),
        "publishedAt" => r.PublishedAtUtc is { } p ? JsonValue.Create(p.ToString("o", CultureInfo.InvariantCulture)) : null,
        "expiresAt" => r.ExpiresAtUtc is { } e ? JsonValue.Create(e.ToString("o", CultureInfo.InvariantCulture)) : null,
        "scheduledAt" => r.ScheduledPublishAtUtc is { } sa ? JsonValue.Create(sa.ToString("o", CultureInfo.InvariantCulture)) : null,
        "ownerId" => r.OwnerId is { } o ? JsonValue.Create(o.ToString()) : null,
        "createdById" => r.CreatedById is { } c ? JsonValue.Create(c.ToString()) : null,
        "sortOrder" => JsonValue.Create(r.SortOrder),
        _ => null
    };

    private static bool MatchesCondition(CmsResolvedCondition c, CmsRecord record, JsonObject data)
    {
        JsonNode? actual;
        string type;
        if (c.System is not null)
        {
            actual = SystemValue(record, c.System);
            type = SystemFields[c.System] switch { "datetime" => "datetime-system", "number" => CmsFieldTypes.Number, _ => CmsFieldTypes.Text };
        }
        else
        {
            actual = CmsJson.At(data, c.Path);
            type = c.FieldType;
        }
        if (actual is JsonValue jv && jv.GetValueKind() == System.Text.Json.JsonValueKind.Null) actual = null;

        switch (c.Op)
        {
            case "exists":
                var wanted = !CmsJson.TryBool(c.Value, out var b) || b;
                return (actual is not null) == wanted;
            case "equals":
                return c.HasMany ? actual is JsonArray arr && arr.Any(i => CmsJson.Equal(i, c.Value)) : actual is not null && ValueEquals(actual, c.Value, type);
            case "not_equals":
                return actual is null || !ValueEquals(actual, c.Value, type);
            case "in":
                var options = (c.Value as JsonArray) ?? new JsonArray();
                return c.HasMany
                    ? actual is JsonArray many && many.Any(i => options.Any(o => CmsJson.Equal(i, o)))
                    : actual is not null && options.Any(o => ValueEquals(actual, o, type));
            case "not_in":
                var excluded = (c.Value as JsonArray) ?? new JsonArray();
                return actual is null || !excluded.Any(o => ValueEquals(actual, o, type));
            case "contains":
                if (c.HasMany) return actual is JsonArray list && list.Any(i => CmsJson.Equal(i, c.Value));
                var text = CmsJson.AsString(actual);
                var term = CmsJson.AsString(c.Value) ?? string.Empty;
                return text is not null && text.Contains(term, StringComparison.OrdinalIgnoreCase);
            default:
                if (actual is null) return false;
                var cmp = CompareValues(actual, c.Value, type);
                if (cmp is null) return false;
                return c.Op switch { "gt" => cmp > 0, "gte" => cmp >= 0, "lt" => cmp < 0, "lte" => cmp <= 0, _ => false };
        }
    }

    private static bool ValueEquals(JsonNode actual, JsonNode? expected, string type)
    {
        if (type == "datetime-system")
            return CompareValues(actual, expected, type) == 0;
        return CmsJson.Equal(actual, expected);
    }

    /// <summary>Compares two values of the same kind: numbers by value, everything else as ordinal text (ISO dates sort correctly).</summary>
    public static int? CompareValues(JsonNode? a, JsonNode? b, string type)
    {
        if (a is null || b is null) return null;
        if (type == CmsFieldTypes.Number)
        {
            if (CmsJson.TryNumber(a, out var x) && CmsJson.TryNumber(b, out var y)) return x.CompareTo(y);
            return null;
        }
        if (type == "datetime-system")
        {
            if (DateTime.TryParse(CmsJson.AsString(a), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var da) &&
                DateTime.TryParse(CmsJson.AsString(b), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var db))
                return da.CompareTo(db);
            return null;
        }
        var sa = CmsJson.AsString(a);
        var sb = CmsJson.AsString(b);
        if (sa is null || sb is null) return null;
        return string.CompareOrdinal(sa, sb);
    }

    /// <summary>Sorts records in memory, missing values last.</summary>
    public static IEnumerable<(CmsRecord Record, JsonObject Data)> Sort(IEnumerable<(CmsRecord Record, JsonObject Data)> items, CmsResolvedSort sort)
    {
        var comparer = Comparer<(CmsRecord Record, JsonObject Data)>.Create((x, y) =>
        {
            var a = SortKey(x, sort);
            var b = SortKey(y, sort);
            int result;
            if (a is null && b is null) result = 0;
            else if (a is null) return 1;
            else if (b is null) return -1;
            else if (CmsJson.TryNumber(a, out var dx) && CmsJson.TryNumber(b, out var dy))
                result = dx.CompareTo(dy);
            else if (CmsJson.TryBool(a, out var bx) && CmsJson.TryBool(b, out var by))
                result = bx.CompareTo(by);
            else
                result = string.Compare(CmsJson.AsString(a) ?? a.ToJsonString(), CmsJson.AsString(b) ?? b.ToJsonString(), StringComparison.OrdinalIgnoreCase);
            if (sort.Descending) result = -result;
            return result != 0 ? result : x.Record.Id.CompareTo(y.Record.Id);
        });
        return items.OrderBy(i => i, comparer);
    }

    private static JsonNode? SortKey((CmsRecord Record, JsonObject Data) item, CmsResolvedSort sort)
    {
        if (sort.System is null) return CmsJson.At(item.Data, sort.Path);
        return sort.System switch
        {
            "title" => JsonValue.Create(item.Record.Title),
            "createdAt" => JsonValue.Create(item.Record.CreatedAtUtc.ToString("o", CultureInfo.InvariantCulture)),
            "updatedAt" => JsonValue.Create((item.Record.UpdatedAtUtc ?? item.Record.CreatedAtUtc).ToString("o", CultureInfo.InvariantCulture)),
            "publishedAt" => item.Record.PublishedAtUtc is { } p ? JsonValue.Create(p.ToString("o", CultureInfo.InvariantCulture)) : null,
            "expiresAt" => item.Record.ExpiresAtUtc is { } e ? JsonValue.Create(e.ToString("o", CultureInfo.InvariantCulture)) : null,
            "status" => JsonValue.Create((int)item.Record.Status),
            "sortOrder" => JsonValue.Create((double)item.Record.SortOrder),
            _ => null
        };
    }
}
