param(
  [string]$Output = (Join-Path $PSScriptRoot '..\native\ScreenshotOverlay.exe')
)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path (Join-Path $PSScriptRoot '..\native\ScreenshotOverlay.cs')).Path
$outputPath = [System.IO.Path]::GetFullPath($Output)
$candidates = @(
  "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe",
  "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
)
$csc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) { throw 'The built-in .NET Framework C# compiler (csc.exe) was not found.' }
$dir = Split-Path -Parent $outputPath
if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
& $csc /nologo /target:exe /optimize+ /codepage:65001 /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "/out:$outputPath" $source
if ($LASTEXITCODE -ne 0) { throw "C# compilation failed with exit code $LASTEXITCODE" }
Write-Output "Built $outputPath"
