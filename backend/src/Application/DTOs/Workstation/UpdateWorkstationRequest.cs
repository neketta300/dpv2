using System.ComponentModel.DataAnnotations;

namespace Application.DTOs.Workstation;

public class UpdateWorkstationRequest
{
    [MaxLength(200)]
    public string? Hostname { get; set; }

    [MaxLength(45)]
    public string? IpAddress { get; set; }

    [MaxLength(17)]
    public string? MacAddress { get; set; }

    public Guid? RegionId { get; set; }
    public Guid? OvdId { get; set; }
}
