# Snippet2text - OCR Image Reader (Chrome extension)

Browser version of [snippet2text](../snippet2text): snip any area of a page, or paste an image, and get the text on your clipboard. OCR runs locally with Tesseract.js (English), nothing is uploaded.

## Install (unpacked)

1. Open `chrome://extensions`, enable **Developer mode**.
2. **Load unpacked** and pick this `extension` folder.

## Use

- **Alt+Shift+S**, the toolbar popup, or the right-click menu: drag over text on the page. The text is copied and shown in a toast.
- **Popup**: paste (Ctrl/Cmd+V), drop, or browse an image to OCR it. Recent results are kept (last 20).
- **Output modes** (same as the original scripts):
  - As-is: for code and paragraphs
  - Single line
  - Letters & digits only: the original Regexp script (strips special chars and dashes)

## Layout

| File | Role |
| --- | --- |
| `background.js` | Snip flow, screenshot crop/upscale, post-processing, history |
| `content/snip.js` | Drag-select overlay and toast (injected on demand via `activeTab`) |
| `offscreen/` | Hosts the Tesseract worker (MV3 service workers can't) |
| `popup/` | Paste/drop UI and settings |
| `lib/`, `lang/` | Bundled tesseract.js 5, WASM core, `eng` model |

Can't snip `chrome://` pages or the Web Store (Chrome blocks injection); the badge shows `!`. Add more languages by dropping `<lang>.traineddata.gz` into `lang/` and passing the code to `createWorker` in `offscreen/offscreen.js`.
