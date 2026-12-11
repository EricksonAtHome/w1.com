using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Infrastructure.Services;

public class MediaProcessingJobService : IMediaProcessingJobService
{
    private readonly IApplicationDbContext _db;
    private readonly ILogger<MediaProcessingJobService> _logger;

    public MediaProcessingJobService(
        IApplicationDbContext db,
        ILogger<MediaProcessingJobService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<MediaProcessingJob> CreateJobAsync(Guid mediaId, JobType jobType, CancellationToken ct = default)
    {
        return await CreateJobAsync(mediaId, jobType, JobPriority.NORMAL, ct);
    }

    public async Task<MediaProcessingJob> CreateJobAsync(Guid mediaId, JobType jobType, JobPriority priority, CancellationToken ct = default)
    {
        var job = new MediaProcessingJob
        {
            MediaId = mediaId,
            JobType = jobType,
            Priority = priority,
            Status = JobStatus.QUEUED,
            Attempts = 0,
            MaxAttempts = 3,
            Progress = 0,
            CreatedAtUtc = DateTime.UtcNow
        };

        _db.MediaProcessingJobs.Add(job);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Created media processing job {JobId} for media {MediaId} (Type={JobType}, Priority={Priority})",
            job.Id, mediaId, jobType, priority);

        return job;
    }

    public async Task<MediaProcessingJob?> ClaimNextJobAsync(string workerId, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var lockTimeoutUtc = now.AddMinutes(-15);

        // Find candidate job: queued or retryable with backoff expired, or expired processing lock
        var candidate = await _db.MediaProcessingJobs
            .Where(j => ((j.Status == JobStatus.QUEUED || j.Status == JobStatus.RETRYABLE) &&
                         (j.NextRetryAtUtc == null || j.NextRetryAtUtc <= now)) ||
                        (j.Status == JobStatus.PROCESSING && (j.LastHeartbeatAtUtc ?? j.LockedAtUtc) < lockTimeoutUtc))
            .OrderByDescending(j => j.Priority)
            .ThenBy(j => j.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);

        if (candidate == null)
            return null;

        // Atomic lock transition
        candidate.Status = JobStatus.PROCESSING;
        candidate.LockedBy = workerId;
        candidate.LockedAtUtc = DateTime.UtcNow;
        candidate.LastHeartbeatAtUtc = DateTime.UtcNow;
        candidate.StartedAtUtc ??= DateTime.UtcNow;
        candidate.UpdatedAtUtc = DateTime.UtcNow;

        try
        {
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation("Worker {WorkerId} claimed job {JobId} for media {MediaId} (Priority: {Priority})",
                workerId, candidate.Id, candidate.MediaId, candidate.Priority);
            return candidate;
        }
        catch (DbUpdateConcurrencyException)
        {
            _logger.LogWarning("Concurrency conflict while claiming job {JobId}; worker {WorkerId} yielded.",
                candidate.Id, workerId);
            return null;
        }
    }

    public async Task UpdateProgressAsync(Guid jobId, int progress, CancellationToken ct = default)
    {
        var job = await _db.MediaProcessingJobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job != null)
        {
            job.Progress = Math.Clamp(progress, 0, 100);
            job.UpdatedAtUtc = DateTime.UtcNow;

            var media = await _db.Media.FirstOrDefaultAsync(m => m.Id == job.MediaId, ct);
            if (media != null)
            {
                media.ProcessingProgress = job.Progress;
                media.UpdatedAtUtc = DateTime.UtcNow;
            }

            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task CompleteJobAsync(Guid jobId, CancellationToken ct = default)
    {
        var job = await _db.MediaProcessingJobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job != null)
        {
            job.Status = JobStatus.COMPLETED;
            job.Progress = 100;
            job.CompletedAtUtc = DateTime.UtcNow;
            job.UpdatedAtUtc = DateTime.UtcNow;
            job.LockedBy = null;
            job.LockedAtUtc = null;

            var media = await _db.Media.FirstOrDefaultAsync(m => m.Id == job.MediaId, ct);
            if (media != null)
            {
                media.Status = MediaStatus.Ready;
                media.ProcessingProgress = 100;
                media.ProcessingError = null;
                media.UpdatedAtUtc = DateTime.UtcNow;
            }

            await _db.SaveChangesAsync(ct);
            _logger.LogInformation("Job {JobId} marked COMPLETED for media {MediaId}", jobId, job.MediaId);
        }
    }

    public async Task UpdateHeartbeatAsync(Guid jobId, CancellationToken ct = default)
    {
        var job = await _db.MediaProcessingJobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job != null)
        {
            job.LastHeartbeatAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task FailJobAsync(Guid jobId, Exception ex, bool isPermanent, CancellationToken ct = default)
    {
        var job = await _db.MediaProcessingJobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job == null) return;

        job.Attempts++;
        job.UpdatedAtUtc = DateTime.UtcNow;

        if (isPermanent || job.Attempts >= job.MaxAttempts)
        {
            job.Status = isPermanent ? JobStatus.FAILED_PERMANENTLY : JobStatus.DEAD_LETTER;
            job.ErrorCode = isPermanent ? "PERMANENT_VALIDATION_ERROR" : "MAX_ATTEMPTS_EXCEEDED";
            job.ErrorMessage = ex.Message;
            job.LockedBy = null;
            job.LockedAtUtc = null;

            var media = await _db.Media.FirstOrDefaultAsync(m => m.Id == job.MediaId, ct);
            if (media != null)
            {
                media.Status = MediaStatus.Failed;
                media.ProcessingError = ex.Message;
                media.UpdatedAtUtc = DateTime.UtcNow;
            }

            _logger.LogError(ex, "Job {JobId} moved to {Status} after {Attempts}/{MaxAttempts} attempts: {Message}",
                jobId, job.Status, job.Attempts, job.MaxAttempts, ex.Message);
        }
        else
        {
            // Transient error: mark retryable with exponential backoff
            job.Status = JobStatus.RETRYABLE;
            job.LockedBy = null;
            job.LockedAtUtc = null;
            job.ErrorMessage = $"Transient failure (Attempt {job.Attempts}/{job.MaxAttempts}): {ex.Message}";
            var backoffSec = Math.Pow(2, job.Attempts) * 10;
            job.NextRetryAtUtc = DateTime.UtcNow.AddSeconds(backoffSec);

            _logger.LogWarning(ex, "Job {JobId} transient failure on attempt {Attempts}. Backoff {Sec}s.",
                jobId, job.Attempts, backoffSec);
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task CancelJobAsync(Guid jobId, CancellationToken ct = default)
    {
        var job = await _db.MediaProcessingJobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job != null)
        {
            job.Status = JobStatus.CANCELLED;
            job.ErrorMessage = "Cancelled by administrator.";
            job.LockedBy = null;
            job.LockedAtUtc = null;
            job.UpdatedAtUtc = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);
            _logger.LogInformation("Job {JobId} marked CANCELLED", jobId);
        }
    }

    public async Task<int> ReclaimStuckJobsAsync(TimeSpan timeout, CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow - timeout;
        var stuckJobs = await _db.MediaProcessingJobs
            .Where(j => j.Status == JobStatus.PROCESSING &&
                       (j.LastHeartbeatAtUtc ?? j.LockedAtUtc) < cutoff)
            .ToListAsync(ct);

        foreach (var job in stuckJobs)
        {
            job.Attempts++;
            job.LockedBy = null;
            job.LockedAtUtc = null;
            job.UpdatedAtUtc = DateTime.UtcNow;

            if (job.Attempts >= job.MaxAttempts)
            {
                job.Status = JobStatus.DEAD_LETTER;
                job.ErrorCode = "PROCESSING_TIMEOUT_EXCEEDED";
                job.ErrorMessage = $"Job heartbeat timed out after {timeout.TotalMinutes} minutes. Max attempts exceeded.";
            }
            else
            {
                job.Status = JobStatus.RETRYABLE;
                job.ErrorMessage = $"Job reclaimed from stuck worker (timeout {timeout.TotalMinutes}m). Requeued.";
                job.NextRetryAtUtc = DateTime.UtcNow.AddSeconds(15);
            }

            _logger.LogWarning("Reclaimed stuck processing job {JobId} -> {Status} (Attempt: {Attempt})",
                job.Id, job.Status, job.Attempts);
        }

        if (stuckJobs.Count > 0)
        {
            await _db.SaveChangesAsync(ct);
        }

        return stuckJobs.Count;
    }

    public async Task<bool> RetryDeadLetterJobAsync(Guid jobId, CancellationToken ct = default)
    {
        var job = await _db.MediaProcessingJobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job == null) return false;

        job.Status = JobStatus.QUEUED;
        job.Priority = JobPriority.HIGH;
        job.Attempts = 0;
        job.ErrorCode = null;
        job.ErrorMessage = null;
        job.LockedBy = null;
        job.LockedAtUtc = null;
        job.NextRetryAtUtc = null;
        job.UpdatedAtUtc = DateTime.UtcNow;

        var media = await _db.Media.FirstOrDefaultAsync(m => m.Id == job.MediaId, ct);
        if (media != null && media.Status == MediaStatus.Failed)
        {
            media.Status = MediaStatus.Processing;
            media.ProcessingError = null;
            media.UpdatedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Dead-letter job {JobId} successfully reset to QUEUED for retry by admin.", jobId);
        return true;
    }

    public async Task<List<MediaProcessingJob>> GetDeadLetterJobsAsync(int page = 1, int pageSize = 50, CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        return await _db.MediaProcessingJobs
            .Include(j => j.Media)
            .Where(j => j.Status == JobStatus.DEAD_LETTER || j.Status == JobStatus.FAILED || j.Status == JobStatus.FAILED_PERMANENTLY)
            .OrderByDescending(j => j.UpdatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
    }
}
