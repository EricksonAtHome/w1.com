using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Services;

public class PlaylistAndCollectionService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _auditService;

    public PlaylistAndCollectionService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IAuditService auditService)
    {
        _db = db;
        _currentUser = currentUser;
        _auditService = auditService;
    }

    #region Playlists
    public async Task<List<PlaylistDto>> GetUserPlaylistsAsync(Guid? targetUserId = null, CancellationToken ct = default)
    {
        var currentId = _currentUser.UserId;
        var query = _db.Playlists
            .Include(p => p.User)
            .Include(p => p.Items)
            .AsNoTracking();

        if (targetUserId.HasValue)
        {
            if (currentId.HasValue && currentId.Value == targetUserId.Value)
                query = query.Where(p => p.UserId == targetUserId.Value);
            else
                query = query.Where(p => p.UserId == targetUserId.Value && p.IsPublic);
        }
        else if (currentId.HasValue)
        {
            query = query.Where(p => p.UserId == currentId.Value || p.IsPublic);
        }
        else
        {
            query = query.Where(p => p.IsPublic);
        }

        var playlists = await query.OrderByDescending(p => p.CreatedAtUtc).ToListAsync(ct);
        var result = new List<PlaylistDto>();
        foreach (var p in playlists)
        {
            var itemDtos = await MapPlaylistItemsAsync(p.Items, ct);
            result.Add(new PlaylistDto(
                p.Id, p.UserId, p.User?.DisplayName ?? "User", p.Title, p.Description, p.CoverImageUrl, p.IsPublic, p.IsCollaborative, p.Items.Count, itemDtos, p.CreatedAtUtc
            ));
        }

        return result;
    }

    public async Task<Result<PlaylistDto>> GetPlaylistByIdAsync(Guid playlistId, CancellationToken ct = default)
    {
        var p = await _db.Playlists
            .Include(p => p.User)
            .Include(p => p.Items)
            .FirstOrDefaultAsync(p => p.Id == playlistId, ct);

        if (p == null)
            return Result<PlaylistDto>.Failure("Playlist not found.");

        bool isOwner = _currentUser.UserId.HasValue && _currentUser.UserId.Value == p.UserId;
        if (!p.IsPublic && !isOwner)
            return Result<PlaylistDto>.Failure("This playlist is private.");

        var itemDtos = await MapPlaylistItemsAsync(p.Items, ct);
        return Result<PlaylistDto>.Success(new PlaylistDto(
            p.Id, p.UserId, p.User?.DisplayName ?? "User", p.Title, p.Description, p.CoverImageUrl, p.IsPublic, p.IsCollaborative, p.Items.Count, itemDtos, p.CreatedAtUtc
        ));
    }

    public async Task<Result<PlaylistDto>> CreatePlaylistAsync(CreatePlaylistRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<PlaylistDto>.Failure("User must be authenticated.");

        var playlist = new Playlist
        {
            UserId = _currentUser.UserId.Value,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            CoverImageUrl = request.CoverImageUrl,
            IsPublic = request.IsPublic,
            IsCollaborative = request.IsCollaborative
        };

        _db.Playlists.Add(playlist);
        await _db.SaveChangesAsync(ct);

        await _auditService.LogAsync("PlaylistCreated", nameof(Playlist), playlist.Id.ToString(), new { playlist.Title }, ct);
        return await GetPlaylistByIdAsync(playlist.Id, ct);
    }

    public async Task<Result<PlaylistDto>> UpdatePlaylistAsync(Guid playlistId, UpdatePlaylistRequest request, CancellationToken ct = default)
    {
        var playlist = await _db.Playlists.FindAsync([playlistId], ct);
        if (playlist == null)
            return Result<PlaylistDto>.Failure("Playlist not found.");

        bool isOwner = _currentUser.UserId.HasValue && _currentUser.UserId.Value == playlist.UserId;
        bool isAdmin = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);

        if (!isOwner && !isAdmin)
            return Result<PlaylistDto>.Failure("Unauthorized to modify this playlist.");

        playlist.Title = request.Title.Trim();
        if (request.Description != null) playlist.Description = request.Description.Trim();
        if (request.CoverImageUrl != null) playlist.CoverImageUrl = request.CoverImageUrl;
        if (request.IsPublic.HasValue) playlist.IsPublic = request.IsPublic.Value;
        playlist.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("PlaylistUpdated", nameof(Playlist), playlist.Id.ToString(), new { playlist.Title }, ct);
        return await GetPlaylistByIdAsync(playlist.Id, ct);
    }

    public async Task<Result> DeletePlaylistAsync(Guid playlistId, CancellationToken ct = default)
    {
        var playlist = await _db.Playlists.FindAsync([playlistId], ct);
        if (playlist == null)
            return Result.Failure("Playlist not found.");

        bool isOwner = _currentUser.UserId.HasValue && _currentUser.UserId.Value == playlist.UserId;
        bool isAdmin = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);

        if (!isOwner && !isAdmin)
            return Result.Failure("Unauthorized to delete this playlist.");

        playlist.IsDeleted = true;
        playlist.DeletedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("PlaylistDeleted", nameof(Playlist), playlist.Id.ToString(), null, ct);
        return Result.Success();
    }

    public async Task<Result> AddPlaylistItemAsync(Guid playlistId, AddPlaylistItemRequest request, CancellationToken ct = default)
    {
        var playlist = await _db.Playlists.Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == playlistId, ct);
        if (playlist == null)
            return Result.Failure("Playlist not found.");

        bool isOwner = _currentUser.UserId.HasValue && _currentUser.UserId.Value == playlist.UserId;
        if (!isOwner && !playlist.IsCollaborative)
            return Result.Failure("Unauthorized to modify this playlist.");

        var maxOrder = playlist.Items.Any() ? playlist.Items.Max(i => i.SortOrder) : 0;
        var item = new PlaylistItem
        {
            PlaylistId = playlistId,
            ContentType = request.ContentType,
            ContentId = request.ContentId,
            SortOrder = maxOrder + 1
        };

        _db.PlaylistItems.Add(item);
        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> RemovePlaylistItemAsync(Guid playlistId, Guid itemId, CancellationToken ct = default)
    {
        var playlist = await _db.Playlists.FindAsync([playlistId], ct);
        if (playlist == null)
            return Result.Failure("Playlist not found.");

        bool isOwner = _currentUser.UserId.HasValue && _currentUser.UserId.Value == playlist.UserId;
        if (!isOwner && !playlist.IsCollaborative)
            return Result.Failure("Unauthorized to modify this playlist.");

        var item = await _db.PlaylistItems.FirstOrDefaultAsync(i => i.Id == itemId && i.PlaylistId == playlistId, ct);
        if (item == null)
            return Result.Failure("Item not found in playlist.");

        _db.PlaylistItems.Remove(item);
        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> ReorderPlaylistItemsAsync(Guid playlistId, ReorderItemsRequest request, CancellationToken ct = default)
    {
        var playlist = await _db.Playlists.Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == playlistId, ct);
        if (playlist == null)
            return Result.Failure("Playlist not found.");

        bool isOwner = _currentUser.UserId.HasValue && _currentUser.UserId.Value == playlist.UserId;
        if (!isOwner && !playlist.IsCollaborative)
            return Result.Failure("Unauthorized to reorder items in this playlist.");

        for (int i = 0; i < request.OrderedItemIds.Count; i++)
        {
            var id = request.OrderedItemIds[i];
            var item = playlist.Items.FirstOrDefault(x => x.Id == id);
            if (item != null)
            {
                item.SortOrder = i;
            }
        }

        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }
    #endregion

    #region Collections
    public async Task<List<CollectionDto>> GetUserCollectionsAsync(Guid? targetUserId = null, CancellationToken ct = default)
    {
        var currentId = _currentUser.UserId;
        var query = _db.Collections
            .Include(c => c.User)
            .Include(c => c.Items)
            .AsNoTracking();

        if (targetUserId.HasValue)
        {
            if (currentId.HasValue && currentId.Value == targetUserId.Value)
                query = query.Where(c => c.UserId == targetUserId.Value);
            else
                query = query.Where(c => c.UserId == targetUserId.Value && c.IsPublic);
        }
        else if (currentId.HasValue)
        {
            query = query.Where(c => c.UserId == currentId.Value || c.IsPublic);
        }
        else
        {
            query = query.Where(c => c.IsPublic);
        }

        var collections = await query.OrderByDescending(c => c.CreatedAtUtc).ToListAsync(ct);
        var result = new List<CollectionDto>();
        foreach (var c in collections)
        {
            var itemDtos = await MapCollectionItemsAsync(c.Items, ct);
            result.Add(new CollectionDto(
                c.Id, c.UserId, c.User?.DisplayName ?? "User", c.Title, c.Description, c.CoverImageUrl, c.IsPublic, c.Items.Count, itemDtos, c.CreatedAtUtc
            ));
        }

        return result;
    }

    public async Task<Result<CollectionDto>> GetCollectionByIdAsync(Guid collectionId, CancellationToken ct = default)
    {
        var c = await _db.Collections
            .Include(c => c.User)
            .Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.Id == collectionId, ct);

        if (c == null)
            return Result<CollectionDto>.Failure("Collection not found.");

        bool isOwner = _currentUser.UserId.HasValue && _currentUser.UserId.Value == c.UserId;
        if (!c.IsPublic && !isOwner)
            return Result<CollectionDto>.Failure("This collection is private.");

        var itemDtos = await MapCollectionItemsAsync(c.Items, ct);
        return Result<CollectionDto>.Success(new CollectionDto(
            c.Id, c.UserId, c.User?.DisplayName ?? "User", c.Title, c.Description, c.CoverImageUrl, c.IsPublic, c.Items.Count, itemDtos, c.CreatedAtUtc
        ));
    }

    public async Task<Result<CollectionDto>> CreateCollectionAsync(CreateCollectionRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<CollectionDto>.Failure("User must be authenticated.");

        var collection = new Collection
        {
            UserId = _currentUser.UserId.Value,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            CoverImageUrl = request.CoverImageUrl,
            IsPublic = request.IsPublic
        };

        _db.Collections.Add(collection);
        await _db.SaveChangesAsync(ct);

        await _auditService.LogAsync("CollectionCreated", nameof(Collection), collection.Id.ToString(), new { collection.Title }, ct);
        return await GetCollectionByIdAsync(collection.Id, ct);
    }

    public async Task<Result<CollectionDto>> UpdateCollectionAsync(Guid collectionId, UpdateCollectionRequest request, CancellationToken ct = default)
    {
        var collection = await _db.Collections.FindAsync([collectionId], ct);
        if (collection == null)
            return Result<CollectionDto>.Failure("Collection not found.");

        bool isOwner = _currentUser.UserId.HasValue && _currentUser.UserId.Value == collection.UserId;
        bool isStaff = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);
        if (!isOwner && !isStaff)
            return Result<CollectionDto>.Failure("Unauthorized to modify this collection.");

        if (!string.IsNullOrWhiteSpace(request.Title)) collection.Title = request.Title.Trim();
        if (request.Description != null) collection.Description = request.Description.Trim();
        if (request.CoverImageUrl != null) collection.CoverImageUrl = request.CoverImageUrl.Trim();
        if (request.IsPublic.HasValue) collection.IsPublic = request.IsPublic.Value;

        await _db.SaveChangesAsync(ct);
        return await GetCollectionByIdAsync(collectionId, ct);
    }

    public async Task<Result> DeleteCollectionAsync(Guid collectionId, CancellationToken ct = default)
    {
        var collection = await _db.Collections.FindAsync([collectionId], ct);
        if (collection == null)
            return Result.Failure("Collection not found.");

        bool isOwner = _currentUser.UserId.HasValue && _currentUser.UserId.Value == collection.UserId;
        bool isStaff = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);
        if (!isOwner && !isStaff)
            return Result.Failure("Unauthorized to delete this collection.");

        _db.Collections.Remove(collection);
        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("CollectionDeleted", nameof(Collection), collectionId.ToString(), null, ct);
        return Result.Success();
    }

    public async Task<Result> AddCollectionItemAsync(Guid collectionId, AddCollectionItemRequest request, CancellationToken ct = default)
    {
        var collection = await _db.Collections.Include(c => c.Items).FirstOrDefaultAsync(c => c.Id == collectionId, ct);
        if (collection == null)
            return Result.Failure("Collection not found.");

        bool isOwner = _currentUser.UserId.HasValue && _currentUser.UserId.Value == collection.UserId;
        if (!isOwner)
            return Result.Failure("Unauthorized to modify this collection.");

        var maxOrder = collection.Items.Any() ? collection.Items.Max(i => i.SortOrder) : 0;
        var item = new CollectionItem
        {
            CollectionId = collectionId,
            ContentType = request.ContentType,
            ContentId = request.ContentId,
            SortOrder = maxOrder + 1
        };

        _db.CollectionItems.Add(item);
        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> RemoveCollectionItemAsync(Guid collectionId, Guid itemId, CancellationToken ct = default)
    {
        var collection = await _db.Collections.FindAsync([collectionId], ct);
        if (collection == null)
            return Result.Failure("Collection not found.");

        bool isOwner = _currentUser.UserId.HasValue && _currentUser.UserId.Value == collection.UserId;
        if (!isOwner)
            return Result.Failure("Unauthorized to modify this collection.");

        var item = await _db.CollectionItems.FirstOrDefaultAsync(i => i.Id == itemId && i.CollectionId == collectionId, ct);
        if (item == null)
            return Result.Failure("Item not found in collection.");

        _db.CollectionItems.Remove(item);
        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }
    #endregion

    private async Task<List<PlaylistItemDto>> MapPlaylistItemsAsync(IEnumerable<PlaylistItem> items, CancellationToken ct)
    {
        var result = new List<PlaylistItemDto>();
        foreach (var item in items.OrderBy(i => i.SortOrder))
        {
            string title = "Item";
            string? subtitle = null;
            string? artwork = null;
            int? duration = null;

            if (item.ContentType == ContentType.PodcastEpisode)
            {
                var ep = await _db.PodcastEpisodes.Include(e => e.Podcast).FirstOrDefaultAsync(e => e.Id == item.ContentId, ct);
                if (ep != null)
                {
                    title = ep.Title;
                    subtitle = ep.Podcast?.Title;
                    artwork = ep.Podcast?.CoverImageUrl;
                    duration = ep.DurationSeconds;
                }
            }
            else if (item.ContentType == ContentType.AudioTrack)
            {
                var track = await _db.AudioTracks.Include(t => t.Creator).FirstOrDefaultAsync(t => t.Id == item.ContentId, ct);
                if (track != null)
                {
                    title = track.Title;
                    subtitle = track.Creator?.DisplayName;
                    artwork = track.ArtworkUrl;
                    duration = track.DurationSeconds;
                }
            }
            else if (item.ContentType == ContentType.RadioStation)
            {
                var st = await _db.RadioStations.FindAsync([item.ContentId], ct);
                if (st != null)
                {
                    title = st.Name;
                    subtitle = st.Genre;
                    artwork = st.ArtworkUrl;
                }
            }

            result.Add(new PlaylistItemDto(item.Id, item.PlaylistId, item.ContentType, item.ContentId, title, subtitle, artwork, duration, item.SortOrder, item.CreatedAtUtc));
        }

        return result;
    }

    private async Task<List<CollectionItemDto>> MapCollectionItemsAsync(IEnumerable<CollectionItem> items, CancellationToken ct)
    {
        var result = new List<CollectionItemDto>();
        foreach (var item in items.OrderBy(i => i.SortOrder))
        {
            string title = "Item";
            string? subtitle = null;
            string? artwork = null;

            if (item.ContentType == ContentType.NewsArticle)
            {
                var a = await _db.Articles.FindAsync([item.ContentId], ct);
                if (a != null) { title = a.Title; subtitle = a.Publisher; artwork = a.CoverImageUrl; }
            }
            else if (item.ContentType == ContentType.Podcast)
            {
                var p = await _db.Podcasts.FindAsync([item.ContentId], ct);
                if (p != null) { title = p.Title; subtitle = p.Category; artwork = p.CoverImageUrl; }
            }
            else if (item.ContentType == ContentType.Book)
            {
                var b = await _db.Books.FindAsync([item.ContentId], ct);
                if (b != null) { title = b.Title; subtitle = b.AuthorNames; artwork = b.CoverImageUrl; }
            }
            else if (item.ContentType == ContentType.AudioTrack)
            {
                var t = await _db.AudioTracks.FindAsync([item.ContentId], ct);
                if (t != null) { title = t.Title; subtitle = t.Genre; artwork = t.ArtworkUrl; }
            }

            result.Add(new CollectionItemDto(item.Id, item.CollectionId, item.ContentType, item.ContentId, title, subtitle, artwork, item.SortOrder, item.CreatedAtUtc));
        }

        return result;
    }
}
