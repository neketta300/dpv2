using System.Management;
using System.Text.RegularExpressions;

namespace Agent.Services;

public class UsbDeviceInfo
{
    public string DeviceId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string VendorId { get; set; } = string.Empty;
    public string ProductId { get; set; } = string.Empty;
    public string SerialNumber { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public string VidPidKey { get; set; } = string.Empty;
}

public class UsbMonitorService : IDisposable
{
    private readonly ILogger<UsbMonitorService> _logger;
    private ManagementEventWatcher? _insertWatcher;
    private ManagementEventWatcher? _removeWatcher;
    private readonly Dictionary<string, DateTime> _recentReports = new();

    public event EventHandler<UsbDeviceInfo>? DeviceInserted;
    public event EventHandler<UsbDeviceInfo>? DeviceRemoved;

    public UsbMonitorService(ILogger<UsbMonitorService> logger)
    {
        _logger = logger;
    }

    public void Start()
    {
        try
        {
            var insertQuery = new WqlEventQuery(
                "SELECT * FROM __InstanceCreationEvent WITHIN 2 WHERE TargetInstance ISA 'Win32_PnPEntity'");
            _insertWatcher = new ManagementEventWatcher(insertQuery);
            _insertWatcher.EventArrived += OnDeviceInserted;
            _insertWatcher.Start();

            var removeQuery = new WqlEventQuery(
                "SELECT * FROM __InstanceDeletionEvent WITHIN 2 WHERE TargetInstance ISA 'Win32_PnPEntity'");
            _removeWatcher = new ManagementEventWatcher(removeQuery);
            _removeWatcher.EventArrived += OnDeviceRemoved;
            _removeWatcher.Start();

            _logger.LogInformation("Мониторинг USB запущен");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось запустить мониторинг USB");
        }
    }

    public List<UsbDeviceInfo> GetConnectedDevices()
    {
        var devices = new List<UsbDeviceInfo>();
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_PnPEntity");
            foreach (ManagementBaseObject device in searcher.Get())
            {
                var pnpDeviceId = device["PNPDeviceID"]?.ToString() ?? "";
                if (!IsUsbDevice(pnpDeviceId, device))
                    continue;

                devices.Add(ExtractDeviceInfo(device));
            }

            // Deduplicate by VID+PID (one physical device may have multiple interfaces)
            var deduplicated = DeduplicateByVidPid(devices);
            _logger.LogInformation("Найдено подключённых USB-устройств: {Count} (после дедупликации: {Dedup})", devices.Count, deduplicated.Count);
            return deduplicated;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка сканирования подключённых USB-устройств");
        }
        return devices;
    }

    public void Stop()
    {
        _insertWatcher?.Stop();
        _removeWatcher?.Stop();
        _logger.LogInformation("Мониторинг USB остановлен");
    }

    private void OnDeviceInserted(object sender, EventArrivedEventArgs e)
    {
        try
        {
            var targetInstance = (ManagementBaseObject)e.NewEvent["TargetInstance"];
            var pnpDeviceId = targetInstance["PNPDeviceID"]?.ToString() ?? "";

            if (!IsUsbDevice(pnpDeviceId, targetInstance))
                return;

            var info = ExtractDeviceInfo(targetInstance);

            // Deduplicate composite device interfaces: skip if same VID+PID was reported recently
            lock (_recentReports)
            {
                var now = DateTime.UtcNow;
                if (_recentReports.TryGetValue(info.VidPidKey, out var lastReport))
                {
                    if ((now - lastReport).TotalSeconds < 3)
                        return;
                }
                _recentReports[info.VidPidKey] = now;

                // Cleanup entries older than 10 seconds
                var staleKeys = _recentReports
                    .Where(kvp => (now - kvp.Value).TotalSeconds > 10)
                    .Select(kvp => kvp.Key)
                    .ToList();
                foreach (var key in staleKeys)
                    _recentReports.Remove(key);
            }

            _logger.LogInformation("USB-устройство подключено: {Name} (VID:{VID} PID:{PID})", info.Name, info.VendorId, info.ProductId);
            DeviceInserted?.Invoke(this, info);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка обработки подключения USB");
        }
    }

    private void OnDeviceRemoved(object sender, EventArrivedEventArgs e)
    {
        try
        {
            var targetInstance = (ManagementBaseObject)e.NewEvent["TargetInstance"];
            var pnpDeviceId = targetInstance["PNPDeviceID"]?.ToString() ?? "";

            if (!IsUsbDevice(pnpDeviceId, targetInstance))
                return;

            var info = ExtractDeviceInfo(targetInstance);
            _logger.LogInformation("USB-устройство отключено: {Name}", info.Name);
            DeviceRemoved?.Invoke(this, info);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка обработки отключения USB");
        }
    }

    private static bool IsUsbDevice(string pnpDeviceId, ManagementBaseObject device)
    {
        if (string.IsNullOrEmpty(pnpDeviceId))
            return false;

        if (!pnpDeviceId.StartsWith("USB", StringComparison.OrdinalIgnoreCase))
            return false;

        // Exclude USB root hubs and controllers by PNPDeviceID prefix
        if (pnpDeviceId.StartsWith("USB\\ROOT_HUB", StringComparison.OrdinalIgnoreCase))
            return false;

        // Exclude USB storage disk devices (USBSTOR) — the parent USB Mass Storage Device
        // with VID+PID is tracked separately. USBSTOR instances do not have VID+PID.
        if (pnpDeviceId.StartsWith("USBSTOR\\", StringComparison.OrdinalIgnoreCase))
            return false;

        var name = device["Name"]?.ToString() ?? "";

        // Exclude hubs and host controllers by name
        var excludedNames = new[]
        {
            "hub", "controller", "host controller", "xhci", "ehci", "uhci",
            "generic usb hub", "usb root hub", "usb host controller",
            "usb-концентратор", "контроллер", "хост-контроллер"
        };

        foreach (var ex in excludedNames)
        {
            if (name.Contains(ex, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        // Exclude internal Intel USB controllers and hubs
        if (pnpDeviceId.Contains("VID_8086", StringComparison.OrdinalIgnoreCase))
            return false;

        // Exclude internal Bluetooth adapters (usually Intel, Realtek, Broadcom integrated)
        if (name.Contains("bluetooth", StringComparison.OrdinalIgnoreCase) &&
            (pnpDeviceId.Contains("VID_8087", StringComparison.OrdinalIgnoreCase) ||
             pnpDeviceId.Contains("VID_0A12", StringComparison.OrdinalIgnoreCase) ||
             pnpDeviceId.Contains("VID_13D3", StringComparison.OrdinalIgnoreCase)))
            return false;

        // Exclude built-in internal devices (integrated cameras, fingerprint readers, etc.)
        var builtInNames = new[]
        {
            "integrated", "built-in", "built in", "fingerprint", "biometric",
            "face", "ir camera", "infrared", "truevision"
        };
        foreach (var ex in builtInNames)
        {
            if (name.Contains(ex, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        // Exclude composite device interfaces — we only track the parent composite device
        if (pnpDeviceId.Contains("&MI_", StringComparison.OrdinalIgnoreCase))
            return false;

        // Exclude known built-in laptop camera vendors by VID + name pattern
        var nameLower = name.ToLowerInvariant();
        var isCameraLike = nameLower.Contains("camera") || nameLower.Contains("webcam");
        if (isCameraLike)
        {
            var builtInCameraVids = new[]
            {
                "VID_04F2", // Chicony
                "VID_0BDA", // Realtek
                "VID_5986", // Bison
                "VID_1BCF", // Sunplus
                "VID_090C", // Silicon Motion
                "VID_2232", // Silicon Motion
            };
            foreach (var vid in builtInCameraVids)
            {
                if (pnpDeviceId.Contains(vid, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
        }

        return true;
    }

    private static List<UsbDeviceInfo> DeduplicateByVidPid(List<UsbDeviceInfo> devices)
    {
        var groups = devices.GroupBy(d => d.VidPidKey, StringComparer.OrdinalIgnoreCase);
        var result = new List<UsbDeviceInfo>();

        foreach (var group in groups)
        {
            var key = group.Key;
            if (string.IsNullOrEmpty(key))
                continue;

            var candidates = group.ToList();
            var best = candidates[0];

            // Prefer descriptive names over generic ones (Composite USB Device, USB Mass Storage, etc.)
            var genericNames = new[] { "composite", "usb device", "usb input device", "usb-устройство",
                "запоминающее устройство", "mass storage", "generic" };
            foreach (var candidate in candidates)
            {
                var nameLower = candidate.Name.ToLowerInvariant();
                bool isGeneric = genericNames.Any(g => nameLower.Contains(g));
                if (!isGeneric)
                {
                    best = candidate;
                    break;
                }
            }

            result.Add(best);
        }

        return result;
    }

    private static UsbDeviceInfo ExtractDeviceInfo(ManagementBaseObject device)
    {
        var pnpDeviceId = device["PNPDeviceID"]?.ToString() ?? "";
        var name = device["Name"]?.ToString() ?? "Unknown USB Device";
        var manufacturer = device["Manufacturer"]?.ToString() ?? "";

        // Parse VID/PID from PNPDeviceID: USB\VID_1234&PID_5678&MI_00\SERIAL123
        var vid = "";
        var pid = "";
        var serial = "";

        var match = Regex.Match(pnpDeviceId, @"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            vid = match.Groups[1].Value.ToUpperInvariant();
            pid = match.Groups[2].Value.ToUpperInvariant();
        }

        var parts = pnpDeviceId.Split('\\');
        if (parts.Length >= 3)
        {
            serial = parts[2];
        }

        // Use the full location path for uniqueness. Stripping at the first '&' caused serial collisions
        // between different devices (e.g., different adapters in ports with the same root hub prefix).
        // Composite device deduplication is handled by DeduplicateByVidPid (initial scan) and _recentReports (real-time).

        // Fallback serial for devices without unique hardware serial
        if (string.IsNullOrEmpty(serial))
        {
            var fallback = $"{vid}_{pid}_{name}";
            var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(fallback));
            serial = Convert.ToHexString(hash)[..16].ToLowerInvariant();
        }

        // Deduplication key: VID+PID (ignoring MI_zz interface suffix)
        var vidPidKey = $"{vid}_{pid}";

        return new UsbDeviceInfo
        {
            DeviceId = pnpDeviceId,
            Name = name,
            VendorId = vid,
            ProductId = pid,
            SerialNumber = serial,
            Manufacturer = manufacturer,
            VidPidKey = vidPidKey,
        };
    }

    public void Dispose()
    {
        Stop();
        _insertWatcher?.Dispose();
        _removeWatcher?.Dispose();
    }
}
