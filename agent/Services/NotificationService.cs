using System.Diagnostics;
using System.Text;

namespace Agent.Services;

public class NotificationService
{
    private readonly ILogger<NotificationService> _logger;
    private readonly HashSet<string> _recentNotifications = new();
    private readonly Lock _lock = new();

    public NotificationService(ILogger<NotificationService> logger)
    {
        _logger = logger;
    }

    public void ShowUsbDetected(string deviceName, string vendorId, string productId)
    {
        var key = $"detected-{vendorId}-{productId}";
        if (!ShouldShow(key)) return;

        ShowToast("OVD Мониторинг", $"Обнаружено USB-устройство: {deviceName} (VID:{vendorId} PID:{productId})");
        _logger.LogInformation("Показано уведомление: обнаружено USB {DeviceName}", deviceName);
    }

    public void ShowUsbBlocked(string deviceName)
    {
        var key = $"blocked-{deviceName}";
        if (!ShouldShow(key)) return;

        ShowToast("OVD Мониторинг — Предупреждение безопасности", $"USB-устройство заблокировано: {deviceName}. Обратитесь к администратору для разблокировки.");
        _logger.LogInformation("Показано уведомление: USB заблокировано {DeviceName}", deviceName);
    }

    public void ShowUsbAllowed(string deviceName)
    {
        var key = $"allowed-{deviceName}";
        if (!ShouldShow(key)) return;

        ShowToast("OVD Мониторинг", $"USB-устройство одобрено: {deviceName}");
        _logger.LogInformation("Показано уведомление: USB разрешено {DeviceName}", deviceName);
    }

    private void ShowToast(string title, string message)
    {
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("Add-Type -AssemblyName System.Runtime.WindowsRuntime");
            sb.AppendLine("[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType=WindowsRuntime] | Out-Null");
            sb.AppendLine("[Windows.Data.Xml.Dom.XmlDocument, Windows.Data.Xml.Dom.XmlDocument, ContentType=WindowsRuntime] | Out-Null");
            sb.AppendLine("$xml = [Windows.Data.Xml.Dom.XmlDocument]::new()");
            sb.Append("$xml.LoadXml('");
            sb.Append("<toast><visual><binding template=\"ToastGeneric\"><text>");
            sb.Append(EscapeXml(title));
            sb.Append("</text><text>");
            sb.Append(EscapeXml(message));
            sb.AppendLine("</text></binding></visual></toast>')");
            sb.AppendLine("$toast = [Windows.UI.Notifications.ToastNotification]::new($xml)");
            sb.AppendLine("[Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier('OVD Monitoring').Show($toast)");

            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"{sb.ToString().Replace("\"", "`\"")}\"",
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                UseShellExecute = false,
            };

            using var process = Process.Start(psi);
            process?.WaitForExit(5000);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось показать всплывающее уведомление");
        }
    }

    private static string EscapeXml(string text)
    {
        return text
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;")
            .Replace("'", "&apos;");
    }

    private bool ShouldShow(string key)
    {
        lock (_lock)
        {
            if (_recentNotifications.Contains(key))
                return false;

            if (_recentNotifications.Count >= 50)
                _recentNotifications.Clear();

            _recentNotifications.Add(key);
            return true;
        }
    }

    public void ClearHistory()
    {
        lock (_lock)
        {
            _recentNotifications.Clear();
        }
    }
}
