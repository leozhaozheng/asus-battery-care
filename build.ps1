$ErrorActionPreference = 'Stop'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    throw "Built-in .NET Framework C# compiler not found at $csc"
}

$src = Join-Path $PSScriptRoot 'AsusBatteryCare.cs'
$out = Join-Path $PSScriptRoot 'AsusBatteryCare.exe'

& $csc /nologo /optimize+ /target:winexe /utf8output /codepage:65001 `
    /reference:System.Windows.Forms.dll `
    /reference:System.Drawing.dll `
    /out:$out $src

if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Write-Host "Built: $out ($((Get-Item $out).Length) bytes)"
