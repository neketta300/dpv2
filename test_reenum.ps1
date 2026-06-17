Add-Type @"
using System;
using System.Runtime.InteropServices;

public class Devcon {
    [DllImport("setupapi.dll", CharSet = CharSet.Auto)]
    public static extern int CM_Locate_DevNode(out IntPtr devInst, string pDeviceID, int ulFlags);
    
    [DllImport("setupapi.dll", CharSet = CharSet.Auto)]
    public static extern int CM_Reenumerate_DevNode(IntPtr devInst, int ulFlags);
}
"@

# Reenumerate the USB root hub to rediscover ejected devices
$hubId = "USB\ROOT_HUB30\4&1FA9F9FE&0&0"
$devInst = [IntPtr]::Zero
$locResult = [Devcon]::CM_Locate_DevNode([ref]$devInst, $hubId, 0)
Write-Host "CM_Locate_DevNode result: $locResult, devInst: $devInst"

if ($locResult -eq 0) {
    $renResult = [Devcon]::CM_Reenumerate_DevNode($devInst, 0)
    Write-Host "CM_Reenumerate_DevNode result: $renResult"
    Start-Sleep -Seconds 3
    $dev = Get-PnpDevice -InstanceId "USB\VID_3554&PID_FA09\5&C2C3C2D&0&3" -ErrorAction SilentlyContinue
    if ($dev) {
        Write-Host "Rediscovered device status: $($dev.Status)"
    } else {
        Write-Host "Device not yet rediscovered"
    }
} else {
    Write-Host "Failed to locate hub"
}
