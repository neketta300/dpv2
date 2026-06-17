using System.Net;
using System.Net.Sockets;

namespace Api.Services;

public class WakeOnLanService
{
    private readonly ILogger<WakeOnLanService> _logger;

    public WakeOnLanService(ILogger<WakeOnLanService> logger)
    {
        _logger = logger;
    }

    public async Task<bool> SendMagicPacketAsync(string macAddress, CancellationToken ct = default)
    {
        try
        {
            var macBytes = ParseMacAddress(macAddress);
            if (macBytes == null)
            {
                _logger.LogWarning("Неверный MAC-адрес: {MacAddress}", macAddress);
                return false;
            }

            // Magic packet: 6 bytes of 0xFF followed by 16 repetitions of MAC address
            var magicPacket = new byte[6 + 16 * 6];
            for (int i = 0; i < 6; i++) magicPacket[i] = 0xFF;
            for (int i = 0; i < 16; i++)
            {
                Buffer.BlockCopy(macBytes, 0, magicPacket, 6 + i * 6, 6);
            }

            using var client = new UdpClient();
            client.EnableBroadcast = true;

            // Send to broadcast address on port 7 and 9
            await client.SendAsync(new ReadOnlyMemory<byte>(magicPacket), new IPEndPoint(IPAddress.Broadcast, 7), ct);
            await client.SendAsync(new ReadOnlyMemory<byte>(magicPacket), new IPEndPoint(IPAddress.Broadcast, 9), ct);

            _logger.LogInformation("Wake-on-LAN пакет отправлен на {MacAddress}", macAddress);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка отправки Wake-on-LAN на {MacAddress}", macAddress);
            return false;
        }
    }

    private static byte[]? ParseMacAddress(string macAddress)
    {
        var clean = macAddress.Replace(":", "-").Replace(".", "-");
        var parts = clean.Split('-');
        if (parts.Length != 6) return null;

        var bytes = new byte[6];
        for (int i = 0; i < 6; i++)
        {
            if (!byte.TryParse(parts[i], System.Globalization.NumberStyles.HexNumber, null, out bytes[i]))
                return null;
        }
        return bytes;
    }
}
