// Injected on demand. Draws a drag-to-select overlay, then reports the region.
(() => {
  if (window.__snippet2text) {
    window.__snippet2text.start();
    return;
  }

  let host = null; // shadow host for overlay / toast
  let toastTimer = null;

  function ensureHost() {
    if (host && host.isConnected) return host.shadowRoot;
    host = document.createElement("div");
    host.style.cssText = "all:initial;position:fixed;inset:0;z-index:2147483647;pointer-events:none;";
    const root = host.attachShadow({ mode: "open" });
    root.innerHTML = `
      <style>
        .layer{position:fixed;inset:0;cursor:crosshair;pointer-events:auto;background:rgba(0,0,0,.28);user-select:none}
        .box{position:fixed;border:2px solid #4f8cff;background:rgba(79,140,255,.12);
             box-shadow:0 0 0 9999px rgba(0,0,0,.35);pointer-events:none;display:none}
        .hint{position:fixed;top:14px;left:50%;transform:translateX(-50%);padding:6px 12px;border-radius:8px;
              font:13px/1.3 -apple-system,system-ui,sans-serif;color:#fff;background:rgba(20,20,24,.9);pointer-events:none}
        .toast{position:fixed;right:18px;bottom:18px;max-width:340px;padding:10px 14px;border-radius:10px;
               font:13px/1.4 -apple-system,system-ui,sans-serif;color:#fff;background:rgba(20,20,24,.94);
               box-shadow:0 6px 24px rgba(0,0,0,.35);pointer-events:none;white-space:pre-wrap;word-break:break-word}
        .toast.err{background:#b3261e}
        .toast small{display:block;opacity:.65;margin-bottom:3px}
      </style>`;
    document.documentElement.appendChild(host);
    return root;
  }

  function removeLayer() {
    const root = host?.shadowRoot;
    root?.querySelectorAll(".layer,.box,.hint").forEach((n) => n.remove());
  }

  function toast(html, isError, ms) {
    const root = ensureHost();
    root.querySelectorAll(".toast").forEach((n) => n.remove());
    const t = document.createElement("div");
    t.className = "toast" + (isError ? " err" : "");
    t.innerHTML = html;
    root.appendChild(t);
    clearTimeout(toastTimer);
    if (ms) toastTimer = setTimeout(() => t.remove(), ms);
  }

  const esc = (s) => s.replace(/[&<>]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;" }[c]));

  function start() {
    const root = ensureHost();
    removeLayer();
    const layer = document.createElement("div");
    layer.className = "layer";
    const box = document.createElement("div");
    box.className = "box";
    const hint = document.createElement("div");
    hint.className = "hint";
    hint.textContent = "Drag to select text. Esc to cancel.";
    root.append(layer, box, hint);

    let sx = 0, sy = 0, dragging = false;

    const rectFrom = (x, y) => ({
      x: Math.min(sx, x), y: Math.min(sy, y), w: Math.abs(x - sx), h: Math.abs(y - sy),
    });
    const paint = (r) => {
      box.style.display = "block";
      box.style.left = r.x + "px"; box.style.top = r.y + "px";
      box.style.width = r.w + "px"; box.style.height = r.h + "px";
    };
    const cleanup = () => {
      window.removeEventListener("keydown", onKey, true);
      removeLayer();
    };
    const onKey = (e) => {
      if (e.key === "Escape") { e.preventDefault(); cleanup(); }
    };

    layer.addEventListener("mousedown", (e) => {
      e.preventDefault();
      dragging = true; sx = e.clientX; sy = e.clientY;
      paint({ x: sx, y: sy, w: 0, h: 0 });
    });
    layer.addEventListener("mousemove", (e) => { if (dragging) paint(rectFrom(e.clientX, e.clientY)); });
    layer.addEventListener("mouseup", (e) => {
      if (!dragging) return;
      dragging = false;
      const r = rectFrom(e.clientX, e.clientY);
      cleanup();
      if (r.w < 3 || r.h < 3) return;
      // Wait two frames so the overlay is gone from the captured screenshot.
      requestAnimationFrame(() => requestAnimationFrame(() => {
        chrome.runtime.sendMessage({ type: "snip-region", rect: r, dpr: window.devicePixelRatio || 1 });
      }));
    });
    window.addEventListener("keydown", onKey, true);
  }

  chrome.runtime.onMessage.addListener(async (msg) => {
    if (msg.type === "snip-start") start();
    else if (msg.type === "snip-status") toast("Reading text…", false, 0);
    else if (msg.type === "snip-result") {
      if (msg.error) return toast(esc(msg.error), true, 4000);
      if (!msg.text) return toast("No text found in that area.", true, 3000);
      const preview = msg.text.length > 280 ? msg.text.slice(0, 280) + "…" : msg.text;
      toast(`<small>${msg.copied ? "Text copied to clipboard" : "Text extracted (not copied)"}</small>${esc(preview)}`, false, 4500);
    }
  });

  window.__snippet2text = { start };
})();
