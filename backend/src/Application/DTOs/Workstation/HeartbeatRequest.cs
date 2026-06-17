namespace Application.DTOs.Workstation;

public class HeartbeatRequest
{
    public string MachineId { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
}
