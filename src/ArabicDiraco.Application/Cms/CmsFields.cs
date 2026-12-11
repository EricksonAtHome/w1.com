using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ArabicDiraco.Application.Cms;

/// <summary>A field of a collection (or of a module's configuration). Stored as JSON in the collection.</summary>
public sealed class CmsField
{
    public string Name { get; set; } = string.Empty;
    public string? Label { get; set; }
    public string Type { get; set; } = "text";
    public string? Description { get; set; }
    public string? Placeholder { get; set; }
    /// <summary>Layout hint for the admin: full, half or third.</summary>
    public string? Width { get; set; }

    public bool Required { get; set; }
    /// <summary>No two records of the collection may have the same value (top-level fields only).</summary>
    public bool Unique { get; set; }
    /// <summary>Shown but not editable in the admin; the API still validates it.</summary>
    public bool ReadOnly { get; set; }
    /// <summary>Left out of the public API.</summary>
    public bool Private { get; set; }
    /// <summary>Included in text search. Defaults to true for text fields.</summary>
    public bool? Searchable { get; set; }

    public JsonNode? DefaultValue { get; set; }

    public double? Min { get; set; }
    public double? Max { get; set; }
    public bool? Integer { get; set; }
    public int? MinLength { get; set; }
    public int? MaxLength { get; set; }
    public string? Pattern { get; set; }
    public string? PatternMessage { get; set; }

    public List<CmsFieldOption>? Options { get; set; }
    public bool HasMany { get; set; }
    public string? RelationTo { get; set; }
    /// <summary>For slug fields: the field the slug is made from when it is left empty.</summary>
    public string? From { get; set; }

    /// <summary>Sub-fields of group and array fields.</summary>
    public List<CmsField>? Fields { get; set; }
    public int? MinRows { get; set; }
    public int? MaxRows { get; set; }

    /// <summary>Show (and require) the field only when another field of the same level has a given value.</summary>
    public CmsFieldCondition? Condition { get; set; }

    public string DisplayLabel => string.IsNullOrWhiteSpace(Label) ? Name : Label!;
}

public sealed class CmsFieldOption
{
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

public sealed class CmsFieldCondition
{
    public string Field { get; set; } = string.Empty;
    /// <summary>Show when the other field equals this value.</summary>
    public JsonNode? EqualsValue { get; set; }
    /// <summary>Show when the other field has any value.</summary>
    public bool? NotEmpty { get; set; }
}

/// <summary>Settings of a collection.</summary>
public sealed class CmsCollectionSettings
{
    /// <summary>Field used as the record title in lists, search and relationships.</summary>
    public string? TitleField { get; set; }
    /// <summary>When true, saves are drafts until published. When false, every save is published.</summary>
    public bool Drafts { get; set; } = true;
    /// <summary>Published records can be read without signing in, through the public API.</summary>
    public bool PublicRead { get; set; }
    public List<string>? ListColumns { get; set; }
    /// <summary>Default sort, for example "-updatedAt" or "name".</summary>
    public string? DefaultSort { get; set; }
    /// <summary>Versions kept per record (published versions are always kept).</summary>
    public int MaxVersions { get; set; } = 50;
}

/// <summary>The field types the engine knows, and what they store.</summary>
public static class CmsFieldTypes
{
    public const string Text = "text", Textarea = "textarea", Email = "email", Url = "url", Slug = "slug", Color = "color",
        Number = "number", Boolean = "boolean", Date = "date", DateTime = "datetime", Select = "select",
        Relationship = "relationship", Image = "image", Json = "json", Group = "group", Array = "array";

    public static readonly IReadOnlyList<string> All = new[]
    {
        Text, Textarea, Email, Url, Slug, Color, Number, Boolean, Date, DateTime, Select, Relationship, Image, Json, Group, Array
    };

    /// <summary>Types whose stored value is a single string.</summary>
    public static readonly HashSet<string> StringTypes = new() { Text, Textarea, Email, Url, Slug, Color, Date, DateTime, Select, Relationship, Image };

    public static readonly HashSet<string> SearchableByDefault = new() { Text, Textarea, Email, Slug };

    public static readonly HashSet<string> TitleCapable = new() { Text, Textarea, Email, Slug, Select, Url };

    public static readonly HashSet<string> CanHaveMany = new() { Select, Relationship, Image };

    /// <summary>Types whose values can be converted into each other without losing data.</summary>
    public static string Family(string type) => type switch
    {
        Text or Textarea or Email or Url or Slug or Color => "string",
        Date or DateTime => "date",
        _ => type
    };

    public static bool IsSearchable(CmsField f) =>
        f.Searchable ?? SearchableByDefault.Contains(f.Type);
}

public sealed class CmsValidationErrors : Dictionary<string, string>
{
    public CmsValidationErrors() : base(StringComparer.Ordinal) { }
    public void AddOnce(string path, string message) { if (!ContainsKey(path)) this[path] = message; }
}

/// <summary>Checks field definitions (the schema) before they are stored.</summary>
public static partial class CmsSchemaValidator
{
    public const int MaxDepth = 4;

    [GeneratedRegex("^[a-zA-Z][a-zA-Z0-9_]{0,62}$")]
    private static partial Regex NamePattern();

    [GeneratedRegex("^[a-z][a-z0-9]*(?:-[a-z0-9]+)*$")]
    private static partial Regex SlugPattern();

    /// <summary>Names used by the system for record properties; fields can't use them at the top level.</summary>
    public static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "id", "status", "createdAt", "updatedAt", "publishedAt", "expiresAt", "scheduledAt", "ownerId", "createdById", "updatedById", "revision", "q"
    };

    public static readonly HashSet<string> ReservedSlugs = new(StringComparer.OrdinalIgnoreCase)
    {
        "new", "collections", "records", "public", "schema", "registry", "roles", "modules", "system", "me"
    };

    public static bool IsValidSlug(string? slug) =>
        !string.IsNullOrEmpty(slug) && slug.Length <= 64 && SlugPattern().IsMatch(slug) && !ReservedSlugs.Contains(slug);

    public static CmsValidationErrors Validate(IReadOnlyList<CmsField> fields, CmsCollectionSettings settings,
        ICollection<string> knownCollections, int maxFields)
    {
        var errors = new CmsValidationErrors();
        if (fields.Count == 0)
            errors.AddOnce("fields", "Add at least one field.");

        var total = 0;
        ValidateLevel(fields, "fields", 1, true, knownCollections, errors, ref total);
        if (total > maxFields)
            errors.AddOnce("fields", $"A collection can have at most {maxFields} fields (including nested fields).");

        var top = fields.Where(f => !string.IsNullOrWhiteSpace(f.Name)).GroupBy(f => f.Name, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        if (!string.IsNullOrEmpty(settings.TitleField))
        {
            if (!top.TryGetValue(settings.TitleField, out var tf) || !CmsFieldTypes.TitleCapable.Contains(tf.Type) || tf.HasMany)
                errors.AddOnce("settings.titleField", "The title field must be a text, e-mail, link, slug or single-choice field of this collection.");
        }
        if (settings.ListColumns is { Count: > 0 })
        {
            foreach (var column in settings.ListColumns)
                if (!top.ContainsKey(column))
                    errors.AddOnce("settings.listColumns", $"List column '{column}' is not a field of this collection.");
            if (settings.ListColumns.Count > 8)
                errors.AddOnce("settings.listColumns", "Choose at most 8 list columns.");
        }
        if (settings.MaxVersions is < 1 or > 1000)
            errors.AddOnce("settings.maxVersions", "Keep between 1 and 1000 versions per record.");
        if (!string.IsNullOrEmpty(settings.DefaultSort))
        {
            var name = settings.DefaultSort.TrimStart('-');
            if (!CmsQuery.SystemSortFields.Contains(name) && !top.ContainsKey(name))
                errors.AddOnce("settings.defaultSort", $"'{name}' can't be used to sort.");
        }
        return errors;
    }

    private static void ValidateLevel(IReadOnlyList<CmsField> fields, string path, int depth, bool topLevel,
        ICollection<string> knownCollections, CmsValidationErrors errors, ref int total)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < fields.Count; i++)
        {
            total++;
            var f = fields[i];
            var p = $"{path}.{i}";
            if (string.IsNullOrWhiteSpace(f.Name) || !NamePattern().IsMatch(f.Name))
            {
                errors.AddOnce($"{p}.name", "Use letters, digits and underscores, starting with a letter (at most 63 characters).");
                continue;
            }
            if (!seen.Add(f.Name))
                errors.AddOnce($"{p}.name", $"'{f.Name}' is used twice.");
            if (topLevel && ReservedNames.Contains(f.Name))
                errors.AddOnce($"{p}.name", $"'{f.Name}' is reserved by the system. Choose another name.");
            if (!topLevel && f.Name == "id")
                errors.AddOnce($"{p}.name", "'id' is reserved inside groups and lists.");
            if (f.Label is { Length: > 120 })
                errors.AddOnce($"{p}.label", "Labels can have at most 120 characters.");
            if (f.Description is { Length: > 500 })
                errors.AddOnce($"{p}.description", "Descriptions can have at most 500 characters.");
            if (!CmsFieldTypes.All.Contains(f.Type))
            {
                errors.AddOnce($"{p}.type", $"Unknown field type '{f.Type}'.");
                continue;
            }

            if (f.HasMany && !CmsFieldTypes.CanHaveMany.Contains(f.Type))
                errors.AddOnce($"{p}.hasMany", "Only choice, relationship and image fields can hold several values.");
            if (f.Unique && (!topLevel || !CmsFieldTypes.StringTypes.Contains(f.Type) && f.Type != CmsFieldTypes.Number || f.HasMany))
                errors.AddOnce($"{p}.unique", "Only single text, number or choice fields at the top level can be unique.");
            if (f.Min.HasValue && f.Max.HasValue && f.Min > f.Max)
                errors.AddOnce($"{p}.max", "The maximum must be at least the minimum.");
            if (f.MinLength is < 0 || f.MaxLength is < 1 || f.MinLength.HasValue && f.MaxLength.HasValue && f.MinLength > f.MaxLength)
                errors.AddOnce($"{p}.maxLength", "Check the length limits.");
            if (!string.IsNullOrEmpty(f.Pattern))
            {
                if (f.Pattern.Length > 300) errors.AddOnce($"{p}.pattern", "Patterns can have at most 300 characters.");
                else
                {
                    try { _ = new Regex(f.Pattern, RegexOptions.None, TimeSpan.FromMilliseconds(100)); }
                    catch (ArgumentException) { errors.AddOnce($"{p}.pattern", "This pattern is not a valid regular expression."); }
                }
            }

            switch (f.Type)
            {
                case CmsFieldTypes.Select:
                    if (f.Options is not { Count: > 0 })
                        errors.AddOnce($"{p}.options", "Add at least one choice.");
                    else if (f.Options.Count > 500)
                        errors.AddOnce($"{p}.options", "A choice field can have at most 500 choices.");
                    else
                    {
                        var values = new HashSet<string>(StringComparer.Ordinal);
                        foreach (var o in f.Options)
                        {
                            if (string.IsNullOrWhiteSpace(o.Value) || o.Value.Length > 200)
                                errors.AddOnce($"{p}.options", "Every choice needs a value of at most 200 characters.");
                            else if (!values.Add(o.Value))
                                errors.AddOnce($"{p}.options", $"The choice value '{o.Value}' is used twice.");
                        }
                    }
                    break;
                case CmsFieldTypes.Relationship:
                    if (string.IsNullOrWhiteSpace(f.RelationTo))
                        errors.AddOnce($"{p}.relationTo", "Choose the collection this field links to.");
                    else if (!knownCollections.Contains(f.RelationTo))
                        errors.AddOnce($"{p}.relationTo", $"There is no collection '{f.RelationTo}'.");
                    break;
                case CmsFieldTypes.Group:
                case CmsFieldTypes.Array:
                    if (depth >= MaxDepth)
                        errors.AddOnce($"{p}.fields", $"Groups and lists can be nested at most {MaxDepth - 1} levels deep.");
                    else if (f.Fields is not { Count: > 0 })
                        errors.AddOnce($"{p}.fields", "Add at least one field inside.");
                    else
                        ValidateLevel(f.Fields, $"{p}.fields", depth + 1, false, knownCollections, errors, ref total);
                    if (f.Type == CmsFieldTypes.Array && (f.MinRows is < 0 || f.MaxRows is < 1 || f.MinRows > f.MaxRows))
                        errors.AddOnce($"{p}.maxRows", "Check the row limits.");
                    break;
                case CmsFieldTypes.Slug:
                    if (!string.IsNullOrEmpty(f.From) && !fields.Any(o => o.Name == f.From && CmsFieldTypes.StringTypes.Contains(o.Type) && o.Type != CmsFieldTypes.Relationship))
                        errors.AddOnce($"{p}.from", $"'{f.From}' is not a text field at the same level.");
                    break;
            }

            if (f.Condition is not null)
            {
                var other = fields.Take(i).FirstOrDefault(o => o.Name == f.Condition.Field);
                if (other is null)
                    errors.AddOnce($"{p}.condition", "A condition must refer to a field above this one, at the same level.");
            }

            if (f.DefaultValue is not null && f.Type is not (CmsFieldTypes.Group or CmsFieldTypes.Array or CmsFieldTypes.Relationship))
            {
                var check = new CmsValidationErrors();
                CmsDataValidator.ValidateValue(f, f.DefaultValue.DeepClone(), "default", check, new CmsDataValidator.Collected(), skipRequired: true);
                if (check.Count > 0)
                    errors.AddOnce($"{p}.defaultValue", $"The default value is not valid: {check.Values.First()}");
            }
        }
    }
}

/// <summary>Validates and normalises record data against the fields of a collection.</summary>
public static partial class CmsDataValidator
{
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailPattern();

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex ColorPattern();

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$")]
    private static partial Regex SlugPattern();

    public const int DefaultTextMax = 1_000;
    public const int DefaultTextareaMax = 100_000;
    public const int MaxJsonLength = 100_000;

    /// <summary>Values that need the database to check: uniqueness and relationship targets.</summary>
    public sealed class Collected
    {
        public List<(CmsField Field, JsonNode Value)> Unique { get; } = new();
        public List<(string Path, string Collection, Guid Id)> Relations { get; } = new();
    }

    /// <summary>
    /// Builds the stored data from <paramref name="input"/>. Keys missing from the input keep their value from
    /// <paramref name="existing"/> (or get the default for new records); <c>null</c> clears a value. Keys that are
    /// not fields are ignored, except values already stored under them, which are kept so a schema change never
    /// loses data.
    /// </summary>
    public static (JsonObject Data, CmsValidationErrors Errors, Collected Collected) Validate(
        IReadOnlyList<CmsField> fields, JsonObject input, JsonObject? existing, bool skipRequired = false)
    {
        var errors = new CmsValidationErrors();
        var collected = new Collected();
        var data = ValidateObject(fields, input, existing, "", errors, collected, skipRequired, topLevel: true);
        return (data, errors, collected);
    }

    private static JsonObject ValidateObject(IReadOnlyList<CmsField> fields, JsonObject input, JsonObject? existing, string prefix,
        CmsValidationErrors errors, Collected collected, bool skipRequired, bool topLevel)
    {
        var result = new JsonObject();
        var known = new HashSet<string>(fields.Select(f => f.Name), StringComparer.Ordinal);

        // Keep stored values of keys that are no longer fields.
        if (existing is not null)
            foreach (var (key, value) in existing)
                if (!known.Contains(key) && key != "id")
                    result[key] = value?.DeepClone();

        foreach (var field in fields)
        {
            JsonNode? value;
            if (input.TryGetPropertyValue(field.Name, out var given)) value = given?.DeepClone();
            else if (existing is not null && existing.TryGetPropertyValue(field.Name, out var stored)) value = stored?.DeepClone();
            else value = field.DefaultValue?.DeepClone();

            var path = prefix.Length == 0 ? field.Name : $"{prefix}.{field.Name}";
            var visible = field.Condition is null || ConditionHolds(field.Condition, input, existing, result);
            var normalized = ValidateValue(field, value, path, errors, collected, skipRequired || !visible,
                existing?[field.Name] as JsonObject, siblingsInput: input, siblingsResult: result);

            if (normalized is not null) result[field.Name] = normalized;
            if (topLevel && field.Unique && normalized is not null && !CmsJson.IsEmpty(normalized))
                collected.Unique.Add((field, normalized));
        }
        return result;
    }

    private static bool ConditionHolds(CmsFieldCondition condition, JsonObject input, JsonObject? existing, JsonObject result)
    {
        var other = result[condition.Field] ?? input[condition.Field] ?? existing?[condition.Field];
        if (condition.NotEmpty == true) return !CmsJson.IsEmpty(other);
        if (condition.EqualsValue is not null) return CmsJson.Equal(other, condition.EqualsValue);
        return true;
    }

    /// <summary>Validates one value; returns the normalised value or null when empty.</summary>
    public static JsonNode? ValidateValue(CmsField field, JsonNode? value, string path, CmsValidationErrors errors, Collected collected,
        bool skipRequired = false, JsonObject? existingGroup = null, JsonObject? siblingsInput = null, JsonObject? siblingsResult = null)
    {
        // Slugs are made from their source field when left empty.
        if (field.Type == CmsFieldTypes.Slug && CmsJson.IsEmpty(value) && !string.IsNullOrEmpty(field.From))
        {
            var source = CmsJson.AsString(siblingsResult?[field.From] ?? siblingsInput?[field.From]);
            var generated = CmsText.Slugify(source);
            if (generated.Length > 0) value = generated;
        }

        if (CmsJson.IsEmpty(value) && field.Type is not (CmsFieldTypes.Group or CmsFieldTypes.Boolean))
        {
            if (field.Required && !skipRequired)
                errors.AddOnce(path, $"{field.DisplayLabel} is required.");
            if (field.Type == CmsFieldTypes.Array && field.MinRows > 0 && !skipRequired)
                errors.AddOnce(path, $"{field.DisplayLabel} needs at least {field.MinRows} rows.");
            return null;
        }

        if (field.HasMany && CmsFieldTypes.CanHaveMany.Contains(field.Type))
        {
            if (value is not JsonArray items)
            {
                errors.AddOnce(path, $"{field.DisplayLabel} must be a list.");
                return null;
            }
            var output = new JsonArray();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < items.Count; i++)
            {
                var single = ValidateSingle(field, items[i]?.DeepClone(), $"{path}.{i}", errors, collected);
                if (single is not null && seen.Add(single.ToJsonString())) output.Add(single);
            }
            if (output.Count == 0 && field.Required && !skipRequired)
                errors.AddOnce(path, $"{field.DisplayLabel} is required.");
            if (field.MaxRows.HasValue && output.Count > field.MaxRows)
                errors.AddOnce(path, $"{field.DisplayLabel} can have at most {field.MaxRows} values.");
            return output.Count == 0 ? null : output;
        }

        return ValidateSingle(field, value, path, errors, collected, skipRequired, existingGroup);
    }

    private static JsonNode? ValidateSingle(CmsField field, JsonNode? value, string path, CmsValidationErrors errors, Collected collected,
        bool skipRequired = false, JsonObject? existingGroup = null)
    {
        var label = field.DisplayLabel;
        switch (field.Type)
        {
            case CmsFieldTypes.Text:
            case CmsFieldTypes.Textarea:
            case CmsFieldTypes.Email:
            case CmsFieldTypes.Url:
            case CmsFieldTypes.Slug:
            case CmsFieldTypes.Color:
            case CmsFieldTypes.Image:
            {
                var s = CmsJson.AsString(value);
                if (s is null)
                {
                    if (field.Type is (CmsFieldTypes.Text or CmsFieldTypes.Textarea) && CmsJson.TryNumber(value, out var num))
                        s = num.ToString(CultureInfo.InvariantCulture);
                    else { errors.AddOnce(path, $"{label} must be text."); return null; }
                }
                if (field.Type is not (CmsFieldTypes.Text or CmsFieldTypes.Textarea)) s = s.Trim();
                var max = field.MaxLength ?? (field.Type == CmsFieldTypes.Textarea ? DefaultTextareaMax : DefaultTextMax);
                if (s.Length > max) { errors.AddOnce(path, $"{label} can have at most {max} characters."); return null; }
                if (field.MinLength.HasValue && s.Length < field.MinLength) { errors.AddOnce(path, $"{label} needs at least {field.MinLength} characters."); return null; }
                switch (field.Type)
                {
                    case CmsFieldTypes.Email when !EmailPattern().IsMatch(s):
                        errors.AddOnce(path, $"{label} must be an e-mail address."); return null;
                    case CmsFieldTypes.Url or CmsFieldTypes.Image when !IsLink(s):
                        errors.AddOnce(path, $"{label} must be a web address (https://…) or a path starting with /."); return null;
                    case CmsFieldTypes.Slug when !SlugPattern().IsMatch(s):
                        errors.AddOnce(path, $"{label} may only use lower-case letters, digits and single hyphens."); return null;
                    case CmsFieldTypes.Color when !ColorPattern().IsMatch(s):
                        errors.AddOnce(path, $"{label} must be a colour like #1a2b3c."); return null;
                }
                if (!string.IsNullOrEmpty(field.Pattern))
                {
                    bool match;
                    try { match = Regex.IsMatch(s, field.Pattern, RegexOptions.None, TimeSpan.FromMilliseconds(100)); }
                    catch (RegexMatchTimeoutException) { match = false; }
                    if (!match) { errors.AddOnce(path, field.PatternMessage ?? $"{label} is not in the expected format."); return null; }
                }
                return JsonValue.Create(field.Type == CmsFieldTypes.Color ? s.ToLowerInvariant() : s);
            }
            case CmsFieldTypes.Number:
            {
                double number;
                if (CmsJson.TryNumber(value, out var d)) number = d;
                else if (CmsJson.AsString(value) is { } str && double.TryParse(str, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)) number = parsed;
                else { errors.AddOnce(path, $"{label} must be a number."); return null; }
                if (double.IsNaN(number) || double.IsInfinity(number)) { errors.AddOnce(path, $"{label} must be a number."); return null; }
                if (field.Integer == true && Math.Abs(number % 1) > double.Epsilon) { errors.AddOnce(path, $"{label} must be a whole number."); return null; }
                if (field.Min.HasValue && number < field.Min) { errors.AddOnce(path, $"{label} must be at least {field.Min.Value.ToString(CultureInfo.InvariantCulture)}."); return null; }
                if (field.Max.HasValue && number > field.Max) { errors.AddOnce(path, $"{label} must be at most {field.Max.Value.ToString(CultureInfo.InvariantCulture)}."); return null; }
                return Math.Abs(number % 1) <= double.Epsilon && Math.Abs(number) < 1e15
                    ? JsonValue.Create((long)number)
                    : JsonValue.Create(number);
            }
            case CmsFieldTypes.Boolean:
            {
                if (value is null) return JsonValue.Create(false);
                if (CmsJson.TryBool(value, out var b)) return JsonValue.Create(b);
                var s = CmsJson.AsString(value)?.Trim().ToLowerInvariant();
                if (s is "true" or "1" or "yes") return JsonValue.Create(true);
                if (s is "false" or "0" or "no" or "") return JsonValue.Create(false);
                errors.AddOnce(path, $"{label} must be yes or no.");
                return null;
            }
            case CmsFieldTypes.Date:
            {
                var s = CmsJson.AsString(value)?.Trim();
                if (s is not null && s.Length >= 10 && DateOnly.TryParseExact(s[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                    return JsonValue.Create(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                errors.AddOnce(path, $"{label} must be a date (YYYY-MM-DD).");
                return null;
            }
            case CmsFieldTypes.DateTime:
            {
                var s = CmsJson.AsString(value)?.Trim();
                if (s is not null && DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
                    return JsonValue.Create(dto.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
                errors.AddOnce(path, $"{label} must be a date and time.");
                return null;
            }
            case CmsFieldTypes.Select:
            {
                var s = CmsJson.AsString(value);
                if (s is null || field.Options is null || field.Options.All(o => o.Value != s))
                {
                    errors.AddOnce(path, $"{label} must be one of the listed choices.");
                    return null;
                }
                return JsonValue.Create(s);
            }
            case CmsFieldTypes.Relationship:
            {
                var s = CmsJson.AsString(value);
                if (s is null || !Guid.TryParse(s, out var id))
                {
                    errors.AddOnce(path, $"{label} must link to a record.");
                    return null;
                }
                collected.Relations.Add((path, field.RelationTo ?? string.Empty, id));
                return JsonValue.Create(id.ToString());
            }
            case CmsFieldTypes.Json:
            {
                var text = value!.ToJsonString();
                if (text.Length > MaxJsonLength) { errors.AddOnce(path, $"{label} is too large."); return null; }
                return value;
            }
            case CmsFieldTypes.Group:
            {
                if (value is not null and not JsonObject) { errors.AddOnce(path, $"{label} must be a group of fields."); return null; }
                var group = value as JsonObject ?? new JsonObject();
                var nested = ValidateObject(field.Fields ?? new List<CmsField>(), group, existingGroup, path, errors, collected, skipRequired, topLevel: false);
                return nested.Count == 0 ? null : nested;
            }
            case CmsFieldTypes.Array:
            {
                if (value is not JsonArray rows) { errors.AddOnce(path, $"{label} must be a list."); return null; }
                var output = new JsonArray();
                for (var i = 0; i < rows.Count; i++)
                {
                    if (rows[i] is not JsonObject row) { errors.AddOnce($"{path}.{i}", "Each row must be a group of fields."); continue; }
                    var nested = ValidateObject(field.Fields ?? new List<CmsField>(), row, null, $"{path}.{i}", errors, collected, skipRequired, topLevel: false);
                    var rowId = CmsJson.AsString(row["id"]);
                    nested["id"] = !string.IsNullOrEmpty(rowId) && rowId.Length <= 40 ? rowId : Guid.NewGuid().ToString("N")[..12];
                    output.Add(nested);
                }
                if (field.MinRows.HasValue && output.Count < field.MinRows && !skipRequired)
                    errors.AddOnce(path, $"{label} needs at least {field.MinRows} rows.");
                if (field.MaxRows.HasValue && output.Count > field.MaxRows)
                    errors.AddOnce(path, $"{label} can have at most {field.MaxRows} rows.");
                return output.Count == 0 ? null : output;
            }
        }
        errors.AddOnce(path, $"{label} has an unknown type.");
        return null;
    }

    private static bool IsLink(string s) =>
        s.StartsWith('/') && !s.StartsWith("//", StringComparison.Ordinal) ||
        Uri.TryCreate(s, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
}
