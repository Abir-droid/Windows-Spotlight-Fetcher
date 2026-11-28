param(
    [string]$Version = ""
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = (Get-Content (Join-Path $root 'VERSION') -Raw).Trim()
}
$Version = $Version.TrimStart('v', 'V')

# Normalize to 4-part assembly version (X.Y.Z.0) for Win32/CLR metadata
$parts = $Version.Split('.')
while ($parts.Count -lt 3) { $parts += '0' }
$assemblyVersion = "$($parts[0]).$($parts[1]).$($parts[2]).0"

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$distDir = Join-Path $root 'dist'
New-Item -ItemType Directory -Path $distDir -Force | Out-Null

$srcDir = Join-Path $root 'src'
$instDir = Join-Path $root 'installer'
$icoPath = Join-Path $srcDir 'spotlight.ico'

$appAssemblyInfo = Join-Path $distDir 'AppAssemblyInfo.generated.cs'
@"
using System.Reflection;

[assembly: AssemblyTitle("Windows Spotlight Fetcher")]
[assembly: AssemblyDescription("Fetches horizontal Windows Spotlight desktop wallpapers automatically.")]
[assembly: AssemblyProduct("Windows Spotlight Fetcher")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Abir-droid")]
[assembly: AssemblyVersion("$assemblyVersion")]
[assembly: AssemblyFileVersion("$assemblyVersion")]
[assembly: AssemblyInformationalVersion("$Version")]
"@ | Set-Content -Path $appAssemblyInfo -Encoding UTF8

$appExe = Join-Path $distDir 'SpotlightFetcher.exe'
& $csc /nologo /target:winexe /optimize+ `
    "/win32icon:$icoPath" `
    "/win32manifest:$(Join-Path $srcDir 'app.manifest')" `
    "/out:$appExe" `
    /r:System.Windows.Forms.dll `
    /r:System.Drawing.dll `
    /r:System.Runtime.Serialization.dll `
    /r:Microsoft.CSharp.dll `
    (Join-Path $srcDir 'Config.cs') `
    (Join-Path $srcDir 'SpotlightSync.cs') `
    (Join-Path $srcDir 'TaskSchedulerHelper.cs') `
    (Join-Path $srcDir 'MainForm.cs') `
    (Join-Path $srcDir 'Program.cs') `
    $appAssemblyInfo
if ($LASTEXITCODE -ne 0) { throw "Failed compiling SpotlightFetcher.exe (exit $LASTEXITCODE)" }

$setupAssemblyInfo = Join-Path $distDir 'SetupAssemblyInfo.generated.cs'
@"
using System.Reflection;

[assembly: AssemblyTitle("Windows Spotlight Fetcher Setup")]
[assembly: AssemblyDescription("Installer for Windows Spotlight Fetcher")]
[assembly: AssemblyProduct("Windows Spotlight Fetcher")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Abir-droid")]
[assembly: AssemblyVersion("$assemblyVersion")]
[assembly: AssemblyFileVersion("$assemblyVersion")]
[assembly: AssemblyInformationalVersion("$Version")]
"@ | Set-Content -Path $setupAssemblyInfo -Encoding UTF8

$setupExe = Join-Path $distDir 'SpotlightFetcher-Setup.exe'
& $csc /nologo /target:winexe /optimize+ `
    "/win32icon:$icoPath" `
    "/win32manifest:$(Join-Path $instDir 'installer.manifest')" `
    "/resource:$appExe,SpotlightFetcher.exe" `
    "/resource:$icoPath,spotlight.ico" `
    "/out:$setupExe" `
    /r:System.Windows.Forms.dll `
    /r:System.Drawing.dll `
    /r:Microsoft.CSharp.dll `
    (Join-Path $instDir 'InstallerProgram.cs') `
    $setupAssemblyInfo
if ($LASTEXITCODE -ne 0) { throw "Failed compiling SpotlightFetcher-Setup.exe (exit $LASTEXITCODE)" }

Remove-Item $appAssemblyInfo, $setupAssemblyInfo -Force -ErrorAction SilentlyContinue

$portableStage = Join-Path $distDir 'portable_stage'
if (Test-Path $portableStage) { Remove-Item $portableStage -Recurse -Force }
New-Item -ItemType Directory -Path $portableStage -Force | Out-Null
Copy-Item $appExe, (Join-Path $root 'README.md'), (Join-Path $root 'LICENSE') -Destination $portableStage -Force
$portableZip = Join-Path $distDir "SpotlightFetcher-v$Version-portable.zip"
if (Test-Path $portableZip) { Remove-Item $portableZip -Force }
Compress-Archive -Path "$portableStage\*" -DestinationPath $portableZip -Force
Remove-Item $portableStage -Recurse -Force

Write-Output "Build complete (v$Version):"
Get-Item $appExe, $setupExe, $portableZip | Select-Object Name, Length | Format-Table -AutoSize
