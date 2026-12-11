using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Services;

public class AdminService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _auditService;

    public AdminService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IAuditService auditService)
    {
        _db = db;
        _currentUser = currentUser;
        _auditService = auditService;
    }

    public async Task<PlatformStatsDto> GetPlatformStatsAsync(CancellationToken ct = default)
    {
        var users = await _db.Users.CountAsync(ct);
        var creators = await _db.CreatorProfiles.CountAsync(ct);
        var articles = await _db.Articles.CountAsync(ct);
        var podcasts = await _db.Podcasts.CountAsync(ct);
        var tracks = await _db.AudioTracks.CountAsync(ct);
        var books = await _db.Books.CountAsync(ct);
        var stations = await _db.RadioStations.CountAsync(ct);
        var pendingReports = await _db.ContentReports.CountAsync(r => r.Status == ModerationStatus.Pending, ct);

        return new PlatformStatsDto(users, creators, articles, podcasts, tracks, books, stations, pendingReports);
    }

    public async Task<PagedList<AuditLogDto>> GetAuditLogsAsync(int page = 1, int pageSize = 50, CancellationToken ct = default)
    {
        var total = await _db.AuditLogs.CountAsync(ct);
        var logs = await _db.AuditLogs
            .OrderByDescending(l => l.TimestampUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(l => new AuditLogDto(
                l.Id, l.UserId, l.UserEmail, l.Action, l.EntityName, l.EntityId, l.DetailsJson, l.IpAddress, l.TimestampUtc
            ))
            .ToListAsync(ct);

        return new PagedList<AuditLogDto>(logs, total, page, pageSize);
    }

    public async Task<Result> UpdateUserRoleAsync(Guid targetUserId, UserRole newRole, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(UserRole.SuperAdmin) && !_currentUser.IsInRole(UserRole.Admin))
            return Result.Failure("Unauthorized to manage user roles.");

        var user = await _db.Users.FindAsync([targetUserId], ct);
        if (user == null)
            return Result.Failure("User not found.");

        if (user.Role == UserRole.SuperAdmin && !_currentUser.IsInRole(UserRole.SuperAdmin))
            return Result.Failure("Only SuperAdmin can modify another SuperAdmin.");

        var oldRole = user.Role;
        user.Role = newRole;
        user.UpdatedAtUtc = DateTime.UtcNow;

        if (newRole == UserRole.Creator)
        {
            var hasProfile = await _db.CreatorProfiles.AnyAsync(cp => cp.UserId == targetUserId, ct);
            if (!hasProfile)
            {
                _db.CreatorProfiles.Add(new CreatorProfile
                {
                    UserId = targetUserId,
                    Handle = user.Username,
                    Bio = user.Bio ?? "Creator on Arabic Diraco"
                });
            }
        }

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("UserRoleUpdated", nameof(User), targetUserId.ToString(), new { OldRole = oldRole, NewRole = newRole }, ct);

        return Result.Success();
    }
}

public class AnalyticsService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public AnalyticsService(IApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<Result> RecordEventAsync(RecordAnalyticsEventRequest request, string? clientIp, string? userAgent, CancellationToken ct = default)
    {
        var ipHash = !string.IsNullOrEmpty(clientIp)
            ? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(clientIp)))[..16]
            : null;

        var evt = new AnalyticsEvent
        {
            UserId = _currentUser.UserId,
            EventType = request.EventType,
            ContentType = request.ContentType,
            ContentId = request.ContentId,
            DurationSeconds = request.DurationSeconds,
            Referrer = request.Referrer,
            IpHash = ipHash,
            UserAgent = userAgent != null ? (userAgent.Length > 200 ? userAgent[..200] : userAgent) : null,
            TimestampUtc = DateTime.UtcNow
        };

        _db.AnalyticsEvents.Add(evt);
        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<CreatorAnalyticsDto>> GetCreatorAnalyticsAsync(Guid creatorUserId, CancellationToken ct = default)
    {
        var profile = await _db.CreatorProfiles.FirstOrDefaultAsync(cp => cp.UserId == creatorUserId, ct);
        if (profile == null)
            return Result<CreatorAnalyticsDto>.Failure("Creator profile not found.");

        var totalFollowers = await _db.Follows.CountAsync(f => f.FolloweeId == creatorUserId, ct);

        var topTracks = await _db.AudioTracks
            .Where(t => t.CreatorId == creatorUserId)
            .OrderByDescending(t => t.PlayCount)
            .Take(5)
            .Select(t => new TopContentMetricDto(t.Id, t.Title, ContentType.AudioTrack, t.PlayCount))
            .ToListAsync(ct);

        var topPodcasts = await _db.Podcasts
            .Where(p => p.CreatorId == creatorUserId)
            .OrderByDescending(p => p.SubscriberCount)
            .Take(5)
            .Select(p => new TopContentMetricDto(p.Id, p.Title, ContentType.Podcast, p.SubscriberCount))
            .ToListAsync(ct);

        var combinedTop = topTracks.Concat(topPodcasts).OrderByDescending(x => x.MetricValue).Take(5).ToList();
        var totalPlays = await _db.AudioTracks.Where(t => t.CreatorId == creatorUserId).SumAsync(t => (long)t.PlayCount, ct);
        var totalLikes = await _db.AudioTracks.Where(t => t.CreatorId == creatorUserId).SumAsync(t => (long)t.LikeCount, ct);

        return Result<CreatorAnalyticsDto>.Success(new CreatorAnalyticsDto(
            creatorUserId,
            totalPlays,
            profile.TotalViews,
            totalLikes,
            totalFollowers,
            combinedTop
        ));
    }
}
