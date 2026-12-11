using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Infrastructure.Persistence;
using Xunit;

namespace ArabicDiraco.UnitTests;

public class SiteTranslationTests
{
    private static ArabicDiracoDbContext NewDb() =>
        new(new DbContextOptionsBuilder<ArabicDiracoDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    [Fact]
    public void Apply_translates_texts_by_position_and_never_links_or_settings()
    {
        var content = (JsonNode.Parse("""
            { "title": "About", "slug": "about", "sections": [
              { "type": "text", "heading": "Profile", "linkHref": "/x" },
              { "type": "cards", "items": [ { "title": "One", "href": "/one" }, { "title": "Two" } ] } ] }
            """) as JsonObject)!;
        var arabic = (JsonNode.Parse("""
            { "title": "من نحن", "slug": "evil", "sections": [
              { "type": "script", "heading": "الملف", "linkHref": "https://evil.example" },
              { "items": [ { "title": "واحد", "href": "https://evil.example" }, { "title": "  " } ] },
              { "heading": "extra block is ignored" } ] }
            """) as JsonObject)!;

        SiteTranslations.Apply(content, arabic);

        content["title"]!.GetValue<string>().Should().Be("من نحن");
        content["slug"]!.GetValue<string>().Should().Be("about");
        var sections = content["sections"]!.AsArray();
        sections.Should().HaveCount(2);
        sections[0]!["type"]!.GetValue<string>().Should().Be("text");
        sections[0]!["heading"]!.GetValue<string>().Should().Be("الملف");
        sections[0]!["linkHref"]!.GetValue<string>().Should().Be("/x");
        sections[1]!["items"]![0]!["title"]!.GetValue<string>().Should().Be("واحد");
        sections[1]!["items"]![0]!["href"]!.GetValue<string>().Should().Be("/one");
        sections[1]!["items"]![1]!["title"]!.GetValue<string>().Should().Be("Two", "an empty translation falls back to English");
    }

    [Fact]
    public void Only_known_languages_are_accepted()
    {
        SiteTranslations.NormalizeLanguage("AR").Should().Be("ar");
        SiteTranslations.NormalizeLanguage("en").Should().BeNull();
        SiteTranslations.NormalizeLanguage("fr").Should().BeNull();
        SiteTranslations.Validate(Json("""{ "ar": { "title": "x" } }""")).Error.Should().BeNull();
        SiteTranslations.Validate(Json("""{ "fr": {} }""")).Error.Should().Contain("Unknown");
        SiteTranslations.Validate(Json("""[]""")).Error.Should().NotBeNull();
        SiteTranslations.Validate(Json("""{ "ar": "x" }""")).Error.Should().NotBeNull();
    }

    [Fact]
    public async Task Seeded_site_is_served_in_arabic_with_english_links_and_without_stored_translations()
    {
        using var db = NewDb();
        await DiracoSiteSeeder.SeedAsync(db);
        var service = new SiteContentService(db);

        var site = (await service.GetSiteAsync("diraco", CancellationToken.None, "ar")).Value;
        site.Name.Should().Be("درعكو");
        site.Navigation[0].GetProperty("label").GetString().Should().Be("من نحن");
        site.Navigation[0].GetProperty("href").GetString().Should().Be("/about");
        site.Translations.EnumerateObject().Should().BeEmpty();

        var english = (await service.GetPageBySlugAsync("diraco", "home", CancellationToken.None, "en")).Value;
        english.Title.Should().Be("Building Value Through Strategic Investments");
        english.Translations.EnumerateObject().Should().BeEmpty();

        var home = (await service.GetPageBySlugAsync("diraco", "home", CancellationToken.None, "ar")).Value;
        home.Title.Should().Be("نبني القيمة عبر الاستثمارات الاستراتيجية");
        home.Sections[0].GetProperty("buttonLabel").GetString().Should().Be("استكشف استثماراتنا");
        home.Sections[0].GetProperty("buttonHref").GetString().Should().Be("/investments");
        home.Sections[2].GetProperty("heading").GetString().Should().Be("ماذا نفعل");
        home.Sections[2].GetProperty("collection").GetString().Should().Be("divisions");

        var entries = (await service.GetEntriesAsync("diraco", "divisions", false, false, 0, CancellationToken.None, "ar")).Value;
        entries.Select(e => e.Title).Should().Contain("الاستثمارات الاستراتيجية");

        var editor = (await service.GetSiteAsync("diraco", CancellationToken.None)).Value;
        editor.Name.Should().Be("DIRACO");
        editor.Translations.GetProperty("ar").GetProperty("name").GetString().Should().Be("درعكو");
    }

    [Fact]
    public async Task Every_seeded_page_has_an_arabic_block_for_each_english_block()
    {
        using var db = NewDb();
        await DiracoSiteSeeder.SeedAsync(db);

        foreach (var page in db.SitePages.ToList())
        {
            var english = JsonNode.Parse(page.SectionsJson)!.AsArray();
            var arabic = JsonNode.Parse(page.TranslationsJson)!["ar"];
            arabic.Should().NotBeNull($"page {page.Slug} has an Arabic translation");
            arabic!["sections"]!.AsArray().Should().HaveCount(english.Count, $"page {page.Slug}");
            for (var i = 0; i < english.Count; i++)
            {
                var items = english[i]!["items"]?.AsArray().Count ?? 0;
                (arabic["sections"]![i]!["items"]?.AsArray().Count ?? 0).Should().Be(items, $"items of block {i} on {page.Slug}");
            }
        }
    }

    [Fact]
    public async Task Existing_site_gets_arabic_only_where_it_still_matches_the_starting_content()
    {
        using var db = NewDb();
        await DiracoSiteSeeder.SeedAsync(db);
        foreach (var p in db.SitePages) p.TranslationsJson = "{}";
        foreach (var e in db.SiteEntries) e.TranslationsJson = "{}";
        db.Sites.Single().TranslationsJson = "{}";
        var about = db.SitePages.Single(p => p.Slug == "about");
        about.Title = "About us (edited)";
        await db.SaveChangesAsync();

        await DiracoSiteSeeder.SeedAsync(db);

        db.SitePages.Single(p => p.Slug == "about").TranslationsJson.Should().Be("{}");
        db.SitePages.Single(p => p.Slug == "home").TranslationsJson.Should().Contain("نبني القيمة");
        db.Sites.Single().TranslationsJson.Should().Contain("درعكو");
        db.SiteEntries.Should().OnlyContain(e => e.TranslationsJson.Contains("\"ar\""));
    }

    [Fact]
    public async Task Saving_without_translations_keeps_them_and_bad_translations_are_refused()
    {
        using var db = NewDb();
        await DiracoSiteSeeder.SeedAsync(db);
        var service = new SiteContentService(db);
        var page = db.SitePages.Single(p => p.Slug == "news");

        UpsertSitePageRequest Request(JsonElement? translations) =>
            new("news", "News", null, null, null, null, null, Json("[]"), null, null, null, true, 0, translations);

        (await service.SavePageAsync("diraco", page.Id, Request(null), CancellationToken.None)).IsSuccess.Should().BeTrue();
        db.SitePages.Single(p => p.Slug == "news").TranslationsJson.Should().Contain("الأخبار");

        (await service.SavePageAsync("diraco", page.Id, Request(Json("""{ "de": {} }""")), CancellationToken.None)).IsFailure.Should().BeTrue();

        var saved = await service.SavePageAsync("diraco", page.Id, Request(Json("""{ "ar": { "title": "الأخبار الجديدة" } }""")), CancellationToken.None);
        saved.Value.Translations.GetProperty("ar").GetProperty("title").GetString().Should().Be("الأخبار الجديدة");
        (await service.GetPageBySlugAsync("diraco", "news", CancellationToken.None, "ar")).Value.Title.Should().Be("الأخبار الجديدة");
    }
}

public class SiteImageTests
{
    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, ".jpg")]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, ".png")]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 }, ".gif")]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 1, 2, 3, 4, 0x57, 0x45, 0x42, 0x50 }, ".webp")]
    [InlineData(new byte[] { 0x3C, 0x73, 0x76, 0x67 }, null)]
    [InlineData(new byte[] { 0x25, 0x50, 0x44, 0x46 }, null)]
    public void Only_real_images_are_recognised(byte[] head, string? expected)
    {
        ArabicDiraco.Api.Controllers.v1.SiteImagesController.DetectImage(head).Should().Be(expected);
    }
}
