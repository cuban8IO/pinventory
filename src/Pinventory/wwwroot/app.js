// Kleine Helfer für Blazor-Komponenten.
window.pinventory = {
    /** Scrollt ein Element (z.B. den markierten Mouser-Treffer) in den sichtbaren Bereich. */
    scrollIntoView: (id) => document.getElementById(id)?.scrollIntoView({ block: "nearest" }),
    /** Setzt den Fokus nach kurzer Verzögerung – z.B. ins Suchfeld eines gerade geöffneten Dialogs. */
    focusLater: (selector, delay) => setTimeout(() => {
        const el = document.querySelector(selector);
        if (el && document.activeElement !== el) el.focus();
    }, delay ?? 50),
};
