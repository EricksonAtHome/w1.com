using System.Text.Json;
using System.Text.Json.Nodes;

namespace ArabicDiraco.Application.Services;

/// <summary>
/// Translations of website content. Every site, page and entry stores its translations as one JSON
/// object per language, for example <c>{ "ar": { "title": "…", "sections": [ { "heading": "…" } ] } }</c>.
/// A translation has the same shape as the English content but holds only the texts: lists are
/// matched by position, so block types, links, images and collections always come from the English
/// version. A text that is not translated falls back to English.
/// </summary>
public static class SiteTranslations
{
    /// <summary>Languages a site can be translated into. English is the content itself.</summary>
    public static readonly IReadOnlySet<string> Languages = new HashSet<string>(StringComparer.Ordinal) { "ar" };

    /// <summary>Text fields that can be translated. Addresses, images, keys and settings never are.</summary>
    public static readonly IReadOnlySet<string> TextKeys = new HashSet<string>(StringComparer.Ordinal)
    {
        "name", "tagline", "address", "footerText", "legalNotice", "defaultSeoTitle", "defaultSeoDescription",
        "title", "kicker", "summary", "body", "backLabel", "seoTitle", "seoDescription",
        "heading", "intro", "text", "label", "value", "emptyText", "buttonLabel", "linkLabel", "filter",
    };

    /// <summary>Lists whose items hold translatable texts.</summary>
    public static readonly IReadOnlySet<string> ListKeys = new HashSet<string>(StringComparer.Ordinal)
    {
        "navigation", "footerLinks", "socialLinks", "sections", "items", "fields",
    };

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    /// <summary>Only known languages are accepted; anything else means English.</summary>
    public static string? NormalizeLanguage(string? lang)
    {
        var value = (lang ?? string.Empty).Trim().ToLowerInvariant();
        return Languages.Contains(value) ? value : null;
    }

    /// <summary>Returns the content with the texts of <paramref name="lang"/> applied, or unchanged for English.</summary>
    public static T Localize<T>(T dto, string? translationsJson, string? lang)
    {
        lang = NormalizeLanguage(lang);
        if (lang is null) return dto;

        var translation = Parse(translationsJson)?[lang] as JsonObject;
        if (translation is null || translation.Count == 0) return dto;

        var node = JsonSerializer.SerializeToNode(dto, Web) as JsonObject;
        if (node is null) return dto;
        Apply(node, translation);
        return node.Deserialize<T>(Web) ?? dto;
    }

    /// <summary>Copies translated texts onto the English content. Only text fields and lists are touched.</summary>
    public static void Apply(JsonObject target, JsonObject translation)
    {
        foreach (var (key, value) in translation)
        {
            if (TextKeys.Contains(key))
            {
                if (value is JsonValue v && v.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text))
                    target[key] = text.Trim();
            }
            else if (ListKeys.Contains(key) && value is JsonArray translatedList && target[key] is JsonArray list)
            {
                for (var i = 0; i < list.Count && i < translatedList.Count; i++)
                {
                    if (list[i] is JsonObject item && translatedList[i] is JsonObject translatedItem)
                        Apply(item, translatedItem);
                }
            }
        }
    }

    /// <summary>
    /// Checks translations sent by an editor: an object of known languages, each an object.
    /// Returns the JSON to store, or an error.
    /// </summary>
    public static (string? Json, string? Error) Validate(JsonElement? translations)
    {
        if (!translations.HasValue || translations.Value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            return ("{}", null);
        if (translations.Value.ValueKind != JsonValueKind.Object)
            return (null, "Translations must be an object with one entry per language");

        foreach (var language in translations.Value.EnumerateObject())
        {
            if (!Languages.Contains(language.Name))
                return (null, $"Unknown translation language \"{language.Name}\"");
            if (language.Value.ValueKind != JsonValueKind.Object)
                return (null, "Each translation must be an object");
        }
        return (translations.Value.GetRawText(), null);
    }

    public static JsonElement ToElement(string? json)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            return doc.RootElement.ValueKind == JsonValueKind.Object ? doc.RootElement.Clone() : Empty();
        }
        catch (JsonException)
        {
            return Empty();
        }
    }

    public static JsonElement Empty()
    {
        using var doc = JsonDocument.Parse("{}");
        return doc.RootElement.Clone();
    }

    private static JsonObject? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonNode.Parse(json) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
