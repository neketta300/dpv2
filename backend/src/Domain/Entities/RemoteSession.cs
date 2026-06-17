namespace Domain.Entities;

public class RemoteSession
{
    public Guid Id { get; set; }
    public Guid AdminId { get; set; }
    public User Admin { get; set; } = null!;
    public Guid WorkstationId { get; set; }
    public Workstation Workstation { get; set; } = null!;
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? EndedAt { get; set; }
    public string Status { get; set; } = "active";
}
