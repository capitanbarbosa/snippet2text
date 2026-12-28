const $ = (id) => document.getElementById(id);
const out = $("out"), status = $("status"), drop = $("drop");

function setStatus(msg, kind = "") { status.textContent = msg; status.className = kind; }
function syncButtons() { $("copy").disabled = $("clear").disabled = !out.value; }

async function copyOut() {
  if (!out.value) return;
  await navigator.clipboard.writeText(out.value);
  setStatus("Copied");
}

function readBlob(blob) {
  return new Promise((resolve, reject) => {
    const r = new FileReader();
    r.onload = () => resolve(r.result);
    r.onerror = () => reject(r.error);
    r.readAsDataURL(blob);
  });
}

async function ocrBlob(blob) {
  setStatus("Reading…");
  out.value = "";
  try {
    const res = await chrome.runtime.sendMessage({ type: "ocr-image", dataUrl: await readBlob(blob) });
    if (res.error) throw new Error(res.error);
    out.value = res.text;
    syncButtons();
    if (!res.text) return setStatus("No text found");
    if ($("autoCopy").checked) await copyOut(); else setStatus("Done");
    loadHistory();
  } catch (e) {
    setStatus(String(e.message || e));
  }
}

function firstImage(items) {
  for (const it of items) if (it.type?.startsWith("image/")) return it.getAsFile ? it.getAsFile() : it;
  return null;
}

// paste / drop / browse
document.addEventListener("paste", (e) => {
  const f = firstImage(e.clipboardData.items);
  if (f) { e.preventDefault(); ocrBlob(f); }
});
drop.addEventListener("dragover", (e) => { e.preventDefault(); drop.classList.add("over"); });
drop.addEventListener("dragleave", () => drop.classList.remove("over"));
drop.addEventListener("drop", (e) => {
  e.preventDefault(); drop.classList.remove("over");
  const f = [...e.dataTransfer.files].find((x) => x.type.startsWith("image/"));
  if (f) ocrBlob(f);
});
$("file").addEventListener("change", (e) => { const f = e.target.files[0]; if (f) ocrBlob(f); });

// snip
$("snip").addEventListener("click", async () => {
  await chrome.runtime.sendMessage({ type: "start-snip" });
  window.close();
});

$("copy").addEventListener("click", copyOut);
$("clear").addEventListener("click", () => { out.value = ""; setStatus(""); syncButtons(); });
out.addEventListener("input", syncButtons);

// settings
(async () => {
  const s = await chrome.storage.local.get({ mode: "asis", autoCopy: true });
  document.querySelector(`input[name=mode][value=${s.mode}]`).checked = true;
  $("autoCopy").checked = s.autoCopy;
})();
document.querySelectorAll("input[name=mode]").forEach((r) =>
  r.addEventListener("change", () => chrome.storage.local.set({ mode: r.value })));
$("autoCopy").addEventListener("change", (e) => chrome.storage.local.set({ autoCopy: e.target.checked }));

// history
async function loadHistory() {
  const { history = [] } = await chrome.storage.local.get({ history: [] });
  const list = $("list");
  list.replaceChildren(...history.map((h) => {
    const li = document.createElement("li");
    li.textContent = h.text.replace(/\s+/g, " ");
    li.title = h.text;
    li.addEventListener("click", () => { out.value = h.text; syncButtons(); copyOut(); });
    return li;
  }));
  $("hist").hidden = history.length === 0;
}
loadHistory();

// Show the result of a snip that just finished (the popup is opened for it).
(async () => {
  const { lastSnip } = await chrome.storage.session.get("lastSnip");
  if (!lastSnip || Date.now() - lastSnip.at > 15000) return;
  await chrome.storage.session.remove("lastSnip");
  if (lastSnip.error) return setStatus(lastSnip.error, "err");
  out.value = lastSnip.text || "";
  syncButtons();
  if (!lastSnip.text) setStatus("No text found in that area", "err");
  else setStatus(lastSnip.copied ? "Text copied to clipboard" : "Text extracted (not copied)", lastSnip.copied ? "ok" : "warn");
})();
