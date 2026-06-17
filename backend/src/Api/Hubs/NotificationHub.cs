using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Api.Hubs;

[Authorize]
public class NotificationHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        var role = Context.User?.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "anonymous";
        var connectionId = Context.ConnectionId;
        
        await Groups.AddToGroupAsync(connectionId, role);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await base.OnDisconnectedAsync(exception);
    }

    public async Task AgentHeartbeat(string machineId)
    {
        await Clients.Group("SuperAdmin").SendAsync("AgentHeartbeat", machineId, DateTime.UtcNow);
    }

    public async Task WorkstationStatusChanged(Guid workstationId, string status)
    {
        await Clients.All.SendAsync("WorkstationStatusChanged", workstationId, status);
    }
}
