![Organizer](assets/header/banner-1200x300.png)

# Organizer – Ringbuch-Organizer im Stil von Lotus Organizer

WPF-Anwendung (C#, .NET 10) mit Firebird 5 **Embedded** als Datenbank.
Die Oberfläche bildet das klassische Ringbuch nach: Ledereinband, zwei Papierseiten mit
Ringbindung, farbige Register, die beim Blättern von rechts nach links wandern, und
Eselsohren zum Umblättern.

## Screenshots

### Kalender
<picture>
  <img src="docs/screenshot1.png" alt="Kalender" width="100%">
</picture> 

### Jahresplanung
<picture>
  <img src="docs/screenshot2.png" alt="Planer" width="100%">
</picture> 

### Aufgaben
<picture>
  <img src="docs/screenshot3.png" alt="Aufgaben" width="100%">
</picture> 


## Bereiche (Register)

| Register | Funktionen |
|---|---|
| **Kalender** | Tagesansicht (2 Tage, Stundenraster), Wochenansicht (Mo–Mi links, Do–So rechts), Monatsansicht mit Tagesdetails; Serientermine (täglich/wöchentlich/monatlich/jährlich); Erinnerungen mit Signalton; Termine und Aufgaben per **Drag & Drop** verschieben; Feiertage, Jahrestage, Geburtstage und fällige Aufgaben erscheinen automatisch |
| **Aufgaben** | Offene Aufgaben links (gruppiert nach Status, Priorität oder Kategorie), erledigte rechts; Abhaken per Checkbox; Überfälliges in Rot |
| **Adressen** | Karteikarten mit A–Z-Buchstabenregister, Schnellsuche, klickbare E-Mail/Web/Telefon-Links, vCard-Export |
| **Planer** | Jahresübersicht (Jan–Jun / Jul–Dez), Zeiträume mit Kennzeichnungen (Urlaub, Reise, Konferenz …) per **Ziehen mit der Maus** markieren; Kennzeichnung **„Eigene“** mit frei wählbarer Farbe |
| **Notizbuch** | Inhaltsverzeichnis + linierte Seiten, automatisches Speichern, Seiten umsortieren |
| **Jahrestage** | Jährlich wiederkehrende Ereignisse, Monat für Monat, inkl. Jahreszählung; Geburtstage aus den Adressen werden übernommen |

### Verknüpfungen

Jeder Eintrag (Termin, Aufgabe, Adresse, Planer-Zeitraum, Notizseite, Jahrestag) hat einen
**Verknüpfungspunkt** (Kettensymbol). Gibt es Verknüpfungen, zeigt er ihre Anzahl.

- **Verknüpfen:** Symbol anklicken, Maustaste halten und auf den Verknüpfungspunkt eines anderen
  Eintrags ziehen. Unterwegs kurz auf einem **Register** verweilen wechselt den Bereich, auf einem
  **Eselsohr** wird (wiederholt) geblättert, auf einem **Buchstaben** im Adressbuch dieser aufgeschlagen;
  am oberen/unteren Rand einer Liste wird automatisch gescrollt. Im Planer kann auch direkt auf einen
  farbigen Balken gezogen werden.
- **Anzeigen:** einfacher Klick auf das Symbol öffnet ein Popup mit allen verknüpften Einträgen.
  Ein Klick auf einen Eintrag springt im Organizer dorthin und markiert ihn; „×“ löst die Verknüpfung.
- Wird ein Eintrag gelöscht, werden seine Verknüpfungen mit entfernt (Tabelle `LINKS`).

### Export und Import zwischen Organizern

**Datei → Bereiche exportieren…** (Strg+E) schreibt die ausgewählten Bereiche – Termine, Aufgaben,
Adressen, Planer, Notizbuch, Jahrestage – in eine Austauschdatei **`*.orgx`** (JSON, UTF-8), optional
mit den Verknüpfungen zwischen den exportierten Einträgen.
**Datei → Bereiche importieren…** (Strg+I) liest sie in einen anderen (oder denselben) Organizer ein.

Jeder Eintrag besitzt eine **organizer-übergreifende Kennung (GUID, Spalte `UID`)** und einen
**Änderungszeitpunkt (`MODIFIED_TS`)**. Beim Import wird über die Kennung erkannt, ob ein Eintrag schon
vorhanden ist; der Dialog zeigt vorab je Bereich „x neu, y vorhanden“. Für vorhandene Einträge wählbar:

| Modus | Verhalten |
|---|---|
| aktualisieren, wenn neuer *(Standard)* | überschreibt nur, wenn der importierte Stand später geändert wurde – geeignet zum Abgleich in beide Richtungen |
| immer überschreiben | übernimmt den importierten Stand ohne Rücksicht auf das Datum |
| nur neue hinzufügen | vorhandene Einträge bleiben unverändert |

Verknüpfungen werden angelegt, wenn beide Einträge im Ziel-Organizer vorhanden sind. Lokale Zustände
(z. B. ob eine Erinnerung schon angezeigt wurde, Reihenfolge der Notizbuchseiten) bleiben erhalten.
Ältere Organizer-Dateien werden beim Öffnen automatisch nachgerüstet: Vorhandene Einträge erhalten dabei eine GUID.

> Hinweise: Die Austauschdatei ist **nicht verschlüsselt**. Gelöschte Einträge werden nicht übertragen –
> ein Eintrag, der im Ziel gelöscht wurde, wird beim nächsten Import wieder angelegt.
> Eine Sicherungskopie (Datei → Sicherungskopie) behält die Kennungen; ein Abgleich zwischen Original
> und Kopie ist daher möglich.

### Kennwortschutz

Beim Anlegen einer Organizer-Datei kann optional ein Kennwort vergeben werden; geschützte Dateien
werden erst nach Eingabe des Kennworts geöffnet (max. 5 Versuche). Die Statuszeile zeigt
„Kennwortgeschützt“ bzw. „Kein Kennwort“ – ein Klick darauf (oder Datei → Kennwort ändern…)
öffnet den Dialog zum Festlegen, Ändern oder Entfernen.

Gespeichert wird nur ein PBKDF2-SHA256-Hash (210.000 Iterationen, zufälliges Salt) in der Tabelle
`SETTINGS` der Datei. **Wichtig:** Das ist ein Schutz auf Anwendungsebene. Die `.fdb`-Datei selbst
wird nicht verschlüsselt – mit Firebird-Werkzeugen (isql, FlameRobin) lässt sie sich weiterhin öffnen.
Echte Verschlüsselung würde ein Firebird-Database-Crypt-Plugin erfordern.

### Supertooltips

Alle Bedienelemente zeigen gestaltete Tooltips mit Überschrift, Tastenkürzel, Beschreibung und Tipp.
In XAML: `ToolTip="{c:Tip Title=…, Keys=…, Text='…', Tip='…'}"`, im Code: `new SuperTip(…)`.

Blättern (Eselsohren, Bild↑/↓, Werkzeugkasten, Verweilen beim Ziehen) wird als **umschlagende Seite**
animiert; ist in Windows „Animationen anzeigen“ ausgeschaltet, wird ohne Animation geblättert.

Dazu: Volltextsuche über alle Bereiche (Strg+F), mehrere Organizer-Dateien (Datei → Neu/Öffnen),
Sicherungskopie, Tastenkürzel (Strg+1…6, Strg+N, F2, Entf, Bild↑/↓, Strg+T).

## Voraussetzungen

- Windows 10/11 x64
- .NET 10 SDK (bzw. Visual Studio 2026) – nur zum Entwickeln. Organizer ist eine **eigenständige Anwendung** (self-contained, win-x64): jeder Build bringt die .NET-Laufzeit mit, Anwender brauchen kein installiertes .NET.
- Firebird 5 Embedded-Dateien und ffmpeg.exe (werden per Skript geholt, siehe unten)
- Für das Setup: **Inno Setup 7** und die Umgebungsvariable `INNOSETUP_ISCC`

## Einrichten und starten

```powershell
# 1. Firebird-Embedded-Dateien nach src\Organizer\firebird laden (einmalig)
powershell -ExecutionPolicy Bypass -File tools\Get-FirebirdEmbedded.ps1

# 2. ffmpeg.exe nach src\Organizer\ffmpeg laden (einmalig; statisches LGPL-Build 9.0, x64)
powershell -ExecutionPolicy Bypass -File tools\Get-FFmpeg.ps1

# 3. Bauen und starten
dotnet run --project src\Organizer
```

Oder `Organizer.slnx` in Visual Studio öffnen und starten.

Das Skript lädt das offizielle Firebird-5-ZIP-Kit (windows-x64) von GitHub und legt
`fbclient.dll`, `plugins\engine13.dll`, ICU-Bibliotheken, `firebird.msg` usw. in
`src\Organizer\firebird`. Beim Build wird dieser Ordner ins Ausgabeverzeichnis kopiert –
ein installierter Firebird-Server ist **nicht** nötig.

Falls kein Internetzugang besteht: das ZIP-Kit manuell von
<https://github.com/FirebirdSQL/firebird/releases> laden und den Inhalt nach
`src\Organizer\firebird` entpacken (mindestens `fbclient.dll`, `plugins\`, `intl\`,
`icu*.dll`, `firebird.msg`, `firebird.conf`, `msvcp140.dll`, `vcruntime140*.dll`).

## Setup (Inno Setup 7)

Bei jedem **Release-Build** – in Visual Studio Konfiguration „Release“ → Erstellen – erzeugt ein
**Post-Build-Ereignis** automatisch das Installationsprogramm `artifacts\setup\Organizer-Setup-<Version>.exe`.

### Einmalig einrichten

1. **Inno Setup 7** installieren, am besten die 64-Bit-Ausgabe von <https://jrsoftware.org/isdl.php>
   (oder `winget install --id JRSoftware.InnoSetup.7 -e -s winget -i`).
2. Umgebungsvariable **`INNOSETUP_ISCC`** auf die `ISCC.exe` setzen, z. B.:

   ```powershell
   setx INNOSETUP_ISCC "C:\Program Files\Inno Setup 7\ISCC.exe"
   ```

   Den tatsächlichen Installationsort prüfen und **Visual Studio danach neu starten**, damit es die
   Variable sieht. ISCC wird **ausschließlich** über diese Variable gefunden; einen Standardpfad als
   Ersatz gibt es nicht. Ein Ordner mit `ISCC.exe` wird ebenfalls akzeptiert.
3. Firebird Embedded und ffmpeg laden (siehe „Einrichten und starten“).

### Ablauf beim Release-Build

| Schritt | Target in `Organizer.csproj` | Ergebnis |
|---|---|---|
| 1 | `DistributionPublish` | `dotnet publish` eigenständig (win-x64, inkl. .NET-Laufzeit, Firebird Embedded und ffmpeg) nach `bin\Release\dist-publish`; `firebird.conf` fest auf `Providers = Engine13` |
| 2 | `PostBuild` (`AfterTargets="PostBuildEvent"`) | `"%INNOSETUP_ISCC%" /Q /DAppVersion=… /DSourceDir=… /DOutputDir=… installer\Organizer.iss` |

Fehlt die Variable, zeigt sie auf keine `ISCC.exe` oder fehlen Firebird bzw. `ffmpeg.exe`, bricht der
Release-Build mit einer klaren Meldung ab. Überspringen mit `-p:SkipSetup=true`.
Version (aktuell 1.2.0), Herausgeber und Copyright kommen aus `<Version>`, `<Company>` und `<Copyright>` in der Projektdatei (Herausgeber: Heiko Müller, Softwareentwicklung) und werden an Inno Setup übergeben.

### Was das Setup installiert

- Anwendung nach `{autopf}\Organizer` – wahlweise für alle Benutzer oder nur den aktuellen
- 64-Bit-Installer (`SetupArchitecture=x64`, neu in Inno Setup 7), nur auf x64-Windows ab Windows 10
- **`ffmpeg\ffmpeg.exe`** mit `LICENSE.txt` und `SOURCE.txt` (Herkunft, Version) – das Skript prüft beim
  Kompilieren, dass `ffmpeg.exe` vorhanden ist
- Startmenü-Eintrag, optional Desktop-Symbol; Deutsch und Englisch; Symbol und Assistentenbilder
  (100–200 %) aus `assets/`
- Benutzerdaten (`*.fdb`, Einstellungen) bleiben bei der Deinstallation erhalten
- Die Firebird-Lizenztexte (IDPL/IPL) im Ordner `firebird\doc` werden mit ausgeliefert

`installer\Organizer.iss` setzt Inno Setup 7 voraus (`#if Ver < EncodeVer(7,0,0)` → Fehler) und ist als
UTF-8 mit BOM gespeichert, weil Inno Setup 7 bei ungültigen Zeichen im Code-Page-Modus abbricht.

> **Lizenz FFmpeg:** Mitgeliefert wird das statische **LGPL**-Build. Bei der Weitergabe müssen der
> Lizenztext beiliegen (erledigt) und der Quellcode von FFmpeg erreichbar sein (Verweis in `SOURCE.txt`).
> Ein GPL-Build (`-Variant gpl`) würde die Weitergabe den Bedingungen der GPL unterwerfen.

## Grafiken

`assets/` enthält das Grafik-Set (SVG-Master und daraus gerenderte Dateien):

| Ordner | Inhalt |
|---|---|
| `assets/svg` | Master: `icon.svg`, `icon-small.svg` (für 16–32 px), `side.svg`, `banner.svg`, `hero.svg` |
| `assets/icon` | `Organizer.ico` (16–256 px) und PNGs 16 … 1024 px |
| `assets/header` | Banner 1200×300 und 2400×600 |
| `assets/hero` | Hero 1920×1080 / 3840×2160, Hochformat-Grafik 400×1000 / 600×1500 |
| `assets/setup` | Assistentenbilder für InnoSetup (100 % – 200 %) |

Neu erzeugen: `pip install cairosvg pillow` und `python tools/make-assets.py`
(kopiert Symbol und Info-Grafik auch nach `src/Organizer/Assets`).

## Info-Fenster

Das **ⓘ-Symbol** rechts in der Menüleiste (oder Hilfe → Über Organizer…) öffnet das Info-Fenster
(600 × 500 geräteunabhängige Pixel, skaliert automatisch mit der Windows-Anzeigeskalierung):
links die Grafik, rechts ein Lauftext mit den Highlights, der langsam nach oben läuft und
anschließend von vorn beginnt. Mauszeiger über dem Text hält ihn an; Esc schließt.

## Daten

- Standarddatei: `%LOCALAPPDATA%\Organizer\Data\Organizer.fdb` (wird beim ersten Start mit Beispieldaten angelegt). Organizer-Dateien müssen auf einem **lokalen** Laufwerk liegen – Firebird Embedded öffnet keine Datenbanken auf Netzlaufwerken (auch nicht in einem auf den Server umgeleiteten Ordner „Dokumente“).
- Zuletzt geöffnete Datei: `%APPDATA%\Organizer\settings.json`
- Lock-/Temp-Dateien der Engine: `%LOCALAPPDATA%\Organizer\`

Die `.fdb`-Dateien sind normale Firebird-Datenbanken und lassen sich auch mit
FlameRobin, IBExpert oder `isql` öffnen (Anwendung vorher schließen).

### Schema

`APPOINTMENTS`, `TODOS`, `CONTACTS`, `PLANNER_EVENTS`, `NOTE_PAGES`, `ANNIVERSARIES`, `LINKS`, `SETTINGS` (alle Eintragstabellen mit `UID` und `MODIFIED_TS`) –
siehe `src/Organizer/Data/Schema.cs`. Fehlende Tabellen werden beim Öffnen automatisch angelegt.

## Projektstruktur

```
src/Organizer/
  App.xaml(.cs)            Start, deutsche Kultur, Datenbank öffnen
  MainWindow.xaml(.cs)     Ringbuch, Register, Werkzeugkasten, Menü, Tastatur, Alarme
  Themes/Organizer.xaml    Gesamtes Aussehen (Leder, Papier, Ringe, Eselsohren, Register)
  Controls/Spread.cs       Aufgeschlagene Doppelseite (linke/rechte Seite + Blättern)
  Views/                   Die sechs Bereiche
  Dialogs/                 Bearbeitungsdialoge und Suche
  Data/                    Modelle, Firebird-Zugriff, Schema, Beispieldaten
  Services/                Kalenderaufbereitung, Feiertage, Farben, Alarme, vCard
tools/Get-FirebirdEmbedded.ps1
```

## Sprache (Deutsch / Englisch)

Die Oberfläche gibt es auf Deutsch und Englisch. Umgeschaltet wird über die Schaltfläche mit dem
Globus und dem Kürzel **DE**/**EN** rechts in der Titelleiste, direkt vor den Systemschaltflächen
(Hauptfenster und Startdialog). Der Wechsel wirkt sofort – Menüs, Register, Ansichten, Dialoge,
Supertooltips, Meldungen und Datumsformate (Deutsch: `de-DE`, Englisch: `en-GB`, Montag als
Wochenbeginn) – und wird in `%APPDATA%\Organizer\settings.json` (`Language`) gespeichert.
Beim allerersten Start gilt die Sprache von Windows (Deutsch, sonst Englisch).

| Baustein | Aufgabe |
| --- | --- |
| `Services/Loc.cs` | Sprache, Kultur, `T("…")` (übersetzen), `F("…{0}…", …)` (übersetzen und formatieren), `Fmt("dd.MM.yyyy")` (Datumsmuster), `Keys("Strg+N")` (Tastennamen) |
| `Services/Strings.cs` | englische Übersetzungen; **Schlüssel ist der deutsche Text** – fehlt eine Übersetzung, erscheint der deutsche Text |
| `{l:T 'Text'}` in XAML | übersetzter Text, der beim Umschalten mitwechselt (`xmlns:l="clr-namespace:Organizer.Services"`) |
| `{c:Tip …}` / `SuperTip` | Supertooltips übersetzen sich selbst |

**Gespeicherte Werte bleiben deutsch:** Kategorien (Termine, Aufgaben, Adressen, Jahrestage) und die
Kennzeichnungen im Planer werden in der Datenbank weiterhin deutsch abgelegt und nur bei der Anzeige
übersetzt (`Loc.Display` / `Loc.Stored`). Dadurch bleiben Organizer-Dateien und `.orgx`-Austauschdateien
zwischen deutschen und englischen Installationen voll kompatibel. Eigene Kategorien bleiben, wie eingegeben.
Beispieleinträge einer neuen Datei werden in der gerade eingestellten Sprache angelegt.

**Neue Texte:** im Code mit `T("…")` bzw. `F("…", …)` umschließen, in XAML `{l:T '…'}` verwenden und die
englische Fassung in `Services/Strings.cs` ergänzen (Platzhalter `{0}` und Datumsmuster in englischer
Schreibweise, z. B. `{0:dd/MM/yyyy}`).

## Hinweise

- Start: Bei jedem Start fragt ein Dialog, mit welcher Organizer-Datei gearbeitet werden soll –
  zuletzt verwendete Dateien (die neueste ist vorausgewählt, Enter öffnet sie), Standarddatei,
  vorhandene Datei öffnen oder neue anlegen. Mit „Beim Start nicht mehr fragen“ wird künftig direkt
  die zuletzt verwendete Datei geöffnet (Einstellung `OpenLastOnStartup` in `%APPDATA%\Organizer\settings.json`).
- Fensterrahmen: Alle Fenster haben einen eigenen Rahmen (`Themes/Chrome.xaml`, Style `ChromeWindow`;
  Dialoge über `DialogWindow`). Das Hauptmenü und das Info-Symbol sitzen in der Titelleiste
  (angefügte Eigenschaften `WindowChromeEx.TitleBarContent`/`TitleBarRightContent`).
  Die Rahmenfarben folgen dem hellen/dunklen App-Modus von Windows und wechseln live
  (`Services/WindowTheme.cs`); Andocken, Schatten, Systemmenü (Klick aufs Symbol, Rechtsklick, Alt+Leertaste)
  und unter Windows 11 runde Ecken bleiben erhalten. Der Fensterinhalt im Ringbuch-Design bleibt unverändert.
- Feiertage: bundesweite gesetzliche Feiertage (plus Heiligabend/Silvester als Hinweis).
  Landesspezifische Feiertage lassen sich in `Services/Holidays.cs` ergänzen.
- Serientermine werden als Serie bearbeitet/gelöscht; Drag & Drop ist für Serien deaktiviert.
- Firebird Embedded öffnet eine Datei exklusiv – die Anwendung kann eine Datei nicht
  gleichzeitig mit einem anderen Programm verwenden.
