[CmdletBinding()]
param(
    [switch]$Install,
    [switch]$Run
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
if (-not $root) { $root = Split-Path -Parent $MyInvocation.MyCommand.Path }
if ($Run -and -not $Install) { throw "-Run requires -Install." }

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$appInfoPath = Join-Path $root "src\AppInfo.cs"
$appInfoText = [System.IO.File]::ReadAllText($appInfoPath, [System.Text.Encoding]::UTF8)
$match = [regex]::Match($appInfoText, 'Version\s*=\s*"([0-9]+\.[0-9]+\.[0-9]+)"')
if (-not $match.Success) { throw "Cannot read product version from src\AppInfo.cs." }
$version = $match.Groups[1].Value

$icon = Join-Path $root "app.ico"
$srcDir = Join-Path $root "src"
$installerDir = Join-Path $root "installer"
$buildDir = Join-Path $root "_build"
$distDir = Join-Path $root "dist"

$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (-not (Test-Path $csc)) { throw ".NET Framework 4.x C# compiler was not found." }
$frameworkDir = Split-Path -Parent $csc

if (Test-Path $buildDir) { Remove-Item $buildDir -Recurse -Force }
if (Test-Path $distDir) { Remove-Item $distDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $buildDir | Out-Null
New-Item -ItemType Directory -Force -Path $distDir | Out-Null

function Get-FrameworkRefs([string[]]$names) {
    $refs = @()
    foreach ($name in $names) {
        $path = Join-Path $frameworkDir $name
        if (-not (Test-Path $path)) { throw "Framework reference not found: $path" }
        $refs += "/r:$path"
    }
    return $refs
}

function Write-AssemblyInfo([string]$path, [string]$title, [string]$description, [string]$version) {
    $text = @"
using System.Reflection;
using System.Runtime.InteropServices;

[assembly: AssemblyTitle("$title")]
[assembly: AssemblyDescription("$description")]
[assembly: AssemblyCompany("AnninF1sh")]
[assembly: AssemblyProduct("CrosshairWidget")]
[assembly: AssemblyCopyright("Copyright (c) 2026 AnninF1sh")]
[assembly: ComVisible(false)]
[assembly: AssemblyVersion("$version.0")]
[assembly: AssemblyFileVersion("$version.0")]
[assembly: AssemblyInformationalVersion("$version")]
"@
    [System.IO.File]::WriteAllText($path, $text, $utf8NoBom)
}

Write-Host "== CrosshairWidget $version =="

# 1. Application
Write-Host "[1/5] Compiling CrosshairWidget.exe ..."
$appDir = Join-Path $buildDir "app"
New-Item -ItemType Directory -Force -Path $appDir | Out-Null
$appOut = Join-Path $appDir "CrosshairWidget.exe"
$appSources = @(Get-ChildItem -LiteralPath $srcDir -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName })
$appRefs = Get-FrameworkRefs @("System.Windows.Forms.dll", "System.Drawing.dll", "System.Web.Extensions.dll")
$appArgs = @(
    "/nologo", "/target:winexe", "/platform:anycpu", "/optimize+", "/debug-", "/codepage:65001",
    "/out:$appOut", "/win32icon:$icon", "/win32manifest:$srcDir\app.manifest"
) + $appRefs + $appSources
& $csc @appArgs
if ($LASTEXITCODE -ne 0) { throw "Application compilation failed." }

# 2. Uninstaller (also packaged into the installed copy)
Write-Host "[2/5] Compiling Uninstall.exe ..."
$payloadDir = Join-Path $buildDir "payload"
New-Item -ItemType Directory -Force -Path $payloadDir | Out-Null
$uninstallerOut = Join-Path $payloadDir "Uninstall.exe"
$uninstallerInfo = Join-Path $buildDir "UninstallerVersion.g.cs"
Write-AssemblyInfo $uninstallerInfo "CrosshairWidget Uninstaller" "Uninstall CrosshairWidget" $version
$uninstallerSources = @(
    (Join-Path $installerDir "InstallerCommon.cs"),
    (Join-Path $installerDir "Uninstaller.cs"),
    $uninstallerInfo
)
$uninstallerRefs = Get-FrameworkRefs @("System.Windows.Forms.dll")
$uninstallerArgs = @(
    "/nologo", "/target:winexe", "/platform:anycpu", "/optimize+", "/debug-", "/codepage:65001",
    "/out:$uninstallerOut", "/win32icon:$icon", "/win32manifest:$installerDir\uninstall.manifest"
) + $uninstallerRefs + $uninstallerSources
& $csc @uninstallerArgs
if ($LASTEXITCODE -ne 0) { throw "Uninstaller compilation failed." }

Copy-Item -LiteralPath $appOut -Destination (Join-Path $payloadDir "CrosshairWidget.exe") -Force
Copy-Item -LiteralPath (Join-Path $root "README.md") -Destination (Join-Path $payloadDir "README.md") -Force

# 3. Packages
Write-Host "[3/5] Packaging portable ZIP and installer payload ..."
$payloadZip = Join-Path $buildDir "payload.zip"
Compress-Archive -Path (Join-Path $payloadDir "*") -DestinationPath $payloadZip -CompressionLevel Optimal -Force

$portableParent = Join-Path $buildDir "portable"
$portableDir = Join-Path $portableParent "CrosshairWidget"
New-Item -ItemType Directory -Force -Path $portableDir | Out-Null
Copy-Item -LiteralPath $appOut -Destination (Join-Path $portableDir "CrosshairWidget.exe") -Force
Copy-Item -LiteralPath (Join-Path $root "README.md") -Destination (Join-Path $portableDir "README.md") -Force
$portableZip = Join-Path $distDir "CrosshairWidget-$version-portable.zip"
Compress-Archive -Path $portableDir -DestinationPath $portableZip -CompressionLevel Optimal -Force

# 4. Setup
Write-Host "[4/5] Compiling CrosshairWidgetSetup-$version.exe ..."
$setupOut = Join-Path $distDir "CrosshairWidgetSetup-$version.exe"
$setupInfo = Join-Path $buildDir "SetupVersion.g.cs"
Write-AssemblyInfo $setupInfo "CrosshairWidget Setup" "Install or update CrosshairWidget" $version
$setupSources = @(
    (Join-Path $installerDir "InstallerCommon.cs"),
    (Join-Path $installerDir "Setup.cs"),
    $setupInfo
)
$setupRefs = Get-FrameworkRefs @("System.Windows.Forms.dll", "System.Drawing.dll", "System.IO.Compression.dll")
$setupArgs = @(
    "/nologo", "/target:winexe", "/platform:anycpu", "/optimize+", "/debug-", "/codepage:65001",
    "/out:$setupOut", "/win32icon:$icon", "/win32manifest:$installerDir\setup.manifest",
    "/resource:$payloadZip,CrosshairWidget.Setup.payload.zip"
) + $setupRefs + $setupSources
& $csc @setupArgs
if ($LASTEXITCODE -ne 0) { throw "Setup compilation failed." }

# 5. Checksums and version sanity
Write-Host "[5/5] Generating checksums ..."
$checksumLines = @()
foreach ($artifact in @($setupOut, $portableZip)) {
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $artifact).Hash.ToLowerInvariant()
    $checksumLines += "$hash  $(Split-Path -Leaf $artifact)"
}
[System.IO.File]::WriteAllLines((Join-Path $distDir "SHA256SUMS.txt"), $checksumLines, $utf8NoBom)

$appVersion = (Get-Item -LiteralPath $appOut).VersionInfo
if ($appVersion.FileVersion -ne "$version.0") {
    throw "Application version metadata mismatch: $($appVersion.FileVersion)"
}
$setupVersion = (Get-Item -LiteralPath $setupOut).VersionInfo
if ($setupVersion.FileVersion -ne "$version.0") {
    throw "Setup version metadata mismatch: $($setupVersion.FileVersion)"
}

# The DSH/dev workspace can carry a Low mandatory integrity label. Executables
# inherited from it are then started at Low integrity and the .NET Framework
# refuses to load them. Give our build outputs an explicit High label.
Write-Host "Setting integrity label on build outputs ..."
& icacls $buildDir /setintegritylevel "(OI)(CI)High" /T | Out-Null
if ($LASTEXITCODE -ne 0) { Write-Warning "Could not set High integrity label on $buildDir" }
& icacls $distDir /setintegritylevel "(OI)(CI)High" /T | Out-Null
if ($LASTEXITCODE -ne 0) { Write-Warning "Could not set High integrity label on $distDir" }

Write-Host ""
Write-Host "Build OK: CrosshairWidget $version"
Write-Host "  $setupOut"
Write-Host "  $portableZip"
Write-Host "  $(Join-Path $distDir 'SHA256SUMS.txt')"

if (-not $Install) {
    Write-Host "Run with -Install to install/update into Program Files; add -Run to launch the installed app."
    exit 0
}

Write-Host ""
Write-Host "Installing CrosshairWidget $version (UAC may be requested) ..."
$setupArgsList = @("/quiet")
if ($Run) { $setupArgsList += "/restart" }
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator)
try {
    if ($isAdmin) {
        $psi = New-Object System.Diagnostics.ProcessStartInfo
        $psi.FileName = $setupOut
        $psi.Arguments = ($setupArgsList -join " ")
        $psi.UseShellExecute = $false
        $proc = [System.Diagnostics.Process]::Start($psi)
        if (-not $proc.WaitForExit(120000)) {
            try { $proc.Kill() } catch { }
            throw "Setup timed out."
        }
    } else {
        $proc = Start-Process -FilePath $setupOut -ArgumentList $setupArgsList -Verb RunAs -Wait -PassThru
    }
} catch {
    throw "Could not start the installer: $($_.Exception.Message)"
}
if ($proc.ExitCode -ne 0) {
    throw "Setup failed with exit code $($proc.ExitCode). See $env:LOCALAPPDATA\CrosshairWidget\install.log"
}

$installed = (Get-ItemProperty -LiteralPath "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\CrosshairWidget").InstallLocation
Write-Host "Installed to: $installed"
if ($Run) { Write-Host "CrosshairWidget was restarted from the installed copy." }
