$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot 'AsusBatteryCare.exe'
if (Test-Path $exe) {
    Start-Process -FilePath $exe -ArgumentList '100' -Wait
}

Unregister-ScheduledTask -TaskName 'ASUS-Battery-Care-Auto' -Confirm:$false -ErrorAction SilentlyContinue

foreach ($name in @('ASUS Battery Care.lnk', 'ASUS 电池保养模式.lnk')) {
    $lnk = Join-Path ([Environment]::GetFolderPath('Programs')) $name
    if (Test-Path $lnk) { Remove-Item $lnk -Force }
}

Write-Host "Uninstalled scheduled task and Start Menu shortcut, and restored 100% charging."
