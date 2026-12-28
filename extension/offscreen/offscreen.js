// Hosts the Tesseract.js worker. Everything is bundled: no network access is needed.

let workerPromise = null;

function getWorker() {
  if (!workerPromise) {
    workerPromise = Tesseract.createWorker("eng", 1, {
      workerPath: chrome.runtime.getURL("lib/worker.min.js"),
      corePath: chrome.runtime.getURL("lib/core"),
      langPath: chrome.runtime.getURL("lang"),
      workerBlobURL: false, // load the worker straight from the extension origin
      gzip: true,
    }).catch((e) => {
      workerPromise = null; // allow a retry on the next request
      throw e;
    });
  }
  return workerPromise;
}

chrome.runtime.onMessage.addListener((msg, _sender, sendResponse) => {
  if (msg.target === "offscreen" && msg.type === "copy") {
    const ta = document.createElement("textarea");
    ta.value = msg.text;
    document.body.appendChild(ta);
    ta.select();
    const ok = document.execCommand("copy");
    ta.remove();
    sendResponse({ ok });
    return;
  }
  if (msg.target !== "offscreen" || msg.type !== "ocr") return;
  getWorker()
    .then((worker) => worker.recognize(msg.dataUrl))
    .then(({ data }) => sendResponse({ text: data.text }))
    .catch((e) => sendResponse({ error: String(e.message || e) }));
  return true;
});
