namespace Domain.Entities;

public class Device
{
    public Guid Id { get; set; }
    public Guid WorkstationId { get; set; }
    public Workstation Workstation { get; set; } = null!;
    public string Type { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string SerialNumber { get; set; } = string.Empty;
    public string VendorId { get; set; } = string.Empty;
    public string ProductId { get; set; } = string.Empty;
    public string Status { get; set; } = "pending";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public bool IsConnected { get; set; } = true;
    public string Notes { get; set; } = string.Empty;
}
