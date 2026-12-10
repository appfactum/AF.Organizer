<#
.SYNOPSIS
  Lädt Firebird (Windows x64, ZIP-Kit) von GitHub und legt die für den
  Embedded-Betrieb nötigen Dateien in src\Organizer\firebird ab.

.PARAMETER Major
  Firebird-Hauptversion (Standard: 5).

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools\Get-FirebirdEmbedded.ps1
#>
param(
    [string]$Major = "5"
)

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$target = Join-Path $PSScriptRoot '..\src\Organizer\firebird'
$target = [IO.Path]::GetFullPath($target)

Write-Host "Suche aktuelles Firebird $Major.x Release auf GitHub ..."
$headers  = @{ 'User-Agent' = 'Organizer-Setup' }
$releases = Invoke-RestMethod -Uri 'https://api.github.com/repos/FirebirdSQL/firebird/releases?per_page=60' -Headers $headers
$release  = $releases |
    Where-Object { -not $_.prerelease -and -not $_.draft -and $_.tag_name -like "v$Major.*" } |
    Select-Object -First 1
if (-not $release) { throw "Kein Firebird-$Major-Release gefunden." }

$asset = $release.assets |
    Where-Object { $_.name -match '-windows-x64\.zip$' } |
    Select-Object -First 1
if (-not $asset) { throw "Im Release $($release.tag_name) wurde kein windows-x64 ZIP gefunden." }

$tmp = Join-Path ([IO.Path]::GetTempPath()) ("fb_" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
$zip = Join-Path $tmp $asset.name

Write-Host "Lade $($asset.name) ($([Math]::Round($asset.size / 1MB, 1)) MB) ..."
Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $zip -Headers $headers

$extract = Join-Path $tmp 'kit'
Expand-Archive -Path $zip -DestinationPath $extract

# Nicht benötigte Teile für den Embedded-Betrieb entfernen
foreach ($dir in 'include','lib','examples','help','misc','system32') {
    $p = Join-Path $extract $dir
    if (Test-Path $p) { Remove-Item $p -Recurse -Force }
}
# Dokumentation entfernen, Lizenztexte (IDPL/IPL) aber für die Weitergabe behalten
$doc = Join-Path $extract 'doc'
if (Test-Path $doc) {
    Get-ChildItem $doc | Where-Object { $_.Name -notmatch 'licen' } | Remove-Item -Recurse -Force
}
Get-ChildItem $extract -Filter *.exe | Remove-Item -Force
Get-ChildItem $extract -Filter *.bat | Remove-Item -Force

if (Test-Path $target) { Remove-Item $target -Recurse -Force }
New-Item -ItemType Directory -Path $target | Out-Null
Copy-Item -Path (Join-Path $extract '*') -Destination $target -Recurse -Force

Remove-Item $tmp -Recurse -Force

# Nur die Embedded-Engine verwenden. Standard ist "Remote, Engine13, Loopback" – dann
# versucht fbclient zuerst einen lokal installierten Firebird-Server (XNET) zu erreichen,
# was mit "unavailable database" scheitern kann.
$conf = Join-Path $target 'firebird.conf'
$lines = if (Test-Path $conf) { @(Get-Content $conf) } else { @() }
foreach ($kv in @(@('Providers','Engine13'), @('ServerMode','Super'))) {
    $key = $kv[0]; $value = $kv[1]
    $found = $false
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match "^\s*$key\s*=") { $lines[$i] = "$key = $value"; $found = $true }
    }
    if (-not $found) { $lines += ''; $lines += '# Organizer: Embedded-Betrieb'; $lines += "$key = $value" }
}
Set-Content -Path $conf -Value $lines -Encoding ASCII

if (-not (Test-Path (Join-Path $target 'fbclient.dll'))) { throw "fbclient.dll fehlt nach dem Entpacken." }
if (-not (Test-Path (Join-Path $target 'plugins\engine13.dll'))) { Write-Warning "plugins\engine13.dll nicht gefunden – Embedded-Betrieb nicht möglich." }

Write-Host ""
Write-Host "Firebird $($release.tag_name) Embedded liegt jetzt in:" -ForegroundColor Green
Write-Host "  $target"
