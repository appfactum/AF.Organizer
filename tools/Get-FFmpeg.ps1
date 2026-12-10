<#
.SYNOPSIS
  Lädt ein statisches FFmpeg-Build für Windows x64 und legt ffmpeg.exe samt
  Lizenztext in src\Organizer\ffmpeg ab. Von dort wird es beim Build in die
  Ausgabe kopiert und vom Setup (Inno Setup 7) nach {app}\ffmpeg installiert.

.DESCRIPTION
  Quelle: die automatischen Builds von BtbN (https://github.com/BtbN/FFmpeg-Builds),
  Release "latest". Standard ist das LGPL-Build des Release-Zweigs 9.0:
    ffmpeg-n9.0-latest-win64-lgpl-9.0.zip
  Das LGPL-Build enthält keine GPL-Bibliotheken (z. B. kein libx264/libx265) und darf
  zusammen mit einem nicht quelloffenen Programm weitergegeben werden, sofern der
  Lizenztext beiliegt und auf den Quellcode von FFmpeg verwiesen wird.

.PARAMETER Branch
  FFmpeg-Release-Zweig, z. B. "9.0" oder "8.1"; "master" für das Entwicklungs-Build.

.PARAMETER Variant
  "lgpl" (Standard) oder "gpl". Achtung: Ein GPL-Build unterwirft die Weitergabe
  den Bedingungen der GPL.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools\Get-FFmpeg.ps1
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools\Get-FFmpeg.ps1 -Branch 8.1
#>
param(
    [string]$Branch = "9.0",
    [ValidateSet("lgpl", "gpl")]
    [string]$Variant = "lgpl"
)

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$target = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\src\Organizer\ffmpeg'))

$name = if ($Branch -eq 'master') {
    "ffmpeg-master-latest-win64-$Variant.zip"
} else {
    "ffmpeg-n$Branch-latest-win64-$Variant-$Branch.zip"
}
$url = "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/$name"

$tmp = Join-Path ([IO.Path]::GetTempPath()) ("ffmpeg_" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
try {
    $zip = Join-Path $tmp $name
    Write-Host "Lade $name ..."
    Invoke-WebRequest -Uri $url -OutFile $zip -Headers @{ 'User-Agent' = 'Organizer-Setup' } -UseBasicParsing

    $extract = Join-Path $tmp 'kit'
    Expand-Archive -Path $zip -DestinationPath $extract

    $exe = Get-ChildItem $extract -Recurse -Filter ffmpeg.exe | Select-Object -First 1
    if (-not $exe) { throw "ffmpeg.exe wurde im Archiv nicht gefunden." }
    $license = Get-ChildItem $extract -Recurse -Filter 'LICENSE*' | Select-Object -First 1

    if (Test-Path $target) { Remove-Item $target -Recurse -Force }
    New-Item -ItemType Directory -Path $target | Out-Null
    Copy-Item $exe.FullName (Join-Path $target 'ffmpeg.exe')
    if ($license) { Copy-Item $license.FullName (Join-Path $target 'LICENSE.txt') }

    # Herkunft festhalten (für Lizenzhinweise und spätere Updates)
    $version = (& (Join-Path $target 'ffmpeg.exe') -hide_banner -version | Select-Object -First 1)
    @(
        "FFmpeg – mitgeliefert mit Organizer"
        "Version:  $version"
        "Variante: $Variant (statisch, Windows x64)"
        "Quelle:   $url"
        "Quellcode von FFmpeg: https://ffmpeg.org/download.html"
        "Geladen:  $(Get-Date -Format 'yyyy-MM-dd HH:mm')"
    ) | Set-Content -Path (Join-Path $target 'SOURCE.txt') -Encoding UTF8

    Write-Host ""
    Write-Host "ffmpeg.exe liegt jetzt in:" -ForegroundColor Green
    Write-Host "  $target"
    Write-Host "  $version"
}
finally {
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
