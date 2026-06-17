using System.ComponentModel.DataAnnotations;

namespace Application.DTOs.Workstation;

public class RegisterWorkstationRequest
{
    [Required]
    [MaxLength(100)]
    public string MachineId { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string Hostname { get; set; } = string.Empty;

    [Required]
    [MaxLength(45)]
    public string IpAddress { get; set; } = string.Empty;

    [Required]
    [MaxLength(17)]
    public string MacAddress { get; set; } = string.Empty;

    [Required]
    [MaxLength(50)]
    public string AgentVersion { get; set; } = string.Empty;

    public Guid? RegionId { get; set; }
    public Guid? OvdId { get; set; }

    [MaxLength(100)]
    public string? RdpUsername { get; set; }

    [MaxLength(100)]
    public string? RdpPassword { get; set; }
}
