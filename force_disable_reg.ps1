
$captureId = "{5541BBF7-21B2-444E-BD02-5AC4E4307775}"
$renderId = "{D2A1F00A-6A77-482F-B340-52B90F1DD2D9}"

# 2 = Disabled
$targetState = 2 

$keys = @(
    @{ Path="HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Capture\$captureId"; Name="Hands-Free Mic" },
    @{ Path="HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\$renderId"; Name="Hands-Free Speaker" }
)

foreach ($item in $keys) {
    $keyPath = $item.Path
    Write-Host "Processing $($item.Name)..." -ForegroundColor Cyan
    
    if (Test-Path $keyPath) {
        try {
             # Take Ownership and Set ACL just in case
             $startInfo = New-Object System.Diagnostics.ProcessStartInfo
             $startInfo.FileName = "icacls"
             $startInfo.Arguments = "`"$($keyPath.Replace('HKLM:', 'HKEY_LOCAL_MACHINE'))`" /grant Administrators:F /t /c"
             $startInfo.WindowStyle = 'Hidden'
             $startInfo.Verb = 'RunAs'
             $process = [System.Diagnostics.Process]::Start($startInfo)
             $process.WaitForExit()

             Set-ItemProperty -Path $keyPath -Name "DeviceState" -Value $targetState -ErrorAction Stop
             Write-Host "Successfully set DeviceState to 2 (Disabled)." -ForegroundColor Green
        }
        catch {
            Write-Error "Failed to set registry key: $_"
        }
    } else {
        Write-Warning "Registry key not found for $($item.Name)"
    }
}

Write-Host "Restarting Audio Service..." -ForegroundColor Cyan
Restart-Service "Audiosrv" -Force
