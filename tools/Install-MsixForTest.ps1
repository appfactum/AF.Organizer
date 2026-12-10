<#
.SYNOPSIS
  Installiert das MSIX-Paket lokal zum Testen (vor der Store-Einreichung).

.DESCRIPTION
  Der Store signiert das Paket nach der Zertifizierung selbst. Für einen lokalen Test muss es
  aber signiert sein. Dieses Skript
    1. liest den Publisher aus dem Paketmanifest,
    2. erzeugt (einmalig) ein selbstsigniertes Testzertifikat mit genau diesem Publisher,
    3. vertraut ihm auf diesem Rechner (Speicher "Vertrauenswürdige Personen" – benötigt Adminrechte),
    4. signiert eine KOPIE des Pakets (artifacts\msix\test\…) mit signtool und installiert sie.
  Das Original für den Store bleibt unsigniert und unverändert.

.PARAMETER Msix
  Pfad zum .msix (Standard: neuestes Paket in artifacts\msix).

.EXAMPLE
  # PowerShell als Administrator:
  powershell -ExecutionPolicy Bypass -File tools\Install-MsixForTest.ps1

.NOTES
  Alternative ohne Zertifikat (Windows-Entwicklermodus aktiv):
    Add-AppxPackage -Register src\Organizer\bin\Release\msix-layout\AppxManifest.xml
#>
param(
    [string]$Msix
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')

if (-not $Msix) {
    $Msix = Get-ChildItem (Join-Path $root 'artifacts\msix') -Filter *.msix -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName
    if (-not $Msix) { throw "Kein MSIX-Paket in artifacts\msix gefunden. Zuerst im Release-Modus erstellen." }
}
$Msix = (Resolve-Path $Msix).Path

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) { throw "Bitte PowerShell als Administrator starten (zum Vertrauen des Testzertifikats)." }

# 1. Publisher aus dem Manifest lesen
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($Msix)
try {
    $reader = New-Object IO.StreamReader($zip.GetEntry('AppxManifest.xml').Open())
    [xml]$manifest = $reader.ReadToEnd()
    $reader.Close()
} finally { $zip.Dispose() }
$publisher = $manifest.Package.Identity.Publisher
Write-Host "Paket:     $($manifest.Package.Identity.Name) $($manifest.Package.Identity.Version)"
Write-Host "Publisher: $publisher"

# 2. Testzertifikat suchen oder anlegen (Codesignatur, Subject = Publisher)
$cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq $publisher -and $_.HasPrivateKey } |
        Sort-Object NotAfter -Descending | Select-Object -First 1
if (-not $cert) {
    Write-Host "Erzeuge Testzertifikat …"
    $cert = New-SelfSignedCertificate -Type Custom -Subject $publisher -KeyUsage DigitalSignature `
        -FriendlyName "Organizer MSIX Test" -CertStoreLocation Cert:\CurrentUser\My `
        -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}")
}

# 3. Zertifikat auf diesem Rechner vertrauen
$cer = Join-Path $env:TEMP "organizer-msix-test.cer"
Export-Certificate -Cert $cert -FilePath $cer | Out-Null
Import-Certificate -FilePath $cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
Remove-Item $cer

# 4. Kopie signieren und installieren
$signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\signtool.exe" -ErrorAction SilentlyContinue |
            Sort-Object FullName | Select-Object -Last 1 -ExpandProperty FullName
if (-not $signtool) { throw "signtool.exe (Windows SDK) nicht gefunden." }

$testDir = Join-Path (Split-Path $Msix) 'test'
New-Item -ItemType Directory -Force -Path $testDir | Out-Null
$testMsix = Join-Path $testDir (Split-Path $Msix -Leaf)
Copy-Item $Msix $testMsix -Force

& $signtool sign /fd SHA256 /sha1 $cert.Thumbprint $testMsix
if ($LASTEXITCODE -ne 0) { throw "Signieren fehlgeschlagen." }

Add-AppxPackage -Path $testMsix -ForceApplicationShutdown
Write-Host ""
Write-Host "Installiert. Start über das Startmenü: 'Organizer'." -ForegroundColor Green
Write-Host "Deinstallieren: Get-AppxPackage *$($manifest.Package.Identity.Name)* | Remove-AppxPackage"
