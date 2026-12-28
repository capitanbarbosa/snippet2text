# Snippet2Text Mac 2

Native macOS menu bar app. Left-click the icon to turn the clipboard image into text.

This rewrite drops Python, Tesseract, and `pngpaste`. It uses AppKit for the status item and clipboard, and Apple’s Vision framework for OCR, so it can live in the menu bar as a real `.app`.

## Use it

```bash
./build.sh
open dist/Snippet2Text.app
```

A viewfinder icon appears on the right side of the menu bar.

1. Copy a screenshot with **Cmd+Ctrl+Shift+4**.
2. **Left-click** the icon. The recognized text replaces the clipboard.
3. Paste anywhere.
4. **Right-click** the icon to toggle **Run at Startup** or to quit.

The icon flashes `…` while reading, `✓` on success, and `!` if there is no image (or no text).

## Why this stack

The original `snippet-text-mac.pyw` is a one-shot Python script. A script cannot stay in the menu bar. The Python `rumps` wrapper can, but packaging it as a Mac app fights system Python and still needs Homebrew Tesseract.

| Need | This app |
| --- | --- |
| Menu bar icon | `NSStatusItem` |
| Click to run | Left-click extracts immediately |
| Clipboard image | `NSPasteboard` / `NSImage` |
| OCR | Vision (`VNRecognizeTextRequest`) |
| No Dock icon | `LSUIElement` |
| Distribution | `dist/Snippet2Text.app` |

Requires macOS 13+. No Homebrew dependencies.

## Install / share

Copy `dist/Snippet2Text.app` to `/Applications`. To start it at login, right-click the icon and check **Run at Startup** (it also appears under **System Settings → General → Login Items**).

The app is ad-hoc signed. On another Mac, first launch is usually right-click → **Open**, or:

```bash
xattr -dr com.apple.quarantine /Applications/Snippet2Text.app
```

Notarized “just double-click” installs need an Apple Developer account.

## CLI smoke test

After a build:

```bash
./dist/Snippet2Text.app/Contents/MacOS/Snippet2Text --once
```

Prints the OCR result and copies it, without showing the menu bar icon.
