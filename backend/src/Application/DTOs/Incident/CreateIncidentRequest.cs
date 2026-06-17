using System.ComponentModel.DataAnnotations;

namespace Application.DTOs.Incident;

public class CreateIncidentRequest
{
    [Required]
    public Guid WorkstationId { get; set; }

    public Guid? DeviceId { get; set; }

    [Required]
    [RegularExpression("^(?i)(Low|Medium|High|Critical)$", ErrorMessage = "Severity must be Low, Medium, High, or Critical.")]
    public string Severity { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Type { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string Description { get; set; } = string.Empty;
}
