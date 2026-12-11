using FluentAssertions;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Ledger;
using ArabicDiraco.Application.Legal;
using ArabicDiraco.Domain.Entities;
using Xunit;

namespace ArabicDiraco.UnitTests;

/// <summary>Enterprise phases E1–E2: money arithmetic, legal codes and the product launch checklist.</summary>
public class EnterpriseFoundationTests
{
    // ------------------------------------------------------------------ Money

    [Theory]
    [InlineData("1250.50", 2, 125050)]
    [InlineData("1250.5", 2, 125050)]
    [InlineData("100,000.00", 2, 10000000)]
    [InlineData(" 1 000 ", 2, 100000)]
    [InlineData("0.01", 2, 1)]
    [InlineData("12.345", 3, 12345)]
    [InlineData("12.3", 3, 12300)]
    [InlineData("5000", 0, 5000)]
    [InlineData("0", 2, 0)]
    public void Amounts_parse_into_whole_minor_units(string text, int minorUnits, long expected)
    {
        LedgerMoney.ParseMinor(text, minorUnits, out var error).Should().Be(expected, error);
        error.Should().BeNull();
    }

    [Theory]
    [InlineData("12.345", 2, "This currency has 2 decimals.")]
    [InlineData("12.5", 0, "This currency has no decimals.")]
    [InlineData("-10", 2, "Enter an amount")]
    [InlineData("1e5", 2, "Enter an amount")]
    [InlineData("12.", 2, "Enter an amount")]
    [InlineData("", 2, "Enter an amount")]
    [InlineData(null, 2, "Enter an amount")]
    [InlineData("ten", 2, "Enter an amount")]
    [InlineData("10000000000000.01", 2, "too large")]
    public void Bad_amounts_are_refused_with_a_reason(string? text, int minorUnits, string reason)
    {
        LedgerMoney.ParseMinor(text, minorUnits, out var error).Should().BeNull();
        error.Should().Contain(reason);
    }

    [Theory]
    [InlineData("3.6725", "3.6725")]
    [InlineData("0.0000000001", "0.0000000001")]
    [InlineData("1000000", "1000000")]
    public void Rates_keep_their_exact_decimals(string text, string expected)
    {
        var rate = LedgerMoney.ParseRate(text, out var error);
        error.Should().BeNull();
        LedgerMoney.FormatRate(rate!.Value).Should().Be(expected);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("0.0")]
    [InlineData("-1")]
    [InlineData("1000000.5")]
    [InlineData("1.12345678901")]
    [InlineData("abc")]
    public void Bad_rates_are_refused(string text)
    {
        LedgerMoney.ParseRate(text, out var error).Should().BeNull();
        error.Should().NotBeNullOrEmpty();
    }

    [Theory]
    // 1,000.00 USD at 3.6725 = 3,672.50 AED
    [InlineData(100000, 2, "3.6725", 2, 367250)]
    // 0.01 USD at 3.6725 = 0.036725 AED → 0.04 (half away from zero)
    [InlineData(1, 2, "3.6725", 2, 4)]
    // 1.005 → 1.01: midpoint goes away from zero, not to even
    [InlineData(1005, 3, "1", 2, 101)]
    [InlineData(1015, 3, "1", 2, 102)]
    // 10.000 KWD (3 decimals) at 11.95 AED = 119.50 AED
    [InlineData(10000, 3, "11.95", 2, 11950)]
    // 1,000 JPY (no decimals) at 0.0245 AED = 24.50 AED
    [InlineData(1000, 0, "0.0245", 2, 2450)]
    // 100.00 AED into JPY at 40.8163 = 4,081.63 → 4,082 JPY
    [InlineData(10000, 2, "40.8163", 0, 4082)]
    public void Conversions_scale_between_decimals_and_round_once(long amount, int from, string rate, int to, long expected)
    {
        LedgerMoney.Convert(amount, from, decimal.Parse(rate, System.Globalization.CultureInfo.InvariantCulture), to).Should().Be(expected);
    }

    [Fact]
    public void Conversions_above_the_line_limit_are_refused_not_overflowed()
    {
        LedgerMoney.TryConvert(LedgerMoney.MaxLineMinor, 0, LedgerMoney.MaxRate, 4).Should().BeNull("1e15 × 1e6 × 10^4 is over the line limit");
        var act = () => LedgerMoney.Convert(LedgerMoney.MaxLineMinor, 0, LedgerMoney.MaxRate, 4);
        act.Should().Throw<OverflowException>();
        LedgerMoney.TryConvert(LedgerMoney.MaxLineMinor, 2, 1m, 2).Should().Be(LedgerMoney.MaxLineMinor);
        LedgerMoney.TryConvert(1, 2, 0.0000000001m, 2).Should().Be(0, "tiny results round to zero; the service refuses those");
    }

    [Theory]
    [InlineData(125050, 2, "1250.50")]
    [InlineData(5, 2, "0.05")]
    [InlineData(-5, 2, "-0.05")]
    [InlineData(12345, 3, "12.345")]
    [InlineData(5000, 0, "5000")]
    [InlineData(0, 2, "0.00")]
    public void Minor_units_format_with_the_currency_decimals(long minor, int minorUnits, string expected)
    {
        LedgerMoney.Format(minor, minorUnits).Should().Be(expected);
    }

    [Theory]
    [InlineData("asset", true)]
    [InlineData("expense", true)]
    [InlineData("liability", false)]
    [InlineData("equity", false)]
    [InlineData("income", false)]
    public void Assets_and_expenses_are_debit_normal(string type, bool debitNormal)
    {
        LedgerAccountTypes.IsDebitNormal(type).Should().Be(debitNormal);
    }

    // ------------------------------------------------------------------ Legal codes

    [Theory]
    [InlineData("ae", "AE")]
    [InlineData(" nl ", "NL")]
    [InlineData("BE", "BE")]
    public void Countries_are_iso_codes(string input, string expected)
    {
        var errors = new CmsValidationErrors();
        LegalCodes.Country(input, errors, "countryCode").Should().Be(expected);
        errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("XX")]
    [InlineData("UAE")]
    [InlineData("EU")]
    [InlineData("")]
    public void Unknown_countries_are_refused(string input)
    {
        var errors = new CmsValidationErrors();
        LegalCodes.Country(input, errors, "countryCode").Should().BeNull();
        errors.Should().ContainKey("countryCode");
    }

    [Theory]
    [InlineData("ae", "AE")]
    [InlineData("AE-DU", "AE-DU")]
    [InlineData("ae-du", "AE-DU")]
    [InlineData("NL-NH", "NL-NH")]
    [InlineData("EU", "EU")]
    public void Jurisdictions_are_countries_regions_or_the_eu(string input, string expected)
    {
        var errors = new CmsValidationErrors();
        LegalCodes.Jurisdiction(input, errors, "jurisdiction").Should().Be(expected);
        errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("EU-NL")]
    [InlineData("XX-DU")]
    [InlineData("AE-")]
    [InlineData("AE-DUBAI")]
    [InlineData("Dubai")]
    public void Bad_jurisdictions_are_refused(string input)
    {
        var errors = new CmsValidationErrors();
        LegalCodes.Jurisdiction(input, errors, "jurisdiction").Should().BeNull();
        errors.Should().ContainKey("jurisdiction");
    }

    [Theory]
    [InlineData("diraco-uae", true)]
    [InlineData("nl1", true)]
    [InlineData("a", false)]
    [InlineData("-uae", false)]
    [InlineData("uae-", false)]
    [InlineData("DIRACO", false)]
    [InlineData("diraco_uae", false)]
    public void Entity_keys_are_short_lowercase_slugs(string key, bool ok)
    {
        LegalCodes.IsKey(key).Should().Be(ok);
    }

    [Theory]
    [InlineData("Asia/Dubai")]
    [InlineData("Europe/Amsterdam")]
    [InlineData("UTC")]
    public void Time_zones_are_iana_names(string zone)
    {
        var errors = new CmsValidationErrors();
        LegalCodes.TimeZone(zone, errors, "timeZone").Should().Be(zone);
        errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("GMT+4")]
    [InlineData("dubai")]
    [InlineData("")]
    public void Bad_time_zones_are_refused(string zone)
    {
        var errors = new CmsValidationErrors();
        LegalCodes.TimeZone(zone, errors, "timeZone").Should().BeNull();
        errors.Should().ContainKey("timeZone");
    }

    // ------------------------------------------------------------------ Launch checklist

    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

    private static Product LiveReadyProduct(LegalEntity? entity)
    {
        var product = new Product { Key = "insure", Name = "DIRACO Insurance", LegalEntityId = entity?.Id };
        product.Domains.Add(new ProductDomain { Host = "insure.diraco.com", IsPrimary = true, Status = "active" });
        return product;
    }

    private static LegalEntity Entity(string status = "active") =>
        new() { Id = Guid.NewGuid(), Key = "diraco-uae", Name = "DIRACO UAE", CountryCode = "AE", Status = status };

    private static RegulatoryRequirement Requirement(string status, bool launch = true, string category = "licence", DateTime? until = null) =>
        new() { Jurisdiction = "AE", Title = $"{category} {status}", Category = category, Status = status, IsRequiredForLaunch = launch, ValidUntilUtc = until };

    [Fact]
    public void A_product_with_a_domain_an_active_entity_and_no_requirements_is_ready()
    {
        var entity = Entity();
        var readiness = ProductLaunchRules.Evaluate(LiveReadyProduct(entity), entity, Array.Empty<RegulatoryRequirement>(), Array.Empty<string>(), Now);
        readiness.Ready.Should().BeTrue();
        readiness.Items.Select(i => i.Key).Should().Equal("domain", "legalEntity", "register");
        ProductLaunchRules.FirstBlocker(readiness).Should().BeNull();
    }

    [Fact]
    public void A_missing_or_inactive_entity_blocks_launch()
    {
        var none = ProductLaunchRules.Evaluate(LiveReadyProduct(null), null, Array.Empty<RegulatoryRequirement>(), Array.Empty<string>(), Now);
        none.Ready.Should().BeFalse();
        ProductLaunchRules.FirstBlocker(none).Should().Contain("Choose the legal entity");

        var inactive = Entity("inactive");
        var blocked = ProductLaunchRules.Evaluate(LiveReadyProduct(inactive), inactive, Array.Empty<RegulatoryRequirement>(), Array.Empty<string>(), Now);
        ProductLaunchRules.FirstBlocker(blocked).Should().Contain("is inactive");
    }

    [Fact]
    public void A_product_without_a_domain_lists_the_domain_first()
    {
        var entity = Entity();
        var product = new Product { Key = "insure", LegalEntityId = entity.Id };
        var readiness = ProductLaunchRules.Evaluate(product, entity, Array.Empty<RegulatoryRequirement>(), Array.Empty<string>(), Now);
        ProductLaunchRules.FirstBlocker(readiness).Should().Be("Add a domain before the product goes live.");
    }

    [Theory]
    [InlineData("open", false)]
    [InlineData("in_review", false)]
    [InlineData("rejected", false)]
    [InlineData("approved", true)]
    [InlineData("not_applicable", true)]
    public void Only_approved_or_not_applicable_launch_requirements_pass(string status, bool ready)
    {
        var entity = Entity();
        var readiness = ProductLaunchRules.Evaluate(LiveReadyProduct(entity), entity, new[] { Requirement(status) }, Array.Empty<string>(), Now);
        readiness.Ready.Should().Be(ready);
    }

    [Fact]
    public void Optional_requirements_do_not_block_and_expired_approvals_do()
    {
        var entity = Entity();
        var optional = ProductLaunchRules.Evaluate(LiveReadyProduct(entity), entity, new[] { Requirement("open", launch: false) }, Array.Empty<string>(), Now);
        optional.Ready.Should().BeTrue();

        var expired = Requirement("approved", until: Now.AddDays(-1));
        ProductLaunchRules.IsExpired(expired, Now).Should().BeTrue();
        var readiness = ProductLaunchRules.Evaluate(LiveReadyProduct(entity), entity, new[] { expired }, Array.Empty<string>(), Now);
        readiness.Ready.Should().BeFalse();
        ProductLaunchRules.FirstBlocker(readiness).Should().Contain("(approval expired)");

        var valid = Requirement("approved", until: Now.AddDays(30));
        ProductLaunchRules.Evaluate(LiveReadyProduct(entity), entity, new[] { valid }, Array.Empty<string>(), Now).Ready.Should().BeTrue();
    }

    [Fact]
    public void Regulated_modules_need_an_approved_legal_review()
    {
        var entity = Entity();
        var noReview = ProductLaunchRules.Evaluate(LiveReadyProduct(entity), entity, Array.Empty<RegulatoryRequirement>(), new[] { "Insurance" }, Now);
        noReview.Ready.Should().BeFalse();
        noReview.Items.Last().Key.Should().Be("legalReview");
        ProductLaunchRules.FirstBlocker(noReview).Should().Contain("Insurance");

        // An optional review still counts as the review, once approved.
        var review = Requirement("approved", launch: false, category: "legal_review");
        ProductLaunchRules.Evaluate(LiveReadyProduct(entity), entity, new[] { review }, new[] { "Insurance" }, Now).Ready.Should().BeTrue();

        var expiredReview = Requirement("approved", launch: false, category: "legal_review", until: Now);
        ProductLaunchRules.Evaluate(LiveReadyProduct(entity), entity, new[] { expiredReview }, new[] { "Insurance" }, Now).Ready.Should().BeFalse();
    }

    [Fact]
    public void Long_lists_of_missing_requirements_are_shortened()
    {
        var entity = Entity();
        var many = Enumerable.Range(1, 5).Select(i => new RegulatoryRequirement
        {
            Jurisdiction = "AE", Title = $"Licence {i}", Category = "licence", Status = "open", IsRequiredForLaunch = true
        }).ToArray();
        var detail = ProductLaunchRules.FirstBlocker(ProductLaunchRules.Evaluate(LiveReadyProduct(entity), entity, many, Array.Empty<string>(), Now));
        detail.Should().StartWith("5 of 5 launch requirement(s) not approved yet").And.EndWith("; …");
    }
}
