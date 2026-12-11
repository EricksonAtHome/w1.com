using System.Text.Json.Nodes;
using FluentAssertions;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;
using Xunit;

namespace ArabicDiraco.UnitTests;

/// <summary>The schema, data, query and permission engines of the website operating system.</summary>
public class CmsEngineTests
{
    private static CmsField Field(string name, string type, Action<CmsField>? configure = null)
    {
        var field = new CmsField { Name = name, Label = name, Type = type };
        configure?.Invoke(field);
        return field;
    }

    private static readonly List<CmsField> PlanFields = new()
    {
        Field("planName", CmsFieldTypes.Text, f => f.Required = true),
        Field("slug", CmsFieldTypes.Slug, f => f.From = "planName"),
        Field("monthlyPrice", CmsFieldTypes.Number, f => { f.Required = true; f.Min = 0; }),
        Field("color", CmsFieldTypes.Color),
        Field("starts", CmsFieldTypes.DateTime),
        Field("coverage", CmsFieldTypes.Select, f => f.Options = new() { new() { Value = "basic", Label = "Basic" }, new() { Value = "full", Label = "Full" } }),
        Field("tags", CmsFieldTypes.Select, f => { f.HasMany = true; f.Options = new() { new() { Value = "a", Label = "A" }, new() { Value = "b", Label = "B" } }; }),
        Field("benefits", CmsFieldTypes.Array, f => { f.MaxRows = 2; f.Fields = new() { Field("title", CmsFieldTypes.Text, g => g.Required = true) }; }),
        Field("contact", CmsFieldTypes.Group, f => f.Fields = new() { Field("email", CmsFieldTypes.Email) }),
        Field("company", CmsFieldTypes.Relationship, f => f.RelationTo = "companies"),
        Field("secret", CmsFieldTypes.Text)
    };

    // ------------------------------------------------------------------ Schema

    [Fact]
    public void Schema_validation_rejects_unsafe_or_inconsistent_field_definitions()
    {
        var known = new List<string> { "companies" };
        CmsSchemaValidator.Validate(PlanFields, new CmsCollectionSettings { TitleField = "planName" }, known, 200).Should().BeEmpty();

        var bad = new List<CmsField>
        {
            Field("1bad", CmsFieldTypes.Text),
            Field("status", CmsFieldTypes.Text),
            Field("dup", CmsFieldTypes.Text),
            Field("dup", CmsFieldTypes.Text),
            Field("kind", "script"),
            Field("link", CmsFieldTypes.Relationship, f => f.RelationTo = "nowhere"),
            Field("pick", CmsFieldTypes.Select),
            Field("size", CmsFieldTypes.Number, f => { f.Min = 10; f.Max = 1; }),
            Field("code", CmsFieldTypes.Text, f => f.Pattern = "(")
        };
        var errors = CmsSchemaValidator.Validate(bad, new CmsCollectionSettings { TitleField = "missing" }, known, 200);
        errors.Keys.Should().HaveCountGreaterThanOrEqualTo(8);
        errors.Values.Should().Contain(m => m.Contains("reserved", StringComparison.OrdinalIgnoreCase));

        CmsSchemaValidator.IsValidSlug("insurance-plans").Should().BeTrue();
        CmsSchemaValidator.IsValidSlug("Insurance Plans").Should().BeFalse();
        CmsSchemaValidator.IsValidSlug("collections").Should().BeFalse("it would clash with an API route");
    }

    [Fact]
    public void Deeply_nested_fields_are_limited()
    {
        CmsField nested = Field("leaf", CmsFieldTypes.Text);
        for (var i = 0; i < 6; i++) { var inner = nested; nested = Field($"g{i}", CmsFieldTypes.Group, f => f.Fields = new() { inner }); }
        CmsSchemaValidator.Validate(new List<CmsField> { nested }, new CmsCollectionSettings(), new List<string>(), 200).Should().NotBeEmpty();
    }

    // ------------------------------------------------------------------ Data

    [Fact]
    public void Data_is_validated_and_normalised_like_the_server_stores_it()
    {
        var input = JsonNode.Parse("""
        {
          "planName": "  Family Plus ",
          "monthlyPrice": "12.5",
          "color": "#AABBCC",
          "starts": "2027-01-05T10:00:00+02:00",
          "coverage": "full",
          "tags": ["b", "a", "b"],
          "benefits": [{ "title": "Dental" }],
          "contact": { "email": "INFO@Example.com" },
          "notAField": "ignored"
        }
        """)!.AsObject();

        var (data, errors, collected) = CmsDataValidator.Validate(PlanFields, input, null);
        errors.Should().BeEmpty();
        data["planName"]!.GetValue<string>().Should().Be("  Family Plus ", "text is stored as typed");
        data["slug"]!.GetValue<string>().Should().Be("family-plus");
        CmsJson.TryNumber(data["monthlyPrice"], out var monthly).Should().BeTrue();
        monthly.Should().Be(12.5);
        data["color"]!.GetValue<string>().Should().Be("#aabbcc");
        data["starts"]!.GetValue<string>().Should().Be("2027-01-05T08:00:00Z");
        data["tags"]!.AsArray().Select(t => t!.GetValue<string>()).Should().Equal("b", "a");
        data["benefits"]![0]!["id"]!.GetValue<string>().Should().MatchRegex("^[a-f0-9]{12}$");
        data.ContainsKey("notAField").Should().BeFalse();
        collected.Relations.Should().BeEmpty();
    }

    [Fact]
    public void Invalid_data_reports_every_problem_by_path()
    {
        var input = JsonNode.Parse("""
        {
          "monthlyPrice": -1,
          "color": "red",
          "coverage": "gold",
          "tags": ["c"],
          "benefits": [{ "title": "" }, { "title": "b" }, { "title": "c" }],
          "contact": { "email": "nope" },
          "company": "not-an-id"
        }
        """)!.AsObject();
        var (_, errors, _) = CmsDataValidator.Validate(PlanFields, input, null);
        errors.Keys.Should().Contain(new[] { "planName", "monthlyPrice", "color", "coverage", "tags.0", "benefits", "benefits.0.title", "contact.email", "company" });
    }

    [Fact]
    public void Missing_keys_keep_stored_values_null_clears_them_and_orphans_survive()
    {
        var existing = JsonNode.Parse("""{ "planName": "Old", "monthlyPrice": 3, "color": "#000000", "removedField": "kept" }""")!.AsObject();
        var input = JsonNode.Parse("""{ "monthlyPrice": 4, "color": null }""")!.AsObject();
        var (data, errors, _) = CmsDataValidator.Validate(PlanFields, input, existing);
        errors.Should().BeEmpty();
        data["planName"]!.GetValue<string>().Should().Be("Old");
        CmsJson.TryNumber(data["monthlyPrice"], out var price).Should().BeTrue();
        price.Should().Be(4);
        data["color"].Should().BeNull();
        data["removedField"]!.GetValue<string>().Should().Be("kept");
    }

    // ------------------------------------------------------------------ Query

    private static (CmsRecord, JsonObject) Record(string title, string json, CmsRecordStatus status = CmsRecordStatus.Draft) =>
        (new CmsRecord { Title = title, Status = status, DataJson = json }, JsonNode.Parse(json)!.AsObject());

    [Fact]
    public void Filters_are_checked_against_the_schema_and_evaluated_in_memory()
    {
        var filter = CmsQuery.Resolve(new CmsFilter
        {
            And = new()
            {
                new() { Field = "monthlyPrice", Op = "lte", Value = JsonValue.Create(50) },
                new() { Or = new() { new() { Field = "tags", Op = "equals", Value = JsonValue.Create("a") }, new() { Field = "status", Op = "equals", Value = JsonValue.Create("published") } } },
                new() { Field = "contact.email", Op = "exists", Value = JsonValue.Create(false) }
            }
        }, PlanFields);

        var (cheapA, cheapAData) = Record("A", """{ "monthlyPrice": 20, "tags": ["a"] }""");
        var (cheapPub, cheapPubData) = Record("B", """{ "monthlyPrice": 30, "tags": ["b"] }""", CmsRecordStatus.Published);
        var (dear, dearData) = Record("C", """{ "monthlyPrice": 80, "tags": ["a"] }""");
        var (withEmail, withEmailData) = Record("D", """{ "monthlyPrice": 10, "tags": ["a"], "contact": { "email": "a@b.co" } }""");

        CmsQuery.Matches(filter, cheapA, cheapAData).Should().BeTrue();
        CmsQuery.Matches(filter, cheapPub, cheapPubData).Should().BeTrue();
        CmsQuery.Matches(filter, dear, dearData).Should().BeFalse();
        CmsQuery.Matches(filter, withEmail, withEmailData).Should().BeFalse();

        FluentActions.Invoking(() => CmsQuery.Resolve(new CmsFilter { Field = "nope", Op = "equals" }, PlanFields)).Should().Throw<CmsException>();
        FluentActions.Invoking(() => CmsQuery.Resolve(new CmsFilter { Field = "benefits", Op = "equals", Value = JsonValue.Create("x") }, PlanFields)).Should().Throw<CmsException>();
        FluentActions.Invoking(() => CmsQuery.Resolve(new CmsFilter { Field = "monthlyPrice", Op = "gt", Value = JsonValue.Create("cheap") }, PlanFields)).Should().Throw<CmsException>();
        FluentActions.Invoking(() => CmsQuery.Resolve(new CmsFilter { Field = "monthlyPrice", Op = "drop table" }, PlanFields)).Should().Throw<CmsException>();
    }

    [Fact]
    public void Sorting_puts_missing_values_last_in_both_directions()
    {
        var items = new[]
        {
            Record("a", """{ "monthlyPrice": 5 }"""), Record("b", "{}"), Record("c", """{ "monthlyPrice": 50 }""")
        }.Select(r => (r.Item1, r.Item2)).ToList();
        var ascending = CmsQuery.Sort(items, CmsQuery.ResolveSort("monthlyPrice", PlanFields)).Select(i => i.Record.Title);
        ascending.Should().Equal("a", "c", "b");
        var descending = CmsQuery.Sort(items, CmsQuery.ResolveSort("-monthlyPrice", PlanFields)).Select(i => i.Record.Title);
        descending.Should().Equal("c", "a", "b");
    }

    // ------------------------------------------------------------------ Permissions

    [Fact]
    public void Roles_combine_and_field_denials_only_apply_when_every_role_denies()
    {
        var reader = new CmsPermissionDocument { Rules = { new CmsPermissionRule { Resource = "collection:plans", Actions = new() { "read" }, DenyRead = new() { "secret", "monthlyPrice" } } } };
        var pricer = new CmsPermissionDocument { Rules = { new CmsPermissionRule { Resource = "collection:*", Actions = new() { "read", "update" }, DenyRead = new() { "secret" } } } };

        var read = CmsPermissionEngine.Evaluate(new[] { reader, pricer }, "collection:plans", "read", "Production");
        read.Allowed.Should().BeTrue();
        read.DeniedFields.Should().BeEquivalentTo(new[] { "secret" });

        CmsPermissionEngine.Evaluate(new[] { reader }, "collection:plans", "update", "Production").Allowed.Should().BeFalse();
        CmsPermissionEngine.Evaluate(new[] { reader }, "collection:other", "read", "Production").Allowed.Should().BeFalse();
        CmsPermissionEngine.Evaluate(new[] { new CmsPermissionDocument { All = true } }, "anything", "delete", "Production").Unrestricted.Should().BeTrue();
    }

    [Fact]
    public void Rules_can_be_limited_to_environments_and_to_own_records()
    {
        var staging = new CmsPermissionDocument { Rules = { new CmsPermissionRule { Resource = "collection:*", Actions = new() { "*" }, Environments = new() { "Staging" } } } };
        CmsPermissionEngine.Evaluate(new[] { staging }, "collection:plans", "delete", "Staging").Allowed.Should().BeTrue();
        CmsPermissionEngine.Evaluate(new[] { staging }, "collection:plans", "delete", "Production").Allowed.Should().BeFalse();

        var own = new CmsPermissionDocument { Rules = { new CmsPermissionRule { Resource = "collection:plans", Actions = new() { "update" }, Scope = "own" } } };
        var decision = CmsPermissionEngine.Evaluate(new[] { own }, "collection:plans", "update", "Production");
        decision.Allowed.Should().BeTrue();
        decision.Unrestricted.Should().BeFalse();
        var me = Guid.NewGuid();
        var filter = CmsPermissionEngine.ToFilter(decision, PlanFields, me);
        CmsQuery.Matches(filter, new CmsRecord { OwnerId = me }, new JsonObject()).Should().BeTrue();
        CmsQuery.Matches(filter, new CmsRecord { OwnerId = Guid.NewGuid() }, new JsonObject()).Should().BeFalse();
    }

    [Fact]
    public void Built_in_roles_follow_account_roles_and_custom_rules_are_validated()
    {
        CmsBuiltInRoles.DefaultFor(UserRole.SuperAdmin).Should().Be(CmsBuiltInRoles.SuperAdmin);
        CmsBuiltInRoles.DefaultFor(UserRole.Admin).Should().Be(CmsBuiltInRoles.Administrator);
        CmsBuiltInRoles.DefaultFor(UserRole.Editor).Should().Be(CmsBuiltInRoles.Editor);
        CmsBuiltInRoles.DefaultFor(UserRole.User).Should().BeNull();
        CmsAccessService.ParsePermissions(CmsBuiltInRoles.SuperAdmin, "{}").All.Should().BeTrue("the super administrator role can't be narrowed");

        var invalid = new CmsPermissionDocument { Rules = { new CmsPermissionRule { Resource = "", Actions = new() { "explode" }, Scope = "team", Environments = new() { "Moon" } } } };
        CmsPermissionEngine.Validate(invalid).Should().NotBeEmpty();
    }

    // ------------------------------------------------------------------ Diff

    [Fact]
    public void Diff_lists_added_removed_and_changed_paths()
    {
        var before = JsonNode.Parse("""{ "a": 1, "b": { "c": "x" }, "gone": true }""");
        var after = JsonNode.Parse("""{ "a": 2, "b": { "c": "x", "d": "new" } }""");
        var changes = CmsJsonDiff.Compare(before, after).ToDictionary(c => c.Path, c => c.Change);
        changes.Should().BeEquivalentTo(new Dictionary<string, string> { ["a"] = "changed", ["b.d"] = "added", ["gone"] = "removed" });
    }
}
