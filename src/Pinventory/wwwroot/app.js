// Kleine Helfer für Blazor-Komponenten.
window.pinventory = {
    /** Scrollt ein Element (z.B. den markierten Mouser-Treffer) in den sichtbaren Bereich. */
    scrollIntoView: (id) => document.getElementById(id)?.scrollIntoView({ block: "nearest" }),
    /** Bietet Text als Datei zum Herunterladen an (z.B. Fehlteilliste als CSV). */
    download: (fileName, content, mimeType) => {
        const blob = new Blob(["﻿" + content], { type: mimeType || "text/csv;charset=utf-8" });
        const url = URL.createObjectURL(blob);
        const a = Object.assign(document.createElement("a"), { href: url, download: fileName });
        document.body.appendChild(a);
        a.click();
        a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    },
    /** Schickt ein Formular ab (z.B. Abmelden). */
    submit: (id) => document.getElementById(id)?.submit(),
    /** Setzt den Fokus nach kurzer Verzögerung – z.B. ins Suchfeld eines gerade geöffneten Dialogs. */
    focusLater: (selector, delay) => setTimeout(() => {
        const el = document.querySelector(selector);
        if (el && document.activeElement !== el) el.focus();
    }, delay ?? 50),
    /** Öffnet den Datei- bzw. Kameradialog eines (versteckten) Eingabefelds. */
    click: (selector) => document.querySelector(selector)?.click(),

    /**
     * Live-Scanner über die Kamera (BarcodeDetector-API, z.B. Chrome/Edge auf Android und Desktop).
     * Liefert gelesene Codes an .NET (OnCodeScanned). Braucht HTTPS bzw. localhost.
     */
    scanner: {
        stream: null,
        timer: null,
        /** Zählt die Kamerastarts – eine Erkennungsschleife eines früheren Starts beendet sich damit selbst. */
        run: 0,
        /** Code-Text → Anzahl Bilder in Folge, in denen er nicht mehr zu sehen war. */
        seen: new Map(),
        /** ~2 s bei 4 Bildern pro Sekunde: kurze Aussetzer (Spiegelung, Unschärfe) zählen nicht als weg. */
        goneAfterFrames: 8,

        /** "ok", "insecure" (kein HTTPS), "nocamera" oder "unsupported". */
        async check() {
            if (!window.isSecureContext) return "insecure";
            if (!navigator.mediaDevices?.getUserMedia) return "nocamera";
            if (!("BarcodeDetector" in window)) return "unsupported";
            try {
                const formats = await BarcodeDetector.getSupportedFormats();
                return formats.includes("data_matrix") || formats.includes("qr_code") ? "ok" : "unsupported";
            } catch {
                return "unsupported";
            }
        },

        async start(videoId, dotnet) {
            this.stop();
            const video = document.getElementById(videoId);
            if (!video) return "error";
            try {
                this.stream = await navigator.mediaDevices.getUserMedia({
                    video: { facingMode: { ideal: "environment" }, width: { ideal: 1920 }, height: { ideal: 1080 } },
                    audio: false,
                });
            } catch (e) {
                return e?.name === "NotAllowedError" ? "denied" : "error";
            }
            video.srcObject = this.stream;
            video.setAttribute("playsinline", "");
            await video.play();

            const supported = await BarcodeDetector.getSupportedFormats();
            const formats = ["data_matrix", "qr_code", "code_128", "pdf417"].filter((f) => supported.includes(f));
            const detector = new BarcodeDetector({ formats });
            const run = ++this.run;
            const tick = async () => {
                if (!this.stream || run !== this.run) return;
                try {
                    const codes = (await detector.detect(video)).filter((c) => c.rawValue);
                    const visible = new Set(codes.map((c) => c.rawValue));
                    // 2D-Codes enthalten alle Angaben – Strichcodes nur melden, wenn kein 2D-Code im Bild ist.
                    const twoD = codes.filter((c) => c.format !== "code_128");
                    const fresh = [...new Set((twoD.length ? twoD : codes).map((c) => c.rawValue))]
                        .filter((text) => !this.seen.has(text));
                    this.remember(visible);
                    if (fresh.length) {
                        navigator.vibrate?.(60);
                        await dotnet.invokeMethodAsync("OnCodesScanned", fresh);
                    }
                } catch { /* Bild noch nicht bereit */ }
                if (this.stream && run === this.run) this.timer = setTimeout(tick, 250);
            };
            tick();
            return "ok";
        },

        /**
         * Merkt sich, welche Codes gerade im Bild sind. Ein Code gilt erst wieder als neu, wenn er
         * mehrere Bilder in Folge gefehlt hat – ein liegen gelassenes Etikett wird so nur einmal gemeldet,
         * egal wie lange es vor der Kamera liegt. Gezählt wird in Bildern statt Sekunden, damit eine
         * langsame Auswertung auf dem Server (Mouser-Abfrage) nicht als "verschwunden" zählt.
         */
        remember(visible) {
            for (const [text, missed] of this.seen) {
                if (visible.has(text)) this.seen.set(text, 0);
                else if (missed + 1 >= this.goneAfterFrames) this.seen.delete(text);
                else this.seen.set(text, missed + 1);
            }
            for (const text of visible) if (!this.seen.has(text)) this.seen.set(text, 0);
        },

        stop() {
            clearTimeout(this.timer);
            this.timer = null;
            this.stream?.getTracks().forEach((t) => t.stop());
            this.stream = null;
            this.seen.clear();
        },
    },
};
