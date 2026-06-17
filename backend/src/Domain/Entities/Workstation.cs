namespace Domain.Entities;

public class Workstation
{
    public Guid Id { get; set; }
    public string Hostname { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public string MachineId { get; set; } = string.Empty;
    public string MacAddress { get; set; } = string.Empty;
    public Guid? RegionId { get; set; }
    public Region? Region { get; set; }
    public Guid? OvdId { get; set; }
    public Ovd? Ovd { get; set; }
    public string Status { get; set; } = "offline";
    public DateTime? LastSeen { get; set; }
    public string AgentVersion { get; set; } = string.Empty;
    public string RdpUsername { get; set; } = string.Empty;
    public string RdpPassword { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<Device> Devices { get; set; } = [];
    public ICollection<Incident> Incidents { get; set; } = [];
    public ICollection<Process> Processes { get; set; } = [];
}
