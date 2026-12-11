using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/admin")]
[Produces("application/json")]
[Authorize(Policy = "AdminOnly")]
public class AdminDeveloperController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly IPartnerService _partnerService;
    private readonly ICurrentUserService _currentUser;

    public AdminDeveloperController(
        IApplicationDbContext db,
        IPartnerService partnerService,
        ICurrentUserService currentUser)
    {
        _db = db;
        _partnerService = partnerService;
        _currentUser = currentUser;
    }

    [HttpGet("developers")]
    public async Task<IActionResult> GetDevelopers([FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = _db.DeveloperAccounts.AsNoTracking().Include(d => d.User);
        var total = await query.CountAsync(ct);

        var accounts = await query
            .OrderByDescending(d => d.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(d => new
            {
                d.Id,
                d.UserId,
                UserEmail = d.User != null ? d.User.Email : null,
                d.DisplayName,
                d.CompanyName,
                d.Website,
                Status = d.Status.ToString(),
                d.CreatedAtUtc
            })
            .ToListAsync(ct);

        return Ok(new { total, page, pageSize, items = accounts });
    }

    [HttpGet("applications")]
    public async Task<IActionResult> GetApplications([FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = _db.DeveloperApplications.AsNoTracking().Include(a => a.DeveloperAccount);
        var total = await query.CountAsync(ct);

        var apps = await query
            .OrderByDescending(a => a.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new
            {
                a.Id,
                a.DeveloperAccountId,
                DeveloperName = a.DeveloperAccount != null ? a.DeveloperAccount.DisplayName : null,
                a.Name,
                a.Environment,
                Status = a.Status.ToString(),
                Classification = a.Classification.ToString(),
                RateLimitTier = a.RateLimitTier.ToString(),
                a.ClientId,
                a.CreatedAtUtc
            })
            .ToListAsync(ct);

        return Ok(new { total, page, pageSize, items = apps });
    }

    [HttpGet("api-usage")]
    public async Task<IActionResult> GetApiUsage([FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = _db.ApiUsageEvents.AsNoTracking();
        var total = await query.CountAsync(ct);

        var events = await query
            .OrderByDescending(e => e.TimestampUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return Ok(new { total, page, pageSize, items = events });
    }

    [HttpGet("partner-applications")]
    public async Task<IActionResult> GetPendingPartnerApplications(CancellationToken ct)
    {
        var list = await _partnerService.GetPendingPartnerApplicationsAsync(ct);
        return Ok(list);
    }

    [HttpPost("partner-applications/{id}/review")]
    public async Task<IActionResult> ReviewPartnerApplication(Guid id, [FromBody] ReviewPartnerApplicationRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var result = await _partnerService.ReviewPartnerApplicationAsync(id, _currentUser.UserId.Value, request, ct);
        return Ok(result);
    }

    [HttpPost("applications/{id}/suspend")]
    public async Task<IActionResult> SuspendApplication(Guid id, [FromBody] SuspendApplicationRequest request, CancellationToken ct)
    {
        var success = await _partnerService.SuspendApplicationAsync(id, request.Reason ?? "Administrative suspension", ct);
        if (!success) return NotFound();

        return Ok(new { success = true, message = "Application suspended and all credentials revoked." });
    }
}

public record SuspendApplicationRequest(string? Reason);
