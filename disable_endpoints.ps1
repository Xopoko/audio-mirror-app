
# Script to disable specific Audio Endpoints for WH-1000XM6 to prevent Hands-Free mode
# MUST BE RUN AS ADMINISTRATOR

$endpoints = @(
    @{ Name="Hands-Free Microphone"; Id="SWD\MMDEVAPI\{0.0.1.00000000}.{5541BBF7-21B2-444E-BD02-5AC4E4307775}" },
    @{ Name="Hands-Free Speakers"; Id="SWD\MMDEVAPI\{0.0.0.00000000}.{D2A1F00A-6A77-482F-B340-52B90F1DD2D9}" }
)

foreach ($ep in $endpoints) {
    Write-Host "Targeting $($ep.Name)..." -ForegroundColor Cyan
    $device = Get-PnpDevice -InstanceId $ep.Id -ErrorAction SilentlyContinue
    
    if ($device) {
        if ($device.Status -eq "OK") {
            Write-Host "Device is Active. Attempting to disable..." -ForegroundColor Yellow
            try {
                Disable-PnpDevice -InstanceId $ep.Id -Confirm:$false -ErrorAction Stop
                Write-Host "Successfully disabled $($ep.Name)." -ForegroundColor Green
            }
            catch {
                Write-Error "PowerShell Disable failed for $($ep.Name): $_"
                Write-Host "Trying pnputil fallback..." -ForegroundColor Magenta
                & pnputil /disable-device $ep.Id
            }
        } else {
            Write-Host "$($ep.Name) is already disabled (Status: $($device.Status))." -ForegroundColor Green
        }
    } else {
        Write-Error "Could not find device with ID: $($ep.Id)"
    }
}

# Also double check the Razer Mic is default (using the previous C# logic if needed, but let's trust the previous run for now)
# Re-verify status
Write-Host "`n--- Verification ---" -ForegroundColor White
Get-PnpDevice -Class 'AudioEndpoint' | Where-Object { $_.FriendlyName -like '*WH-1000XM6*' } | Select-Object FriendlyName, Status, InstanceId

Read-Host "Press Enter to exit..."
