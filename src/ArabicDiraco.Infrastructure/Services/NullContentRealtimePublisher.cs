using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Infrastructure.Services;

public sealed class NullContentRealtimePublisher : IContentRealtimePublisher
{
    public Task PublishAsync(ContentRealtimeEvent change, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
