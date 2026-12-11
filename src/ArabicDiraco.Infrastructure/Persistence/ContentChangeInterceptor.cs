using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Infrastructure.Persistence;

/// <summary>
/// After CMS content is saved, notify the public site so pages update live.
/// Site-user tables live in Turso — this only watches the admin/Neon database.
/// </summary>
public sealed class ContentChangeInterceptor : SaveChangesInterceptor
{
    private static readonly HashSet<Type> ContentTypes =
    [
        typeof(Article),
        typeof(Podcast),
        typeof(PodcastEpisode),
        typeof(AudioTrack),
        typeof(RadioStation),
        typeof(Book),
        typeof(BookChapter),
        typeof(FeaturedContent),
        typeof(Category)
    ];

    private static readonly AsyncLocal<List<ContentRealtimeEvent>?> Pending = new();

    private readonly IContentRealtimePublisher _publisher;

    public ContentChangeInterceptor(IContentRealtimePublisher publisher)
    {
        _publisher = publisher;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Capture(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Publish(eventData.Context).GetAwaiter().GetResult();
        return base.SavedChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        await Publish(eventData.Context, cancellationToken);
        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    private static void Capture(DbContext? context)
    {
        if (context is null)
            return;

        var changes = context.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Where(e => ContentTypes.Contains(e.Metadata.ClrType))
            .Select(e =>
            {
                var id = e.Entity is BaseEntity be ? be.Id.ToString() : "unknown";
                var action = e.State switch
                {
                    EntityState.Added => "created",
                    EntityState.Deleted => "deleted",
                    _ => "updated"
                };
                var slug = e.Properties.FirstOrDefault(p => p.Metadata.Name == "Slug")?.CurrentValue?.ToString();
                var title = e.Properties.FirstOrDefault(p => p.Metadata.Name == "Title")?.CurrentValue?.ToString();
                return new ContentRealtimeEvent(e.Metadata.ClrType.Name, id, action, slug, title);
            })
            .ToList();

        if (changes.Count == 0)
            return;

        Pending.Value = changes;
    }

    private async Task Publish(DbContext? context, CancellationToken ct = default)
    {
        var changes = Pending.Value;
        Pending.Value = null;
        if (changes is null || changes.Count == 0)
            return;

        foreach (var change in changes.DistinctBy(c => $"{c.ContentType}:{c.Id}:{c.Action}"))
        {
            await _publisher.PublishAsync(change, ct);
        }
    }
}
