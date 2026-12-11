using System.Net;
using System.Text.Json.Nodes;
using FluentAssertions;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Products;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Infrastructure.Services;
using Xunit;

namespace ArabicDiraco.UnitTests;

/// <summary>Products phases 1–2: host names, product status rules, domain checks and settings.</summary>
public class ProductPlatformTests
{
    // ------------------------------------------------------------------ Host names

    [Theory]
    [InlineData("insure.diraco.com", "insure.diraco.com")]
    [InlineData("  Insure.DIRACO.com  ", "insure.diraco.com")]
    [InlineData("https://insure.diraco.com/claims?x=1#top", "insure.diraco.com")]
    [InlineData("insure.diraco.com:443", "insure.diraco.com")]
    [InlineData("insure.diraco.com.", "insure.diraco.com")]
    [InlineData("car.localhost:3002", "car.localhost")]
    [InlineData("بيت.Diraco.com", "xn--ngbe9g.diraco.com")]
    [InlineData("a-b.c-d.example.ae", "a-b.c-d.example.ae")]
    public void Hosts_are_normalised(string input, string expected)
    {
        ProductHost.Normalize(input, out var error).Should().Be(expected, error);
        error.Should().BeNull();
    }

    [Theory]
    [InlineData("", "Enter a host name")]
    [InlineData("localhost", "full host name")]
    [InlineData("10.0.0.1", "IP address")]
    [InlineData("[::1]:80", "IP address")]
    [InlineData("192.168.1.10:8080", "IP address")]
    [InlineData("user@insure.diraco.com", "only the host")]
    [InlineData("insure.diraco.com:abc", "valid host")]
    [InlineData("*.diraco.com", "letters, digits and dashes")]
    [InlineData("-insure.diraco.com", "letters, digits and dashes")]
    [InlineData("insure_.diraco.com", "letters, digits and dashes")]
    [InlineData("insure..diraco.com", "letters, digits and dashes")]
    [InlineData("insure.diraco.123", "IP address")]
    public void Invalid_hosts_are_refused_with_a_reason(string input, string reason)
    {
        ProductHost.Normalize(input, out var error).Should().BeNull();
        error.Should().Contain(reason);
    }

    [Fact]
    public void Very_long_hosts_and_labels_are_refused()
    {
        ProductHost.Normalize(new string('a', 64) + ".diraco.com", out _).Should().BeNull();
        ProductHost.Normalize(string.Join('.', Enumerable.Repeat(new string('a', 60), 5)) + ".com", out var error).Should().BeNull();
        error.Should().Contain("253");
    }

    [Fact]
    public void Platform_domains_are_recognised_by_their_suffix_only()
    {
        var platform = new[] { "diraco.com", " Diraco.AE. " };
        ProductHost.KindOf("insure.diraco.com", platform).Should().Be(ProductDomainKinds.Platform);
        ProductHost.KindOf("a.b.diraco.ae", platform).Should().Be(ProductDomainKinds.Platform);
        ProductHost.KindOf("diraco.com", platform).Should().Be(ProductDomainKinds.Platform);
        ProductHost.KindOf("notdiraco.com", platform).Should().Be(ProductDomainKinds.Custom);
        ProductHost.KindOf("diraco.com.evil.example", platform).Should().Be(ProductDomainKinds.Custom);
        ProductHost.IsLocal("car.localhost").Should().BeTrue();
        ProductHost.IsLocal("localhost.diraco.com").Should().BeFalse();
        ProductHost.Display(ProductHost.Normalize("تأمين.diraco.com", out _)!).Should().Be("تأمين.diraco.com");
        ProductHost.Normalize("تأمين.diraco.com", out _).Should().StartWith("xn--");
    }

    // ------------------------------------------------------------------ Status rules

    [Theory]
    [InlineData("draft", "active", CmsActions.Publish)]
    [InlineData("active", "draft", CmsActions.Publish)]
    [InlineData("maintenance", "draft", CmsActions.Publish)]
    [InlineData("active", "maintenance", CmsActions.Update)]
    [InlineData("maintenance", "active", CmsActions.Update)]
    [InlineData("active", "retired", CmsActions.Delete)]
    [InlineData("draft", "retired", CmsActions.Delete)]
    [InlineData("retired", "draft", CmsActions.Update)]
    [InlineData("retired", "active", null)]
    [InlineData("draft", "maintenance", null)]
    [InlineData("draft", "unknown", null)]
    public void Each_status_change_needs_a_specific_permission(string from, string to, string? action) =>
        ProductService.ActionFor(from, to).Should().Be(action);

    [Fact]
    public void A_product_goes_live_only_with_an_active_primary_domain()
    {
        var product = new Product { Key = "insure", Name = "Insurance" };
        ProductService.BlockedBecause(product, ProductStatuses.Active).Should().Contain("Add a domain");
        product.Domains.Add(new ProductDomain { Host = "insure.diraco.com", IsPrimary = true, Status = ProductDomainStatuses.Disabled });
        product.Domains.Add(new ProductDomain { Host = "insure.diraco.ae", Status = ProductDomainStatuses.Active });
        ProductService.BlockedBecause(product, ProductStatuses.Active).Should().Contain("primary");
        product.Domains.First().Status = ProductDomainStatuses.Active;
        ProductService.BlockedBecause(product, ProductStatuses.Active).Should().BeNull();
        ProductService.BlockedBecause(new Product(), ProductStatuses.Draft).Should().BeNull("going back to draft is always possible");
        ProductStatuses.IsLive(ProductStatuses.Maintenance).Should().BeTrue();
        ProductStatuses.IsLive(ProductStatuses.Retired).Should().BeFalse();
    }

    // ------------------------------------------------------------------ Domain checks

    [Fact]
    public void Check_results_set_the_connection_and_certificate_status()
    {
        var now = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
        var domain = new ProductDomain { Host = "insure.diraco.com" };

        ProductDomainChecks.Apply(domain, "insure", new(false, false, null, null, ProductSslStatuses.Unknown, null, null), now).Should().BeTrue();
        domain.CheckStatus.Should().Be(ProductCheckStatuses.NotConnected);
        domain.CheckError.Should().NotBeNullOrEmpty();
        domain.ConnectedAtUtc.Should().BeNull();

        ProductDomainChecks.Apply(domain, "insure", new(true, true, null, null, ProductSslStatuses.Valid, now.AddDays(80), "R11"), now).Should().BeTrue();
        domain.CheckStatus.Should().Be(ProductCheckStatuses.Connected, "a draft product's portal answers without a product key");
        domain.CheckError.Should().BeNull();
        domain.ConnectedAtUtc.Should().Be(now);
        domain.SslIssuer.Should().Be("R11");

        ProductDomainChecks.Apply(domain, "insure", new(true, true, "insure", null, ProductSslStatuses.Valid, now.AddDays(80), "R11"), now.AddHours(6))
            .Should().BeFalse("nothing changed");
        domain.ConnectedAtUtc.Should().Be(now, "the first connection is kept");
        domain.CheckedAtUtc.Should().Be(now.AddHours(6));

        ProductDomainChecks.Apply(domain, "insure", new(true, true, "car", null, ProductSslStatuses.Valid, null, null), now).Should().BeTrue();
        domain.CheckStatus.Should().Be(ProductCheckStatuses.WrongProduct);
        domain.CheckError.Should().Contain("car");

        ProductDomainChecks.Apply(domain, "insure", new(true, false, null, null, ProductSslStatuses.Invalid, null, null), now);
        domain.CheckStatus.Should().Be(ProductCheckStatuses.NotConnected);
        domain.SslStatus.Should().Be(ProductSslStatuses.Invalid);
    }

    [Fact]
    public void Certificates_close_to_expiry_are_reported()
    {
        var now = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);
        ProductDomainChecks.SslStatusFor(now.AddDays(90), now).Should().Be(ProductSslStatuses.Valid);
        ProductDomainChecks.SslStatusFor(now.AddDays(ProductSslStatuses.ExpiringDays), now).Should().Be(ProductSslStatuses.Expiring);
        ProductDomainChecks.SslStatusFor(now.AddDays(2), now).Should().Be(ProductSslStatuses.Expiring);
        ProductDomainChecks.SslStatusFor(now.AddMinutes(-1), now).Should().Be(ProductSslStatuses.Invalid);
    }

    [Theory]
    [InlineData("8.8.8.8", true)]
    [InlineData("104.16.0.1", true)]
    [InlineData("2606:4700::1111", true)]
    [InlineData("127.0.0.1", false)]
    [InlineData("10.1.2.3", false)]
    [InlineData("172.16.0.1", false)]
    [InlineData("172.31.255.255", false)]
    [InlineData("172.32.0.1", true)]
    [InlineData("192.168.0.1", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("100.64.0.1", false)]
    [InlineData("0.0.0.0", false)]
    [InlineData("224.0.0.1", false)]
    [InlineData("255.255.255.255", false)]
    [InlineData("198.18.0.1", false)]
    [InlineData("::1", false)]
    [InlineData("::", false)]
    [InlineData("fe80::1", false)]
    [InlineData("fd00::1", false)]
    [InlineData("ff02::1", false)]
    [InlineData("::ffff:127.0.0.1", false)]
    [InlineData("::ffff:10.0.0.1", false)]
    [InlineData("::ffff:8.8.8.8", true)]
    [InlineData("2001:db8::1", false)]
    public void The_domain_check_never_connects_to_internal_addresses(string address, bool allowed) =>
        ProductDomainProbe.IsPublic(IPAddress.Parse(address)).Should().Be(allowed);

    // ------------------------------------------------------------------ Settings

    [Fact]
    public void Settings_are_validated_field_by_field_and_together()
    {
        var (defaults, errors, _) = CmsDataValidator.Validate(ProductSettingsSchema.Fields, new JsonObject(), null);
        errors.Should().BeEmpty();
        defaults["defaultLanguage"]!.GetValue<string>().Should().Be("en");

        var input = new JsonObject
        {
            ["defaultLanguage"] = "fr",
            ["supportPhone"] = "call me",
            ["analyticsProvider"] = "plausible",
            ["ogImageUrl"] = "http://img.example.com/x.png"
        };
        var (settings, fieldErrors, _) = CmsDataValidator.Validate(ProductSettingsSchema.Fields, input, defaults);
        fieldErrors.Keys.Should().Contain(new[] { "defaultLanguage", "supportPhone" });
        var together = new CmsValidationErrors();
        ProductSettingsSchema.CheckTogether(settings, together);
        together.Keys.Should().Contain(new[] { "settings.analyticsId", "settings.ogImageUrl" });

        var ok = new JsonObject { ["analyticsProvider"] = "google", ["analyticsId"] = "G-ABC123", ["ogImageUrl"] = "https://img.example.com/x.png" };
        var (good, goodErrors, _) = CmsDataValidator.Validate(ProductSettingsSchema.Fields, ok, defaults);
        goodErrors.Should().BeEmpty();
        var none = new CmsValidationErrors();
        ProductSettingsSchema.CheckTogether(good, none);
        none.Should().BeEmpty();
        good["defaultLanguage"]!.GetValue<string>().Should().Be("en", "keys left out keep their value");
    }
}
