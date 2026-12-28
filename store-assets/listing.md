# Chrome Web Store listing: copy and paste

## Store listing tab

**Summary (from manifest, max 132):**
Snip any area of a page or paste an image and turn it into text. OCR runs locally and the result goes to your clipboard.

**Description:**
Snippet2text turns text trapped in images into text you can paste.

Press Alt+Shift+S (or click the toolbar icon), drag over any part of the page, and the text is copied to your clipboard in about a second. You can also paste, drop or browse an image in the popup.

- Snip text from images, videos, PDFs, screenshots and anything else on screen
- Paste (Ctrl/Cmd+V), drop or upload an image in the popup
- Three output modes: as-is (code, paragraphs), single line, or letters and digits only (reference numbers, codes, bank details)
- Result copied automatically, with a status badge on the toolbar icon
- Last 20 results kept for quick re-copy
- Works offline: recognition runs inside your browser with Tesseract. Your images and text are never uploaded.

Currently recognises English text.

**Category:** Productivity
**Language:** English
**Icon:** store-assets/icon-128.png
**Screenshots:** store-assets/screenshot-1.png, screenshot-2.png

## Privacy tab

**Single purpose:**
Extract text from a selected area of a web page or from a user-supplied image and copy it to the clipboard.

**Permission justifications:**
- activeTab: Capture the visible part of the current tab, only after the user starts a snip, so the selected area can be read.
- scripting: Inject the selection overlay into the current page when the user starts a snip.
- offscreen: Host the OCR engine's web worker and perform clipboard writes, which service workers can't do.
- clipboardWrite: Copy the recognised text to the clipboard.
- contextMenus: Add the "snip text from this page" right-click item.
- storage: Save the output-mode setting, the auto-copy setting and the last 20 results locally.

**Remote code:** No. All code and OCR models are bundled in the package.

**Data usage:** Check none of the collection boxes. Certify: no selling data, no use unrelated to the single purpose, no creditworthiness or lending use.

**Privacy policy URL:** not required when no user data is collected.
