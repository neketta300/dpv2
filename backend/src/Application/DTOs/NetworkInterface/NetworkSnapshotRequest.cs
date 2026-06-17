namespace Application.DTOs.NetworkInterface;

public class NetworkSnapshotRequest
{
    public string MachineId { get; set; } = string.Empty;
    public List<NetworkInterfaceDto> Interfaces { get; set; } = [];
}

public class NetworkInterfaceDto
{
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string MacAddress { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}
