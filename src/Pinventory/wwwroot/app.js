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
        last: { text: "", time: 0 },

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
            const tick = async () => {
                if (!this.stream) return;
                try {
                    const codes = await detector.detect(video);
                    // 2D-Codes zuerst (enthalten alle Angaben), denselben Code nicht mehrfach melden.
                    const code = codes.sort((a, b) => (a.format === "code_128") - (b.format === "code_128"))[0];
                    const now = Date.now();
                    if (code && !(code.rawValue === this.last.text && now - this.last.time < 4000)) {
                        this.last = { text: code.rawValue, time: now };
                        navigator.vibrate?.(60);
                        await dotnet.invokeMethodAsync("OnCodeScanned", code.rawValue);
                    }
                } catch { /* Bild noch nicht bereit */ }
                this.timer = setTimeout(tick, 250);
            };
            tick();
            return "ok";
        },

        stop() {
            clearTimeout(this.timer);
            this.timer = null;
            this.stream?.getTracks().forEach((t) => t.stop());
            this.stream = null;
        },
    },
};
