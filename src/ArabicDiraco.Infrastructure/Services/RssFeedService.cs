using System.Security;
using System.Text;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Infrastructure.Services;

public class RssFeedService : IRssFeedService
{
    private readonly IApplicationDbContext _db;
    private readonly ICdnService? _cdnService;

    public RssFeedService(IApplicationDbContext db, ICdnService? cdnService = null)
    {
        _db = db;
        _cdnService = cdnService;
    }

    public async Task<string> GeneratePodcastRssAsync(Guid podcastId, string baseUrl, CancellationToken ct = default)
    {
        var podcast = await _db.Podcasts
            .Include(p => p.Creator)
            .Include(p => p.Episodes.Where(e => e.Status == ContentPublishStatus.Published))
            .FirstOrDefaultAsync(p => p.Id == podcastId, ct);

        if (podcast == null)
            throw new KeyNotFoundException($"Podcast with ID {podcastId} not found.");

        XNamespace itunes = "http://www.itunes.com/dtds/podcast-1.0.dtd";
        XNamespace atom = "http://www.w3.org/2005/Atom";

        var channel = new XElement("channel",
            new XElement(atom + "link",
                new XAttribute("href", $"{baseUrl}/api/v1/podcasts/{podcast.Id}/rss"),
                new XAttribute("rel", "self"),
                new XAttribute("type", "application/rss+xml")),
            new XElement("title", podcast.Title),
            new XElement("link", podcast.WebsiteUrl ?? $"{baseUrl}/podcasts/{podcast.Slug}"),
            new XElement("description", podcast.Description),
            new XElement("language", podcast.Language ?? "en"),
            new XElement("copyright", $"Copyright {DateTime.UtcNow.Year} {podcast.AuthorName ?? podcast.Creator?.DisplayName}"),
            new XElement(itunes + "author", podcast.AuthorName ?? podcast.Creator?.DisplayName ?? "Arabic Diraco Creator"),
            new XElement(itunes + "summary", podcast.Description),
            new XElement(itunes + "explicit", podcast.IsExplicit ? "yes" : "no")
        );

        var episodes = podcast.Episodes
            .Where(e => e.Status == ContentPublishStatus.Published)
            .OrderByDescending(e => e.PublishedAtUtc ?? e.CreatedAtUtc)
            .ToList();

        var coverUrl = podcast.CoverImageUrl;
        if (podcast.CoverMediaId.HasValue && string.IsNullOrWhiteSpace(coverUrl))
        {
            coverUrl = _cdnService.GetPublicUrl($"media/{podcast.CoverMediaId.Value}/stream");
        }

        if (!string.IsNullOrWhiteSpace(coverUrl))
        {
            channel.Add(new XElement(itunes + "image", new XAttribute("href", coverUrl)));
            channel.Add(new XElement("image",
                new XElement("url", coverUrl),
                new XElement("title", podcast.Title),
                new XElement("link", podcast.WebsiteUrl ?? $"{baseUrl}/podcasts/{podcast.Slug}")));
        }

        foreach (var ep in episodes)
        {
            var pubDate = (ep.PublishedAtUtc ?? ep.CreatedAtUtc).ToString("R");
            var audioUrl = $"{baseUrl}/api/v1/episodes/{ep.Id}/audio";

            if (ep.AudioMediaId.HasValue && _cdnService != null)
            {
                // Prefer CDN public compatible audio enclosure, fallback to storage
                var encKey = $"media/{ep.AudioMediaId.Value}/processed/audio/enclosure.mp3";
                audioUrl = _cdnService.GetPublicUrl(encKey);
            }
            else if (!string.IsNullOrWhiteSpace(ep.AudioFileUrl) && ep.AudioFileUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                audioUrl = ep.AudioFileUrl;
            }

            var item = new XElement("item",
                new XElement("title", ep.Title),
                new XElement("description", ep.Description),
                new XElement("guid", new XAttribute("isPermaLink", "false"), ep.Id.ToString()),
                new XElement("pubDate", pubDate),
                new XElement("enclosure",
                    new XAttribute("url", audioUrl),
                    new XAttribute("length", ep.FileSizeBytes > 0 ? ep.FileSizeBytes : 1024000),
                    new XAttribute("type", "audio/mpeg")),
                new XElement(itunes + "title", ep.Title),
                new XElement(itunes + "episode", ep.EpisodeNumber),
                new XElement(itunes + "season", ep.SeasonNumber),
                new XElement(itunes + "duration", ep.DurationSeconds),
                new XElement(itunes + "explicit", ep.IsExplicit ? "yes" : "no")
            );

            if (!string.IsNullOrWhiteSpace(ep.Description))
            {
                item.Add(new XElement(itunes + "summary", ep.Description));
            }

            channel.Add(item);
        }

        var doc = new XDocument(
            new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement("rss",
                new XAttribute("version", "2.0"),
                new XAttribute(XNamespace.Xmlns + "itunes", itunes.NamespaceName),
                new XAttribute(XNamespace.Xmlns + "atom", atom.NamespaceName),
                channel)
        );

        var sb = new StringBuilder();
        using (var writer = new Utf8StringWriter(sb))
        {
            doc.Save(writer);
        }

        return sb.ToString();
    }

    private class Utf8StringWriter : StringWriter
    {
        public Utf8StringWriter(StringBuilder sb) : base(sb) { }
        public override Encoding Encoding => Encoding.UTF8;
    }
}
