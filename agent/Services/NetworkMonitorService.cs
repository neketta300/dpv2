using System.Net;
using System.Net.NetworkInformation;

namespace Agent.Services;

public class NetworkInterfaceInfo
{
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string MacAddress { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}

public class NetworkMonitorService
{
    private readonly ILogger<NetworkMonitorService> _logger;

    public NetworkMonitorService(ILogger<NetworkMonitorService> logger)
    {
        _logger = logger;
    }

    public List<NetworkInterfaceInfo> GetInterfaces()
    {
        var result = new List<NetworkInterfaceInfo>();
        var adapters = NetworkInterface.GetAllNetworkInterfaces();

        foreach (var adapter in adapters)
        {
            try
            {
                // Skip loopback
                if (adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;

                // Skip disconnected adapters
                if (adapter.OperationalStatus != OperationalStatus.Up)
                    continue;

                var name = adapter.Name;
                var desc = adapter.Description;

                // Skip virtual / tunnel / hyper-v / vmware adapters
                var excludedKeywords = new[] { "Virtual", "VMware", "Hyper-V", "Teredo", "Tunnel", "Pseudo", "TAP", "VPN" };
                bool isVirtual = false;
                foreach (var kw in excludedKeywords)
                {
                    if (name.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                        desc.Contains(kw, StringComparison.OrdinalIgnoreCase))
                    {
                        isVirtual = true;
                        break;
                    }
                }
                if (isVirtual)
                    continue;

                var ips = adapter.GetIPProperties().UnicastAddresses
                    .Where(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    .Select(a => a.Address.ToString())
                    .ToList();

                // Skip if no IPv4 address
                if (ips.Count == 0)
                    continue;

                var mac = adapter.GetPhysicalAddress().ToString();
                // Skip if MAC is empty or all zeros
                if (string.IsNullOrEmpty(mac) || mac.Replace(":", "").Replace("-", "").Trim('0').Length == 0)
                    continue;

                var info = new NetworkInterfaceInfo
                {
                    Name = adapter.Name,
                    Type = adapter.NetworkInterfaceType.ToString(),
                    MacAddress = mac,
                    IpAddress = string.Join(", ", ips),
                    Status = adapter.OperationalStatus.ToString(),
                };

                result.Add(info);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось прочитать сетевой интерфейс {Name}", adapter.Name);
            }
        }

        return result;
    }
}
