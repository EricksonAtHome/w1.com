using Microsoft.AspNetCore.SignalR;
using ArabicDiraco.Api.Hubs;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Api.Realtime;

public sealed class SignalRContentRealtimePublisher : IContentRealtimePublisher
{
    private readonly IHubContext<ContentHub> _hub;

    public SignalRContentRealtimePublisher(IHubContext<ContentHub> hub)
    {
        _hub = hub;
    }

    public Task PublishAsync(ContentRealtimeEvent change, CancellationToken cancellationToken = default)
    {
        return _hub.Clients.All.SendAsync("ContentChanged", change, cancellationToken);
    }
}
