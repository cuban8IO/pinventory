# Changelog

All notable changes to Pinventory are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project follows [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [1.3.0] - 2026-12-15

### Added

- **Stacked boxes:** a box can get a *position* on its level. Boxes with the same position are stacked (lowest number at
  the bottom) and appear on top of each other in the shelf view; boxes without a position stand alone as before. The
  location codes do not change. The shelf wizard can stack a number of boxes per position right away.
- **Box types:** templates for boxes with their compartment layout – a grid of rows and columns in which neighbouring
  compartments can be merged into larger ones. Assigning a type to a box creates its compartments (numbered row by row
  from the top left, e.g. `1-02-03-05`); the box page shows them as a grid coloured by occupancy, and a compartment's page
  shows where it sits in the box. Changing a type updates all its boxes, but never removes a compartment that still holds
  parts. In the location list, the compartments of typed boxes are folded into their box.

### Changed

- **Website:** new design with a section per main feature (part page, label scanning, locations, projects), a light
  and dark theme that follows the system, and the new features since 1.0. For search engines: share images per
  language, an image sitemap, structured data for the app and the FAQ, a web manifest and optional Google Search
  Console verification through the repository variable `GOOGLE_SITE_VERIFICATION`.

## [1.2.0] - 2026-12-11

### Changed

- **Part page:** one card per package with its stock, Mouser details and prices instead of two separate lists. *Stock in* is
  a labelled button (also for packages without stock), quantities can be typed in directly (booked as a correction), and the
  master data is shown compactly with the form behind *Edit*. Short hints explain *Value* and *Attributes*.
- **Releases:** a tag with a suffix such as `v1.2.0-rc.1` is published as a GitHub pre-release and only as the Docker
  tag with its version. The Docker tag `latest` and `update` stay on the last stable release. The build workflows give
  each job only the permissions it needs.

### Security

- **ASP.NET Core 10.0.16:** Identity and Entity Framework packages updated from 10.0.15 to 10.0.16, which fixes two
  denial-of-service vulnerabilities (CVE-2026-136581, CVE-2026-136568). The Docker image and the Linux packages are
  built against the current .NET 10 runtime, so the next build includes the fixed runtime.
- **First-run setup** needs a one-time setup code. Until now, whoever reached a new instance first became its
  administrator – Docker and the LXC installer listen on all network interfaces. The code is written to the log and to
  `setup-code.txt` in the data folder; the LXC installer shows it at the end, and `pinventory setup-code` (or
  `Pinventory setup-code`) prints it again. Two simultaneous setup requests can no longer create two administrators.
- **Sign-in after a password reset:** an old sign-in cookie can no longer renew itself via `/account/refresh` after the
  password was reset or changed elsewhere – it is signed out instead. Renewing now needs a short-lived, signed proof that
  only the account page issues after your own password or 2FA change. As a side effect, changing your own password no
  longer signs you out when the page had been open for more than 30 minutes.
- **Datasheet and image downloads** only connect to public internet addresses. A datasheet link pointing to the server
  itself or to the home network (router, NAS, `169.254.169.254`) is no longer fetched – also not via a redirect or a
  host name that resolves to such an address. The check happens on every connection, so it also covers DNS tricks.
  Downloads no longer use an HTTP proxy, because the target address could not be checked through one.
- **`update` (LXC/Linux)** checks the downloaded package against the release's `SHA256SUMS` before anything is
  stopped or replaced. It no longer runs the installer straight from the `main` branch, but the `install.sh` published
  with the release it updates to – and only if it matches `SHA256SUMS`; otherwise the installed copy runs. Releases now
  include `install.sh`. Until the next stable release, `update` uses the installed copy.

### Fixed

- **User management:** removing admin rights or deleting a user checks the number of administrators freshly in the
  database, one change at a time. Before it used the list from when the page was opened, so two admins (or two
  windows) could remove each other's rights and leave no administrator. All actions on the page now work on fresh data
  and show an error instead of silently doing nothing when a change fails. In English, the role of a normal account now
  reads "User" instead of "Users".
- **Mouser product images:** a download that returns a web page instead of an image or PDF is now logged instead of
  being dropped silently. Mouser's image server answers automated requests with a bot-protection page, so no local copy
  of the image is saved; the part page keeps showing the image directly from Mouser. Documented in the README.
- **Downloads of datasheets and images** stop at 25 MB while reading instead of loading the whole response into memory
  first, and give up after 60 seconds in total – a server sending endless or very slow data can no longer tie them up.
- **Scan photos** are no longer decoded at full resolution first. JPEGs are scaled down while decoding, so a 50 MP photo
  needs about 60 MB instead of 250 MB (200 MP: 66 MB instead of over 800 MB). Images that would still exceed 40 MP –
  for example a small PNG that unpacks to gigabytes – are rejected with a message, and at most two photos are read at
  the same time.
- **Settings:** leaving the settings or closing the browser tab no longer writes errors (`JSDisconnectedException`,
  `ObjectDisposedException`) to the log. Only a click on a tab changes the address now, not the tabs being removed when
  the page closes.
- **Live camera with *Stock known parts right away*** no longer books the same bag again every few seconds while its
  label stays in view. A label counts as new only after it has been out of view for about two seconds; scanning the same
  label again right after it was stocked (double read, camera restarted) asks for confirmation instead of booking it
  silently. Without automatic stocking, a label left in view no longer repeats the Mouser lookup or resets the edited
  quantity. The page also no longer stays on "Stocking …" after a camera scan, and a photo showing a box and a bag label
  now books the bag even when an earlier scan was still open.
- **Uploads that are too large** (BOM, scan photo, datasheet, certificate) show a message with the allowed size instead of
  breaking the connection to the page. The size is checked before the file is transferred.
- **Deleting a location** with stock no longer leaves several "without location" entries for the same part. The stock is
  now combined into one entry per part; duplicates left by earlier versions are merged once when updating.
- **Language switch:** `/culture` with a return address like `//host`, `/\host` or one containing control characters
  now goes to the start page instead of failing with error 500. The sign-in pages use the same, now stricter check.
- Editing a variant no longer removes its locally stored datasheet and image.
- **HTTPS certificates:** importing a PFX or a PEM pair (e.g. `fullchain.pem`) keeps the intermediate certificates, and
  HTTPS sends them along. Before, only the server certificate was kept, so clients that cannot fetch missing
  intermediates – for example in an offline LAN – reported an incomplete chain. The settings page shows how many
  intermediates are stored. A CA private key that is part of a PFX is not stored. Certificates imported before need to be
  imported again.
- **Projects:** stock is shared between bill-of-materials lines that use the same part instead of being counted for each
  line – availability, missing-parts CSV, picking and consumption booking are now consistent.
- **BOM import:** resistor values written as `10R` or `0R` (KiCad style) now match parts with `10Ω` or `0` in stock.
- **Projects:** booking consumption uses the current stock, reports the quantity actually booked and is no longer possible
  once the project is done. It is booked completely or not at all, so an error no longer leaves partial withdrawals that
  would be booked twice on the next attempt.
- **BOM import:** stock is shared between lines that use the same part, so the preview, the Mouser search and the order
  suggestion no longer come out too low. Order quantities follow when lines are excluded or the number of boards changes.
- **BOM import:** files that are not UTF-8 are read as Windows-1252 instead of Latin1, so `€`, `„ “` and `–` from older
  Excel exports come out right; UTF-16 files (Excel "Unicode text") are recognised. A `"` inside a value
  (`Header 0.1" 1x04`) no longer swallows the following lines, files with old Mac line endings (`\r` only) no longer end
  up as a single row, spaces before a quoted value are ignored, and Excel's `sep=;` first line is understood. The
  "… available" label of fully stocked lines is translated.
- **Scan labels:** a fast double-click on *Stock in* no longer books the quantity twice or creates the part twice, and
  *Undo* can no longer reduce the stock twice.
- **Quick add:** a fast double-click on *Undo* no longer reduces the stock twice. Two texts that were always German
  ("… angehängt", "(jetzt …)") are now translated.
- **Scan labels:** Mouser data is only used when the Mouser number or the manufacturer part number matches the label
  exactly. Before, the first search result was taken, so a label for a part Mouser doesn't sell (e.g. from LCSC) could
  create an unrelated part. Without an exact match the part is created with the part number from the label only.
- **Mouser:**
  - Without a confirmed Mouser hit, a scanned label no longer stores its supposed Mouser number. The label's number is
    only a guess (`123-…` in the customer field) and can belong to another distributor or the customer.
  - Looking up a part by its Mouser number only accepts a result with exactly that number (case, dashes and spaces
    ignored). Before, the first result of any other part could be taken, so a refresh could copy foreign data onto a
    part.
  - The search cache now drops expired answers and keeps at most 500. Before it only grew.
  - *Ordered at Mouser* is stored without language and shown in the language of whoever looks at it. Before it was
    stored in the language of the first request, or of the server for the nightly refresh.

## [1.1.0] - 2026-11-30

> **Upgrading from 1.0.0:** Pinventory now requires a sign-in. After the update, the first visit opens the setup page
> for the administrator account. To keep running without sign-in (e.g. behind a reverse proxy with its own
> authentication), set `Pinventory__Auth__Enabled=false`.

### Added

- **Sign-in** with username and password: first-run setup of an administrator account, user management for
  administrators (add, reset password, reset 2FA, unlock, delete), roles *Administrator* and *User*, lockout after five
  wrong passwords, "stay signed in" for 30 days. Settings and backups are for administrators only.
- **Two-factor authentication (2FA)** with an authenticator app (TOTP, QR code) and 10 recovery codes.
- **Scan bag labels** (*Scan labels*): reads the DataMatrix codes on Mouser/DigiKey bags (ECIA) and LCSC QR codes via
  handheld scanner, live camera (BarcodeDetector, HTTPS) or a photo decoded on the server; recognises or creates the part
  with Mouser data and stocks the quantity from the label. Scanning a box QR label selects the location; *Scan here* on
  box pages.
- Emergency command `reset-password <user> [--disable-2fa]` (`pinventory reset-password` in LXC/Linux installs).

### Fixed

- **LXC / Linux installer:** the service did not start (`CHDIR … Permission denied`) because the app folder was only
  readable by root; the release packages now have the right permissions and the installer repairs them.
- **Proxmox script:** no more locale warnings (`Setting locale failed`) and no apt output between the progress messages;
  the container gets the `en_US.UTF-8` locale, details go to a log file that is shown on errors.
- The service no longer uses systemd sandboxing, which fails in unprivileged containers without nesting.
- `update` now always runs the newest installer from GitHub, so installer fixes reach existing installations.
- If Pinventory does not start, the installer shows the last lines of the service log.

## [1.0.0] - 2026-11-29

The first public release.

### Added

- **Settings page** with Mouser API configuration (including a key test), nightly refresh options, the address used in QR labels, HTTPS certificate management (self-signed, PFX or PEM upload, export for phones), backup download and an *About* section with version, changelog and update check.
- **Parts with variants**: one part (e.g. *10 kΩ resistor*) can exist in several packages; each variant has its own manufacturer part number, Mouser number, datasheet, image and minimum stock. Duplicate entries are detected while typing.
- **Stock per location** with a table of all locations and packages on the part page.
- **Quick add** for keyboard-only stocking: search, create, add a package or add stock in one flow, with undo.
- **Categories** with their own attributes (number with unit, choice, text) and **packages** as a managed list (THT/SMD).
- **Storage layout** with location numbers `shelf-level-box` (e.g. `1-02-03`), a shelf assistant, a visual shelf view, a mobile box page and printable **QR labels**.
- **Stock movements**: every receipt, withdrawal, transfer and correction is logged; transfers between locations.
- **Mouser integration**: search by keyword or part number, automatic category and attribute detection from the description, lifecycle, stock, lead time, RoHS, packaging, country of origin, price breaks with a **price history chart** and a nightly refresh.
- **Projects** with a bill of materials, availability check, cost estimate, picking into a project location, consumption booking and a missing-parts CSV for the Mouser cart.
- **BOM import** from KiCad and JLCPCB with column detection, value normalisation (`4k7` = 4.7 kΩ), package detection from footprints, inventory matching, ranked Mouser candidates and an order suggestion.
- **English and German** user interface (English by default, switchable in the top bar or the settings); the starter
  categories, attributes and packages can be translated between both languages.
- **Docker image** (`ghcr.io/cuban8io/pinventory`, amd64 and arm64) and `docker-compose.yml`.
- **Proxmox VE LXC script** and a **Linux installer** for Debian/Ubuntu with an `update` command for the latest release
  (`update`) or the development build (`update --dev`), automatic database backup and rollback.
- Automatic **release and development builds** via GitHub Actions.
- **Website** at [pinventory.cuban8io.net](https://pinventory.cuban8io.net) and an English and German README.
- Light and dark theme.

[Unreleased]: https://github.com/cuban8IO/pinventory/compare/v1.3.0...HEAD
[1.3.0]: https://github.com/cuban8IO/pinventory/compare/v1.2.0...v1.3.0
[1.2.0]: https://github.com/cuban8IO/pinventory/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/cuban8IO/pinventory/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/cuban8IO/pinventory/releases/tag/v1.0.0
