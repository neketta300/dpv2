namespace Domain.Entities;

public class Process
{
    public Guid Id { get; set; }
    public Guid WorkstationId { get; set; }
    public Workstation Workstation { get; set; } = null!;
    public int Pid { get; set; }
    public int? ParentPid { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string User { get; set; } = string.Empty;
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? EndedAt { get; set; }
}
