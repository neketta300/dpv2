$ErrorActionPreference = 'Stop'

# Find parent USB composite device for mouse VID_3554&PID_FA09
$parent = Get-PnpDevice -InstanceId 'USB\VID_3554&PID_FA09\*' | Select-Object -First 1
Write-Host "Parent device: $($parent.Name) - $($parent.InstanceId) - Status = $($parent.Status)"

try {
    Disable-PnpDevice -InstanceId $parent.InstanceId -Confirm:$false
    Write-Host "Disable executed successfully"
} catch {
    Write-Host "Disable failed: $($_.Exception.Message)"
}

Start-Sleep -Seconds 2
$after = Get-PnpDevice -InstanceId $parent.InstanceId -ErrorAction SilentlyContinue
if ($after) {
    Write-Host "After: Status = $($after.Status)"
} else {
    Write-Host "Device not found after disable"
}
