<#
.SYNOPSIS
  Builds AutoDialer.exe and packs it into an MSIX package for the Microsoft Store.

.DESCRIPTION
  1. Builds the exe with build.bat
  2. Downloads Microsoft's packaging tools (makeappx/makepri, NuGet package
     Microsoft.Windows.SDK.BuildTools) into tools\ the first time
  3. Lays out exe + manifest + logos in dist\layout
  4. Writes dist\AutoDialer_<version>_x64.msix

  The .msix is unsigned. That is what Partner Center expects: the Store signs it.

  Package identity comes from packaging\identity.json. For a Store upload, copy the
  values from Partner Center > your app > Product management > Product identity.
  The version comes from AssemblyVersion in src\AutoDialer.cs.

.PARAMETER Install
  Also registers dist\layout on this PC so you can test the packaged app
  (startup task, Start menu entry, uninstall). Needs Developer Mode:
  Settings > System > For developers. Remove it from Start menu > right-click > Uninstall.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File packaging\package.ps1
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File packaging\package.ps1 -Install
#>
param([switch]$Install)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$dist = Join-Path $root 'dist'
$layout = Join-Path $dist 'layout'

# ---- identity + version ------------------------------------------------
$id = Get-Content (Join-Path $PSScriptRoot 'identity.json') -Raw | ConvertFrom-Json
foreach ($k in 'IdentityName', 'Publisher', 'PublisherDisplayName', 'DisplayName') {
    if ([string]::IsNullOrWhiteSpace($id.$k)) { throw "identity.json: '$k' is empty." }
}

$src = Get-Content (Join-Path $root 'src\AutoDialer.cs') -Raw
if ($src -notmatch 'AssemblyVersion\("(\d+)\.(\d+)\.(\d+)\.(\d+)"\)') { throw 'AssemblyVersion not found in src\AutoDialer.cs' }
if ($Matches[4] -ne '0') { throw "The Store needs the last version number to be 0 (found $($Matches[0])). Use e.g. 1.0.1.0." }
$version = "$($Matches[1]).$($Matches[2]).$($Matches[3]).0"
if ($Matches[1] -eq '0') { throw 'The first version number must be 1 or higher.' }

# ---- packaging tools ---------------------------------------------------
$btVersion = '10.0.28000.3231'
$btDir = Join-Path $root "tools\sdk-buildtools\$btVersion"
if (-not (Test-Path $btDir)) {
    Write-Host "Downloading Microsoft.Windows.SDK.BuildTools $btVersion ..."
    New-Item -ItemType Directory -Force $btDir | Out-Null
    $zip = Join-Path $btDir 'buildtools.zip'
    $url = "https://api.nuget.org/v3-flatcontainer/microsoft.windows.sdk.buildtools/$btVersion/microsoft.windows.sdk.buildtools.$btVersion.nupkg"
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest $url -OutFile $zip -UseBasicParsing
    Expand-Archive $zip $btDir -Force
    Remove-Item $zip
}
$bin = Get-ChildItem (Join-Path $btDir 'bin') -Directory | Sort-Object Name | Select-Object -Last 1
$makeappx = Join-Path $bin.FullName 'x64\makeappx.exe'
$makepri = Join-Path $bin.FullName 'x64\makepri.exe'
if (-not (Test-Path $makeappx)) { throw "makeappx.exe not found under $btDir. Delete that folder and run again." }

# ---- build -------------------------------------------------------------
& cmd /c "`"$root\build.bat`" nopause"
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

# ---- layout ------------------------------------------------------------
if (Test-Path $layout) { Remove-Item $layout -Recurse -Force }
New-Item -ItemType Directory -Force (Join-Path $layout 'Assets') | Out-Null
Copy-Item (Join-Path $root 'AutoDialer.exe') $layout
Copy-Item (Join-Path $PSScriptRoot 'Assets\*.png') (Join-Path $layout 'Assets')
Copy-Item (Join-Path $root 'LICENSE') $layout

$manifest = Get-Content (Join-Path $PSScriptRoot 'AppxManifest.xml') -Raw
$values = @{
    IdentityName         = $id.IdentityName
    Publisher            = $id.Publisher
    PublisherDisplayName = $id.PublisherDisplayName
    DisplayName          = $id.DisplayName
    Version              = $version
}
foreach ($k in $values.Keys) {
    $manifest = $manifest.Replace("{{$k}}", [Security.SecurityElement]::Escape([string]$values[$k]))
}
if ($manifest -match '\{\{\w+\}\}') { throw "Unfilled placeholder in AppxManifest.xml: $($Matches[0])" }
[IO.File]::WriteAllText((Join-Path $layout 'AppxManifest.xml'), $manifest, (New-Object Text.UTF8Encoding $false))

# resources.pri: lets Windows pick the right logo size (scale-200, targetsize-32, ...)
$priConfig = Join-Path $dist 'priconfig.xml'
& $makepri createconfig /cf $priConfig /dq en-US /pv 10.0.0 /o | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'makepri createconfig failed.' }
& $makepri new /pr $layout /cf $priConfig /mn (Join-Path $layout 'AppxManifest.xml') /of (Join-Path $layout 'resources.pri') /o | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'makepri new failed.' }

# ---- pack --------------------------------------------------------------
$msix = Join-Path $dist "AutoDialer_${version}_x64.msix"
& $makeappx pack /d $layout /p $msix /o
if ($LASTEXITCODE -ne 0) { throw 'makeappx pack failed.' }
Write-Host ''
Write-Host "Package: $msix"
Write-Host "Identity: $($id.IdentityName) / $($id.Publisher) / v$version"

# ---- optional local test install --------------------------------------
if ($Install) {
    Add-AppxPackage -Register (Join-Path $layout 'AppxManifest.xml') -ForceApplicationShutdown
    Write-Host 'Registered for testing. Find "AutoDialer" in the Start menu.'
}
