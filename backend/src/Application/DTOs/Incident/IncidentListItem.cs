namespace Application.DTOs.Incident;

public class IncidentListItem
{
    public Guid Id { get; set; }
    public Guid WorkstationId { get; set; }
    public string WorkstationName { get; set; } = string.Empty;
    public Guid? DeviceId { get; set; }
    public string? DeviceName { get; set; }
    public string Severity { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public string ResolutionComment { get; set; } = string.Empty;
}
