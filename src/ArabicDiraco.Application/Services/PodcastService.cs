using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Services;

public class PodcastService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _auditService;
    private readonly INotificationService _notificationService;
    private readonly IStorageService _storageService;

    public PodcastService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IAuditService auditService,
        INotificationService notificationService)
        : this(db, currentUser, auditService, notificationService, null!)
    {
    }

    public PodcastService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IAuditService auditService,
        INotificationService notificationService,
        IStorageService storageService)
    {
        _db = db;
        _currentUser = currentUser;
        _auditService = auditService;
        _notificationService = notificationService;
        _storageService = storageService;
    }

    public async Task<PagedList<PodcastDto>> GetPodcastsAsync(string? searchQuery, string? category, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        var query = _db.Podcasts.Include(p => p.Creator).AsNoTracking();

        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(p => p.Category == category);

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            var s = searchQuery.Trim().ToLowerInvariant();
            query = query.Where(p => p.Title.ToLower().Contains(s) || p.Description.ToLower().Contains(s));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(p => p.SubscriberCount)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => MapToDto(p))
            .ToListAsync(ct);

        return new PagedList<PodcastDto>(items, total, page, pageSize);
    }

    public async Task<Result<PodcastDto>> GetPodcastBySlugOrIdAsync(string identifier, CancellationToken ct = default)
    {
        var query = _db.Podcasts.Include(p => p.Creator).AsNoTracking();
        Podcast? podcast;
        if (Guid.TryParse(identifier, out var id))
            podcast = await query.FirstOrDefaultAsync(p => p.Id == id, ct);
        else
            podcast = await query.FirstOrDefaultAsync(p => p.Slug == identifier.ToLowerInvariant(), ct);

        if (podcast == null)
            return Result<PodcastDto>.Failure("Podcast not found.");

        return Result<PodcastDto>.Success(MapToDto(podcast));
    }

    public async Task<Result<PodcastDto>> CreatePodcastAsync(CreatePodcastRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<PodcastDto>.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var slug = GenerateSlug(request.Title);
        if (await _db.Podcasts.AnyAsync(p => p.Slug == slug, ct))
            slug += $"-{Guid.NewGuid().ToString("N")[..6]}";

        var coverMediaId = request.CoverMediaId;
        string? coverUrl = request.CoverImageUrl;
        if (coverMediaId.HasValue && string.IsNullOrWhiteSpace(coverUrl))
        {
            var coverMedia = await _db.Media.FirstOrDefaultAsync(m => m.Id == coverMediaId.Value, ct);
            if (coverMedia != null)
            {
                coverUrl = coverMedia.ThumbnailStorageKey != null 
                    ? _storageService.GetPublicUrl(coverMedia.ThumbnailStorageKey) 
                    : _storageService.GetPublicUrl(coverMedia.StorageKey);
            }
        }

        var podcast = new Podcast
        {
            Title = request.Title.Trim(),
            Slug = slug,
            Description = request.Description.Trim(),
            CoverImageUrl = coverUrl,
            CoverMediaId = coverMediaId,
            Language = request.Language ?? "en",
            WebsiteUrl = request.WebsiteUrl,
            AuthorName = request.AuthorName,
            Category = request.Category,
            SubCategory = request.SubCategory,
            IsExplicit = request.IsExplicit,
            CreatorId = userId
        };

        _db.Podcasts.Add(podcast);
        await _db.SaveChangesAsync(ct);

        await _auditService.LogAsync("PodcastCreated", nameof(Podcast), podcast.Id.ToString(), new { podcast.Title }, ct);
        return await GetPodcastBySlugOrIdAsync(podcast.Id.ToString(), ct);
    }

    public async Task<Result<PodcastDto>> UpdatePodcastAsync(Guid podcastId, UpdatePodcastRequest request, CancellationToken ct = default)
    {
        var podcast = await _db.Podcasts.FindAsync([podcastId], ct);
        if (podcast == null)
            return Result<PodcastDto>.Failure("Podcast not found.");

        bool isOwner = _currentUser.UserId.HasValue && _currentUser.UserId.Value == podcast.CreatorId;
        bool isAdmin = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);

        if (!isOwner && !isAdmin)
            return Result<PodcastDto>.Failure("Unauthorized to modify this podcast.");

        podcast.Title = request.Title.Trim();
        podcast.Description = request.Description.Trim();
        podcast.CoverImageUrl = request.CoverImageUrl;
        podcast.Language = request.Language ?? "en";
        podcast.WebsiteUrl = request.WebsiteUrl;
        podcast.AuthorName = request.AuthorName;
        podcast.Category = request.Category;
        podcast.SubCategory = request.SubCategory;
        podcast.IsExplicit = request.IsExplicit;
        podcast.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("PodcastUpdated", nameof(Podcast), podcast.Id.ToString(), null, ct);

        return await GetPodcastBySlugOrIdAsync(podcast.Id.ToString(), ct);
    }

    public async Task<PagedList<PodcastEpisodeDto>> GetEpisodesAsync(Guid podcastId, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        var query = _db.PodcastEpisodes
            .Include(e => e.Podcast)
            .Where(e => e.PodcastId == podcastId && e.Status == ContentPublishStatus.Published)
            .AsNoTracking();

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(e => e.PublishedAtUtc ?? e.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(e => MapEpisodeToDto(e))
            .ToListAsync(ct);

        return new PagedList<PodcastEpisodeDto>(items, total, page, pageSize);
    }

    public async Task<Result<PodcastEpisodeDto>> GetEpisodeByIdAsync(Guid episodeId, bool trackPlay = false, CancellationToken ct = default)
    {
        var episode = await _db.PodcastEpisodes
            .Include(e => e.Podcast)
            .FirstOrDefaultAsync(e => e.Id == episodeId, ct);

        if (episode == null || !CanSeeEpisode(episode))
            return Result<PodcastEpisodeDto>.Failure("Episode not found.");

        if (trackPlay)
        {
            episode.PlayCount++;
            await _db.SaveChangesAsync(ct);
        }

        return Result<PodcastEpisodeDto>.Success(MapEpisodeToDto(episode));
    }

    /// <summary>
    /// Finds an episode inside its own podcast. Each identifier may be an id or a slug:
    /// episode slugs are only unique within one podcast, so a slug alone cannot name an episode.
    /// Unpublished episodes are visible only to the podcast's creator and to admins, as for the audio.
    /// </summary>
    public async Task<Result<PodcastEpisodeDto>> GetEpisodeInPodcastAsync(string podcastIdentifier, string episodeIdentifier, CancellationToken ct = default)
    {
        var podcastQuery = _db.Podcasts.AsNoTracking();
        Guid podcastId;
        if (Guid.TryParse(podcastIdentifier, out var givenPodcastId))
            podcastId = await podcastQuery.Where(p => p.Id == givenPodcastId).Select(p => p.Id).FirstOrDefaultAsync(ct);
        else
        {
            var podcastSlug = podcastIdentifier.Trim().ToLowerInvariant();
            podcastId = await podcastQuery.Where(p => p.Slug == podcastSlug).Select(p => p.Id).FirstOrDefaultAsync(ct);
        }

        if (podcastId == Guid.Empty)
            return Result<PodcastEpisodeDto>.Failure("Episode not found.");

        var episodes = _db.PodcastEpisodes
            .Include(e => e.Podcast)
            .AsNoTracking()
            .Where(e => e.PodcastId == podcastId);

        PodcastEpisode? episode;
        if (Guid.TryParse(episodeIdentifier, out var episodeId))
            episode = await episodes.FirstOrDefaultAsync(e => e.Id == episodeId, ct);
        else
        {
            var episodeSlug = episodeIdentifier.Trim().ToLowerInvariant();
            episode = await episodes.FirstOrDefaultAsync(e => e.Slug == episodeSlug, ct);
        }

        if (episode == null || !CanSeeEpisode(episode))
            return Result<PodcastEpisodeDto>.Failure("Episode not found.");

        return Result<PodcastEpisodeDto>.Success(MapEpisodeToDto(episode));
    }

    private bool CanSeeEpisode(PodcastEpisode episode)
    {
        if (episode.Status == ContentPublishStatus.Published)
            return true;

        if (_currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin))
            return true;

        return _currentUser.UserId.HasValue && episode.Podcast?.CreatorId == _currentUser.UserId.Value;
    }

    public async Task<Result<PodcastEpisodeDto>> CreateEpisodeAsync(Guid podcastId, CreateEpisodeRequest request, CancellationToken ct = default)
    {
        var podcast = await _db.Podcasts.FindAsync([podcastId], ct);
        if (podcast == null)
            return Result<PodcastEpisodeDto>.Failure("Podcast not found.");

        bool isOwner = _currentUser.UserId.HasValue && _currentUser.UserId.Value == podcast.CreatorId;
        bool isAdmin = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);

        if (!isOwner && !isAdmin)
            return Result<PodcastEpisodeDto>.Failure("Unauthorized to add episodes to this podcast.");

        var slug = GenerateSlug(request.Title);
        var isScheduled = request.ScheduledPublishAtUtc.HasValue && request.ScheduledPublishAtUtc.Value > DateTime.UtcNow;

        var audioMediaId = request.AudioMediaId;
        int durationSeconds = request.DurationSeconds;
        long fileSizeBytes = request.FileSizeBytes;

        if (audioMediaId.HasValue)
        {
            var media = await _db.Media.FirstOrDefaultAsync(m => m.Id == audioMediaId.Value, ct);
            if (media == null)
                return Result<PodcastEpisodeDto>.Failure("Referenced audio media not found.");

            if (request.Status == ContentPublishStatus.Published && media.Status != MediaStatus.Ready)
                return Result<PodcastEpisodeDto>.Failure("Cannot publish episode because media processing is not ready.");

            if (durationSeconds == 0 && media.Duration.HasValue)
                durationSeconds = (int)media.Duration.Value;

            if (fileSizeBytes == 0)
                fileSizeBytes = media.FileSize;
        }

        var episodeId = Guid.NewGuid();
        var audioFileUrl = !string.IsNullOrWhiteSpace(request.AudioFileUrl) 
            ? request.AudioFileUrl 
            : (audioMediaId.HasValue ? $"/api/v1/episodes/{episodeId}/audio" : "");

        var episode = new PodcastEpisode
        {
            Id = episodeId,
            PodcastId = podcastId,
            Title = request.Title.Trim(),
            Slug = slug,
            Description = request.Description.Trim(),
            AudioMediaId = audioMediaId,
            AudioFileUrl = audioFileUrl,
            StreamingUrl = request.StreamingUrl ?? audioFileUrl,
            EpisodeNumber = request.EpisodeNumber,
            SeasonNumber = request.SeasonNumber,
            DurationSeconds = durationSeconds,
            FileSizeBytes = fileSizeBytes,
            IsExplicit = request.IsExplicit,
            Hosts = request.Hosts,
            Guests = request.Guests,
            Status = isScheduled ? ContentPublishStatus.Approved : request.Status,
            PublishedAtUtc = isScheduled ? null : DateTime.UtcNow,
            ScheduledPublishAtUtc = request.ScheduledPublishAtUtc
        };

        _db.PodcastEpisodes.Add(episode);
        podcast.TotalEpisodes++;
        await _db.SaveChangesAsync(ct);

        // Notify followers if published immediately
        if (episode.Status == ContentPublishStatus.Published)
        {
            var subscribers = await _db.Subscriptions
                .Where(s => s.TargetType == ContentType.Podcast && s.TargetId == podcastId)
                .Select(s => s.UserId)
                .ToListAsync(ct);

            foreach (var subUserId in subscribers)
            {
                await _notificationService.SendNotificationAsync(
                    subUserId,
                    $"New episode in {podcast.Title}",
                    $"'{episode.Title}' is now available to listen.",
                    NotificationType.NewEpisode,
                    ContentType.PodcastEpisode,
                    episode.Id,
                    ct);
            }
        }

        await _auditService.LogAsync("EpisodeCreated", nameof(PodcastEpisode), episode.Id.ToString(), new { episode.Title, podcast.Id }, ct);
        return Result<PodcastEpisodeDto>.Success(MapEpisodeToDto(episode));
    }

    private static string GenerateSlug(string text)
    {
        var clean = text.ToLowerInvariant().Trim();
        var chars = clean.Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-').ToArray();
        var str = new string(chars).Replace(' ', '-');
        while (str.Contains("--"))
            str = str.Replace("--", "-");
        return string.IsNullOrWhiteSpace(str) ? Guid.NewGuid().ToString("N")[..8] : str;
    }

    public async Task<PodcastEpisode?> GetEpisodeEntityByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _db.PodcastEpisodes
            .Include(e => e.Podcast)
            .Include(e => e.AudioMedia)
            .FirstOrDefaultAsync(e => e.Id == id, ct);
    }

    public static PodcastDto MapToDto(Podcast p) => new(
        p.Id,
        p.Title,
        p.Slug,
        p.Description,
        p.CoverImageUrl,
        p.Language,
        p.WebsiteUrl,
        p.AuthorName ?? p.Creator?.DisplayName,
        p.Category,
        p.SubCategory,
        p.IsExplicit,
        p.CreatorId,
        p.Creator?.DisplayName ?? "Creator",
        p.SubscriberCount,
        p.TotalEpisodes,
        p.CreatedAtUtc,
        p.CoverMediaId
    );

    private static PodcastEpisodeDto MapEpisodeToDto(PodcastEpisode e) => new(
        e.Id,
        e.PodcastId,
        e.Podcast?.Title ?? string.Empty,
        e.Title,
        e.Slug,
        e.Description,
        e.AudioFileUrl,
        e.StreamingUrl,
        e.EpisodeNumber,
        e.SeasonNumber,
        e.DurationSeconds,
        e.FileSizeBytes,
        e.IsExplicit,
        e.Status,
        e.PublishedAtUtc,
        e.ScheduledPublishAtUtc,
        e.Hosts,
        e.Guests,
        e.PlayCount,
        e.LikeCount,
        e.CommentCount,
        e.CreatedAtUtc,
        e.AudioMediaId
    );
}
