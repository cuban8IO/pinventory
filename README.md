# 📌 Pinventory

Kleine Lagerverwaltung für Elektronik-Bauteile – Blazor Web-App (.NET 10) mit [MudBlazor](https://mudblazor.com) und SQLite.

## Funktionen

- **Schnellerfassung** zum Einlagern am Stück – komplett per Tastatur (siehe unten)
- **Bauformen** als Auswahlliste – ca. 125 Standard-Gehäuse (0201–2512, SOT, SOIC, QFN, DIP, TO, Axial …) sind vorab angelegt und unter *Bauformen* erweiterbar
- **Kategorie-Eigenschaften** wie Vorwärtsspannung bei Dioden oder R_DS(on) bei MOSFETs – erscheinen automatisch, sobald die Kategorie gewählt ist (siehe unten)
- **Mouser-Suche**: Teilenummer tippen, `F2` – Hersteller, Beschreibung, Datenblatt und Bauform werden übernommen (siehe unten)
- **Bauteile mit mehreren Bauformen**: ein Bauteil (z.B. *74HC165*) hat Ausführungen je Bauform (DIP-16, SOIC-16 …) mit Hersteller, Teilenummer, Mouser-Nr., Datenblatt und Mindestbestand – und Bestand an beliebig vielen Lagerorten (siehe unten)
- **Dubletten-Warnung** schon beim Tippen: gleiches Bauteil in gleicher Bauform wird nicht doppelt angelegt, sondern nachgefüllt
- **Kategorien** und **Lagerorte** beliebig verschachtelt (z.B. *Regal A › Sortimentskasten 2 › Fach 14*)
- **Schnellsuche** über alle Felder – mehrere Wörter werden kombiniert (`10k 0805`)
- Filter nach Kategorie / Lagerort (inkl. Unterebenen) und „nur nachbestellen“
- Menge direkt in der Liste per **−/+** anpassen; aufgeklappt zeigt jede Zeile Bauform × Lagerort × Menge
- „Speichern & nächstes“ und „Duplizieren“ zum schnellen Erfassen ganzer Sortimente
- Übersicht mit Kennzahlen, Nachbestell-Liste und zuletzt geänderten Bauteilen
- Helles und dunkles Design (startet passend zum Betriebssystem)

## Schnellerfassung

Unter **Schnellerfassung** (oder „Einlagern“ oben rechts) lassen sich viele Bauteile ohne Maus erfassen:

1. **Kategorie** und **Lagerort** oben einmal wählen – tippen filtert (`halb trans` → *Halbleiter › Transistoren*), `Tab` übernimmt.
2. Zeile ausfüllen: `Tab` springt von Feld zu Feld, `Enter` lagert ein – aus jedem Feld heraus.
3. Danach ist die Zeile leer und der Cursor wieder vorne. `Esc` leert die Zeile ohne zu speichern.

**Felder behalten (📌):** Angepinnte Felder bleiben nach dem Einlagern stehen, der Cursor springt ins erste freie Feld.
Beispiel Widerstandsserie: *Name*, *Bauform* und *Menge* anpinnen → nur noch `10k` `Enter`, `4k7` `Enter`, `1k` `Enter` …

**Bauform und Auswahl-Eigenschaften** per Tastatur: tippen (`sot`, `to-220`, `n`) und mit `Tab` übernehmen.

**Keine Dubletten:** Schon beim Tippen erscheint ein Hinweis, wenn es das Bauteil gibt:
- gleicher Name und Wert, **andere Bauform** → wird als weitere Bauform angehängt (Protokoll: *+ Bauform*)
- gleicher Name, Wert und **gleiche Bauform** → Warnung; `Enter` legt nichts doppelt an, sondern erhöht den Bestand (*+ Bestand*)

Jeder Eintrag der Sitzung lässt sich unten mit ↶ rückgängig machen.

Tipp: Das ⚡-Symbol bei einem Lagerort oder der Button in der gefilterten Bauteilliste öffnet die Schnellerfassung mit passender Vorbelegung.

## Bauteile, Bauformen und Bestand

| Ebene | Beispiel | Inhalt |
|---|---|---|
| **Bauteil** | 74HC165 | Name, Wert, Kategorie, Beschreibung, Eigenschaften, Notizen |
| **Ausführung** | DIP-16 / SOIC-16 | Bauform, Hersteller, Teilenummer, Mouser-Nr., Datenblatt, Mindestbestand |
| **Bestand** | Kasten 2: 12 Stück | Menge je Ausführung und Lagerort |

Die Detailseite eines Bauteils zeigt den Bestand als Tabelle. Dort lässt sich je Ausführung einlagern (auch an einem
weiteren Lagerort), die Ausführung bearbeiten oder eine **Bauform hinzufügen**. Der Mindestbestand gilt je Ausführung
über alle Lagerorte.

## Kategorie-Eigenschaften

Unter **Kategorien** → Symbol *Regler* (🎚) legt man fest, welche Eigenschaften eine Kategorie hat:

- **Zahl** mit Einheit (z.B. *U_F* in V) – Eingabe mit Komma oder Punkt, in der Bauteilliste numerisch sortierbar
- **Auswahl** aus festen Möglichkeiten (z.B. *N-Kanal; P-Kanal*) – tippen filtert, `Tab` übernimmt
- **Text** für alles andere

Eigenschaften werden an Unterkategorien vererbt. Für gängige Kategorien (Widerstände, Kondensatoren, Dioden,
Transistoren, MOSFETs, LEDs, Spannungsregler …) sind Startwerte angelegt.
Filtert man die Bauteilliste nach einer Kategorie, werden ihre Eigenschaften als Spalten angezeigt.

## Mouser-Suche

In der Schnellerfassung und im Bauteil-Formular: Teilenummer oder Stichwort ins Feld *Name* tippen, dann `F2`
(oder 🔍 am Feld). Im Dialog: `Enter` sucht bzw. übernimmt, `↑` `↓` wählt einen Treffer, `Esc` bricht ab.

Übernommen werden Teilenummer, Hersteller, Beschreibung, Datenblatt-Link, die Mouser-Bestellnummer und – wenn erkennbar –
die Bauform. Als Name wird ein vorhandenes Bauteil genommen, dessen Name in der Teilenummer steckt (*74HC165* für
*SN74HC165D*), sonst der eingetippte Suchbegriff – so landen DIP- und SOIC-Ausführung beim selben Bauteil.
Bei einem vorhandenen Bauteil sucht `F2` im Dialog *Bauform hinzufügen* bzw. *Ausführung bearbeiten*. Mouser liefert das Gehäuse nicht als eigenes Feld; es wird aus Beschreibung und
Bildname erkannt (z.B. `PDIP-16` → *DIP-16*, `SO16` → *SOIC-16*). Klappt das nicht, springt der Cursor ins Feld *Bauform*.

**Einrichtung (einmalig):** Kostenlosen API-Schlüssel für die *Search API* unter <https://www.mouser.com/apihome> beantragen
und lokal hinterlegen – er landet so nicht im Repository:

```powershell
dotnet user-secrets set "Mouser:ApiKey" "DEIN-SCHLÜSSEL" --project src/Pinventory
```

Limits von Mouser: 30 Abfragen pro Minute, 1.000 pro Tag. Gleiche Suchen werden einen Tag lang zwischengespeichert.

## Starten

```powershell
dotnet run --project src/Pinventory --launch-profile http
```

Dann im Browser <http://localhost:5285> öffnen.

**Vom Handy / anderen Geräten im Netz** erreichbar machen:

```powershell
dotnet run --project src/Pinventory --urls http://0.0.0.0:5285
```

(Port 5285 muss dafür in der Windows-Firewall freigegeben sein.)

## Daten

Die Datenbank liegt in `src/Pinventory/pinventory.db`. Zum Sichern einfach diese Datei kopieren.
Sie wird beim ersten Start automatisch angelegt und mit Startkategorien befüllt.

## Datenmodell ändern

Nach Änderungen an `Data/Models.cs` eine Migration erzeugen – sie wird beim nächsten Start automatisch angewendet:

```powershell
dotnet tool restore
dotnet ef migrations add <Name> --project src/Pinventory --output-dir Data/Migrations
```
