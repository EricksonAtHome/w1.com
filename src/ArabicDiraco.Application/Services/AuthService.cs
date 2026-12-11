using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Services;

public class AuthService
{
    private readonly IApplicationDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;
    private readonly IAuditService _auditService;
    private readonly IEmailService _emailService;

    public AuthService(
        IApplicationDbContext db,
        IPasswordHasher passwordHasher,
        ITokenService tokenService,
        IAuditService auditService,
        IEmailService emailService)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _auditService = auditService;
        _emailService = emailService;
    }

    public async Task<Result<AuthResponse>> RegisterAsync(RegisterRequest request, string? ipAddress, string? userAgent, CancellationToken ct = default)
    {
        var emailNormalized = request.Email.Trim().ToLowerInvariant();
        var usernameNormalized = request.Username.Trim().ToLowerInvariant();

        if (await _db.Users.AnyAsync(u => u.Email == emailNormalized, ct))
            return Result<AuthResponse>.Failure("Email is already registered.");

        if (await _db.Users.AnyAsync(u => u.Username == usernameNormalized, ct))
            return Result<AuthResponse>.Failure("Username is already taken.");

        var user = new User
        {
            Email = emailNormalized,
            Username = usernameNormalized,
            DisplayName = request.DisplayName.Trim(),
            PasswordHash = _passwordHasher.HashPassword(request.Password),
            Role = UserRole.User,
            Status = UserStatus.Active,
            EmailConfirmed = false,
            EmailConfirmationToken = Guid.NewGuid().ToString("N")
        };

        _db.Users.Add(user);
        // Saved with the account or not at all (transactional outbox).
        Events.PlatformEvents.Stage(_db, "user.registered", 1,
            new { userId = user.Id, registeredAtUtc = user.CreatedAtUtc, method = "email" }, actorUserId: user.Id);
        await _db.SaveChangesAsync(ct);

        await _auditService.LogAsync("UserRegistered", nameof(User), user.Id.ToString(), new { user.Email, user.Username }, ct);
        await _emailService.SendEmailConfirmationAsync(user.Email, user.EmailConfirmationToken, ct);

        var accessToken = _tokenService.GenerateAccessToken(user);
        var refreshToken = _tokenService.GenerateRefreshToken(user.Id, ipAddress, userAgent);

        _db.RefreshTokens.Add(refreshToken);
        await _db.SaveChangesAsync(ct);

        return Result<AuthResponse>.Success(new AuthResponse(
            accessToken,
            refreshToken.Token,
            DateTime.UtcNow.AddMinutes(15),
            MapToDto(user)
        ));
    }

    public async Task<Result<AuthResponse>> LoginAsync(LoginRequest request, string? ipAddress, string? userAgent, CancellationToken ct = default)
    {
        var identifier = (request.EmailOrUsername ?? request.Email ?? request.Username ?? string.Empty)
            .Trim()
            .ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(identifier))
            return Result<AuthResponse>.Failure("Email or username is required.");
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Email == identifier || u.Username == identifier, ct);

        if (user == null || !_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            await _auditService.LogAsync("FailedLoginAttempt", nameof(User), null, new { Identifier = identifier, Ip = ipAddress }, ct);
            return Result<AuthResponse>.Failure("Invalid email/username or password.");
        }

        if (user.Status == UserStatus.Banned)
            return Result<AuthResponse>.Failure("This account has been permanently suspended.");

        if (user.Status == UserStatus.Suspended)
            return Result<AuthResponse>.Failure("This account is currently suspended. Please contact support.");

        user.LastLoginAtUtc = DateTime.UtcNow;

        var accessToken = _tokenService.GenerateAccessToken(user);
        var refreshToken = _tokenService.GenerateRefreshToken(user.Id, ipAddress, userAgent);

        _db.RefreshTokens.Add(refreshToken);
        await _db.SaveChangesAsync(ct);

        await _auditService.LogAsync("UserLoggedIn", nameof(User), user.Id.ToString(), new { user.Email }, ct);

        return Result<AuthResponse>.Success(new AuthResponse(
            accessToken,
            refreshToken.Token,
            DateTime.UtcNow.AddMinutes(15),
            MapToDto(user)
        ));
    }

    public async Task<Result<AuthResponse>> RefreshTokenAsync(string token, string? ipAddress, string? userAgent, CancellationToken ct = default)
    {
        var existingToken = await _db.RefreshTokens
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Token == token, ct);

        if (existingToken != null && existingToken.IsRevoked)
        {
            // Token family reuse detection: a revoked token was submitted!
            // Invalidate all tokens for this user immediately and record a security incident.
            var userTokens = await _db.RefreshTokens
                .Where(r => r.UserId == existingToken.UserId && !r.IsRevoked)
                .ToListAsync(ct);
            foreach (var t in userTokens)
            {
                t.IsRevoked = true;
                t.RevokedAtUtc = DateTime.UtcNow;
            }
            await _db.SaveChangesAsync(ct);
            await _auditService.LogAsync("SecurityAlert_RefreshTokenReuseDetected", nameof(User), existingToken.UserId.ToString(), new { ReusedToken = token, Ip = ipAddress }, ct);
            return Result<AuthResponse>.Failure("Invalid refresh token. Session revoked due to suspected reuse.");
        }

        if (existingToken == null || !existingToken.IsActive)
            return Result<AuthResponse>.Failure("Invalid or expired refresh token.");

        var user = existingToken.User;
        if (user.Status != UserStatus.Active)
            return Result<AuthResponse>.Failure("Account is not active.");

        // Revoke the old token (rotation)
        existingToken.IsRevoked = true;
        existingToken.RevokedAtUtc = DateTime.UtcNow;

        var newRefreshToken = _tokenService.GenerateRefreshToken(user.Id, ipAddress, userAgent);
        existingToken.ReplacedByToken = newRefreshToken.Token;

        _db.RefreshTokens.Add(newRefreshToken);

        var newAccessToken = _tokenService.GenerateAccessToken(user);
        await _db.SaveChangesAsync(ct);

        return Result<AuthResponse>.Success(new AuthResponse(
            newAccessToken,
            newRefreshToken.Token,
            DateTime.UtcNow.AddMinutes(15),
            MapToDto(user)
        ));
    }

    public async Task<Result> RevokeAllSecuritySessionsAsync(Guid userId, CancellationToken ct = default)
    {
        var tokens = await _db.RefreshTokens
            .Where(r => r.UserId == userId && !r.IsRevoked)
            .ToListAsync(ct);
        foreach (var t in tokens)
        {
            t.IsRevoked = true;
            t.RevokedAtUtc = DateTime.UtcNow;
        }

        var sessions = await _db.PlaybackSessions
            .Where(s => s.UserId == userId && s.IsActive)
            .ToListAsync(ct);
        foreach (var s in sessions)
        {
            s.IsActive = false;
        }

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("SecuritySessionsRevokedAll", nameof(User), userId.ToString(), null, ct);
        return Result.Success();
    }

    public async Task<Result> RevokeTokenAsync(string token, CancellationToken ct = default)
    {
        var existingToken = await _db.RefreshTokens.FirstOrDefaultAsync(r => r.Token == token, ct);
        if (existingToken == null)
            return Result.Failure("Token not found.");

        existingToken.IsRevoked = true;
        existingToken.RevokedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return Result.Success();
    }

    public async Task<Result> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        var user = await _db.Users.FindAsync([userId], ct);
        if (user == null)
            return Result.Failure("User not found.");

        if (!_passwordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
            return Result.Failure("Current password is incorrect.");

        user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);
        user.UpdatedAtUtc = DateTime.UtcNow;

        // Revoke all active refresh tokens for security
        var tokens = await _db.RefreshTokens
            .Where(r => r.UserId == userId && !r.IsRevoked)
            .ToListAsync(ct);

        foreach (var t in tokens)
        {
            t.IsRevoked = true;
            t.RevokedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("PasswordChanged", nameof(User), user.Id.ToString(), null, ct);

        return Result.Success();
    }

    public async Task<Result<UserDto>> GetMeAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _db.Users.FindAsync([userId], ct);
        if (user == null)
            return Result<UserDto>.Failure("User not found.");

        return Result<UserDto>.Success(MapToDto(user));
    }

    public async Task<Result<UserDto>> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct = default)
    {
        var user = await _db.Users.FindAsync([userId], ct);
        if (user == null)
            return Result<UserDto>.Failure("User not found.");

        var name = !string.IsNullOrWhiteSpace(request.Name) ? request.Name : request.DisplayName;
        if (!string.IsNullOrWhiteSpace(name))
            user.DisplayName = name.Trim();

        var avatar = !string.IsNullOrWhiteSpace(request.Avatar) ? request.Avatar : request.AvatarUrl;
        if (avatar != null)
            user.AvatarUrl = avatar.Trim();

        if (request.Bio != null)
            user.Bio = request.Bio.Trim();

        user.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return Result<UserDto>.Success(MapToDto(user));
    }

    public async Task<Result<UserProfileDetailDto>> GetUserProfileDetailAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _db.Users
            .Include(u => u.AuthoredArticles.Where(a => a.Status == ContentPublishStatus.Published))
            .Include(u => u.Podcasts)
            .Include(u => u.AudioTracks.Where(a => a.Visibility == Visibility.Public))
            .Include(u => u.Playlists.Where(p => p.IsPublic))
            .AsNoTracking()
            .FirstOrDefaultAsync((User u) => u.Id == userId, ct);

        if (user == null)
            return Result<UserProfileDetailDto>.Failure("User not found.");

        var articles = user.AuthoredArticles.Select(a => new ArticleDto(
            a.Id, a.Title, a.Slug, a.Summary, a.Content, a.CoverImageUrl, a.AudioVersionUrl, a.Publisher,
            a.AuthorId, user.DisplayName, a.Status, a.IsBreakingNews, a.IsFeatured, a.IsProfessionalNews,
            a.PublishedAtUtc, a.ScheduledPublishAtUtc, a.ViewCount, a.LikeCount, a.CommentCount,
            new(), new(), a.CreatedAtUtc
        )).ToList();

        var podcasts = user.Podcasts.Select(p => new PodcastDto(
            p.Id, p.Title, p.Slug, p.Description, p.CoverImageUrl, p.Language, p.WebsiteUrl, p.AuthorName,
            p.Category, p.SubCategory, p.IsExplicit, p.CreatorId, user.DisplayName, p.SubscriberCount, p.TotalEpisodes, p.CreatedAtUtc
        )).ToList();

        var tracks = user.AudioTracks.Select(t => new AudioTrackDto(
            t.Id, t.Title, t.Slug, t.Description, t.ArtworkUrl, t.CreatorId, user.DisplayName,
            t.AudioFileUrl, t.StreamingUrl, t.DurationSeconds, t.Genre, new(), t.AudioType,
            t.Visibility, t.Status, t.WaveformDataJson, t.PlayCount, t.LikeCount, t.CommentCount, t.CreatedAtUtc
        )).ToList();

        var playlists = user.Playlists.Select(p => new PlaylistDto(
            p.Id, p.UserId, user.DisplayName, p.Title, p.Description, p.CoverImageUrl,
            p.IsPublic, p.IsCollaborative, p.Items.Count, new(), p.CreatedAtUtc
        )).ToList();

        return Result<UserProfileDetailDto>.Success(new UserProfileDetailDto(
            user.Id,
            user.DisplayName,
            user.Username,
            user.Email,
            user.AvatarUrl,
            user.Bio,
            user.Role,
            user.CreatedAtUtc,
            user.UpdatedAtUtc,
            articles,
            podcasts,
            tracks,
            playlists
        ));
    }

    public async Task<Result> VerifyEmailAsync(string token, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.EmailConfirmationToken == token, ct);
        if (user == null)
            return Result.Failure("Invalid verification token.");

        user.EmailConfirmed = true;
        user.EmailConfirmationToken = null;
        user.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> ForgotPasswordAsync(string email, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email.Trim().ToLowerInvariant(), ct);
        if (user == null)
            return Result.Success(); // Silent success to prevent enumeration

        user.PasswordResetToken = Guid.NewGuid().ToString("N");
        user.PasswordResetTokenExpiresAtUtc = DateTime.UtcNow.AddHours(2);
        await _db.SaveChangesAsync(ct);

        await _emailService.SendPasswordResetAsync(user.Email, user.PasswordResetToken, ct);
        return Result.Success();
    }

    public async Task<Result> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u =>
            u.Email == request.Email.Trim().ToLowerInvariant() &&
            u.PasswordResetToken == request.Token &&
            u.PasswordResetTokenExpiresAtUtc > DateTime.UtcNow, ct);

        if (user == null)
            return Result.Failure("Invalid or expired password reset token.");

        user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);
        user.PasswordResetToken = null;
        user.PasswordResetTokenExpiresAtUtc = null;
        user.UpdatedAtUtc = DateTime.UtcNow;

        // Revoke active sessions
        var tokens = await _db.RefreshTokens
            .Where(r => r.UserId == user.Id && !r.IsRevoked)
            .ToListAsync(ct);

        foreach (var t in tokens)
        {
            t.IsRevoked = true;
            t.RevokedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }

    private static UserDto MapToDto(User user) => new(
        user.Id,
        user.Email,
        user.Username,
        user.DisplayName,
        user.AvatarUrl,
        user.Bio,
        user.Role,
        user.Status,
        user.EmailConfirmed,
        user.CreatedAtUtc,
        user.UpdatedAtUtc
    );
}
