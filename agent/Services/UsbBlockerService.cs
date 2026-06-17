using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Agent.Services;

public class DevicePolicy
{
    public Guid Id { get; set; }
    public string VendorId { get; set; } = string.Empty;
    public string ProductId { get; set; } = string.Empty;
    public string SerialNumber { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}

public class UsbBlockerService
{
    private readonly ILogger<UsbBlockerService> _logger;

    private const string RestrictionsKey = @"SOFTWARE\Policies\Microsoft\Windows\DeviceInstall\Restrictions";
    private const string RestrictionsKeyPath = @"SOFTWARE\Policies\Microsoft\Windows\DeviceInstall\Restrictions\DenyDeviceIDsList";

    private HashSet<string> _lastBlockedIds = new();
    private readonly ConcurrentDictionary<string, EjectedDeviceInfo> _ejectedDevices = new();

    public UsbBlockerService(ILogger<UsbBlockerService> logger)
    {
        _logger = logger;
    }

    public void ApplyPolicies(List<DevicePolicy> policies)
    {
        try
        {
            if (!IsAdministrator())
            {
                _logger.LogWarning("Блокировка USB требует прав администратора. Работаем без блокировки.");
                return;
            }

            var currentBlocked = policies
                .Where(p => p.Status.Equals("blocked", StringComparison.OrdinalIgnoreCase))
                .Select(p => $"{p.VendorId}:{p.ProductId}")
                .ToHashSet();

            var newlyBlocked = currentBlocked.Except(_lastBlockedIds).ToList();
            var unblocked = _lastBlockedIds.Except(currentBlocked).ToList();
            _lastBlockedIds = currentBlocked;

            UpdateRegistry(currentBlocked);

            foreach (var key in newlyBlocked)
            {
                var parts = key.Split(':');
                DisablePnpDevice(parts[0], parts[1]);
            }

            foreach (var key in unblocked)
            {
                var parts = key.Split(':');
                EnablePnpDevice(parts[0], parts[1]);
            }
        }
        catch (UnauthorizedAccessException)
        {
            _logger.LogWarning("Блокировка USB требует прав администратора. Работаем без блокировки.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось применить ограничения USB");
        }
    }

    public void AddBlockedDevice(string vendorId, string productId)
    {
        try
        {
            if (!IsAdministrator())
            {
                _logger.LogWarning("Блокировка USB требует прав администратора.");
                return;
            }

            var key = $"{vendorId}:{productId}";
            var deviceId = $"USB\\VID_{vendorId}&PID_{productId}";

            using var restrictions = Registry.LocalMachine.CreateSubKey(RestrictionsKey);
            restrictions?.SetValue("DenyDeviceIDs", 1, RegistryValueKind.DWord);

            using var denyList = Registry.LocalMachine.CreateSubKey(RestrictionsKeyPath);
            var existingValues = denyList?.GetValueNames() ?? [];
            var existingDeviceIds = existingValues
                .Select(n => denyList?.GetValue(n)?.ToString())
                .Where(v => !string.IsNullOrEmpty(v))
                .ToHashSet();

            if (!existingDeviceIds.Contains(deviceId))
            {
                var nextIndex = existingValues.Length + 1;
                denyList?.SetValue(nextIndex.ToString(), deviceId, RegistryValueKind.String);
                _logger.LogInformation("Устройство добавлено в реестр блокировки: {DeviceId}", deviceId);
            }
            else
            {
                _logger.LogDebug("Устройство уже есть в реестре блокировки: {DeviceId}", deviceId);
            }

            _lastBlockedIds.Add(key);
            DisablePnpDevice(vendorId, productId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось добавить устройство в блокировку");
        }
    }

    public void RemoveBlockedDevice(string vendorId, string productId)
    {
        try
        {
            var key = $"{vendorId}:{productId}";
            var targetId = $"USB\\VID_{vendorId}&PID_{productId}";

            using var denyList = Registry.LocalMachine.OpenSubKey(RestrictionsKeyPath, true);
            if (denyList != null)
            {
                var values = denyList.GetValueNames();
                foreach (var name in values)
                {
                    var value = denyList.GetValue(name)?.ToString();
                    if (value == targetId)
                    {
                        denyList.DeleteValue(name, false);
                        _logger.LogInformation("Устройство удалено из реестра блокировки: {DeviceId}", targetId);
                    }
                }

                var remaining = denyList.GetValueNames();
                if (remaining.Length == 0)
                {
                    using var restrictions = Registry.LocalMachine.OpenSubKey(RestrictionsKey, true);
                    restrictions?.DeleteValue("DenyDeviceIDs", false);
                    _logger.LogInformation("Ограничения USB сняты (реестр пуст)");
                }
            }

            _lastBlockedIds.Remove(key);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось удалить устройство из блокировки");
        }
    }

    private const int CR_SUCCESS = 0x00000000;
    private const int CR_REMOVE_VETOED = 0x00000017;
    private const int CR_NOT_DISABLEABLE = 0x00000028;

    /// <summary>
    /// Disables all PnP device instances matching the VID+PID (parent USB nodes and HID children).
    /// Falls back to eject for protected devices (keyboards, mice) and vetoed devices (flash drives in use).
    /// </summary>
    public void DisablePnpDevice(string vendorId, string productId)
    {
        try
        {
            if (string.IsNullOrEmpty(vendorId) || string.IsNullOrEmpty(productId))
            {
                _logger.LogWarning("Не удалось отключить устройство: VendorId или ProductId пусты");
                return;
            }

            _logger.LogInformation("Отключение USB устройства VID_{VendorId}&PID_{ProductId}...", vendorId, productId);

            var instanceIds = GetInstanceIdsForVidPid(vendorId, productId);
            if (instanceIds.Count == 0)
            {
                _logger.LogWarning("Устройства VID_{VendorId}&PID_{ProductId} не найдены", vendorId, productId);
                return;
            }

            // Remember the USB port/hub for every parent USB node BEFORE we disable/eject it.
            // This is required to power-cycle the port during unblock even if the device stays
            // visible in WMI but does not actually work without a physical re-plug.
            var parentInstanceIds = instanceIds
                .Where(id => id.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var instanceId in parentInstanceIds)
            {
                var portInfo = GetUsbPortInfo(instanceId);
                if (portInfo != null)
                {
                    _ejectedDevices[$"{vendorId}:{productId}"] = portInfo;
                    _logger.LogDebug("Сохранена информация о USB-порте для VID_{VendorId}&PID_{ProductId}: порт {Port}, хаб {Hub}",
                        vendorId, productId, portInfo.PortNumber, portInfo.ParentHubInstanceId);
                }
            }

            // Disable HID children first so the parent can be disabled cleanly.
            var ordered = instanceIds
                .OrderBy(id => id.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
                .ToList();

            foreach (var instanceId in ordered)
            {
                var result = DisableDeviceNode(instanceId);
                if (result == CR_SUCCESS)
                {
                    _logger.LogInformation("Устройство {InstanceId} отключено успешно", instanceId);
                    continue;
                }

                _logger.LogWarning("Устройство {InstanceId} не удалось отключить, код: 0x{Result:X} ({Result})", instanceId, result, result);

                // Fallback: eject devices that cannot be disabled directly.
                // - CR_REMOVE_VETOED: device is in use (common for flash drives).
                // - CR_NOT_DISABLEABLE: device is protected by Windows (keyboards, mice).
                if (result == CR_REMOVE_VETOED || result == CR_NOT_DISABLEABLE)
                {
                    var ejectResult = RequestDeviceEject(instanceId);
                    if (ejectResult == CR_SUCCESS)
                    {
                        _logger.LogInformation("Устройство {InstanceId} извлечено успешно", instanceId);
                    }
                    else if (ejectResult == CR_REMOVE_VETOED)
                    {
                        _logger.LogWarning("Устройство {InstanceId} заблокировано вето при извлечении", instanceId);
                    }
                    else
                    {
                        _logger.LogWarning("Устройство {InstanceId} не удалось извлечь, код: 0x{Result:X} ({Result})", instanceId, ejectResult, ejectResult);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось отключить USB устройство VID_{VendorId}&PID_{ProductId}", vendorId, productId);
        }
    }

    /// <summary>
    /// Enables all PnP device instances matching the VID+PID and power-cycles the USB port
    /// when the device was previously ejected, so it comes back without physically re-plugging.
    /// </summary>
    public void EnablePnpDevice(string vendorId, string productId)
    {
        try
        {
            if (string.IsNullOrEmpty(vendorId) || string.IsNullOrEmpty(productId))
            {
                _logger.LogWarning("Не удалось включить устройство: VendorId или ProductId пусты");
                return;
            }

            var key = $"{vendorId}:{productId}";
            _logger.LogInformation("Включение USB устройства VID_{VendorId}&PID_{ProductId}...", vendorId, productId);

            var instanceIds = GetInstanceIdsForVidPid(vendorId, productId);

            // First pass: enable parent USB nodes.
            var parentIds = instanceIds
                .Where(id => id.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var instanceId in parentIds)
            {
                var result = EnableDeviceNode(instanceId);
                if (result == 0)
                {
                    _logger.LogInformation("Устройство {InstanceId} включено успешно", instanceId);
                }
                else
                {
                    _logger.LogWarning("Устройство {InstanceId} не удалось включить, код: 0x{Result:X} ({Result})", instanceId, result, result);
                }
            }

            // Re-enumerate parent nodes so Windows recreates child HID devices.
            foreach (var instanceId in parentIds)
            {
                var reenumResult = ReenumerateDeviceNode(instanceId);
                if (reenumResult == 0)
                {
                    _logger.LogInformation("Устройство {InstanceId} перечислено заново", instanceId);
                }
                else
                {
                    _logger.LogWarning("Не удалось перечислить устройство {InstanceId}, код: 0x{Result:X} ({Result})", instanceId, reenumResult, reenumResult);
                }
            }

            // Give Windows a moment to recreate child devices before enabling them.
            System.Threading.Thread.Sleep(500);

            // Second pass: enable any remaining disabled children (HID, etc.).
            var remaining = GetInstanceIdsForVidPid(vendorId, productId)
                .Where(id => !id.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var instanceId in remaining)
            {
                var result = EnableDeviceNode(instanceId);
                if (result == 0)
                {
                    _logger.LogInformation("Дочернее устройство {InstanceId} включено успешно", instanceId);
                }
                else
                {
                    _logger.LogDebug("Дочернее устройство {InstanceId} не удалось включить, код: 0x{Result:X}", instanceId, result);
                }
            }

            // If we captured the USB port during block, power-cycle it now so the device
            // comes back without physically re-plugging. This handles both "ejected" and
            // "disabled but still visible in WMI" cases.
            if (_ejectedDevices.TryRemove(key, out var portInfo))
            {
                _logger.LogInformation("Перезагрузка USB-порта для VID_{VendorId}&PID_{ProductId}...", vendorId, productId);
                var cycled = CycleUsbPort(portInfo);
                if (cycled)
                {
                    // Give Windows time to rediscover the device, then try enabling any newly appeared children.
                    System.Threading.Thread.Sleep(1500);
                    var rediscovered = GetInstanceIdsForVidPid(vendorId, productId)
                        .Where(id => !id.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase))
                        .ToList();

                    foreach (var instanceId in rediscovered)
                    {
                        var result = EnableDeviceNode(instanceId);
                        if (result == CR_SUCCESS)
                        {
                            _logger.LogInformation("Перезапущенное устройство {InstanceId} включено успешно", instanceId);
                        }
                        else
                        {
                            _logger.LogDebug("Перезапущенное устройство {InstanceId} не удалось включить, код: 0x{Result:X}", instanceId, result);
                        }
                    }
                }
            }
            else
            {
                // Fallback if we did not capture port info (e.g. agent was restarted).
                var stillPresent = GetInstanceIdsForVidPid(vendorId, productId);
                if (stillPresent.Count == 0)
                {
                    _logger.LogInformation("Устройства VID_{VendorId}&PID_{ProductId} не найдены после включения. Повторное перечисление родительского хаба...", vendorId, productId);
                    ReenumerateParentHub(vendorId, productId);
                }
            }

            // Fallback: pnputil enable (USB only) + scan
            RunPnputilEnableAndScan(vendorId, productId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось включить USB устройство VID_{VendorId}&PID_{ProductId}", vendorId, productId);
        }
    }

    private void ReenumerateParentHub(string vendorId, string productId)
    {
        try
        {
            // Find any device instance with this VID/PID and get its parent hub.
            using var searcher = new ManagementObjectSearcher(
                $"SELECT * FROM Win32_PnPEntity WHERE PNPDeviceID LIKE '%VID_{vendorId}&PID_{productId}%'");
            var devices = searcher.Get();
            string? childInstanceId = null;
            foreach (ManagementBaseObject device in devices)
            {
                childInstanceId = device["PNPDeviceID"]?.ToString();
                if (!string.IsNullOrEmpty(childInstanceId))
                    break;
            }

            if (string.IsNullOrEmpty(childInstanceId))
            {
                _logger.LogWarning("Не найдено устройство VID_{VendorId}&PID_{ProductId} для определения родительского хаба", vendorId, productId);
                return;
            }

            var parentInstanceId = GetParentDeviceId(childInstanceId);
            if (string.IsNullOrEmpty(parentInstanceId))
            {
                _logger.LogWarning("Не удалось определить родительский хаб для {InstanceId}", childInstanceId);
                return;
            }

            var result = ReenumerateDeviceNode(parentInstanceId);
            if (result == CR_SUCCESS)
            {
                _logger.LogInformation("Родительский хаб {ParentInstanceId} перечислен заново", parentInstanceId);
            }
            else
            {
                _logger.LogWarning("Не удалось перечислить родительский хаб {ParentInstanceId}, код: 0x{Result:X} ({Result})", parentInstanceId, result, result);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка повторного перечисления родительского хаба для VID_{VendorId}&PID_{ProductId}", vendorId, productId);
        }
    }

    private static string? GetParentDeviceId(string instanceId)
    {
        try
        {
            var result = CM_Locate_DevNode(out var devInst, instanceId, 0);
            if (result != CR_SUCCESS) return null;

            result = CM_Get_Parent(out var parentDevInst, devInst, 0);
            if (result != CR_SUCCESS) return null;

            var sb = new StringBuilder(256);
            result = CM_Get_Device_ID(parentDevInst, sb, sb.Capacity, 0);
            if (result != CR_SUCCESS) return null;

            return sb.ToString();
        }
        catch
        {
            return null;
        }
    }

    private EjectedDeviceInfo? GetUsbPortInfo(string instanceId)
    {
        try
        {
            var result = CM_Locate_DevNode(out var devInst, instanceId, 0);
            if (result != CR_SUCCESS)
            {
                _logger.LogDebug("CM_Locate_DevNode не удался для {InstanceId}, код: 0x{Result:X}", instanceId, result);
                return null;
            }

            var locationBuilder = new StringBuilder(256);
            uint length = (uint)locationBuilder.Capacity;
            uint dataType;
            result = CM_Get_DevNode_Registry_Property(devInst, CM_DRP_LOCATION_INFORMATION, out dataType, locationBuilder, ref length, 0);
            if (result != CR_SUCCESS)
            {
                _logger.LogDebug("CM_Get_DevNode_Registry_Property не удался для {InstanceId}, код: 0x{Result:X}", instanceId, result);
                return null;
            }

            var location = locationBuilder.ToString();
            _logger.LogDebug("LocationInformation для {InstanceId}: {Location}", instanceId, location);

            if (!location.StartsWith("Port_#", StringComparison.OrdinalIgnoreCase))
                return null;

            var dotIndex = location.IndexOf('.');
            var portStr = dotIndex > 0
                ? location.Substring(6, dotIndex - 6)
                : location.Substring(6);

            if (!int.TryParse(portStr, out var portNumber))
                return null;

            result = CM_Get_Parent(out var parentDevInst, devInst, 0);
            if (result != CR_SUCCESS)
            {
                _logger.LogDebug("CM_Get_Parent не удался для {InstanceId}, код: 0x{Result:X}", instanceId, result);
                return null;
            }

            var parentSb = new StringBuilder(256);
            result = CM_Get_Device_ID(parentDevInst, parentSb, parentSb.Capacity, 0);
            if (result != CR_SUCCESS)
            {
                _logger.LogDebug("CM_Get_Device_ID родителя не удался для {InstanceId}, код: 0x{Result:X}", instanceId, result);
                return null;
            }

            return new EjectedDeviceInfo(instanceId, portNumber, parentSb.ToString());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка получения информации о USB порте для {InstanceId}", instanceId);
            return null;
        }
    }

    private bool CycleUsbPort(EjectedDeviceInfo info)
    {
        try
        {
            var hubPath = GetHubDevicePath(info.ParentHubInstanceId);
            if (string.IsNullOrEmpty(hubPath))
            {
                _logger.LogWarning("Не удалось найти путь устройства к родительскому хабу {Parent}", info.ParentHubInstanceId);
                return false;
            }

            _logger.LogInformation("Перезагрузка USB-порта {Port} на хабе {HubPath}...", info.PortNumber, hubPath);

            using var hubHandle = CreateFile(
                hubPath,
                GENERIC_WRITE,
                FileShare.Read | FileShare.Write,
                IntPtr.Zero,
                FileMode.Open,
                FileAttributes.Normal,
                IntPtr.Zero);

            if (hubHandle.IsInvalid)
            {
                var err = Marshal.GetLastWin32Error();
                _logger.LogWarning("Не удалось открыть хаб {HubPath}, ошибка {Error}", hubPath, err);
                return false;
            }

            var cycleParams = new USB_CYCLE_PORT_PARAMS
            {
                ConnectionIndex = (uint)info.PortNumber,
                StatusReturned = 0
            };
            var size = Marshal.SizeOf<USB_CYCLE_PORT_PARAMS>();
            var ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(cycleParams, ptr, false);
                var success = DeviceIoControl(
                    hubHandle,
                    IOCTL_USB_HUB_CYCLE_PORT,
                    ptr,
                    size,
                    ptr,
                    size,
                    out var bytesReturned,
                    IntPtr.Zero);

                if (!success)
                {
                    var err = Marshal.GetLastWin32Error();
                    _logger.LogWarning("IOCTL_USB_HUB_CYCLE_PORT не удался для порта {Port}, ошибка {Error}", info.PortNumber, err);
                    return false;
                }

                var returned = Marshal.PtrToStructure<USB_CYCLE_PORT_PARAMS>(ptr);
                if (returned.StatusReturned != 0)
                {
                    _logger.LogWarning("IOCTL_USB_HUB_CYCLE_PORT вернул статус {Status} для порта {Port}", returned.StatusReturned, info.PortNumber);
                    return false;
                }

                _logger.LogInformation("USB-порт {Port} перезагружен успешно", info.PortNumber);
                return true;
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка перезагрузки USB-порта {Port}", info.PortNumber);
            return false;
        }
    }

    private string? GetHubDevicePath(string hubInstanceId)
    {
        var guid = GUID_DEVINTERFACE_USB_HUB;
        var hDevInfo = SetupDiGetClassDevs(ref guid, null, IntPtr.Zero, DIGCF_DEVICEINTERFACE | DIGCF_PRESENT);
        if (hDevInfo == IntPtr.Zero || hDevInfo == INVALID_HANDLE_VALUE)
        {
            _logger.LogWarning("SetupDiGetClassDevs не удался для USB хабов, ошибка {Error}", Marshal.GetLastWin32Error());
            return null;
        }

        try
        {
            uint index = 0;
            while (true)
            {
                var interfaceData = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>() };
                if (!SetupDiEnumDeviceInterfaces(hDevInfo, IntPtr.Zero, ref guid, index, ref interfaceData))
                    break;

                var devInfoData = new SP_DEVINFO_DATA { cbSize = Marshal.SizeOf<SP_DEVINFO_DATA>() };
                uint requiredSize = 0;
                SetupDiGetDeviceInterfaceDetail(hDevInfo, ref interfaceData, IntPtr.Zero, 0, ref requiredSize, ref devInfoData);

                var buffer = Marshal.AllocHGlobal((int)requiredSize);
                try
                {
                    // cbSize is the size of the fixed part of the detail structure (4 + sizeof(WCHAR) = 6 for Unicode).
                    Marshal.WriteInt32(buffer, 6);

                    devInfoData = new SP_DEVINFO_DATA { cbSize = Marshal.SizeOf<SP_DEVINFO_DATA>() };
                    if (!SetupDiGetDeviceInterfaceDetail(hDevInfo, ref interfaceData, buffer, requiredSize, ref requiredSize, ref devInfoData))
                    {
                        index++;
                        continue;
                    }

                    if (devInfoData.DevInst == 0)
                    {
                        index++;
                        continue;
                    }

                    var instanceSb = new StringBuilder(256);
                    if (CM_Get_Device_ID((IntPtr)(ulong)devInfoData.DevInst, instanceSb, instanceSb.Capacity, 0) != CR_SUCCESS)
                    {
                        index++;
                        continue;
                    }

                    if (!instanceSb.ToString().Equals(hubInstanceId, StringComparison.OrdinalIgnoreCase))
                    {
                        index++;
                        continue;
                    }

                    // DevicePath immediately follows the cbSize field (4 bytes).
                    var path = Marshal.PtrToStringAuto(buffer + 4);
                    if (!string.IsNullOrEmpty(path))
                    {
                        _logger.LogDebug("Найден путь хаба {HubInstanceId}: {Path}", hubInstanceId, path);
                    }
                    return path;
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(hDevInfo);
        }

        _logger.LogWarning("Не найден путь устройства для хаба {HubInstanceId}", hubInstanceId);
        return null;
    }

    private static List<string> GetInstanceIdsForVidPid(string vendorId, string productId)
    {
        var instanceIds = new List<string>();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                $"SELECT * FROM Win32_PnPEntity WHERE PNPDeviceID LIKE '%VID_{vendorId}&PID_{productId}%'");
            var devices = searcher.Get();
            foreach (ManagementBaseObject device in devices)
            {
                var instanceId = device["PNPDeviceID"]?.ToString() ?? "";
                if (!string.IsNullOrEmpty(instanceId))
                    instanceIds.Add(instanceId);
            }
        }
        catch
        {
            // ignored
        }
        return instanceIds;
    }

    private void RunPnputilEnableAndScan(string vendorId, string productId)
    {
        try
        {
            // Enable only USB parent nodes; HID children will reappear after scan-devices
            var psScript =
                $"$ErrorActionPreference = 'SilentlyContinue'; " +
                $"$devs = Get-PnpDevice -InstanceId '*VID_{vendorId}&PID_{productId}*' | Where-Object {{ $_.InstanceId -like 'USB*' }}; " +
                $"foreach ($d in $devs) {{ pnputil /enable-device $d.InstanceId }}; " +
                $"pnputil /scan-devices";

            var startInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"{psScript}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };

            using var process = Process.Start(startInfo);
            if (process == null) return;
            process.WaitForExit(TimeSpan.FromSeconds(30));
            var output = process.StandardOutput.ReadToEnd();
            var error = process.StandardError.ReadToEnd();

            if (!string.IsNullOrWhiteSpace(error))
                _logger.LogWarning("pnputil stderr: {Error}", error.Trim());

            if (!string.IsNullOrWhiteSpace(output))
                _logger.LogInformation("pnputil enable/scan завершён. Output: {Output}", output.Trim());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка pnputil enable/scan");
        }
    }

    private static int RequestDeviceEject(string instanceId)
    {
        try
        {
            var result = CM_Locate_DevNode(out var devInst, instanceId, 0);
            if (result != CR_SUCCESS) return result;

            var sb = new StringBuilder(256);
            return CM_Request_Device_Eject(devInst, out var _, sb, 256, 0);
        }
        catch
        {
            return -1;
        }
    }

    private void UpdateRegistry(HashSet<string> currentBlocked)
    {
        if (currentBlocked.Count == 0)
        {
            ClearRestrictions();
            return;
        }

        using var restrictions = Registry.LocalMachine.CreateSubKey(RestrictionsKey);
        restrictions?.SetValue("DenyDeviceIDs", 1, RegistryValueKind.DWord);

        Registry.LocalMachine.DeleteSubKeyTree(RestrictionsKeyPath, false);

        using var denyList = Registry.LocalMachine.CreateSubKey(RestrictionsKeyPath);
        int index = 1;
        foreach (var key in currentBlocked)
        {
            var parts = key.Split(':');
            var deviceId = $"USB\\VID_{parts[0]}&PID_{parts[1]}";
            denyList?.SetValue(index.ToString(), deviceId, RegistryValueKind.String);
            index++;
        }

        _logger.LogInformation("Ограничения USB применены. Заблокировано устройств: {Count}", currentBlocked.Count);
    }

    private static int DisableDeviceNode(string instanceId)
    {
        try
        {
            var result = CM_Locate_DevNode(out var devInst, instanceId, 0);
            if (result != 0) return result;

            return CM_Disable_DevNode(devInst, 0);
        }
        catch
        {
            return -1;
        }
    }

    private static int EnableDeviceNode(string instanceId)
    {
        try
        {
            var result = CM_Locate_DevNode(out var devInst, instanceId, 0);
            if (result != 0) return result;

            return CM_Enable_DevNode(devInst, 0);
        }
        catch
        {
            return -1;
        }
    }

    private static int ReenumerateDeviceNode(string instanceId)
    {
        try
        {
            var result = CM_Locate_DevNode(out var devInst, instanceId, 0);
            if (result != 0) return result;

            return CM_Reenumerate_DevNode(devInst, 0);
        }
        catch
        {
            return -1;
        }
    }

    private static bool IsAdministrator()
    {
        try
        {
            using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            var principal = new System.Security.Principal.WindowsPrincipal(identity);
            return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public void ClearRestrictions()
    {
        try
        {
            using var restrictions = Registry.LocalMachine.OpenSubKey(RestrictionsKey, true);
            restrictions?.DeleteValue("DenyDeviceIDs", false);
            Registry.LocalMachine.DeleteSubKeyTree(RestrictionsKeyPath, false);
            _logger.LogInformation("Ограничения USB сняты");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось снять ограничения USB");
        }
    }

    // -------------------------------------------------------------------------
    // P/Invoke and data structures
    // -------------------------------------------------------------------------

    private record EjectedDeviceInfo(string InstanceId, int PortNumber, string ParentHubInstanceId);

    private static readonly Guid GUID_DEVINTERFACE_USB_HUB = new("f18a0e88-c30c-11d0-8815-00a0c906bed8");

    private const uint IOCTL_USB_HUB_CYCLE_PORT = 0x00222AB4;
    private const uint DIGCF_DEVICEINTERFACE = 0x00000010;
    private const uint DIGCF_PRESENT = 0x00000002;
    private const uint CM_DRP_LOCATION_INFORMATION = 0x0000000D;
    private const uint GENERIC_WRITE = 0x40000000;
    private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

    [StructLayout(LayoutKind.Sequential)]
    private struct USB_CYCLE_PORT_PARAMS
    {
        public uint ConnectionIndex;
        public uint StatusReturned;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVICE_INTERFACE_DATA
    {
        public int cbSize;
        public Guid InterfaceClassGuid;
        public uint Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVINFO_DATA
    {
        public int cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Auto)]
    private static extern int CM_Locate_DevNode(out IntPtr devInst, string pDeviceID, int ulFlags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Auto)]
    private static extern int CM_Disable_DevNode(IntPtr devInst, int ulFlags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Auto)]
    private static extern int CM_Enable_DevNode(IntPtr devInst, int ulFlags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Auto)]
    private static extern int CM_Reenumerate_DevNode(IntPtr devInst, int ulFlags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Auto)]
    private static extern int CM_Request_Device_Eject(IntPtr devInst, out IntPtr vetoType, StringBuilder vetoName, int vetoNameLength, int flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Auto)]
    private static extern int CM_Get_Parent(out IntPtr pdnDevInst, IntPtr dnDevInst, int ulFlags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Auto)]
    private static extern int CM_Get_Device_ID(IntPtr dnDevInst, StringBuilder Buffer, int BufferLen, int ulFlags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Auto)]
    private static extern int CM_Get_DevNode_Registry_Property(
        IntPtr dnDevInst,
        uint ulProperty,
        out uint pulRegDataType,
        StringBuilder Buffer,
        ref uint pulLength,
        int ulFlags);

    [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(ref Guid ClassGuid, string? Enumerator, IntPtr hwndParent, uint Flags);

    [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfaces(
        IntPtr hDevInfo,
        IntPtr devInfoData,
        ref Guid interfaceClassGuid,
        uint memberIndex,
        ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData);

    [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(
        IntPtr hDevInfo,
        ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData,
        IntPtr deviceInterfaceDetailData,
        uint deviceInterfaceDetailDataSize,
        ref uint requiredSize,
        ref SP_DEVINFO_DATA deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr hDevInfo);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(
        string lpFileName,
        uint dwDesiredAccess,
        FileShare dwShareMode,
        IntPtr lpSecurityAttributes,
        FileMode dwCreationDisposition,
        FileAttributes dwFlagsAndAttributes,
        IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(
        SafeFileHandle hDevice,
        uint dwIoControlCode,
        IntPtr lpInBuffer,
        int nInBufferSize,
        IntPtr lpOutBuffer,
        int nOutBufferSize,
        out uint lpBytesReturned,
        IntPtr lpOverlapped);
}
