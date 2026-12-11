using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Services;

public class DeviceAndSessionService : IDeviceAndSessionService
{
    private readonly IApplicationDbContext _db;
    private readonly IAuditService _auditService;

    public DeviceAndSessionService(IApplicationDbContext db, IAuditService auditService)
    {
        _db = db;
        _auditService = auditService;
    }

    public async Task<UserDeviceDto> RegisterDeviceAsync(Guid userId, RegisterDeviceRequest request, CancellationToken ct = default)
    {
        var device = await _db.UserDevices
            .FirstOrDefaultAsync(d => d.UserId == userId && d.DeviceId == request.DeviceId, ct);

        if (device != null)
        {
            device.DeviceType = request.DeviceType;
            device.Platform = request.Platform;
            device.AppVersion = request.AppVersion;
            if (!string.IsNullOrWhiteSpace(request.PushToken))
                device.PushToken = request.PushToken;
            device.LastActiveAtUtc = DateTime.UtcNow;
            device.UpdatedAtUtc = DateTime.UtcNow;
        }
        else
        {
            device = new UserDevice
            {
                UserId = userId,
                DeviceId = request.DeviceId,
                DeviceType = request.DeviceType,
                Platform = request.Platform,
                AppVersion = request.AppVersion,
                PushToken = request.PushToken,
                LastActiveAtUtc = DateTime.UtcNow
            };
            _db.UserDevices.Add(device);
        }

        await _db.SaveChangesAsync(ct);

        return new UserDeviceDto(
            device.Id,
            device.DeviceId,
            device.DeviceType,
            device.Platform,
            device.AppVersion,
            device.LastActiveAtUtc,
            device.CreatedAtUtc
        );
    }

    public async Task<List<UserDeviceDto>> GetUserDevicesAsync(Guid userId, CancellationToken ct = default)
    {
        return await _db.UserDevices
            .Where(d => d.UserId == userId)
            .OrderByDescending(d => d.LastActiveAtUtc)
            .Select(d => new UserDeviceDto(
                d.Id,
                d.DeviceId,
                d.DeviceType,
                d.Platform,
                d.AppVersion,
                d.LastActiveAtUtc,
                d.CreatedAtUtc
            ))
            .ToListAsync(ct);
    }

    public async Task<Result> DeleteDeviceAsync(Guid userId, Guid deviceId, CancellationToken ct = default)
    {
        var device = await _db.UserDevices
            .FirstOrDefaultAsync(d => d.Id == deviceId && d.UserId == userId, ct);

        if (device == null)
            return Result.Failure("Device not found.");

        _db.UserDevices.Remove(device);
        await _db.SaveChangesAsync(ct);

        return Result.Success();
    }

    public async Task<List<UserSecuritySessionDto>> GetUserSessionsAsync(Guid userId, string? currentToken, CancellationToken ct = default)
    {
        var tokens = await _db.RefreshTokens
            .Where(r => r.UserId == userId && !r.IsRevoked && r.ExpiresAtUtc > DateTime.UtcNow)
            .OrderByDescending(r => r.CreatedAtUtc)
            .ToListAsync(ct);

        var devices = await _db.UserDevices
            .Where(d => d.UserId == userId)
            .ToDictionaryAsync(d => d.DeviceId, d => d, ct);

        var sessions = new List<UserSecuritySessionDto>();

        foreach (var r in tokens)
        {
            var isCurrent = !string.IsNullOrEmpty(currentToken) && r.Token == currentToken;
            var maskedIp = MaskIpAddress(r.CreatedByIp);
            var device = devices.Values.FirstOrDefault();

            sessions.Add(new UserSecuritySessionDto(
                r.Id,
                device?.DeviceId,
                device != null ? device.DeviceType.ToString().ToUpperInvariant() : "BROWSER",
                device?.Platform ?? r.UserAgent ?? "Unknown Platform",
                device?.AppVersion ?? "1.0.0",
                maskedIp,
                r.CreatedAtUtc,
                r.UpdatedAtUtc ?? r.CreatedAtUtc,
                isCurrent
            ));
        }

        return sessions;
    }

    public async Task<Result> RevokeSessionAsync(Guid userId, Guid sessionId, CancellationToken ct = default)
    {
        var token = await _db.RefreshTokens
            .FirstOrDefaultAsync(r => r.Id == sessionId && r.UserId == userId, ct);

        if (token == null)
            return Result.Failure("Session not found.");

        token.IsRevoked = true;
        token.RevokedAtUtc = DateTime.UtcNow;
        token.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("UserSessionRevoked", nameof(RefreshToken), sessionId.ToString(), null, ct);

        return Result.Success();
    }

    public async Task<Result> RevokeAllSessionsExceptCurrentAsync(Guid userId, string? currentToken, CancellationToken ct = default)
    {
        var tokens = await _db.RefreshTokens
            .Where(r => r.UserId == userId && !r.IsRevoked)
            .ToListAsync(ct);

        int count = 0;
        foreach (var t in tokens)
        {
            if (string.IsNullOrEmpty(currentToken) || t.Token != currentToken)
            {
                t.IsRevoked = true;
                t.RevokedAtUtc = DateTime.UtcNow;
                t.UpdatedAtUtc = DateTime.UtcNow;
                count++;
            }
        }

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("UserAllSessionsRevoked", nameof(User), userId.ToString(), new { RevokedCount = count }, ct);

        return Result.Success();
    }

    private static string? MaskIpAddress(string? ip)
    {
        if (string.IsNullOrWhiteSpace(ip))
            return null;

        var parts = ip.Split('.');
        if (parts.Length == 4)
        {
            return $"{parts[0]}.{parts[1]}.***.***";
        }

        if (ip.Contains(':'))
        {
            var segments = ip.Split(':');
            return segments.Length > 2 ? $"{segments[0]}:{segments[1]}:****:****" : "::1";
        }

        return "***.***.***";
    }
}
