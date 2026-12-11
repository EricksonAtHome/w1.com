using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.DTOs;

public record RegisterRequest(
    string Email,
    string Username,
    string Password,
    string DisplayName
);

public record LoginRequest(
    string? EmailOrUsername,
    string Password,
    string? Email = null,
    string? Username = null
);

public record RefreshTokenRequest(
    string RefreshToken
);

public record AuthResponse(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAtUtc,
    UserDto User
);

public record UserDto(
    Guid Id,
    string Email,
    string Username,
    string DisplayName,
    string? AvatarUrl,
    string? Bio,
    UserRole Role,
    UserStatus Status,
    bool EmailConfirmed,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc = null
)
{
    public string Name => DisplayName;
    public string? Avatar => AvatarUrl;
    public DateTime CreatedAt => CreatedAtUtc;
    public DateTime? UpdatedAt => UpdatedAtUtc;
}

public record UpdateProfileRequest(
    string? DisplayName = null,
    string? Bio = null,
    string? AvatarUrl = null,
    string? Name = null,
    string? Avatar = null
);

public record UserProfileDetailDto(
    Guid Id,
    string Name,
    string Username,
    string Email,
    string? Avatar,
    string? Bio,
    UserRole Role,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    List<ArticleDto> Articles,
    List<PodcastDto> Podcasts,
    List<AudioTrackDto> AudioTracks,
    List<PlaylistDto> Playlists
);

public record ChangePasswordRequest(
    string CurrentPassword,
    string NewPassword
);

public record ForgotPasswordRequest(
    string Email
);

public record ResetPasswordRequest(
    string Email,
    string Token,
    string NewPassword
);
