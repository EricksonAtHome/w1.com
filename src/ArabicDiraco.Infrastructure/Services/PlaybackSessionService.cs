using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Infrastructure.Services;

public class PlaybackSessionService : IPlaybackSessionService
{
    private readonly IApplicationDbContext _db;

    public PlaybackSessionService(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<Result> UpdatePlaybackProgressAsync(Guid userId, PlaybackProgressUpdateRequest request, CancellationToken ct = default)
    {
        var session = await _db.PlaybackSessions
            .FirstOrDefaultAsync(s => s.UserId == userId && s.MediaId == request.MediaId, ct);

        // A session for media that does not exist would break the foreign key (a 500 on PostgreSQL): refuse it plainly.
        if (session is null && !await _db.Media.AnyAsync(m => m.Id == request.MediaId, ct))
            return Result.Failure("Unknown media.");

        if (session != null)
        {
            session.PositionSeconds = request.PositionSeconds;
            session.DurationSeconds = request.DurationSeconds;
            session.PlaybackSpeed = request.PlaybackSpeed;
            session.Completed = request.Completed;
            session.LastSeenAtUtc = DateTime.UtcNow;
            session.UpdatedAtUtc = DateTime.UtcNow;
        }
        else
        {
            session = new PlaybackSession
            {
                UserId = userId,
                MediaId = request.MediaId,
                ContentType = request.ContentType,
                ContentId = request.ContentId,
                PositionSeconds = request.PositionSeconds,
                DurationSeconds = request.DurationSeconds,
                PlaybackSpeed = request.PlaybackSpeed,
                Completed = request.Completed,
                StartedAtUtc = DateTime.UtcNow,
                LastSeenAtUtc = DateTime.UtcNow
            };
            _db.PlaybackSessions.Add(session);
        }

        // Also synchronize ListeningHistory
        var history = await _db.ListeningHistories
            .FirstOrDefaultAsync(h => h.UserId == userId && h.ContentId == request.ContentId && h.ContentType == request.ContentType, ct);

        if (history != null)
        {
            history.ProgressSeconds = request.PositionSeconds;
            history.TotalDurationSeconds = request.DurationSeconds;
            history.IsCompleted = request.Completed;
            history.PlayedAtUtc = DateTime.UtcNow;
            history.MediaId = request.MediaId;
            history.UpdatedAtUtc = DateTime.UtcNow;
        }
        else
        {
            history = new ListeningHistory
            {
                UserId = userId,
                ContentType = request.ContentType,
                ContentId = request.ContentId,
                MediaId = request.MediaId,
                ProgressSeconds = request.PositionSeconds,
                TotalDurationSeconds = request.DurationSeconds,
                IsCompleted = request.Completed,
                StartedAtUtc = DateTime.UtcNow,
                PlayedAtUtc = DateTime.UtcNow
            };
            _db.ListeningHistories.Add(history);
        }

        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<List<ListeningHistoryDto>> GetContinueListeningAsync(Guid userId, int limit = 10, CancellationToken ct = default)
    {
        var items = await _db.ListeningHistories
            .Where(h => h.UserId == userId && !h.IsCompleted && h.ProgressSeconds > 0)
            .OrderByDescending(h => h.PlayedAtUtc)
            .Take(limit)
            .ToListAsync(ct);

        var result = new List<ListeningHistoryDto>();

        foreach (var h in items)
        {
            string title = "Audio";
            string? coverUrl = null;
            string? audioUrl = null;
            string? creatorName = null;

            if (h.ContentType == ContentType.PodcastEpisode)
            {
                var ep = await _db.PodcastEpisodes.Include(e => e.Podcast).FirstOrDefaultAsync(e => e.Id == h.ContentId, ct);
                if (ep != null)
                {
                    title = ep.Title;
                    coverUrl = ep.Podcast?.CoverImageUrl;
                    audioUrl = ep.StreamingUrl ?? ep.AudioFileUrl;
                    creatorName = ep.Podcast?.AuthorName;
                }
            }
            else if (h.ContentType == ContentType.AudioTrack)
            {
                var track = await _db.AudioTracks.Include(t => t.Creator).FirstOrDefaultAsync(t => t.Id == h.ContentId, ct);
                if (track != null)
                {
                    title = track.Title;
                    coverUrl = track.ArtworkUrl;
                    audioUrl = track.StreamingUrl ?? track.AudioFileUrl;
                    creatorName = track.Creator?.DisplayName;
                }
            }
            else if (h.ContentType == ContentType.RadioStation)
            {
                var station = await _db.RadioStations.FindAsync([h.ContentId], ct);
                if (station != null)
                {
                    title = station.Name;
                    coverUrl = station.ArtworkUrl;
                    audioUrl = station.StreamUrl;
                    creatorName = station.Genre;
                }
            }

            result.Add(new ListeningHistoryDto(
                h.Id,
                h.ContentType,
                h.ContentId,
                title,
                coverUrl,
                h.ProgressSeconds,
                h.TotalDurationSeconds,
                h.IsCompleted,
                h.PlayedAtUtc
            ));
        }


        return result;
    }
}
