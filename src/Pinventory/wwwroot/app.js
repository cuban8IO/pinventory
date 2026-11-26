// Kleine Helfer für Blazor-Komponenten.
window.pinventory = {
    /** Scrollt ein Element (z.B. den markierten Mouser-Treffer) in den sichtbaren Bereich. */
    scrollIntoView: (id) => document.getElementById(id)?.scrollIntoView({ block: "nearest" }),
};
