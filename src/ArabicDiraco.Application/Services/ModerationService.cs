using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Services;

public class ModerationService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _auditService;
    private readonly INotificationService _notificationService;

    public ModerationService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IAuditService auditService,
        INotificationService notificationService)
    {
        _db = db;
        _currentUser = currentUser;
        _auditService = auditService;
        _notificationService = notificationService;
    }

    public async Task<Result<ContentReportDto>> CreateReportAsync(CreateReportRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<ContentReportDto>.Failure("User must be authenticated to report content.");

        var userId = _currentUser.UserId.Value;
        var report = new ContentReport
        {
            ReporterId = userId,
            ContentType = request.ContentType,
            ContentId = request.ContentId,
            Reason = request.Reason,
            Description = request.Description.Trim(),
            Status = ModerationStatus.Pending
        };

        _db.ContentReports.Add(report);
        await _db.SaveChangesAsync(ct);

        await _auditService.LogAsync("ContentReportSubmitted", nameof(ContentReport), report.Id.ToString(), new { request.ContentType, request.ContentId, request.Reason }, ct);
        var user = await _db.Users.FindAsync([userId], ct);

        return Result<ContentReportDto>.Success(new ContentReportDto(
            report.Id,
            report.ReporterId,
            user?.DisplayName ?? "Reporter",
            report.ContentType,
            report.ContentId,
            report.Reason,
            report.Description,
            report.Status,
            null,
            null,
            null,
            report.CreatedAtUtc
        ));
    }

    public async Task<PagedList<ContentReportDto>> GetReportsQueueAsync(ModerationStatus? status, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        var query = _db.ContentReports.Include(r => r.Reporter).AsNoTracking();

        if (status.HasValue)
            query = query.Where(r => r.Status == status.Value);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(r => r.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new ContentReportDto(
                r.Id,
                r.ReporterId,
                r.Reporter != null ? r.Reporter.DisplayName : "Reporter",
                r.ContentType,
                r.ContentId,
                r.Reason,
                r.Description,
                r.Status,
                r.AssignedModeratorId,
                r.ModeratorNotes,
                r.ResolvedAtUtc,
                r.CreatedAtUtc
            ))
            .ToListAsync(ct);

        return new PagedList<ContentReportDto>(items, total, page, pageSize);
    }

    public async Task<Result> ResolveReportAsync(Guid reportId, ResolveReportRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(UserRole.Moderator) && !_currentUser.IsInRole(UserRole.Admin) && !_currentUser.IsInRole(UserRole.SuperAdmin))
            return Result.Failure("Unauthorized. Moderator privileges required.");

        var report = await _db.ContentReports.FindAsync([reportId], ct);
        if (report == null)
            return Result.Failure("Report not found.");

        report.Status = request.Status;
        report.ModeratorNotes = request.ModeratorNotes;
        report.AssignedModeratorId = _currentUser.UserId;
        report.ResolvedAtUtc = DateTime.UtcNow;

        // Optional takedown action
        if (request.TakeDownContent)
        {
            await ExecuteContentTakedownAsync(report.ContentType, report.ContentId, ct);
        }

        // Optional user suspension
        if (request.SuspendUser)
        {
            await SuspendContentOwnerAsync(report.ContentType, report.ContentId, ct);
        }

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("ReportResolved", nameof(ContentReport), report.Id.ToString(), new { request.Status, request.TakeDownContent, request.SuspendUser }, ct);

        return Result.Success();
    }

    public async Task<Result> ModerateUserStatusAsync(Guid targetUserId, UserModerationRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(UserRole.Moderator) && !_currentUser.IsInRole(UserRole.Admin) && !_currentUser.IsInRole(UserRole.SuperAdmin))
            return Result.Failure("Unauthorized. Moderator privileges required.");

        var user = await _db.Users.FindAsync([targetUserId], ct);
        if (user == null)
            return Result.Failure("User not found.");

        if (user.Role is UserRole.Admin or UserRole.SuperAdmin)
            return Result.Failure("Cannot suspend/ban administrators.");

        user.Status = request.Status;
        user.UpdatedAtUtc = DateTime.UtcNow;

        if (request.Status is UserStatus.Suspended or UserStatus.Banned)
        {
            // Revoke all tokens
            var tokens = await _db.RefreshTokens.Where(r => r.UserId == targetUserId && !r.IsRevoked).ToListAsync(ct);
            foreach (var t in tokens)
            {
                t.IsRevoked = true;
                t.RevokedAtUtc = DateTime.UtcNow;
            }
        }

        await _db.SaveChangesAsync(ct);

        await _notificationService.SendNotificationAsync(
            targetUserId,
            "Account Status Update",
            $"Your account status has been updated to {request.Status}. Reason: {request.Reason}",
            NotificationType.SecurityAlert,
            null,
            null,
            ct);

        await _auditService.LogAsync("UserModerationStatusChanged", nameof(User), targetUserId.ToString(), new { request.Status, request.Reason }, ct);
        return Result.Success();
    }

    private async Task ExecuteContentTakedownAsync(ContentType contentType, Guid contentId, CancellationToken ct)
    {
        switch (contentType)
        {
            case ContentType.NewsArticle:
            case ContentType.UserArticle:
                var article = await _db.Articles.FindAsync([contentId], ct);
                if (article != null)
                {
                    article.Status = ContentPublishStatus.Archived;
                    article.IsDeleted = true;
                }
                break;

            case ContentType.PodcastEpisode:
                var ep = await _db.PodcastEpisodes.FindAsync([contentId], ct);
                if (ep != null)
                {
                    ep.Status = ContentPublishStatus.Archived;
                    ep.IsDeleted = true;
                }
                break;

            case ContentType.AudioTrack:
                var track = await _db.AudioTracks.FindAsync([contentId], ct);
                if (track != null)
                {
                    track.Status = ContentPublishStatus.Archived;
                    track.Visibility = Visibility.Private;
                    track.IsDeleted = true;
                }
                break;

            case ContentType.Comment:
                var comment = await _db.Comments.FindAsync([contentId], ct);
                if (comment != null)
                {
                    comment.ModerationStatus = ModerationStatus.Removed;
                    comment.IsDeleted = true;
                }
                break;
        }
    }

    private async Task SuspendContentOwnerAsync(ContentType contentType, Guid contentId, CancellationToken ct)
    {
        Guid? ownerId = null;
        if (contentType is ContentType.NewsArticle or ContentType.UserArticle)
            ownerId = (await _db.Articles.FindAsync([contentId], ct))?.AuthorId;
        else if (contentType == ContentType.AudioTrack)
            ownerId = (await _db.AudioTracks.FindAsync([contentId], ct))?.CreatorId;
        else if (contentType == ContentType.Comment)
            ownerId = (await _db.Comments.FindAsync([contentId], ct))?.UserId;

        if (ownerId.HasValue)
        {
            var user = await _db.Users.FindAsync([ownerId.Value], ct);
            if (user != null && user.Role is not UserRole.Admin and not UserRole.SuperAdmin)
            {
                user.Status = UserStatus.Suspended;
            }
        }
    }
}
