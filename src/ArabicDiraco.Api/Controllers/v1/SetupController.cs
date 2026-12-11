using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;
using ArabicDiraco.Infrastructure.Persistence;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[AllowAnonymous]
[Route("api/v1/setup")]
[Produces("application/json")]
public class SetupController : ControllerBase
{
    private readonly ArabicDiracoDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly IConnectionStringProvider _connections;
    private readonly ILogger<SetupController> _logger;

    public SetupController(
        ArabicDiracoDbContext db,
        IPasswordHasher hasher,
        IConnectionStringProvider connections,
        ILogger<SetupController> logger)
    {
        _db = db;
        _hasher = hasher;
        _connections = connections;
        _logger = logger;
    }

    [HttpGet("status")]
    [EnableRateLimiting("public")]
    public async Task<ActionResult<SetupStatusResponse>> GetStatus(CancellationToken ct)
    {
        try
        {
            var canConnect = await _db.Database.CanConnectAsync(ct);
            if (!canConnect)
            {
                return Ok(new SetupStatusResponse(false, false, "Database is not connected. Enter a PostgreSQL connection string to install ArabicDiraco CMS."));
            }

            var installed = false;
            try
            {
                installed = await _db.Users.AnyAsync(u =>
                    u.Role == UserRole.Admin || u.Role == UserRole.SuperAdmin, ct);
            }
            catch
            {
                installed = false;
            }

            return Ok(new SetupStatusResponse(
                installed,
                true,
                installed
                    ? "ArabicDiraco CMS is installed."
                    : "Database connected. Create the first administrator to finish setup."));
        }
        catch
        {
            return Ok(new SetupStatusResponse(false, false, "Database is not connected. Enter a PostgreSQL connection string to install ArabicDiraco CMS."));
        }
    }

    [HttpPost("install")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Install([FromBody] SetupInstallRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Username) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new { error = "Email, username, and password are required." });
        }

        if (request.Password.Length < 8)
            return BadRequest(new { error = "Password must be at least 8 characters." });

        var connectionString = _connections.GetConnectionString();
        if (!string.IsNullOrWhiteSpace(request.ConnectionString))
        {
            connectionString = _connections.Normalize(request.ConnectionString);
            try
            {
                _connections.SaveConnectionString(request.ConnectionString);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not persist CMS connection string to disk; using it for this install only.");
            }
        }

        if (string.IsNullOrWhiteSpace(connectionString) ||
            connectionString.Contains("InMemory", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { error = "A PostgreSQL connection string is required." });
        }

        try
        {
            var options = new DbContextOptionsBuilder<ArabicDiracoDbContext>()
                .UseNpgsql(connectionString)
                .Options;

            await using var db = new ArabicDiracoDbContext(options);
            await DatabaseBootstrap.EnsureSchemaAsync(db, ct);

            if (await db.Users.AnyAsync(u => u.Role == UserRole.Admin || u.Role == UserRole.SuperAdmin, ct))
            {
                return Conflict(new { error = "ArabicDiraco CMS is already installed." });
            }

            var email = request.Email.Trim().ToLowerInvariant();
            var username = request.Username.Trim().ToLowerInvariant();

            if (await db.Users.AnyAsync(u => u.Email == email || u.Username.ToLower() == username, ct))
                return Conflict(new { error = "That email or username is already in use." });

            db.Users.Add(new User
            {
                Email = email,
                Username = username,
                DisplayName = string.IsNullOrWhiteSpace(request.DisplayName) ? username : request.DisplayName.Trim(),
                PasswordHash = _hasher.HashPassword(request.Password),
                Role = UserRole.SuperAdmin,
                Status = UserStatus.Active,
                EmailConfirmed = true
            });

            await db.SaveChangesAsync(ct);
            _logger.LogInformation("ArabicDiraco CMS installed. SuperAdmin {Username} created.", username);

            return Ok(new { success = true, installed = true });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "CMS installation failed.");
            return BadRequest(new { error = "Could not connect to the database. Check the connection string and try again." });
        }
    }
}
