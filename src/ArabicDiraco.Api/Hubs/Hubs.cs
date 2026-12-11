using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ArabicDiraco.Api.Hubs;

public class RadioHub : Hub
{
    public async Task JoinStationGroup(string stationId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"station_{stationId}");
    }

    public async Task LeaveStationGroup(string stationId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"station_{stationId}");
    }
}

[Authorize]
public class NotificationHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        var userId = Context.UserIdentifier;
        if (!string.IsNullOrEmpty(userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"user_{userId}");
        }
        await base.OnConnectedAsync();
    }
}

public class MediaProcessingHub : Hub
{
    public async Task TrackUpload(string uploadId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"upload_{uploadId}");
    }
}

[AllowAnonymous]
public class ContentHub : Hub
{
}
