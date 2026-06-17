namespace Domain.Entities;

public class Ovd
{
    public Guid Id { get; set; }
    public Guid RegionId { get; set; }
    public Region Region { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public ICollection<Workstation> Workstations { get; set; } = [];
}
