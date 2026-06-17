using Microsoft.AspNetCore.SignalR;

namespace Api.Hubs;

public class AgentHub : Hub
{
    public async Task JoinGroup(string machineId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, machineId);
    }

    public async Task LeaveGroup(string machineId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, machineId);
    }

    public async Task ShutdownAgent(string machineId)
    {
        await Clients.Group(machineId).SendAsync("Shutdown");
    }

    public async Task AgentHeartbeat(string machineId)
    {
        await Clients.Group("SuperAdmin").SendAsync("AgentHeartbeat", machineId, DateTime.UtcNow);
    }
}
