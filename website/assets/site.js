// Pinventory website: lightbox, installation tabs, copy buttons, scroll effects and the current release version.
(() => {
  document.documentElement.classList.add("js");
  const de = document.documentElement.lang === "de";
  const t = de
    ? { copy: "Kopieren", copied: "Kopiert", select: "Markieren & kopieren", released: "veröffentlicht am", badge: "kostenlos & Open Source", locale: "de-DE" }
    : { copy: "Copy", copied: "Copied", select: "Select & copy", released: "released", badge: "free & open source", locale: "en" };

  // ---- Lightbox ----
  const dialog = document.getElementById("lightbox");
  const img = document.getElementById("lb-img");
  const caption = document.getElementById("lb-caption");
  const shots = [...document.querySelectorAll(".shot-button")];
  let index = 0;

  const show = (i) => {
    index = (i + shots.length) % shots.length;
    const shot = shots[index];
    img.src = shot.dataset.full;
    img.alt = shot.querySelector("img")?.alt ?? "";
    caption.textContent = shot.dataset.caption ?? "";
  };

  shots.forEach((shot, i) => shot.addEventListener("click", () => {
    show(i);
    dialog.showModal();
  }));
  dialog.querySelector(".lb-close").addEventListener("click", () => dialog.close());
  dialog.querySelector(".lb-prev").addEventListener("click", () => show(index - 1));
  dialog.querySelector(".lb-next").addEventListener("click", () => show(index + 1));
  dialog.addEventListener("click", (e) => { if (e.target === dialog) dialog.close(); });
  dialog.addEventListener("keydown", (e) => {
    if (e.key === "ArrowLeft") show(index - 1);
    if (e.key === "ArrowRight") show(index + 1);
  });

  // ---- Installation tabs (keyboard accessible) ----
  const tabs = [...document.querySelectorAll('[role="tab"]')];
  const select = (tab, focus = true) => {
    tabs.forEach((x) => {
      const on = x === tab;
      x.setAttribute("aria-selected", on);
      x.tabIndex = on ? 0 : -1;
      document.getElementById(x.getAttribute("aria-controls")).hidden = !on;
    });
    if (focus) tab.focus();
  };
  tabs.forEach((tab, i) => {
    tab.addEventListener("click", () => select(tab));
    tab.addEventListener("keydown", (e) => {
      if (e.key === "ArrowRight") select(tabs[(i + 1) % tabs.length]);
      if (e.key === "ArrowLeft") select(tabs[(i - 1 + tabs.length) % tabs.length]);
    });
  });
  const hash = location.hash.replace("#", "");
  const fromHash = tabs.find((x) => x.id === `tab-${hash}`);
  if (fromHash) { select(fromHash, false); document.getElementById("install").scrollIntoView(); }

  // ---- Copy buttons (comments after # are left out) ----
  document.querySelectorAll(".copy").forEach((button) => {
    button.textContent = t.copy;
    button.addEventListener("click", async () => {
      const text = button.parentElement.querySelector("code").innerText
        .split("\n").map((line) => line.replace(/\s+#.*$/, "")).join("\n").trim();
      try {
        await navigator.clipboard.writeText(text);
        button.textContent = t.copied;
        button.classList.add("done");
        setTimeout(() => { button.textContent = t.copy; button.classList.remove("done"); }, 1600);
      } catch {
        button.textContent = t.select;
      }
    });
  });

  // ---- Top bar: darker after scrolling, current section highlighted ----
  const topbar = document.querySelector(".topbar");
  const onScroll = () => topbar.classList.toggle("scrolled", scrollY > 8);
  addEventListener("scroll", onScroll, { passive: true });
  onScroll();

  const links = new Map([...document.querySelectorAll(".topbar nav a.nav-link")]
    .map((a) => [a.getAttribute("href").slice(1), a]));
  if ("IntersectionObserver" in window) {
    const spy = new IntersectionObserver((entries) => {
      entries.forEach((e) => {
        if (!e.isIntersecting) return;
        links.forEach((a) => a.classList.remove("active"));
        links.get(e.target.id)?.classList.add("active");
      });
    }, { rootMargin: "-45% 0px -50% 0px" });
    links.forEach((_, id) => { const el = document.getElementById(id); if (el) spy.observe(el); });

    // ---- Fade in while scrolling ----
    const reveal = new IntersectionObserver((entries) => {
      entries.forEach((e) => {
        if (!e.isIntersecting) return;
        e.target.classList.add("in");
        reveal.unobserve(e.target);
      });
    }, { rootMargin: "0px 0px -8% 0px", threshold: 0.08 });
    document.querySelectorAll(".reveal").forEach((el, i) => {
      el.style.transitionDelay = `${(i % 3) * 70}ms`;
      reveal.observe(el);
    });
  } else {
    document.querySelectorAll(".reveal").forEach((el) => el.classList.add("in"));
  }

  // ---- Current release from GitHub (cached for an hour) ----
  const render = (release) => {
    if (!release?.tag_name) return;
    const version = release.tag_name.replace(/^v/, "");
    const date = release.published_at
      ? new Date(release.published_at).toLocaleDateString(t.locale, { year: "numeric", month: "short", day: "numeric" })
      : "";
    document.getElementById("release-version").textContent = `v${version}`;
    document.getElementById("release-link").href = release.html_url;
    document.getElementById("version-link").href = release.html_url;
    document.getElementById("release-date").textContent = date ? ` · ${t.released} ${date}` : "";
    document.getElementById("version-badge").textContent = `v${version} · ${t.badge}`;
  };
  try {
    const cached = JSON.parse(localStorage.getItem("pinventory-release") ?? "null");
    if (cached && Date.now() - cached.time < 3600_000) return render(cached.release);
  } catch { /* ignore */ }
  fetch("https://api.github.com/repos/cuban8IO/pinventory/releases/latest", { headers: { Accept: "application/vnd.github+json" } })
    .then((r) => (r.ok ? r.json() : null))
    .then((release) => {
      if (!release) return;
      render(release);
      localStorage.setItem("pinventory-release", JSON.stringify({ time: Date.now(), release: { tag_name: release.tag_name, html_url: release.html_url, published_at: release.published_at } }));
    })
    .catch(() => { /* offline or rate limited – keep the static text */ });
})();
