# Script to disable Hands-Free profile for Sony WH-1000XM6 (or similar)
# This prevents the audio quality drop when the microphone is activated.
# MUST BE RUN AS ADMINISTRATOR

$deviceName = "WH-1000XM6" # Target device name part

Write-Host "Searching for Hands-Free device related to '$deviceName'..." -ForegroundColor Cyan

# Find the device. The class for Hands-Free AG is typically related to the UUID 0000111e...
# We filter by name and checks if it's a BTHENUM device.
$device = Get-PnpDevice | Where-Object { 
    ($_.FriendlyName -like "*$deviceName*" -or $_.FriendlyName -like "*Hands-Free AG*") -and 
    $_.InstanceId -like "BTHENUM\*" -and
    $_.InstanceId -match "\{0000111e-0000-1000-8000-00805f9b34fb\}"
}

if ($device) {
    Write-Host "Found device: $($device.FriendlyName)" -ForegroundColor Green
    Write-Host "Instance ID: $($device.InstanceId)" -ForegroundColor Gray
    
    if ($device.Status -eq "OK") {
        Write-Host "Disabling device..." -ForegroundColor Yellow
        try {
            Disable-PnpDevice -InstanceId $device.InstanceId -Confirm:$false -ErrorAction Stop
            Write-Host "Success! Hands-Free profile disabled via PowerShell." -ForegroundColor Green
        }
        catch {
            Write-Warning "PowerShell Disable failed: $_"
            Write-Host "Trying pnputil..." -ForegroundColor Cyan
            & pnputil /disable-device $device.InstanceId
        }
        
        Start-Sleep -Seconds 2
        
        # Verification
        $check = Get-PnpDevice -InstanceId $device.InstanceId
        if ($check.Status -ne "OK") {
             Write-Host "VERIFIED: Device is now $($check.Status)." -ForegroundColor Green
        } else {
             Write-Host "FAILURE: Device is still $($check.Status)." -ForegroundColor Red
        }
        
        Read-Host "Press Enter to exit..."
