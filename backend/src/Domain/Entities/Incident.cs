namespace Domain.Entities;

public class Incident
{
    public Guid Id { get; set; }
    public Guid WorkstationId { get; set; }
    public Workstation Workstation { get; set; } = null!;
    public Guid? DeviceId { get; set; }
    public Device? Device { get; set; }
    public string Severity { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }
    public string ResolutionComment { get; set; } = string.Empty;
}
