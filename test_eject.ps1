Add-Type @"
using System;
using System.Runtime.InteropServices;
using System.Text;

public class Devcon {
    [DllImport("setupapi.dll", CharSet = CharSet.Auto)]
    public static extern int CM_Locate_DevNode(out IntPtr devInst, string pDeviceID, int ulFlags);
    
    [DllImport("setupapi.dll", CharSet = CharSet.Auto)]
    public static extern int CM_Request_Device_Eject(IntPtr devInst, out IntPtr vetoType, StringBuilder vetoName, int vetoNameLength, int flags);
}
"@

$devId = "USB\VID_3554&PID_FA09\5&C2C3C2D&0&3"
$devInst = [IntPtr]::Zero
$locResult = [Devcon]::CM_Locate_DevNode([ref]$devInst, $devId, 0)
Write-Host "CM_Locate_DevNode result: $locResult, devInst: $devInst"

if ($locResult -eq 0) {
    $vetoType = [IntPtr]::Zero
    $vetoName = New-Object System.Text.StringBuilder 256
    $ejResult = [Devcon]::CM_Request_Device_Eject($devInst, [ref]$vetoType, $vetoName, 256, 0)
    Write-Host "CM_Request_Device_Eject result: $ejResult, vetoType: $vetoType, vetoName: $($vetoName.ToString())"
    Start-Sleep -Seconds 2
    $after = Get-PnpDevice -InstanceId $devId -ErrorAction SilentlyContinue
    if ($after) {
        Write-Host "After eject: Status = $($after.Status)"
    } else {
        Write-Host "Device not found after eject"
    }
} else {
    Write-Host "Failed to locate device node"
}
