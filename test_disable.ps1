$devices = Get-PnpDevice -InstanceId '*VID_3554&PID_FA09*'
foreach ($d in $devices) {
    Write-Host "Disabling: $($d.Name) - $($d.Status)"
    try {
        Disable-PnpDevice -InstanceId $d.InstanceId -Confirm:$false -ErrorAction Stop
        Write-Host "  -> Disabled successfully"
    } catch {
        Write-Host "  -> Error: $($_.Exception.Message)"
    }
}
Write-Host "Done"
