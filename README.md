<p align="center">
  <img src="website/assets/logo.svg" width="96" alt="Pinventory logo">
</p>

<h1 align="center">Pinventory</h1>

<p align="center">
  <b>Self-hosted inventory management for electronic components</b><br>
  Shelves, boxes and QR labels · Mouser lookup with prices · projects and BOM import from KiCad and JLCPCB
</p>

<p align="center">
  <a href="https://github.com/cuban8IO/pinventory/releases/latest"><img alt="Release" src="https://img.shields.io/github/v/release/cuban8IO/pinventory?label=release"></a>
  <a href="https://github.com/cuban8IO/pinventory/pkgs/container/pinventory"><img alt="Docker" src="https://img.shields.io/badge/docker-ghcr.io-2496ED?logo=docker&logoColor=white"></a>
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/github/license/cuban8IO/pinventory"></a>
  <a href="https://pinventory.cuban8io.net"><img alt="Website" src="https://img.shields.io/badge/website-pinventory.cuban8io.net-4F46E5"></a>
</p>

<p align="center">
  <a href="https://pinventory.cuban8io.net">Website</a> ·
  <a href="#installation">Installation</a> ·
  <a href="CHANGELOG.md">Changelog</a> ·
  <a href="README.de.md">Deutsch</a>
</p>

![Pinventory dashboard](website/screenshots/dashboard.png)

## Features

- **Parts with variants** – one part (e.g. *74HC165*) in several packages (DIP-16, SOIC-16 …), each with manufacturer,
  part number, Mouser number, datasheet and minimum stock, stored in any number of locations.
- **Quick add** – stock in whole assortments by keyboard only. Duplicates are detected while you type.
- **Shelves, levels and boxes** with location codes like `1-02-03`, a visual **shelf view**, printable **QR labels**
  and a mobile **box page** – scan a label with your phone and see what's inside. **Stacked boxes** and **box types**
  with their own compartment grid (e.g. `1-02-03-05`) for divided assortment boxes.
- **Mouser integration** – type a part number, press `F2`: category, value, attributes (e.g. 10 kΩ, 1 %, 0.125 W, thick
  film), package, manufacturer, datasheet, price breaks, stock, lead time, lifecycle and more are filled in.
  **Price history** and a nightly refresh included. Datasheets and product images are copied into the data folder;
  Mouser's image server often answers automated requests with a bot-protection page instead of the picture, so the
  image is then shown straight from Mouser by your browser (the log says `… verworfen: Bild erwartet, Server lieferte
  text/html`).
- **Scan bag labels** – the DataMatrix/QR codes on Mouser, DigiKey and LCSC bags (handheld scanner, phone camera or a
  photo): the part is recognised or created with Mouser data and stocked with the quantity from the label.
- **Projects** with a bill of materials, availability check, cost estimate, **picking** into a project location,
  consumption booking and a missing-parts CSV for the Mouser cart.
- **BOM import** from **KiCad** and **JLCPCB** – columns, values (`4k7` = 4.7 kΩ) and packages (from footprints) are
  recognised, matched against your inventory, and missing parts get ranked Mouser candidates and an order suggestion.
- **Stock movements** – every receipt, withdrawal, transfer and correction is logged.
- **Categories with attributes** (number with unit, choice, text) and ~125 built-in **packages**.
- **Settings page** – Mouser API key, HTTPS certificate (self-signed or your own), backup download, version info,
  changelog and update check.
- **English and German**, light and dark theme, works on phones.
- **Easy to run** – Proxmox LXC script, Docker image or a single install script; `update` brings you the latest
  release or the current development build.

## Screenshots

| | |
|---|---|
| ![Parts list](website/screenshots/parts.png) | ![Part with Mouser data and prices](website/screenshots/part.png) |
| **Parts** – search everything, attributes as columns | **Part** – stock per location, Mouser data, price breaks |
| ![Shelf view](website/screenshots/shelf.png) | ![Project with bill of materials](website/screenshots/project.png) |
| **Shelf view** – boxes coloured by occupied / reorder / empty | **Project** – BOM, availability, cost, picking |
| ![Quick add](website/screenshots/quick-add.png) | ![Settings](website/screenshots/settings.png) |
| **Quick add** – keyboard-only stocking with Mouser lookup | **Settings** – version, update check and changelog |

<p align="center"><img src="website/screenshots/labels.png" alt="QR labels" width="760"></p>

## Installation

Pinventory is a single web app with an SQLite database. Pick whatever fits your setup – all variants support updating
to the latest **release** or to the current **development build**.

### Proxmox VE (LXC container)

Run this in the **Proxmox host shell** (as root):

```bash
bash -c "$(curl -fsSL https://raw.githubusercontent.com/cuban8IO/pinventory/main/deploy/proxmox/pinventory.sh)"
```

The script asks for *default* or *advanced* settings (ID, hostname, CPU, RAM, disk, network, VLAN, port, release
channel), creates a Debian 12 container, installs Pinventory as a service and prints the address.
Default: 1 core, 1 GB RAM, 4 GB disk, DHCP, port 5285.

**Update** – open the container console (`pct enter <id>`) and run:

```bash
update          # latest release
update --dev    # current development build (switch back with: update --stable)
```

The package and the installer are checked against the release's `SHA256SUMS` first. A database backup is written before
every update, and the previous version is restored automatically if the new one does not start.

### Docker

```bash
docker run -d --name pinventory -p 5285:5285 -v pinventory-data:/data --restart unless-stopped \
  ghcr.io/cuban8io/pinventory:latest
```

Or with Docker Compose – [`docker-compose.yml`](docker-compose.yml):

```bash
curl -fsSLO https://raw.githubusercontent.com/cuban8IO/pinventory/main/docker-compose.yml
docker compose up -d
```

**Update:** `docker compose pull && docker compose up -d`.
Tags: `latest` (release), `1.0.0` (a specific version), `dev` (development build). Images for `amd64` and `arm64`.

### Debian / Ubuntu (VM or bare metal)

```bash
curl -fsSL https://raw.githubusercontent.com/cuban8IO/pinventory/main/deploy/install.sh -o install.sh
sudo bash install.sh install            # options: --dev, --port 8080
```

Installs to `/opt/pinventory`, data in `/var/lib/pinventory`, configuration in `/etc/pinventory/pinventory.env`,
systemd service `pinventory`. Afterwards: `update`, `update --dev`, `pinventory status`, `pinventory logs`,
`pinventory uninstall`.

### From source (Windows, macOS, Linux)

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/cuban8IO/pinventory.git
cd pinventory
dotnet run --project src/Pinventory --launch-profile http   # http://localhost:5285
```

Use the profile `lan` to make it reachable from other devices on your network (`http://<your-ip>:5285`).

## Getting started

1. Open `http://<host>:5285`. The language defaults to English – switch to German with the 文A icon in the top bar.
2. **Locations → Create shelf** creates a shelf with all levels and boxes in one step.
3. **Settings → Mouser**: enter your free [Mouser Search API](https://www.mouser.com/api-hub/) key and test it.
4. **Quick add**: pick a location, type a part number, press `F2`, then `Enter` – done.
5. **Labels**: print QR labels for your boxes. Set the address your phone uses under **Settings → General**.

## Configuration

Most settings live on the **Settings** page and are stored in `pinventory.settings.json` in the data folder.
Environment variables (Docker/LXC) work as well – use `__` as separator:

| Variable | Default | Description |
|---|---|---|
| `Pinventory__DataDirectory` | app folder | Database, files, settings and certificates (`/data` in Docker, `/var/lib/pinventory` in LXC) |
| `ASPNETCORE_URLS` | `http://+:5285` | HTTP address and port |
| `Mouser__ApiKey` | – | Mouser Search API key (alternatively under *Settings → Mouser*) |
| `Pinventory__PublicBaseUrl` | – | Address printed in QR codes, e.g. `http://192.168.1.20:5285/` |
| `Pinventory__MouserNightlyRefresh` | `true` | Refresh prices and stock from Mouser every night |
| `Pinventory__MouserNightlyHour` | `3` | Hour of the nightly refresh |
| `Pinventory__MouserNightlyLimit` | `200` | Max. variants per night (Mouser allows 1,000 requests/day) |
| `Pinventory__UpdateCheck` | `true` | Check GitHub for new releases (at most every 6 hours) |
| `Pinventory__StarterDataLanguage` | `en` | Language of the starter categories/packages for a **new** database (`de` for German) |
| `Pinventory__Https__Enabled` / `__Port` | `false` / `5286` | HTTPS – easier to set up under *Settings → HTTPS & certificate* |
| `Pinventory__Auth__Enabled` | `true` | Sign-in with username and password. `false` only behind a reverse proxy that authenticates |

**HTTPS:** under *Settings → HTTPS & certificate* you can create a self-signed certificate (or upload a PFX / PEM such
as Let's Encrypt), enable HTTPS on its own port and restart the app. Download the `.crt` to trust it on your phone.

## Users and sign-in

- On the first start Pinventory asks you to **create the first account** – it becomes an administrator. To make sure
  nobody else on the network gets there first, this needs a one-time **setup code**. The LXC installer shows it at the
  end; otherwise it is in the log and in `setup-code.txt` in the data folder:

  ```bash
  pinventory setup-code                                             # LXC / Linux installer
  docker logs pinventory 2>&1 | grep -i "setup code"                # Docker
  ```
- **Two-factor sign-in (2FA):** account menu (top right) → *Account & security* → *Set up*. Scan the QR code with an
  authenticator app (Aegis, 2FAS, Google or Microsoft Authenticator …) and keep the 10 recovery codes safe.
- **Administrators** manage users under *Settings → Users* (add, reset password, reset 2FA, unlock, delete) and are the
  only ones who can change settings or download backups. Everyone else can use the inventory as usual.
- Five wrong passwords lock an account for 5 minutes. "Stay signed in" keeps you signed in for 30 days.

**Locked out?** Set a new random password from the command line (add `--disable-2fa` to turn off 2FA as well):

```bash
pinventory reset-password <username>                                              # LXC / Linux installer
docker exec pinventory dotnet Pinventory.dll reset-password <username>              # Docker
dotnet run --project src/Pinventory -- reset-password <username>                    # from source
```

Even with sign-in enabled, run Pinventory in your home network or behind a VPN / reverse proxy rather than exposing it
directly to the internet.

## Backup and restore

*Settings → Data & backup → Download backup* creates a ZIP with the database, datasheets, images, settings and
certificate. To restore, stop the app, extract the ZIP into the data folder and start it again.
The LXC/Linux installer also keeps the last 10 database backups in `<data>/backups` (one before every update).

## Scanning bag labels

*Scan labels* (or **Scan here** on a box page) reads the 2D codes that distributors print on their bags:

| Source | Code | Read |
|---|---|---|
| Mouser, DigiKey and others | DataMatrix (ECIA / ANSI MH10.8.2) | manufacturer part number, distributor number, quantity, order, country, lot/date code |
| LCSC | QR code | LCSC number, manufacturer part number, quantity, order |
| Pinventory | box QR label | selects the location to stock into |

Three ways to scan:

- **Handheld scanner** (USB/Bluetooth, keyboard mode) into the scanner field – also works for plain part numbers.
- **Live camera** – needs HTTPS and a browser with the BarcodeDetector API (Chrome/Edge on Android).
- **Take photo** – works in every browser (iPhone, Firefox …); the photo is decoded on the server.

Known parts are matched by Mouser number or part number; unknown ones are looked up at Mouser (category, value,
package, attributes) and created on confirmation – as a new variant if the part already exists in another package.
Every scan is booked as a receipt with the order number and can be undone from the session list.

## BOM import

In a project: **Import BOM** – or *Projects → New project from BOM*.

1. Load a CSV – **KiCad** (symbol fields table / BOM export: *Reference, Value, Footprint, Qty, DNP*, custom fields like
   *MPN*, *Manufacturer*, *Mouser*, *LCSC*) or **JLCPCB** (*Comment, Designator, Footprint, LCSC Part #*).
2. Each line is matched against your inventory by part number, otherwise by value and package
   (`Resistor_SMD:R_0805_2012Metric` → *0805*).
3. **Search Mouser for missing parts** – up to three ranked candidates per line, order quantity with minimum and multiple.
4. Export an **order suggestion (CSV)** for the Mouser cart and **add the lines to the project**.

## Development

```bash
dotnet run --project src/Pinventory --launch-profile http
dotnet test                                                  # unit tests (tests/Pinventory.Tests)
```

- Blazor Web App (.NET 10, interactive server), [MudBlazor](https://mudblazor.com), EF Core with SQLite.
- Translations: German source texts with an English dictionary in
  [`Services/Localization/English.cs`](src/Pinventory/Services/Localization/English.cs) –
  `/api/i18n/missing` lists untranslated texts in development, and a unit test fails for every `L("…")` without a translation.
- Database changes: `dotnet ef migrations add <Name> --project src/Pinventory --output-dir Data/Migrations`
  (applied automatically on start).
- Releases: push a tag `vX.Y.Z` – GitHub Actions builds the Linux packages, the release and the Docker images.
  Every push to `main` publishes the rolling `dev` build.

## License

[MIT](LICENSE) © Niklas Fischbach. Not affiliated with Mouser Electronics.
