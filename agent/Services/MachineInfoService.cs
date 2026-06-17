using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;

namespace Agent.Services;

public class MachineInfoService
{
    public string MachineId { get; }
    public string Hostname { get; }
    public string IpAddress { get; }
    public string MacAddress { get; }

    public MachineInfoService()
    {
        Hostname = Dns.GetHostName();
        MacAddress = GetPrimaryMacAddress();
        IpAddress = GetPrimaryIpAddress();
        MachineId = LoadOrCreateMachineId();
    }

    private static string GetPrimaryMacAddress()
    {
        var nic = NetworkInterface.GetAllNetworkInterfaces()
            .FirstOrDefault(n => n.OperationalStatus == OperationalStatus.Up
                && n.NetworkInterfaceType != NetworkInterfaceType.Loopback
                && n.GetPhysicalAddress().ToString().Length > 0);

        return nic?.GetPhysicalAddress().ToString() ?? "UNKNOWN";
    }

    private static string GetPrimaryIpAddress()
    {
        try
        {
            var host = Dns.GetHostEntry(Dns.GetHostName());
            var ip = host.AddressList
                .FirstOrDefault(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork);
            return ip?.ToString() ?? "127.0.0.1";
        }
        catch
        {
            return "127.0.0.1";
        }
    }

    private string LoadOrCreateMachineId()
    {
        try
        {
            var dir = AppContext.BaseDirectory;
            var idPath = Path.Combine(dir, "machine.id");

            if (File.Exists(idPath))
            {
                var id = File.ReadAllText(idPath).Trim();
                if (!string.IsNullOrEmpty(id))
                    return id;
            }

            var newId = GenerateMachineId();
            File.WriteAllText(idPath, newId);
            return newId;
        }
        catch
        {
            return GenerateMachineId();
        }
    }

    private string GenerateMachineId()
    {
        var raw = $"{Hostname}-{MacAddress}";
        var bytes = Encoding.UTF8.GetBytes(raw);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash)[..32].ToLowerInvariant();
    }
}
