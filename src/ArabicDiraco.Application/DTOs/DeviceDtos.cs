using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.DTOs;

public record RegisterDeviceRequest(
    string DeviceId,
    DeviceType DeviceType,
    string Platform,
    string AppVersion,
    string? PushToken = null
);

public record UserDeviceDto(
    Guid Id,
    string DeviceId,
    DeviceType DeviceType,
    string Platform,
    string AppVersion,
    DateTime LastActiveAtUtc,
    DateTime CreatedAtUtc
);

public record RevokeAllSessionsRequest(
    string? CurrentRefreshToken = null
);
