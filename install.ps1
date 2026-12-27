$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot 'AsusBatteryCare.exe'
if (-not (Test-Path $exe)) {
    & (Join-Path $PSScriptRoot 'build.ps1')
}

# Register logon auto-apply task (no admin privileges required)
$action = New-ScheduledTaskAction -Execute $exe -Argument '--apply' -WorkingDirectory $PSScriptRoot
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $env:USERNAME
$trigger.Delay = 'PT15S'
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable
Register-ScheduledTask -TaskName 'ASUS-Battery-Care-Auto' -Action $action -Trigger $trigger -Settings $settings -Description 'Auto-apply ASUS battery charge limit on logon' -Force | Out-Null

# Create Start Menu shortcut
$lnkPath = Join-Path ([Environment]::GetFolderPath('Programs')) 'ASUS Battery Care.lnk'
$wsh = New-Object -ComObject WScript.Shell
$sc = $wsh.CreateShortcut($lnkPath)
$sc.TargetPath = $exe
$sc.WorkingDirectory = $PSScriptRoot
$sc.Description = 'Toggle ASUS Battery Care Mode (80% / 100%)'
if (Test-Path 'C:\Windows\System32\powercpl.dll') { $sc.IconLocation = 'C:\Windows\System32\powercpl.dll,0' }
$sc.Save()

# Apply 80% immediately
$p = Start-Process -FilePath $exe -ArgumentList '80' -Wait -PassThru
if ($p.ExitCode -ne 0) {
    Write-Warning "Failed to apply 80% limit (exit code $($p.ExitCode)). Make sure ASUS System Control Interface (ATKACPI) driver is installed."
} else {
    Write-Host "Installed! 80% Battery Care Mode is active and will auto-apply on logon."
}
