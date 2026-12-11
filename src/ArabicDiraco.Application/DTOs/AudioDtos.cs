using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.DTOs;

public record AudioTrackDto(
    Guid Id,
    string Title,
    string Slug,
    string? Description,
    string? ArtworkUrl,
    Guid CreatorId,
    string CreatorName,
    string AudioFileUrl,
    string? StreamingUrl,
    int DurationSeconds,
    string? Genre,
    List<string> Tags,
    AudioType AudioType,
    Visibility Visibility,
    ContentPublishStatus Status,
    string? WaveformDataJson,
    long PlayCount,
    long LikeCount,
    long CommentCount,
    DateTime CreatedAtUtc,
    Guid? MediaId = null,
    Guid? ArtworkMediaId = null,
    DateTime? PublishedAt = null
);

public record CreateAudioTrackRequest(
    string Title,
    string? Description = null,
    string? ArtworkUrl = null,
    string AudioFileUrl = "",
    string? StreamingUrl = null,
    Guid? AudioMediaId = null,
    int DurationSeconds = 0,
    string? Genre = null,
    List<string>? Tags = null,
    AudioType AudioType = AudioType.Music,
    Visibility Visibility = Visibility.Public,
    string? WaveformDataJson = null,
    Guid? MediaId = null,
    Guid? ArtworkMediaId = null,
    ContentPublishStatus Status = ContentPublishStatus.Published
);

public record UpdateAudioTrackRequest(
    string Title,
    string? Description = null,
    string? ArtworkUrl = null,
    string? Genre = null,
    List<string>? Tags = null,
    AudioType AudioType = AudioType.Music,
    Visibility Visibility = Visibility.Public,
    Guid? MediaId = null,
    Guid? ArtworkMediaId = null,
    ContentPublishStatus? Status = null
);
