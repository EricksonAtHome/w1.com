using FluentAssertions;
using ArabicDiraco.Application.Navigation;
using Xunit;

namespace ArabicDiraco.UnitTests;

/// <summary>The shared menu bar and footer: what is accepted, and what each site shows.</summary>
public class NavigationRulesTests
{
    private static readonly string[] Sites = { NavigationSites.Main, "insure", "car" };

    private static NavigationLink Link(string label, string href, bool local = false, params string[] hiddenOn) =>
        new() { Label = label, Href = href, Local = local, HiddenOn = hiddenOn.ToList() };

    [Theory]
    [InlineData("/news", true)]
    [InlineData("/about#team", true)]
    [InlineData("https://diraco.com/news", true)]
    [InlineData("http://partner.example.org", true)]
    [InlineData("mailto:info@diraco.com", true)]
    [InlineData("tel:+971-4-000-0000", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("data:text/html,hi", false)]
    [InlineData("//evil.example.org", false)]
    [InlineData("/a b", false)]
    [InlineData("/a\\b", false)]
    [InlineData("news", false)]
    [InlineData("ftp://files.example.org", false)]
    [InlineData("mailto:nobody", false)]
    [InlineData("tel:call-me", false)]
    public void Only_paths_web_addresses_mail_and_phone_links_are_accepted(string href, bool ok)
    {
        var (_, errors) = NavigationRules.Normalize(new NavigationDocument { Header = { Link("x", href) } }, Sites);
        errors.ContainsKey("header[0].href").Should().Be(!ok);
    }

    [Theory]
    [InlineData("https://diraco.com", "https://diraco.com")]
    [InlineData("https://Diraco.COM/", "https://diraco.com")]
    [InlineData("https://diraco.com:8443", "https://diraco.com:8443")]
    [InlineData("http://localhost:5173", "http://localhost:5173")]
    [InlineData("http://diraco.com", null)]
    [InlineData("https://diraco.com/en", null)]
    [InlineData("https://diraco.com/?a=1", null)]
    [InlineData("diraco.com", null)]
    public void The_main_website_address_is_a_bare_https_origin(string value, string? expected) =>
        NavigationRules.MainSiteOrigin(value).Should().Be(expected);

    [Fact]
    public void Normalizing_keeps_known_sites_fills_ids_and_drops_local_on_full_addresses()
    {
        var input = new NavigationDocument
        {
            Header =
            {
                new NavigationLink { Id = "same", Label = "  A  ", Href = " /a ", HiddenOn = new() { "car", "ghost", "main", "car" } },
                new NavigationLink { Id = "same", Label = "B", Href = "https://diraco.com", Local = true },
            }
        };
        var (doc, errors) = NavigationRules.Normalize(input, Sites);
        errors.Should().BeEmpty();
        doc.Header[0].Label.Should().Be("A");
        doc.Header[0].Href.Should().Be("/a");
        doc.Header[0].HiddenOn.Should().Equal("main", "car");
        doc.Header[1].Id.Should().NotBe("same", "ids must be unique");
        doc.Header[1].Local.Should().BeFalse("only a path can be local");
    }

    [Fact]
    public void Too_many_links_are_refused()
    {
        var doc = new NavigationDocument();
        for (var i = 0; i < NavigationRules.MaxHeaderLinks + 1; i++) doc.Header.Add(Link($"L{i}", $"/l{i}"));
        NavigationRules.Normalize(doc, Sites).Errors.Should().ContainKey("header");
    }

    [Fact]
    public void Each_site_sees_only_its_links_with_main_site_paths_made_absolute_elsewhere()
    {
        var doc = new NavigationDocument
        {
            MainSiteUrl = "https://diraco.com",
            Header = { Link("About", "/about"), Link("Home", "/", local: true), Link("Claims", "/claims", true, "main", "car"), Link("Partner", "https://partner.example.org") },
            Footer = { new NavigationGroup { Title = "Car only", HiddenOn = new() { "main", "insure" }, Links = { Link("Loans", "/loans", true) } } }
        };
        var internalHosts = new[] { "diraco.com", "insure.diraco.com" };

        var main = NavigationRules.ForSite(doc, "main", null, internalHosts);
        main.Header.Select(l => l.Href).Should().Equal("/about", "/", "https://partner.example.org");
        main.Header[2].External.Should().BeTrue();
        main.Footer.Should().BeEmpty();

        var insure = NavigationRules.ForSite(doc, "insure", null, internalHosts);
        insure.Header.Select(l => l.Href).Should().Equal("https://diraco.com/about", "/", "/claims", "https://partner.example.org");

        var car = NavigationRules.ForSite(doc, "car", null, internalHosts);
        car.Header.Select(l => l.Label).Should().Equal("About", "Home", "Partner");
        car.Footer.Should().ContainSingle().Which.Links.Single().Href.Should().Be("/loans");
    }

    [Fact]
    public void Without_a_main_website_address_product_sites_leave_out_the_main_sites_pages()
    {
        var doc = new NavigationDocument
        {
            Header = { Link("About", "/about"), new NavigationLink { Label = "Claims", Href = "/claims", Local = true }, Link("Partner", "https://partner.example") }
        };
        // Product site: /about would point at a page it doesn't have, so it is left out; its own page and full addresses stay.
        var product = NavigationRules.ForSite(doc, "insure", null, Array.Empty<string>());
        product.Header.Select(l => l.Href).Should().Equal("/claims", "https://partner.example");
        product.MainSiteUrl.Should().BeNull();
        // Main website: its own paths stay as they are.
        NavigationRules.ForSite(doc, "main", null, Array.Empty<string>()).Header.Select(l => l.Href).Should().Equal("/about", "/claims", "https://partner.example");
    }

    [Fact]
    public void Labels_use_the_visitors_language_when_translated()
    {
        var doc = new NavigationDocument { Header = { new NavigationLink { Label = "About", Href = "/about", Labels = new() { ["ar"] = "من نحن" } }, Link("News", "/news") } };
        NavigationRules.ForSite(doc, "main", "ar", Array.Empty<string>()).Header.Select(l => l.Label).Should().Equal("من نحن", "News");
        NavigationRules.ForSite(doc, "main", "fr", Array.Empty<string>()).Header.Select(l => l.Label).Should().Equal("About", "News");
    }

    [Fact]
    public void The_default_is_the_main_sites_menu_and_footer_and_is_valid()
    {
        var (doc, errors) = NavigationRules.Normalize(NavigationRules.Default(), Sites);
        errors.Should().BeEmpty();
        doc.Header.Should().HaveCount(8);
        doc.Footer.Select(g => g.Title).Should().Equal("Media", "Explore", "DIRACO");
    }
}
