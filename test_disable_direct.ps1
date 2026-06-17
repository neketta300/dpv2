$ErrorActionPreference = 'Stop'
$dev = Get-PnpDevice -InstanceId 'HID\VID_3554&PID_FA09&MI_01&COL05\7&3A1AD0E8&0&0004'
Write-Host "Before: Status = $($dev.Status)"

# Direct disable
try {
    Disable-PnpDevice -InstanceId $dev.InstanceId -Confirm:$false
    Write-Host "Disable executed successfully"
} catch {
    Write-Host "Disable failed: $($_.Exception.Message)"
}

Start-Sleep -Seconds 2
$after = Get-PnpDevice -InstanceId $dev.InstanceId -ErrorAction SilentlyContinue
if ($after) {
    Write-Host "After: Status = $($after.Status)"
} else {
    Write-Host "Device not found after disable"
}
