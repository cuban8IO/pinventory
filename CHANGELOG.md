# Changelog

All notable changes to Pinventory are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project follows [Semantic Versioning](https://semver.org/).

## [Unreleased]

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
- Light and dark theme.

[Unreleased]: https://github.com/cuban8IO/pinventory/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/cuban8IO/pinventory/releases/tag/v1.0.0
