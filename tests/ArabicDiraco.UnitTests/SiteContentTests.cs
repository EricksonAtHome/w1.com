using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Infrastructure.Persistence;
using Xunit;

namespace ArabicDiraco.UnitTests;

public class SiteContentTests
{
    private static ArabicDiracoDbContext NewDb() =>
        new(new DbContextOptionsBuilder<ArabicDiracoDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    [Fact]
    public async Task Seeder_creates_diraco_site_once_without_invented_portfolio_or_people()
    {
        using var db = NewDb();
        await DiracoSiteSeeder.SeedAsync(db);
        await DiracoSiteSeeder.SeedAsync(db);

        db.Sites.Should().ContainSingle(s => s.Key == "diraco");
        db.SitePages.Select(p => p.Slug).Should().Contain(new[] { "home", "about", "investments", "group", "strategy", "corporate/governance", "contact" });
        db.SitePages.Select(p => p.Slug).Should().NotContain(new[] { "insurance", "businesses" });
        db.SiteEntries.Select(e => e.Collection).Distinct().Should().BeEquivalentTo(new[] { "divisions" });
        db.SiteEntries.Select(e => e.Slug).Should().BeEquivalentTo(new[] { "holdings", "strategic-investments", "private-investments", "acquisitions", "corporate-development", "asset-management" });
    }

    [Fact]
    public async Task Public_reads_hide_drafts_and_admin_reads_include_them()
    {
        using var db = NewDb();
        await DiracoSiteSeeder.SeedAsync(db);
        var service = new SiteContentService(db);

        var draft = await service.SaveEntryAsync("diraco", null, new UpsertSiteEntryRequest(
            "news", "draft-item", "Draft", null, null, null, null, null, null, null, null,
            IsPublished: false, IsFeatured: false, SortOrder: 0, PublishedAtUtc: null), CancellationToken.None);
        draft.IsSuccess.Should().BeTrue();

        (await service.GetEntriesAsync("diraco", "news", includeDrafts: false, false, 0, CancellationToken.None)).Value.Should().BeEmpty();
        (await service.GetEntriesAsync("diraco", "news", includeDrafts: true, false, 0, CancellationToken.None)).Value.Should().HaveCount(1);
        (await service.GetEntryBySlugAsync("diraco", "news", "draft-item", CancellationToken.None)).IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task Pages_reject_bad_slugs_duplicates_and_non_list_sections()
    {
        using var db = NewDb();
        await DiracoSiteSeeder.SeedAsync(db);
        var service = new SiteContentService(db);

        UpsertSitePageRequest Page(string slug, string sections = "[]") =>
            new(slug, "Title", null, null, null, null, null, Json(sections), null, null, null, true, 0);

        (await service.SavePageAsync("diraco", null, Page("Bad Slug!"), CancellationToken.None)).IsFailure.Should().BeTrue();
        (await service.SavePageAsync("diraco", null, Page("about"), CancellationToken.None)).Error.Should().Contain("already exists");
        (await service.SavePageAsync("diraco", null, Page("new-page", "{}"), CancellationToken.None)).IsFailure.Should().BeTrue();

        var created = await service.SavePageAsync("diraco", null, Page("corporate/new-page", "[{\"type\":\"text\",\"heading\":\"Hi\"}]"), CancellationToken.None);
        created.IsSuccess.Should().BeTrue();
        created.Value.Sections[0].GetProperty("heading").GetString().Should().Be("Hi");
        (await service.GetPageBySlugAsync("diraco", "/corporate/new-page/", CancellationToken.None)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Deleting_a_page_frees_its_slug()
    {
        using var db = NewDb();
        await DiracoSiteSeeder.SeedAsync(db);
        var service = new SiteContentService(db);
        var about = db.SitePages.Single(p => p.Slug == "about");

        (await service.DeletePageAsync("diraco", about.Id, CancellationToken.None)).IsSuccess.Should().BeTrue();
        (await service.GetPageBySlugAsync("diraco", "about", CancellationToken.None)).IsFailure.Should().BeTrue();
        var again = await service.SavePageAsync("diraco", null,
            new UpsertSitePageRequest("about", "About", null, null, null, null, null, null, null, null, null, true, 0), CancellationToken.None);
        again.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Bootstrap_picks_only_site_tables_and_makes_them_idempotent()
    {
        const string script = """
            CREATE TABLE "Users" ("Id" uuid NOT NULL);
            CREATE TABLE "Sites" ("Id" uuid NOT NULL, "Key" character varying(64) NOT NULL);
            CREATE TABLE "SitePages" ("Id" uuid NOT NULL, "SiteId" uuid NOT NULL);
            CREATE UNIQUE INDEX "IX_Users_Email" ON "Users" ("Email");
            CREATE UNIQUE INDEX "IX_Sites_Key" ON "Sites" ("Key");
            CREATE INDEX "IX_SiteEntries_SiteId_Collection_SortOrder" ON "SiteEntries" ("SiteId", "Collection", "SortOrder");
            """;

        var statements = SiteContentBootstrap.BuildStatements(script);

        statements.Should().HaveCount(4);
        statements.Should().NotContain(s => s.Contains("\"Users\""));
        statements[0].Should().StartWith("CREATE TABLE IF NOT EXISTS \"Sites\"");
        statements.Should().Contain(s => s.StartsWith("CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Sites_Key\""));
        statements.Should().Contain(s => s.StartsWith("CREATE INDEX IF NOT EXISTS \"IX_SiteEntries"));
    }

    [Fact]
    public void Bootstrap_works_on_the_real_postgres_create_script()
    {
        using var db = new ArabicDiracoDbContext(new DbContextOptionsBuilder<ArabicDiracoDbContext>()
            .UseNpgsql("Host=localhost;Database=unused").Options);

        var statements = SiteContentBootstrap.BuildStatements(db.Database.GenerateCreateScript());

        statements.Should().Contain(s => s.StartsWith("CREATE TABLE IF NOT EXISTS \"Sites\""));
        statements.Should().Contain(s => s.StartsWith("CREATE TABLE IF NOT EXISTS \"SitePages\""));
        statements.Should().Contain(s => s.StartsWith("CREATE TABLE IF NOT EXISTS \"SiteEntries\""));
        statements.Should().Contain(s => s.Contains("IF NOT EXISTS \"IX_SitePages_SiteId_Slug\""));
        statements.Should().OnlyContain(s => s.Contains("IF NOT EXISTS"));
        statements.FindIndex(s => s.Contains("TABLE IF NOT EXISTS \"Sites\""))
            .Should().BeLessThan(statements.FindIndex(s => s.Contains("TABLE IF NOT EXISTS \"SitePages\"")));
    }
}
