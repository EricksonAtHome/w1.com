using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.DTOs;

public record PlaylistItemDto(
    Guid Id,
    Guid PlaylistId,
    ContentType ContentType,
    Guid ContentId,
    string Title,
    string? Subtitle,
    string? ArtworkUrl,
    int? DurationSeconds,
    int SortOrder,
    DateTime AddedAtUtc
);

public record PlaylistDto(
    Guid Id,
    Guid UserId,
    string OwnerName,
    string Title,
    string? Description,
    string? CoverImageUrl,
    bool IsPublic,
    bool IsCollaborative,
    int ItemCount,
    List<PlaylistItemDto> Items,
    DateTime CreatedAtUtc
);

public record CreatePlaylistRequest(
    string Title,
    string? Description,
    string? CoverImageUrl,
    bool IsPublic,
    bool IsCollaborative
);

public record UpdatePlaylistRequest(
    string Title,
    string? Description = null,
    string? CoverImageUrl = null,
    bool? IsPublic = null
);

public record AddPlaylistItemRequest(
    ContentType ContentType,
    Guid ContentId
);

public record ReorderItemsRequest(
    List<Guid> OrderedItemIds
);

public record CollectionItemDto(
    Guid Id,
    Guid CollectionId,
    ContentType ContentType,
    Guid ContentId,
    string Title,
    string? Subtitle,
    string? ArtworkUrl,
    int SortOrder,
    DateTime AddedAtUtc
);

public record CollectionDto(
    Guid Id,
    Guid UserId,
    string OwnerName,
    string Title,
    string? Description,
    string? CoverImageUrl,
    bool IsPublic,
    int ItemCount,
    List<CollectionItemDto> Items,
    DateTime CreatedAtUtc
);

public record CreateCollectionRequest(
    string Title,
    string? Description,
    string? CoverImageUrl,
    bool IsPublic
);

public record AddCollectionItemRequest(
    ContentType ContentType,
    Guid ContentId
);

public record UpdateCollectionRequest(
    string? Title,
    string? Description,
    string? CoverImageUrl,
    bool? IsPublic
);
