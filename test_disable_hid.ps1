$ErrorActionPreference = 'SilentlyContinue'
$devs = Get-PnpDevice -Class Mouse | Where-Object { $_.Status -ne 'OK' }
Write-Host "Disabled/Unknown mice:"
$devs | Select-Object Name, Status, InstanceId

# Test Disable on one device
$testDev = Get-PnpDevice -Class Mouse | Select-Object -First 1
if ($testDev) {
    Write-Host "Testing Disable on: $($testDev.Name) - $($testDev.InstanceId)"
    Disable-PnpDevice -InstanceId $testDev.InstanceId -Confirm:$false
    Start-Sleep -Seconds 2
    $after = Get-PnpDevice -InstanceId $testDev.InstanceId -ErrorAction SilentlyContinue
    if ($after) {
        Write-Host "After Disable: Status = $($after.Status)"
    } else {
        Write-Host "Device disappeared after Disable"
    }
}
