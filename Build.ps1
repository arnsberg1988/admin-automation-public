param([string] $Output = (Join-Path $PSScriptRoot 'AdminAutomation.exe'))

$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$source = Join-Path $PSScriptRoot 'AdminAutomation.cs'
$window = Join-Path $PSScriptRoot 'AdminWindow.cs'
$iso = Join-Path $PSScriptRoot 'WindowsIso.cs'
$isoWindow = Join-Path $PSScriptRoot 'IsoWindow.cs'
$isoMaintenance = Join-Path $PSScriptRoot 'IsoMaintenance.cs'
$microsoftMedia = Join-Path $PSScriptRoot 'MicrosoftMedia.cs'
$isoChecksums = Join-Path $PSScriptRoot 'IsoChecksums26H2.tsv'
$manifest = Join-Path $PSScriptRoot 'AdminAutomation.manifest'
$icon = Join-Path $PSScriptRoot 'AdminAutomation.ico'

& $compiler /nologo /codepage:65001 /warn:4 /warnaserror+ /optimize+ /target:winexe /platform:anycpu `
    /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll `
    "/win32manifest:$manifest" `
    "/resource:$isoChecksums,AdminAutomation.IsoChecksums26H2.tsv" "/win32icon:$icon" "/out:$Output" `
    $source $window $iso $isoWindow $isoMaintenance $microsoftMedia
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE." }
