namespace ArabicDiraco.Application.Interfaces;

public record ContentRealtimeEvent(
    string ContentType,
    string Id,
    string Action,
    string? Slug = null,
    string? Title = null
);

public interface IContentRealtimePublisher
{
    Task PublishAsync(ContentRealtimeEvent change, CancellationToken cancellationToken = default);
}
