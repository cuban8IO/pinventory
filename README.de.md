<p align="center">
  <img src="website/assets/logo.svg" width="96" alt="Pinventory-Logo">
</p>

<h1 align="center">Pinventory</h1>

<p align="center">
  <b>Selbst gehostete Lagerverwaltung für Elektronik-Bauteile</b><br>
  Regale, Boxen und QR-Etiketten · Mouser-Abfrage mit Preisen · Projekte und BOM-Import aus KiCad und JLCPCB
</p>

<p align="center">
  <a href="https://pinventory.cuban8io.net">Website</a> ·
  <a href="#installation">Installation</a> ·
  <a href="CHANGELOG.md">Changelog</a> ·
  <a href="README.md">English</a>
</p>

![Pinventory-Übersicht](website/screenshots/dashboard.png)

## Funktionen

- **Bauteile mit Ausführungen** – ein Bauteil (z.B. *74HC165*) in mehreren Bauformen (DIP-16, SOIC-16 …), jeweils mit
  Hersteller, Teilenummer, Mouser-Nr., Datenblatt und Mindestbestand – gelagert an beliebig vielen Lagerorten.
- **Schnellerfassung** – ganze Sortimente nur mit der Tastatur einlagern. Dubletten werden schon beim Tippen erkannt.
- **Regale, Ebenen und Boxen** mit Lagernummern wie `1-02-03`, **Regalansicht**, druckbaren **QR-Etiketten** und einer
  **Box-Seite** fürs Handy – Etikett scannen und sehen, was drin ist. **Gestapelte Boxen** und **Box-Typen** mit eigenem
  Fach-Raster (z.B. `1-02-03-05`) für unterteilte Sortimentskästen.
- **Mouser-Anbindung** – Teilenummer tippen, `F2`: Kategorie, Wert, Eigenschaften (z.B. 10 kΩ, 1 %, 0,125 W,
  Dickschicht), Bauform, Hersteller, Datenblatt, Preisstaffeln, Bestand, Lieferzeit, Lebenszyklus und mehr werden
  übernommen. Mit **Preisverlauf** und nächtlicher Aktualisierung.
- **Tütenetiketten scannen** – die DataMatrix-/QR-Codes auf Mouser-, DigiKey- und LCSC-Tüten (Handscanner,
  Handykamera oder Foto): Das Bauteil wird erkannt oder mit Mouser-Daten angelegt und mit der Menge vom Etikett eingelagert.
- **Projekte** mit Stückliste, Verfügbarkeitsprüfung, Kostenschätzung, **Kommissionieren** ins Projektlager,
  Verbrauchsbuchung und Fehlteilliste (CSV) für den Mouser-Warenkorb.
- **BOM-Import** aus **KiCad** und **JLCPCB** – Spalten, Werte (`4k7` = 4,7 kΩ) und Bauformen (aus dem Footprint) werden
  erkannt und mit dem Lager abgeglichen; für Fehlteile gibt es bewertete Mouser-Kandidaten und einen Bestellvorschlag.
- **Buchungsprotokoll** – jeder Zugang, jede Entnahme, Umbuchung und Korrektur wird festgehalten.
- **Kategorien mit Eigenschaften** (Zahl mit Einheit, Auswahl, Text) und rund 125 vorbereitete **Bauformen**.
- **Einstellungsseite** – Mouser-API-Schlüssel, HTTPS-Zertifikat (selbst signiert oder eigenes), Sicherung,
  Versionsinfo, Changelog und Update-Prüfung.
- **Englisch und Deutsch**, helles und dunkles Design, auch auf dem Handy.
- **Einfacher Betrieb** – Proxmox-LXC-Skript, Docker-Image oder ein Installationsskript; `update` holt die neueste
  Version oder den aktuellen Entwicklungsstand.

Weitere Screenshots: siehe [README (englisch)](README.md#screenshots).

## Installation

Pinventory ist eine einzelne Web-App mit SQLite-Datenbank. Alle Varianten lassen sich auf die neueste **Version**
oder den aktuellen **Dev-Build** aktualisieren.

### Proxmox VE (LXC-Container)

In der **Shell des Proxmox-Hosts** (als root) ausführen:

```bash
bash -c "$(curl -fsSL https://raw.githubusercontent.com/cuban8IO/pinventory/main/deploy/proxmox/pinventory.sh)"
```

Das Skript fragt nach Standard- oder erweiterten Einstellungen (ID, Hostname, CPU, RAM, Disk, Netzwerk, VLAN, Port,
Release-Kanal), legt einen Debian-12-Container an, installiert Pinventory als Dienst und zeigt die Adresse an.
Standard: 1 Kern, 1 GB RAM, 4 GB Disk, DHCP, Port 5285.

**Aktualisieren** – Konsole des Containers öffnen (`pct enter <id>`) und:

```bash
update          # neueste Version
update --dev    # aktueller Entwicklungsstand (zurück mit: update --stable)
```

Paket und Installer werden vorher gegen die `SHA256SUMS` des Releases geprüft. Vor jedem Update wird die Datenbank
gesichert; startet die neue Version nicht, wird automatisch die alte wiederhergestellt.

### Docker

```bash
docker run -d --name pinventory -p 5285:5285 -v pinventory-data:/data --restart unless-stopped \
  ghcr.io/cuban8io/pinventory:latest
```

Oder mit Docker Compose – [`docker-compose.yml`](docker-compose.yml):

```bash
curl -fsSLO https://raw.githubusercontent.com/cuban8IO/pinventory/main/docker-compose.yml
docker compose up -d
```

**Aktualisieren:** `docker compose pull && docker compose up -d`.
Tags: `latest` (Version), `1.0.0` (bestimmte Version), `dev` (Entwicklungsstand). Images für `amd64` und `arm64`.
Für deutsche Startdaten in einer neuen Datenbank: `Pinventory__StarterDataLanguage=de` setzen.

### Debian / Ubuntu (VM oder Hardware)

```bash
curl -fsSL https://raw.githubusercontent.com/cuban8IO/pinventory/main/deploy/install.sh -o install.sh
sudo bash install.sh install            # Optionen: --dev, --port 8080
```

Programm in `/opt/pinventory`, Daten in `/var/lib/pinventory`, Konfiguration in `/etc/pinventory/pinventory.env`,
systemd-Dienst `pinventory`. Danach: `update`, `update --dev`, `pinventory status`, `pinventory logs`,
`pinventory uninstall`.

### Aus dem Quellcode (Windows, macOS, Linux)

Benötigt das [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/cuban8IO/pinventory.git
cd pinventory
dotnet run --project src/Pinventory --launch-profile http   # http://localhost:5285
```

Mit dem Profil `lan` ist die App im Heimnetz erreichbar (`http://<ip>:5285`). Unter Windows dafür einmalig den Port
freigeben (PowerShell als Administrator):

```powershell
New-NetFirewallRule -DisplayName "Pinventory" -Direction Inbound -Protocol TCP -LocalPort 5285 -Action Allow -Profile Private
```

## Erste Schritte

1. `http://<host>:5285` öffnen. Standardsprache ist Englisch – über das Symbol 文A oben rechts auf Deutsch umschalten.
   Unter *Einstellungen → Allgemein* lassen sich auch die Startdaten (Kategorien, Bauformen) auf Deutsch umstellen.
2. **Lagerorte → Regal anlegen** legt ein Regal mit allen Ebenen und Boxen in einem Schritt an.
3. **Einstellungen → Mouser**: kostenlosen Schlüssel für die [Mouser Search API](https://www.mouser.com/api-hub/)
   eintragen und testen.
4. **Schnellerfassung**: Lagerort wählen, Teilenummer tippen, `F2`, dann `Enter` – fertig.
5. **Etiketten**: QR-Etiketten für die Boxen drucken. Die Adresse fürs Handy unter *Einstellungen → Allgemein* festlegen.

## Konfiguration

Die meisten Einstellungen stehen auf der **Einstellungsseite** und landen in `pinventory.settings.json` im Datenordner.
Umgebungsvariablen (Docker/LXC) funktionieren ebenso – Trenner ist `__`; die vollständige Liste steht im
[englischen README](README.md#configuration). Die wichtigsten: `Pinventory__DataDirectory`, `ASPNETCORE_URLS`,
`Mouser__ApiKey`, `Pinventory__PublicBaseUrl`, `Pinventory__StarterDataLanguage`.

**HTTPS:** unter *Einstellungen → HTTPS & Zertifikat* ein selbst signiertes Zertifikat erzeugen (oder PFX / PEM, z.B.
von Let's Encrypt, hochladen), HTTPS auf eigenem Port einschalten und die App neu starten. Die `.crt`-Datei lässt sich
herunterladen und auf dem Handy als vertrauenswürdig installieren.

## Benutzer und Anmeldung

- Beim ersten Start fragt Pinventory nach dem **ersten Konto** – es wird Administrator. Damit niemand anderes im Netz
  schneller ist, braucht es dafür einen einmaligen **Einrichtungscode**. Der LXC-Installer zeigt ihn am Ende an;
  sonst steht er im Log und in `setup-code.txt` im Datenordner:

  ```bash
  pinventory setup-code                                             # LXC / Linux-Installer
  docker logs pinventory 2>&1 | grep -i "setup code"                # Docker
  ```
- **Zwei-Faktor-Anmeldung (2FA):** Kontomenü oben rechts → *Konto & Sicherheit* → *Einrichten*. QR-Code mit einer
  Authenticator-App scannen (Aegis, 2FAS, Google oder Microsoft Authenticator …) und die 10 Wiederherstellungscodes
  sicher aufbewahren.
- **Administratoren** verwalten unter *Einstellungen → Benutzer* die Konten (anlegen, Passwort zurücksetzen, 2FA
  zurücksetzen, entsperren, löschen) und dürfen als Einzige Einstellungen ändern und Sicherungen laden. Alle anderen
  nutzen das Lager ganz normal.
- Nach fünf falschen Passwörtern ist ein Konto 5 Minuten gesperrt. „Angemeldet bleiben“ hält die Anmeldung 30 Tage.
- Hinter einem Reverse-Proxy mit eigener Anmeldung lässt sich die Anmeldung mit `Pinventory__Auth__Enabled=false`
  abschalten.

**Ausgesperrt?** Neues zufälliges Passwort per Kommandozeile (mit `--disable-2fa` wird auch 2FA abgeschaltet):

```bash
pinventory reset-password <benutzer>                                              # LXC / Linux-Installer
docker exec pinventory dotnet Pinventory.dll reset-password <benutzer>              # Docker
dotnet run --project src/Pinventory -- reset-password <benutzer>                    # aus dem Quellcode
```

Auch mit Anmeldung gilt: Pinventory im Heimnetz oder hinter VPN bzw. Reverse-Proxy betreiben, nicht direkt im Internet.

## Tütenetiketten scannen

*Etiketten scannen* (oder **Hier scannen** auf einer Box-Seite) liest die 2D-Codes, die Distributoren auf ihre Tüten drucken:

| Quelle | Code | Gelesen wird |
|---|---|---|
| Mouser, DigiKey u.a. | DataMatrix (ECIA / ANSI MH10.8.2) | Hersteller-Teilenummer, Distributor-Nr., Menge, Bestellung, Ursprungsland, Los/Datumscode |
| LCSC | QR-Code | LCSC-Nr., Hersteller-Teilenummer, Menge, Bestellung |
| Pinventory | Box-QR-Etikett | wählt den Lagerort zum Einlagern |

Drei Wege zum Scannen:

- **Handscanner** (USB/Bluetooth, Tastaturmodus) ins Scannerfeld – geht auch mit reinen Teilenummern.
- **Live-Kamera** – braucht HTTPS und einen Browser mit BarcodeDetector-API (Chrome/Edge auf Android).
- **Foto aufnehmen** – funktioniert in jedem Browser (iPhone, Firefox …); das Foto wird auf dem Server ausgewertet.

Bekannte Bauteile werden über Mouser-Nr. oder Teilenummer gefunden; unbekannte werden bei Mouser nachgeschlagen
(Kategorie, Wert, Bauform, Eigenschaften) und nach Bestätigung angelegt – als neue Ausführung, wenn es das Bauteil in
einer anderen Bauform schon gibt. Jeder Scan wird als Zugang mit Bestellnummer gebucht und lässt sich in der
Sitzungsliste rückgängig machen.

## Sicherung und Wiederherstellung

*Einstellungen → Daten & Sicherung → Sicherung herunterladen* erzeugt eine ZIP-Datei mit Datenbank, Datenblättern,
Bildern, Einstellungen und Zertifikat. Wiederherstellen: App beenden, ZIP in den Datenordner entpacken, App starten.
Der LXC-/Linux-Installer hebt zusätzlich die letzten 10 Datenbank-Sicherungen in `<Daten>/backups` auf.

## Entwicklung

Blazor Web App (.NET 10), [MudBlazor](https://mudblazor.com), EF Core mit SQLite. Texte sind deutsch im Code und werden
über [`Services/Localization/English.cs`](src/Pinventory/Services/Localization/English.cs) übersetzt. Tests laufen mit `dotnet test`.
Releases entstehen über einen Tag `vX.Y.Z`, jeder Push auf `main` erzeugt den Dev-Build. Details im
[englischen README](README.md#development).

## Lizenz

[MIT](LICENSE) © Niklas Fischbach. Keine Verbindung zu Mouser Electronics.
