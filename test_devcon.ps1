Add-Type @"
using System;
using System.Runtime.InteropServices;

public class Devcon {
    [DllImport("setupapi.dll", CharSet = CharSet.Auto)]
    public static extern int CM_Locate_DevNode(out IntPtr devInst, string pDeviceID, int ulFlags);
    
    [DllImport("setupapi.dll", CharSet = CharSet.Auto)]
    public static extern int CM_Disable_DevNode(IntPtr devInst, int ulFlags);
    
    [DllImport("setupapi.dll", CharSet = CharSet.Auto)]
    public static extern int CM_Enable_DevNode(IntPtr devInst, int ulFlags);
}
"@

$devId = "USB\VID_3554&PID_FA09\5&C2C3C2D&0&3"
$devInst = [IntPtr]::Zero
$locResult = [Devcon]::CM_Locate_DevNode([ref]$devInst, $devId, 0)
Write-Host "CM_Locate_DevNode result: $locResult, devInst: $devInst"

if ($locResult -eq 0) {
    $disResult = [Devcon]::CM_Disable_DevNode($devInst, 0)
    Write-Host "CM_Disable_DevNode result: $disResult"
    Start-Sleep -Seconds 2
    $after = Get-PnpDevice -InstanceId $devId -ErrorAction SilentlyContinue
    if ($after) {
        Write-Host "After disable: Status = $($after.Status)"
    } else {
        Write-Host "Device not found after disable"
    }
} else {
    Write-Host "Failed to locate device node"
}
