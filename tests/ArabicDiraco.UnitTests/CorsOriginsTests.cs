using Microsoft.Extensions.Configuration;
using ArabicDiraco.Api.Configuration;
using Xunit;

namespace ArabicDiraco.UnitTests;

public class CorsOriginsTests
{
    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value))).Build();

    [Fact]
    public void Reads_allowed_origins_frontend_and_admin()
    {
        var origins = CorsOrigins.FromConfiguration(Config(
            ("App:AllowedOrigins", "https://DIRACO.com/, https://admin.diraco.com"),
            ("App:FrontendUrl", "https://diraco.com"),
            ("App:AdminUrl", "https://cms.diraco.com")));

        Assert.Equal(new[] { "https://diraco.com", "https://admin.diraco.com", "https://cms.diraco.com" }, origins);
    }

    [Fact]
    public void Nothing_configured_allows_nothing()
    {
        var origins = CorsOrigins.FromConfiguration(Config());
        Assert.Empty(origins);
        Assert.False(CorsOrigins.IsAllowed("https://evil.example", origins, allowLoopback: false));
    }

    [Theory]
    [InlineData("*")]
    [InlineData("https://*.diraco.com")]
    [InlineData("diraco.com")]
    [InlineData("ftp://diraco.com")]
    [InlineData("https://diraco.com/path")]
    [InlineData("https://user@diraco.com")]
    public void Wildcards_and_bad_addresses_stop_startup(string value)
    {
        Assert.Throws<InvalidOperationException>(() => CorsOrigins.FromConfiguration(Config(("App:AllowedOrigins", value))));
    }

    [Theory]
    [InlineData("https://diraco.com", true)]
    [InlineData("https://DIRACO.com", true)]
    [InlineData("http://diraco.com", false)]
    [InlineData("https://diraco.com:8443", false)]
    [InlineData("https://evil.diraco.com", false)]
    [InlineData("https://diraco.com.evil.example", false)]
    [InlineData("null", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("http://localhost:3000", false)]
    public void Only_exact_origins_are_allowed(string? origin, bool expected)
    {
        Assert.Equal(expected, CorsOrigins.IsAllowed(origin, new[] { "https://diraco.com" }, allowLoopback: false));
    }

    [Theory]
    [InlineData("http://localhost:3005", true)]
    [InlineData("http://127.0.0.1:5173", true)]
    [InlineData("http://localhost.evil.example", false)]
    [InlineData("https://evil.example", false)]
    public void Development_also_allows_this_computer(string origin, bool expected)
    {
        Assert.Equal(expected, CorsOrigins.IsAllowed(origin, Array.Empty<string>(), allowLoopback: true));
    }

    [Fact]
    public void Production_allows_diraco_com_and_diraco_ae()
    {
        var config = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(FindApiFolder(), "appsettings.Production.json"))
            .Build();
        var origins = CorsOrigins.FromConfiguration(config);

        Assert.True(CorsOrigins.IsAllowed("https://diraco.com", origins, allowLoopback: false));
        Assert.True(CorsOrigins.IsAllowed("https://diraco.ae", origins, allowLoopback: false));
        Assert.False(CorsOrigins.IsAllowed("http://diraco.com", origins, allowLoopback: false));
        Assert.False(CorsOrigins.IsAllowed("https://diraco.com.evil.example", origins, allowLoopback: false));
    }

    private static string FindApiFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ArabicDiraco.Api"))) dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? throw new DirectoryNotFoundException("src/ArabicDiraco.Api"), "src", "ArabicDiraco.Api");
    }
}
