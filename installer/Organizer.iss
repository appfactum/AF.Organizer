; =============================================================================
;  Organizer – Setup-Skript für Inno Setup 7
;  Wird bei jedem Release-Build automatisch kompiliert: Post-Build-Ereignis
;  (Target "PostBuild" in Organizer.csproj). ISCC.exe wird dabei ausschließlich
;  über die Umgebungsvariable INNOSETUP_ISCC gefunden. Manuell:
;    "%INNOSETUP_ISCC%" /DAppVersion=1.2.0 /DSourceDir=<publish-Ordner> installer\Organizer.iss
;  Die Datei ist UTF-8 mit BOM gespeichert (Inno Setup 7 bricht bei ungültigen
;  Zeichen im Code-Page-Modus ab).
; =============================================================================

#if Ver < EncodeVer(7, 0, 0)
  #error Dieses Skript benötigt Inno Setup 7 oder neuer (INNOSETUP_ISCC auf die ISCC.exe von Inno Setup 7 setzen).
#endif

#ifndef AppVersion
  #define AppVersion "1.2.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\src\Organizer\bin\Release\dist-publish"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts\setup"
#endif

#define AppName      "Organizer"
#define AppExe       "Organizer.exe"
#ifndef AppPublisher
  #define AppPublisher "Heiko Müller, Softwareentwicklung"
#endif
#ifndef AppCopyright
  #define AppCopyright "© 2026 Heiko Müller, Softwareentwicklung"
#endif
#define Assets       "..\assets"

; ffmpeg.exe muss in der veröffentlichten Anwendung liegen (tools\Get-FFmpeg.ps1)
#if !FileExists(AddBackslash(SourceDir) + "ffmpeg\ffmpeg.exe")
  #error ffmpeg.exe fehlt in SourceDir\ffmpeg – bitte zuerst tools\Get-FFmpeg.ps1 ausführen und neu erstellen.
#endif

[Setup]
; Nicht ändern – identifiziert die Installation für Updates/Deinstallation
AppId={{8F2C6B1E-4A7D-4C3B-9E51-2D7A6F0C9B13}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppCopyright={#AppCopyright}
VersionInfoVersion={#AppVersion}
VersionInfoCompany={#AppPublisher}
VersionInfoCopyright={#AppCopyright}
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppVersion}
VersionInfoDescription={#AppName} Setup

DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}

; Installation für alle Benutzer (Admin) oder nur für den aktuellen Benutzer – Auswahl im Setup
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog

; 64-Bit: 64-Bit-Installer (neu in Inno Setup 7) für eine 64-Bit-Anwendung (Firebird Embedded x64, ffmpeg x64)
SetupArchitecture=x64
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0

OutputDir={#OutputDir}
OutputBaseFilename=Organizer-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes

; Gestaltung – Bilder in mehreren Auflösungen für HighDPI (100 % … 200 %)
WizardStyle=modern
SetupIconFile={#Assets}\icon\Organizer.ico
WizardImageFile={#Assets}\setup\wizard-100.bmp,{#Assets}\setup\wizard-125.bmp,{#Assets}\setup\wizard-150.bmp,{#Assets}\setup\wizard-175.bmp,{#Assets}\setup\wizard-200.bmp
WizardSmallImageFile={#Assets}\setup\wizard-small-100.bmp,{#Assets}\setup\wizard-small-125.bmp,{#Assets}\setup\wizard-small-150.bmp,{#Assets}\setup\wizard-small-175.bmp,{#Assets}\setup\wizard-small-200.bmp
WizardImageStretch=yes

; Laufende Instanz vor dem Aktualisieren schließen
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "german";  MessagesFile: "compiler:Languages\German.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; Komplette, eigenständige Anwendung inkl. .NET-Laufzeit und Firebird Embedded (Unterordner "firebird")
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb,firebird.log,\ffmpeg\*"
; FFmpeg (statisches LGPL-Build, x64) mit Lizenztext – ausdrücklich, damit es nie stillschweigend fehlt
Source: "{#SourceDir}\ffmpeg\ffmpeg.exe"; DestDir: "{app}\ffmpeg"; Flags: ignoreversion
Source: "{#SourceDir}\ffmpeg\*.txt"; DestDir: "{app}\ffmpeg"; Flags: ignoreversion skipifsourcedoesntexist

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}";  Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

; Hinweis: Organizer-Dateien (*.fdb) und Einstellungen liegen im Benutzerprofil
; (%LOCALAPPDATA%\Organizer, %APPDATA%\Organizer) und bleiben bei der Deinstallation erhalten.
