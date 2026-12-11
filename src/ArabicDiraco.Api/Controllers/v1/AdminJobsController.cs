using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/admin/jobs")]
[Authorize(Roles = "Admin,SuperAdmin")]
[EnableRateLimiting("admin")]
[Produces("application/json")]
public class AdminJobsController : ControllerBase
{
    private readonly IMediaProcessingJobService _jobService;
    private readonly IApplicationDbContext _db;

    public AdminJobsController(
        IMediaProcessingJobService jobService,
        IApplicationDbContext db)
    {
        _jobService = jobService;
        _db = db;
    }

    /// <summary>
    /// List dead-letter jobs that failed or exceeded retry limits
    /// </summary>
    [HttpGet("dead-letter")]
    public async Task<IActionResult> GetDeadLetterJobs([FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        var jobs = await _jobService.GetDeadLetterJobsAsync(page, pageSize, ct);
        var result = jobs.Select(j => new
        {
            j.Id,
            j.MediaId,
            MediaTitle = j.Media != null ? j.Media.OriginalFileName : null,
            JobType = j.JobType.ToString(),
            Status = j.Status.ToString(),
            Priority = j.Priority.ToString(),
            j.Attempts,
            j.MaxAttempts,
            j.ErrorCode,
            j.ErrorMessage,
            j.StartedAtUtc,
            j.CompletedAtUtc,
            j.CreatedAtUtc,
            j.UpdatedAtUtc
        });

        return Ok(result);
    }

    /// <summary>
    /// Retry a dead-letter job
    /// </summary>
    [HttpPost("{id:guid}/retry")]
    public async Task<IActionResult> RetryDeadLetterJob(Guid id, CancellationToken ct)
    {
        var success = await _jobService.RetryDeadLetterJobAsync(id, ct);
        if (!success)
            return NotFound(new { error = $"Job {id} not found." });

        return Ok(new { message = $"Job {id} successfully reset to QUEUED for retry." });
    }

    /// <summary>
    /// Monitor background job queues and execution statistics
    /// </summary>
    [HttpGet("stats")]
    public async Task<IActionResult> GetJobStats(CancellationToken ct)
    {
        var queued = await _db.MediaProcessingJobs.CountAsync(j => j.Status == JobStatus.QUEUED, ct);
        var processing = await _db.MediaProcessingJobs.CountAsync(j => j.Status == JobStatus.PROCESSING, ct);
        var completed = await _db.MediaProcessingJobs.CountAsync(j => j.Status == JobStatus.COMPLETED, ct);
        var failed = await _db.MediaProcessingJobs.CountAsync(j => j.Status == JobStatus.FAILED || j.Status == JobStatus.FAILED_PERMANENTLY, ct);
        var deadLetter = await _db.MediaProcessingJobs.CountAsync(j => j.Status == JobStatus.DEAD_LETTER, ct);
        var retryable = await _db.MediaProcessingJobs.CountAsync(j => j.Status == JobStatus.RETRYABLE, ct);

        // Platform events (outbox): waiting for a consumer, handled (delivered or nobody listens), or given up.
        var pendingOutbox = await _db.OutboxMessages.CountAsync(m => m.Status == "pending", ct);
        var processedOutbox = await _db.OutboxMessages.CountAsync(m => m.Status == "delivered" || m.Status == "no_consumers", ct);
        var deadLetterOutbox = await _db.OutboxMessages.CountAsync(m => m.Status == "dead_letter", ct);

        return Ok(new
        {
            mediaJobs = new
            {
                queued,
                processing,
                retryable,
                completed,
                failed,
                deadLetter,
                total = queued + processing + retryable + completed + failed + deadLetter
            },
            outbox = new
            {
                pending = pendingOutbox,
                processed = processedOutbox,
                deadLetter = deadLetterOutbox
            },
            timestampUtc = DateTime.UtcNow
        });
    }
}
