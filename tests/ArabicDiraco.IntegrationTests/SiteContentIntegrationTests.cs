using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using ArabicDiraco.Application.DTOs;
using Xunit;

namespace ArabicDiraco.IntegrationTests;

/// <summary>CMS websites over HTTP: Arabic reads and image uploads for editors.</summary>
public class SiteContentIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string SeedPassword = "ArabicDiracoPlatform2025!";
    private readonly HttpClient _client;

    public SiteContentIntegrationTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<HttpClient> SignedInAs(string email)
    {
        var res = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, SeedPassword));
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = await res.Content.ReadFromJsonAsync<AuthResponse>();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return _client;
    }

    private static MultipartFormDataContent ImageForm(byte[] bytes, string name = "photo.png")
    {
        var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(content, "file", name);
        return form;
    }

    private static readonly byte[] Png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 1, 2, 3, 4 };

    [Fact]
    public async Task Public_site_is_served_in_arabic_without_the_stored_translations()
    {
        var res = await _client.GetAsync("/api/v1/sites/diraco/pages/about?lang=ar");
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("title").GetString().Should().Be("عن درعكو");
        doc.RootElement.GetProperty("translations").EnumerateObject().Should().BeEmpty();
    }

    [Fact]
    public async Task Editor_uploads_an_image_that_anyone_can_view()
    {
        var client = await SignedInAs("editor@diraco.com");
        var res = await client.PostAsync("/api/v1/admin/sites/diraco/images", ImageForm(Png));
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        var url = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("url").GetString()!;
        url.Should().MatchRegex("/api/v1/sites/diraco/images/[a-f0-9]{32}\\.png$");

        client.DefaultRequestHeaders.Authorization = null;
        var image = await client.GetAsync(new Uri(url).PathAndQuery);
        image.StatusCode.Should().Be(HttpStatusCode.OK);
        image.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        (await image.Content.ReadAsByteArrayAsync()).Should().Equal(Png);
        image.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");
    }

    [Fact]
    public async Task Uploads_are_refused_for_visitors_listeners_and_files_that_are_not_images()
    {
        (await _client.PostAsync("/api/v1/admin/sites/diraco/images", ImageForm(Png))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var listener = await SignedInAs("listener@diraco.com");
        (await listener.PostAsync("/api/v1/admin/sites/diraco/images", ImageForm(Png))).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var editor = await SignedInAs("editor@diraco.com");
        var svg = System.Text.Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>");
        (await editor.PostAsync("/api/v1/admin/sites/diraco/images", ImageForm(svg, "x.png"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await editor.PostAsync("/api/v1/admin/sites/unknown-site/images", ImageForm(Png))).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("/api/v1/sites/diraco/images/..%2F..%2Fappsettings.json")]
    [InlineData("/api/v1/sites/diraco/images/not-a-real-file.png")]
    [InlineData("/api/v1/sites/diraco/images/0123456789abcdef0123456789abcdef.svg")]
    public async Task Only_uploaded_image_names_can_be_read(string path)
    {
        (await _client.GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
