using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/moderation")]
[Produces("application/json")]
public class ModerationController : ControllerBase
{
    private readonly ModerationService _moderationService;

    public ModerationController(ModerationService moderationService)
    {
        _moderationService = moderationService;
    }

    /// <summary>
    /// Report content or user violation
    /// </summary>
    [Authorize]
    [HttpPost("reports")]
    [HttpPost("/api/v1/reports")]
    public async Task<IActionResult> CreateReport([FromBody] CreateReportRequest request, CancellationToken ct)
    {
        var result = await _moderationService.CreateReportAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Review reports queue (Moderator, Admin)
    /// </summary>
    [Authorize(Roles = "Moderator,Admin,SuperAdmin")]
    [HttpGet("reports")]
    [HttpGet("/api/v1/admin/moderation")]
    public async Task<IActionResult> GetReports([FromQuery] ModerationStatus? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var result = await _moderationService.GetReportsQueueAsync(status, page, pageSize, ct);
        return Ok(result);
    }

    /// <summary>
    /// Resolve report with decision and optional takedown / suspension
    /// </summary>
    [Authorize(Roles = "Moderator,Admin,SuperAdmin")]
    [HttpPost("reports/{id:guid}/resolve")]
    [HttpPost("/api/v1/admin/moderation/{id:guid}/decision")]
    public async Task<IActionResult> ResolveReport(Guid id, [FromBody] ResolveReportRequest request, CancellationToken ct)
    {
        var result = await _moderationService.ResolveReportAsync(id, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = "Report resolved successfully." });
    }

    /// <summary>
    /// Update user account status (Active, Suspended, Banned)
    /// </summary>
    [Authorize(Roles = "Moderator,Admin,SuperAdmin")]
    [HttpPost("users/{userId:guid}/status")]
    public async Task<IActionResult> ModerateUser(Guid userId, [FromBody] UserModerationRequest request, CancellationToken ct)
    {
        var result = await _moderationService.ModerateUserStatusAsync(userId, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = $"User status updated to {request.Status}." });
    }
}

[ApiController]
[Route("api/v1/admin")]
[Produces("application/json")]
[Authorize(Roles = "Admin,SuperAdmin")]
public class AdminController : ControllerBase
{
    private readonly AdminService _adminService;

    public AdminController(AdminService adminService)
    {
        _adminService = adminService;
    }

    /// <summary>
    /// Get overview platform counts and metrics
    /// </summary>
    [HttpGet("stats")]
    public async Task<IActionResult> GetPlatformStats(CancellationToken ct)
    {
        var stats = await _adminService.GetPlatformStatsAsync(ct);
        return Ok(stats);
    }

    /// <summary>
    /// View administrative and security audit trail
    /// </summary>
    [HttpGet("audit-logs")]
    public async Task<IActionResult> GetAuditLogs([FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        var logs = await _adminService.GetAuditLogsAsync(page, pageSize, ct);
        return Ok(logs);
    }

    /// <summary>
    /// Promote or change user role
    /// </summary>
    [HttpPut("users/{userId:guid}/role")]
    public async Task<IActionResult> UpdateUserRole(Guid userId, [FromBody] UserRole newRole, CancellationToken ct)
    {
        var result = await _adminService.UpdateUserRoleAsync(userId, newRole, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = $"User role updated to {newRole}." });
    }

    /// <summary>
    /// List users across the platform with filtering and role management
    /// </summary>
    [HttpGet("users")]
    public async Task<IActionResult> GetUsers(
        [FromServices] IApplicationDbContext db,
        [FromQuery] string? query,
        [FromQuery] UserRole? role,
        [FromQuery] UserStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = db.Users.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var clean = query.Trim().ToLower();
            q = q.Where(u => u.Email.ToLower().Contains(clean) || u.Username.ToLower().Contains(clean) || (u.DisplayName != null && u.DisplayName.ToLower().Contains(clean)));
        }

        if (role.HasValue)
            q = q.Where(u => u.Role == role.Value);

        if (status.HasValue)
            q = q.Where(u => u.Status == status.Value);

        var total = await q.CountAsync(ct);

        var items = await q
            .OrderByDescending(u => u.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.Username,
                u.DisplayName,
                Role = u.Role.ToString(),
                Status = u.Status.ToString(),
                IsCreator = u.Role == UserRole.Creator,
                u.AvatarUrl,
                u.CreatedAtUtc
            })
            .ToListAsync(ct);

        return Ok(new { items, totalCount = total, page, pageSize });
    }

    /// <summary>
    /// Get pending creator verification requests
    /// </summary>
    [HttpGet("verification")]
    public async Task<IActionResult> GetPendingVerifications(
        [FromServices] CreatorService creatorService,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await creatorService.GetPendingVerificationsAsync(page, pageSize, ct);
        return Ok(result);
    }

    /// <summary>
    /// Verify creator profile
    /// </summary>
    [HttpPost("creators/{id:guid}/verify")]
    public async Task<IActionResult> VerifyCreator(
        Guid id,
        [FromServices] CreatorService creatorService,
        [FromBody] CreatorVerificationDecisionRequest? request,
        CancellationToken ct)
    {
        var result = await creatorService.VerifyCreatorAsync(id, request?.Notes, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { success = true, message = "Creator verified successfully." });
    }

    /// <summary>
    /// Reject creator verification
    /// </summary>
    [HttpPost("creators/{id:guid}/reject")]
    public async Task<IActionResult> RejectCreator(
        Guid id,
        [FromServices] CreatorService creatorService,
        [FromBody] CreatorVerificationDecisionRequest? request,
        CancellationToken ct)
    {
        var result = await creatorService.RejectCreatorAsync(id, request?.Notes, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { success = true, message = "Creator verification rejected." });
    }

    /// <summary>
    /// List featured content in admin portal
    /// </summary>
    [HttpGet("featured")]
    public async Task<IActionResult> GetFeaturedAdmin(
        [FromServices] IApplicationDbContext db,
        CancellationToken ct)
    {
        var items = await db.FeaturedContents
            .OrderBy(f => f.Position)
            .Select(f => new FeaturedContentDto(
                f.Id, f.ContentType, f.ContentId, f.Position, null, null, null, f.StartAtUtc, f.EndAtUtc, f.CreatedById, f.CreatedAtUtc
            ))
            .ToListAsync(ct);

        return Ok(items);
    }

    /// <summary>
    /// Create new featured content slot
    /// </summary>
    [HttpPost("featured")]
    public async Task<IActionResult> CreateFeatured(
        [FromServices] IApplicationDbContext db,
        [FromServices] ICurrentUserService currentUser,
        [FromBody] CreateFeaturedContentRequest request,
        CancellationToken ct)
    {
        var featured = new FeaturedContent
        {
            ContentType = request.ContentType,
            ContentId = request.ContentId,
            Position = request.Position,
            StartAtUtc = request.StartAtUtc,
            EndAtUtc = request.EndAtUtc,
            CreatedById = currentUser.UserId
        };

        db.FeaturedContents.Add(featured);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetFeaturedAdmin), new { id = featured.Id }, new FeaturedContentDto(
            featured.Id, featured.ContentType, featured.ContentId, featured.Position, null, null, null, featured.StartAtUtc, featured.EndAtUtc, featured.CreatedById, featured.CreatedAtUtc
        ));
    }

    /// <summary>
    /// Remove featured content slot
    /// </summary>
    [HttpDelete("featured/{id:guid}")]
    public async Task<IActionResult> DeleteFeatured(
        Guid id,
        [FromServices] IApplicationDbContext db,
        CancellationToken ct)
    {
        var item = await db.FeaturedContents.FindAsync([id], ct);
        if (item == null)
            return NotFound(new { error = "Featured content not found." });

        db.FeaturedContents.Remove(item);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
