// Kleine Helfer für Blazor-Komponenten.
window.pinventory = {
    /** Scrollt ein Element (z.B. den markierten Mouser-Treffer) in den sichtbaren Bereich. */
    scrollIntoView: (id) => document.getElementById(id)?.scrollIntoView({ block: "nearest" }),
    /** Setzt den Fokus nach kurzer Verzögerung – z.B. ins Suchfeld eines gerade geöffneten Dialogs. */
    /** Bietet Text als Datei zum Herunterladen an (z.B. Fehlteilliste als CSV). */
    download: (fileName, content, mimeType) => {
        const blob = new Blob(["\ufeff" + content], { type: mimeType || "text/csv;charset=utf-8" });
        const url = URL.createObjectURL(blob);
        const a = Object.assign(document.createElement("a"), { href: url, download: fileName });
        document.body.appendChild(a);
        a.click();
        a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    },
    /** Schickt ein Formular ab (z.B. Abmelden). */
    submit: (id) => document.getElementById(id)?.submit(),
    focusLater: (selector, delay) => setTimeout(() => {
        const el = document.querySelector(selector);
        if (el && document.activeElement !== el) el.focus();
    }, delay ?? 50),
};
