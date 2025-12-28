
$captureId = "{5541BBF7-21B2-444E-BD02-5AC4E4307775}"
$renderId = "{D2A1F00A-6A77-482F-B340-52B90F1DD2D9}"

$keys = @(
    "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Capture\$captureId",
    "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\$renderId"
)

foreach ($keyPath in $keys) {
    Write-Host "Checking $keyPath..." -ForegroundColor Cyan
    try {
        $val = Get-ItemProperty -Path $keyPath -Name "DeviceState"
        Write-Host "Current State: $($val.DeviceState)"
        
        # 1 = Active, 2 = Disabled
        if ($val.DeviceState -ne 268435457) { # Sometimes it's a large number or just 1. 0x10000001 is disabled by user? Or just 1 is active.
             # Standard values: 1 (Active), 2 (Disabled)
             
             # Try to set to 0x00000002 (Disabled)
             Set-ItemProperty -Path $keyPath -Name "DeviceState" -Value 268435457 -ErrorAction Stop # 0x10000001 (Disabled by user)
             
             Write-Host "Successfully set DeviceState to Disabled (268435457)." -ForegroundColor Green
        } else {
             Write-Host "Already disabled." -ForegroundColor Yellow
        }
    }
    catch {
        Write-Error "Failed to modify registry: $_"
        Write-Host "Attempting to take ownership..." -ForegroundColor Magenta
        
        # Simple ACL fix attempt
        $acl = Get-Acl $keyPath
        $rule = New-Object System.Security.AccessControl.RegistryAccessRule ("Administrators","FullControl","Allow")
        $acl.SetAccessRule($rule)
        try {
            Set-Acl -Path $keyPath -AclObject $acl
            Write-Host "ACL Updated. Retrying write..."
            Set-ItemProperty -Path $keyPath -Name "DeviceState" -Value 268435457
            Write-Host "Success after ACL fix!" -ForegroundColor Green
        } catch {
            Write-Error "Could not change permissions. You might need SYSTEM access. $_"
        }
    }
}

# Restart Audio Service to apply changes
Write-Host "Restarting Audio Service..." -ForegroundColor Cyan
Restart-Service "Audiosrv" -Force
