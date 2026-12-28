// Snippet2text service worker: orchestrates snipping, OCR and post-processing.

const DEFAULTS = { mode: "asis", autoCopy: true, history: [] };
const HISTORY_LIMIT = 20;

// ---------- settings ----------
async function getSettings() {
  return { ...DEFAULTS, ...(await chrome.storage.local.get(DEFAULTS)) };
}

// ---------- text post-processing (mirrors the original scripts) ----------
// asis:    text exactly as recognised (good for copying code)
// oneline: collapse all whitespace into single spaces
// alnum:   the original "Regexp" script: drop everything but letters, digits
//          and underscores, then remove dashes (bank refs, form transcription)
function postProcess(text, mode) {
  const trimmed = text.replace(/\s+$/g, "").replace(/^\s*\n/, "");
  switch (mode) {
    case "oneline":
      return trimmed.replace(/\s+/g, " ").trim();
    case "alnum":
      return trimmed.replace(/[^\w-]+/g, "").replace(/-/g, "");
    default:
      return trimmed;
  }
}

// ---------- offscreen OCR document ----------
let creating = null;
async function ensureOffscreen() {
  const url = chrome.runtime.getURL("offscreen/offscreen.html");
  const existing = await chrome.runtime.getContexts({
    contextTypes: ["OFFSCREEN_DOCUMENT"],
    documentUrls: [url],
  });
  if (existing.length) return;
  if (!creating) {
    creating = chrome.offscreen
      .createDocument({
        url,
        reasons: ["WORKERS", "CLIPBOARD"],
        justification: "Run the Tesseract OCR engine in a web worker and write results to the clipboard.",
      })
      .finally(() => (creating = null));
  }
  await creating;
}

async function runOcr(dataUrl) {
  await ensureOffscreen();
  const res = await chrome.runtime.sendMessage({ target: "offscreen", type: "ocr", dataUrl });
  if (!res || res.error) throw new Error(res?.error || "OCR failed");
  return res.text;
}

// Clipboard writes from a page need focus/user activation, which is gone by the
// time OCR finishes. The offscreen document (CLIPBOARD reason) has no such limit.
async function copyText(text) {
  await ensureOffscreen();
  const res = await chrome.runtime.sendMessage({ target: "offscreen", type: "copy", text });
  return !!res?.ok;
}

async function finish(rawText) {
  const settings = await getSettings();
  const text = postProcess(rawText, settings.mode);
  if (text) {
    const history = [{ text, at: Date.now() }, ...settings.history].slice(0, HISTORY_LIMIT);
    await chrome.storage.local.set({ history });
  }
  return text;
}

// ---------- image helpers ----------
async function cropCapture(dataUrl, rect, dpr) {
  const blob = await (await fetch(dataUrl)).blob();
  const bitmap = await createImageBitmap(blob);
  const sx = Math.max(0, Math.round(rect.x * dpr));
  const sy = Math.max(0, Math.round(rect.y * dpr));
  const sw = Math.min(bitmap.width - sx, Math.round(rect.w * dpr));
  const sh = Math.min(bitmap.height - sy, Math.round(rect.h * dpr));
  if (sw < 2 || sh < 2) throw new Error("Selection too small");
  // Tesseract does best with ~30px+ glyphs: upscale small snips.
  const scale = sh < 120 ? 3 : sh < 300 ? 2 : 1;
  const canvas = new OffscreenCanvas(sw * scale, sh * scale);
  const ctx = canvas.getContext("2d");
  ctx.imageSmoothingQuality = "high";
  ctx.drawImage(bitmap, sx, sy, sw, sh, 0, 0, sw * scale, sh * scale);
  const out = await canvas.convertToBlob({ type: "image/png" });
  return await blobToDataUrl(out);
}

function blobToDataUrl(blob) {
  return new Promise((resolve, reject) => {
    const r = new FileReader();
    r.onload = () => resolve(r.result);
    r.onerror = () => reject(r.error);
    r.readAsDataURL(blob);
  });
}

// ---------- snip flow ----------
async function startSnip(tab) {
  if (!tab?.id) return;
  try {
    await chrome.scripting.executeScript({ target: { tabId: tab.id }, files: ["content/snip.js"] });
    await chrome.tabs.sendMessage(tab.id, { type: "snip-start" });
  } catch (e) {
    flashBadge("!", "#d93025", "Snippet2text can\u2019t snip this page");
    console.warn("Cannot snip on this page:", e);
  }
}

const DEFAULT_TITLE = "Snippet2text: snip text from the screen";

// Shows a short status on the toolbar icon: a coloured badge plus a tooltip
// with the full message. Clears itself after `ms` (0 = stay until replaced).
let badgeTimer = null;
function flashBadge(text, color, title, ms = 3000) {
  clearTimeout(badgeTimer);
  chrome.action.setBadgeBackgroundColor({ color });
  chrome.action.setBadgeText({ text });
  chrome.action.setTitle({ title: title || DEFAULT_TITLE });
  if (ms) {
    badgeTimer = setTimeout(() => {
      chrome.action.setBadgeText({ text: "" });
      chrome.action.setTitle({ title: DEFAULT_TITLE });
    }, ms);
  }
}

async function handleRegion(msg, sender) {
  const tab = sender.tab;
  const notify = (m) => chrome.tabs.sendMessage(tab.id, m).catch(() => {});
  try {
    const shot = await chrome.tabs.captureVisibleTab(tab.windowId, { format: "png" });
    notify({ type: "snip-status", state: "reading" });
    flashBadge("…", "#4f8cff", "Reading text…", 0);
    const cropped = await cropCapture(shot, msg.rect, msg.dpr);
    const raw = await runOcr(cropped);
    const text = await finish(raw);
    const settings = await getSettings();
    const copied = text && settings.autoCopy ? await copyText(text) : false;
    await chrome.storage.session.set({ lastSnip: { text, copied, at: Date.now() } });
    // Pop the toolbar popup open so the result shows right next to the icon.
    chrome.action.openPopup().catch(() => {});
    notify({ type: "snip-result", text, copied });
    if (!text) flashBadge("0", "#d93025", "No text found in that area");
    else if (copied) flashBadge("✓", "#188038", "Text copied to clipboard");
    else flashBadge("✓", "#f9ab00", "Text extracted (not copied)");
  } catch (e) {
    await chrome.storage.session.set({ lastSnip: { error: String(e.message || e), at: Date.now() } });
    chrome.action.openPopup().catch(() => {});
    notify({ type: "snip-result", error: String(e.message || e) });
    flashBadge("!", "#d93025", String(e.message || e));
  }
}

// ---------- wiring ----------
chrome.runtime.onMessage.addListener((msg, sender, sendResponse) => {
  if (msg.target === "offscreen") return; // handled by the offscreen document
  switch (msg.type) {
    case "snip-region":
      handleRegion(msg, sender);
      return; // no response needed
    case "start-snip":
      chrome.tabs.query({ active: true, currentWindow: true }).then(([tab]) => startSnip(tab));
      return;
    case "ocr-image":
      // Used by the popup for pasted / dropped / uploaded images.
      runOcr(msg.dataUrl)
        .then(finish)
        .then((text) => sendResponse({ text }))
        .catch((e) => sendResponse({ error: String(e.message || e) }));
      return true; // async response
  }
});

chrome.commands.onCommand.addListener(async (command) => {
  if (command !== "snip") return;
  const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
  startSnip(tab);
});

chrome.runtime.onInstalled.addListener(() => {
  chrome.contextMenus.create({
    id: "snip",
    title: "Snippet2text: snip text from this page",
    contexts: ["page", "image", "selection"],
  });
});

chrome.contextMenus.onClicked.addListener((info, tab) => {
  if (info.menuItemId === "snip") startSnip(tab);
});
