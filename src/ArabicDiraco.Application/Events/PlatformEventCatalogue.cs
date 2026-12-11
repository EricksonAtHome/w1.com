using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using NJsonSchema;
using NJsonSchema.Validation;

namespace ArabicDiraco.Application.Events;

/// <summary>One event type at one version, with the JSON Schema its payload must follow.</summary>
public sealed class PlatformEventDefinition
{
    public required string Type { get; init; }
    public required int Version { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    /// <summary>The module that publishes it.</summary>
    public required string Source { get; init; }
    /// <summary>public, internal, personal or financial (see <see cref="PlatformEventClassifications"/>).</summary>
    public required string Classification { get; init; }
    public bool Deprecated { get; init; }
    /// <summary>The schema as written in the catalogue, for display and documentation.</summary>
    public required JsonObject SchemaJson { get; init; }
    internal JsonSchema Schema { get; init; } = null!;

    /// <summary>May the event leave DIRACO (for example to developer webhooks)?</summary>
    public bool IsPublic => Classification == PlatformEventClassifications.Public;
    /// <summary>Is the payload sensitive, so only people who may manage events may read it?</summary>
    public bool IsSensitive => Classification is PlatformEventClassifications.Personal or PlatformEventClassifications.Financial;
}

public static class PlatformEventClassifications
{
    public const string Public = "public", Internal = "internal", Personal = "personal", Financial = "financial";
    public static readonly IReadOnlyList<string> All = new[] { Public, Internal, Personal, Financial };
}

/// <summary>
/// The registry of event types: every type and version that may be published, from <c>event-catalogue.json</c>
/// (embedded). Types are defined by the code that publishes them, so the catalogue changes with the code, through
/// review, never at run time.
/// </summary>
public sealed class PlatformEventCatalogue
{
    private static readonly Lazy<PlatformEventCatalogue> _default = new(LoadEmbedded);
    public static PlatformEventCatalogue Default => _default.Value;

    private readonly Dictionary<(string Type, int Version), PlatformEventDefinition> _byKey;

    public IReadOnlyList<PlatformEventDefinition> Events { get; }
    public IReadOnlyDictionary<string, string> ClassificationLabels { get; }

    private PlatformEventCatalogue(IReadOnlyList<PlatformEventDefinition> events, IReadOnlyDictionary<string, string> labels)
    {
        Events = events;
        ClassificationLabels = labels;
        _byKey = events.ToDictionary(e => (e.Type, e.Version));
    }

    public PlatformEventDefinition? Find(string type, int version) => _byKey.GetValueOrDefault((type, version));

    /// <summary>The newest version of each type.</summary>
    public IEnumerable<PlatformEventDefinition> Latest() =>
        Events.GroupBy(e => e.Type).Select(g => g.OrderByDescending(e => e.Version).First());

    /// <summary>Checks a payload against its type's schema. Returns the problems, or an empty list.</summary>
    public IReadOnlyList<string> Validate(string type, int version, JsonNode? payload)
    {
        var definition = Find(type, version);
        if (definition is null) return new[] { $"Event type '{type}' version {version} is not in the event catalogue." };
        if (payload is not JsonObject) return new[] { "The payload must be a JSON object." };
        var errors = definition.Schema.Validate(payload.ToJsonString());
        return errors.Select(Describe).OrderBy(e => e, StringComparer.Ordinal).ToList();
    }

    private static string Describe(ValidationError error)
    {
        var path = string.IsNullOrEmpty(error.Path) ? "#" : error.Path;
        var nested = error is ChildSchemaValidationError child
            ? string.Join("; ", child.Errors.SelectMany(e => e.Value).Select(Describe))
            : null;
        return nested is { Length: > 0 } ? $"{path}: {error.Kind} ({nested})" : $"{path}: {error.Kind}";
    }

    public static PlatformEventCatalogue Parse(string json)
    {
        var root = JsonNode.Parse(json) as JsonObject ?? throw new InvalidOperationException("The event catalogue must be a JSON object.");
        var labels = (root["classifications"] as JsonObject ?? new JsonObject())
            .ToDictionary(p => p.Key, p => p.Value?.GetValue<string>() ?? p.Key);
        var events = new List<PlatformEventDefinition>();
        var problems = new List<string>();
        foreach (var node in root["events"] as JsonArray ?? new JsonArray())
        {
            if (node is not JsonObject e) { problems.Add("Every event must be an object."); continue; }
            var type = e["type"]?.GetValue<string>() ?? "";
            var version = e["version"]?.GetValue<int>() ?? 0;
            var label = $"{type} v{version}";
            if (!System.Text.RegularExpressions.Regex.IsMatch(type, "^[a-z][a-z0-9_]*(\\.[a-z][a-z0-9_]*)+$") || type.Length > 100)
                problems.Add($"{label}: the type must be lower-case words joined by dots, at most 100 characters.");
            if (version < 1) problems.Add($"{label}: the version must be 1 or higher.");
            var classification = e["classification"]?.GetValue<string>() ?? "";
            if (!PlatformEventClassifications.All.Contains(classification)) problems.Add($"{label}: unknown classification '{classification}'.");
            if (!labels.ContainsKey(classification)) problems.Add($"{label}: classification '{classification}' has no description.");
            var title = e["title"]?.GetValue<string>() ?? "";
            var description = e["description"]?.GetValue<string>() ?? "";
            var source = e["source"]?.GetValue<string>() ?? "";
            if (title.Length == 0 || description.Length == 0 || source.Length == 0) problems.Add($"{label}: title, description and source are required.");
            if (e["schema"] is not JsonObject schemaJson) { problems.Add($"{label}: a schema object is required."); continue; }
            if (schemaJson["type"]?.GetValue<string>() != "object" || schemaJson["additionalProperties"]?.GetValue<bool>() != false)
                problems.Add($"{label}: the schema must describe an object with additionalProperties false, so no field is sent by accident.");

            JsonSchema schema;
            try
            {
                schema = JsonSchema.FromJsonAsync(schemaJson.ToJsonString()).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                problems.Add($"{label}: the schema can't be read ({ex.Message}).");
                continue;
            }

            events.Add(new PlatformEventDefinition
            {
                Type = type, Version = version, Title = title, Description = description, Source = source,
                Classification = classification, Deprecated = e["deprecated"]?.GetValue<bool>() ?? false,
                SchemaJson = (JsonObject)schemaJson.DeepClone(), Schema = schema
            });
        }

        foreach (var duplicate in events.GroupBy(e => (e.Type, e.Version)).Where(g => g.Count() > 1))
            problems.Add($"{duplicate.Key.Type} v{duplicate.Key.Version} is listed more than once.");
        foreach (var type in events.GroupBy(e => e.Type))
        {
            var versions = type.Select(e => e.Version).OrderBy(v => v).ToList();
            if (!versions.SequenceEqual(Enumerable.Range(1, versions.Count))) problems.Add($"{type.Key}: versions must run 1, 2, 3 … without gaps.");
            if (type.All(e => e.Deprecated)) problems.Add($"{type.Key}: at least one version must not be deprecated.");
        }

        if (problems.Count > 0) throw new InvalidOperationException("The event catalogue is invalid: " + string.Join(" ", problems));
        return new PlatformEventCatalogue(events.OrderBy(e => e.Type, StringComparer.Ordinal).ThenBy(e => e.Version).ToList(), labels);
    }

    private static PlatformEventCatalogue LoadEmbedded()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ArabicDiraco.event-catalogue.json")
            ?? throw new InvalidOperationException("The embedded event catalogue is missing.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    internal static JsonSerializerOptions PayloadJson { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };
}
