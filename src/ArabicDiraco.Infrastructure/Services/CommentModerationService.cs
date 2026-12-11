using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Infrastructure.Services;

public class CommentModerationService : ICommentModerationService
{
    private readonly IApplicationDbContext _db;

    private static readonly HashSet<string> BlockedWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "spam", "buy-crypto-now", "free-tokens", "scam", "phishing", "hate-speech-test", "offensive_slur"
    };

    public CommentModerationService(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<(bool IsApproved, CommentStatus Status, string? Reason)> ValidateCommentAsync(
        string content,
        Guid userId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return (false, CommentStatus.Removed, "Comment cannot be empty.");
        }

        var trimmed = content.Trim();
        if (trimmed.Length < 1)
        {
            return (false, CommentStatus.Removed, "Comment is too short.");
        }

        if (trimmed.Length > 2000)
        {
            return (false, CommentStatus.Removed, "Comment exceeds maximum length of 2000 characters.");
        }

        // Check for blocked words / prohibited vocabulary
        foreach (var word in BlockedWords)
        {
            if (trimmed.Contains(word, StringComparison.OrdinalIgnoreCase))
            {
                return (false, CommentStatus.Hidden, $"Comment contains prohibited or abusive content: '{word}'.");
            }
        }

        // Rate limiting / rapid comment spam prevention: max 5 comments in 60 seconds
        var oneMinuteAgo = DateTime.UtcNow.AddMinutes(-1);
        var recentCount = await _db.Comments
            .CountAsync(c => c.UserId == userId && c.CreatedAtUtc >= oneMinuteAgo, ct);

        if (recentCount >= 5)
        {
            return (false, CommentStatus.Pending, "Rate limit exceeded. Too many comments in a short period. Flagged for review.");
        }

        // Check for repetitive characters spam (e.g., 20+ identical characters in a row)
        if (System.Text.RegularExpressions.Regex.IsMatch(trimmed, @"(.)\1{19,}"))
        {
            return (false, CommentStatus.Pending, "Repetitive pattern detected. Flagged for review.");
        }

        return (true, CommentStatus.Visible, null);
    }
}
