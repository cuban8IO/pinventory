# 📌 Pinventory

Kleine Lagerverwaltung für Elektronik-Bauteile – Blazor Web-App (.NET 10) mit [MudBlazor](https://mudblazor.com) und SQLite.

## Funktionen

- **Schnellerfassung** zum Einlagern am Stück – komplett per Tastatur (siehe unten)
- **Bauformen** als Auswahlliste – ca. 125 Standard-Gehäuse (0201–2512, SOT, SOIC, QFN, DIP, TO, Axial …) sind vorab angelegt und unter *Bauformen* erweiterbar
- **Kategorie-Eigenschaften** wie Vorwärtsspannung bei Dioden oder R_DS(on) bei MOSFETs – erscheinen automatisch, sobald die Kategorie gewählt ist (siehe unten)
- **Mouser-Suche**: Teilenummer tippen, `F2` – Kategorie, Wert, Eigenschaften, Bauform, Hersteller, Datenblatt sowie Preise, Bestand und Lieferzeit werden übernommen; **Preisverlauf** und nächtliche Aktualisierung (siehe unten)
- **Bauteile mit mehreren Bauformen**: ein Bauteil (z.B. *74HC165*) hat Ausführungen je Bauform (DIP-16, SOIC-16 …) mit Hersteller, Teilenummer, Mouser-Nr., Datenblatt und Mindestbestand – und Bestand an beliebig vielen Lagerorten (siehe unten)
- **Dubletten-Warnung** schon beim Tippen: gleiches Bauteil in gleicher Bauform wird nicht doppelt angelegt, sondern nachgefüllt
- **Projekte** mit Stückliste, Abgleich gegen das Lager, Fehlteilliste (CSV), Kommissionieren ins Projektlager und Verbrauchsbuchung (siehe unten)
- **BOM-Import** aus KiCad und JLCPCB mit Lagerabgleich, Mouser-Kandidaten für Fehlteile und Bestellvorschlag (siehe unten)
- **Kategorien** beliebig verschachtelt
- **Regale mit Ebenen und Boxen** und Lagernummern wie `1-02-03` – mit **Regalansicht**, **QR-Etiketten** fürs Handy, **Umbuchen** und **Buchungsprotokoll** (siehe unten)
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

## Lager: Regale, Lagernummern und QR-Etiketten

Unter **Lagerorte** legt *Regal anlegen* ein Regal mit allen Ebenen und Boxen in einem Schritt an (z.B. 4 Ebenen × 5 Boxen).
Jede Stufe hat eine Nummer, daraus ergibt sich die **Lagernummer** `Regal-Ebene-Box`, z.B. `1-02-03`.
Die Nummer funktioniert überall als Suche: in der Schnellerfassung `1-02-03` tippen, `Tab` – fertig.
Haupt- und Projektlager trennt man einfach über die Regalnummer (z.B. Regal 1–8 Hauptlager, Regal 9 Projektlager).

- **Regalansicht**: das Regal als Raster (oberste Ebene oben), Boxen farbig nach belegt / nachbestellen / leer.
- **Box-Seite** (`/l/1-02-03`): Inhalt mit Mengen, `−`/`+`, **Umbuchen** an einen anderen Lagerort, „Hier einlagern“.
- **Etiketten**: QR-Code + Lagernummer + Lage (+ Inhalt) für jede Box, direkt druckbar (70 × 30 mm).
  Der QR-Code öffnet auf dem Handy die Box-Seite.
- **Buchungen**: jeder Zugang, jede Entnahme und Umbuchung wird protokolliert – filterbar nach Lagerort, Art und Bauteil.

## Projekte

Unter **Projekte** beschreibt ein Projekt z.B. eine Platine mit ihrer **Stückliste**:

- Positionen verweisen auf ein Bauteil aus dem Lager (optional eine bestimmte Bauform) oder sind **freie Positionen**
  für Teile, die es noch nicht gibt (Bezeichnung, Hersteller, Teilenummer, Mouser-Nr.).
- **Anzahl Platinen** multipliziert den Bedarf. Je Position: Bedarf, Lagerbestand, Menge im Projektlager und Status
  (*kommissioniert*, *im Lager*, *fehlen n*, *beschaffen*) – dazu eine Materialkosten-Schätzung aus den Mouser-Preisen.
- **Kommissionieren** bucht die benötigten Mengen aus dem übrigen Lager in das **Projektlager** (z.B. Regal 9) um.
- **Verbrauch buchen** bucht den Bedarf nach dem Aufbau als Entnahme aus (zuerst aus dem Projektlager).
- **Fehlteile (CSV)** exportiert die fehlenden Mengen mit Mouser-Nummer, Teilenummer und Menge (Mindestmenge
  berücksichtigt) – direkt für den BOM-Import im Mouser-Warenkorb.

## BOM-Import (KiCad, JLCPCB)

Im Projekt **BOM importieren** – oder unter *Projekte* → **Neues Projekt aus BOM**:

1. **CSV laden** – KiCad (Symbolfelder-Tabelle bzw. BOM-Export: *Reference, Value, Footprint, Qty, DNP*, eigene Felder
   wie *MPN*, *Manufacturer*, *Mouser*, *LCSC*) oder JLCPCB (*Comment, Designator, Footprint, LCSC Part #*).
   Format und Spalten werden erkannt und lassen sich bei Bedarf umstellen; Trennzeichen `,` `;` oder Tab.
2. **Abgleich mit dem Lager** je Zeile: über Teilenummer bzw. Mouser-Nr., sonst über Wert und Bauform. Werte werden
   normalisiert (`4k7` = `4,7kΩ`, `100n` = `0,1µF`), die Bauform kommt aus dem Footprint
   (`Resistor_SMD:R_0805_2012Metric` → *0805*, `Package_SO:SOIC-8_3.9x4.9mm…` → *SOIC-8*). DNP-Zeilen sind abgewählt.
3. **Fehlende bei Mouser suchen** – für jede Zeile mit Fehlmenge bis zu drei Kandidaten, bewertet nach Teilenummer,
   Bauform, Wert, Lieferbarkeit und Lebenszyklus, dann Preis. Bestellmenge mit Mindestmenge und Vielfachem.
   (Gedrosselt auf 30 Abfragen pro Minute – größere Stücklisten dauern etwas.)
4. **Bestellvorschlag (CSV)** mit Mouser-Nr., Menge und Stückpreis – für den BOM-Import im Mouser-Warenkorb.
5. **Ins Projekt übernehmen** – Lagertreffer verweisen auf das Bauteil, alle anderen werden freie Positionen mit dem
   gewählten Mouser-Vorschlag.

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

**Was zusätzlich übernommen wird:**

- **Kategorie** – zuerst aus gelernten Zuordnungen (jede Übernahme merkt sich „Mouser-Kategorie → eigene Kategorie“),
  sonst über Stichwortregeln (*Thick Film Resistors* → Widerstände, *MOSFETs* → MOSFETs …).
- **Wert und Eigenschaften** aus der Beschreibung: z.B. *„… 0805, 10kOhms, 1%, 1/8W“* → Wert `10kΩ`, Toleranz `1 %`,
  Leistung `0,125 W`, Technologie *Dickschicht*. Passive Bauteile heißen dann „Widerstand“, „Kondensator“ … – so landen
  0805 und 0603 als Bauformen beim selben Bauteil *Widerstand 10kΩ*. Es werden nur leere Felder gefüllt.
- **Mouser-Angaben** je Ausführung (Bauteilseite → *Ausführungen*): Lebenszyklus, Mouser-Lagerbestand, Lieferzeit,
  bestellte Mengen, RoHS, Mindestmenge/Vielfaches, Verpackung, Gewicht, Ursprungsland, Zolltarif/ECCN, Nachfolger.
- **Preisstaffel und Preisverlauf**: jede Abfrage speichert die Preise (bei Änderung bzw. höchstens einmal am Tag);
  das Diagramm zeigt die Staffeln 1 / 10 / 100 Stück über die Zeit. *Bei Mouser aktualisieren* fragt sofort neu ab.
- **Nächtliche Aktualisierung** um 03:00 Uhr für alle Ausführungen mit Bestand oder Mindestbestand (höchstens 200 je
  Nacht, gedrosselt auf das Mouser-Limit). Abschalten in `appsettings.json`: `"Pinventory": { "MouserNightlyRefresh": false }`.
- **Datenblatt und Bild** werden – wenn der Server es erlaubt – lokal im Ordner `src/Pinventory/files` gespeichert.
  Mouser selbst blockt automatische Downloads; dann bleibt der Online-Link, und das PDF lässt sich auf der Bauteilseite
  hochladen. Technische Werte, die nicht in der Beschreibung stehen, liefert die Mouser-Suche leider nicht.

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

**Vom Handy** (QR-Etiketten) bzw. von anderen Geräten im Heimnetz: mit dem Profil `lan` starten –

```powershell
dotnet run --project src/Pinventory --launch-profile lan
```

– und Port 5285 einmalig in der Windows-Firewall freigeben (PowerShell **als Administrator**):

```powershell
New-NetFirewallRule -DisplayName "Pinventory" -Direction Inbound -Protocol TCP -LocalPort 5285 -Action Allow -Profile Private
```

Die Etiketten-Seite schlägt die Adresse des PCs im Netz vor (z.B. `http://192.168.178.20:5285/`). Feste Adresse für die
QR-Codes optional in `appsettings.json` unter `Pinventory:PublicBaseUrl`. Hinweis: Die App hat keine Anmeldung –
im Heimnetz kann sie jeder öffnen, der die Adresse kennt.

## Daten

Die Datenbank liegt in `src/Pinventory/pinventory.db`, Datenblätter und Bilder in `src/Pinventory/files`.
Zum Sichern beides kopieren.
Sie wird beim ersten Start automatisch angelegt und mit Startkategorien befüllt.

## Datenmodell ändern

Nach Änderungen an `Data/Models.cs` eine Migration erzeugen – sie wird beim nächsten Start automatisch angewendet:

```powershell
dotnet tool restore
dotnet ef migrations add <Name> --project src/Pinventory --output-dir Data/Migrations
```
