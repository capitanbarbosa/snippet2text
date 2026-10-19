#!/usr/bin/env python3
"""Mac menu bar app for Snippet2Text.

Click the Aa icon in the menu bar, then Extract Text from Clipboard.
The recognized text replaces the clipboard so you can paste it.
"""

from __future__ import annotations

import io
import os
import shutil
import subprocess
import sys
import tempfile

import PIL.Image
import pytesseract
import rumps

HOMEBREW_PATHS = "/opt/homebrew/bin:/usr/local/bin"


class ClipboardImageError(Exception):
    """Raised when the clipboard does not contain a usable image."""


class TesseractMissingError(Exception):
    """Raised when the Tesseract binary cannot be found."""


def _nsdata_to_bytes(data) -> bytes:
    return bytes(data)


def grab_clipboard_image() -> PIL.Image.Image:
    """Return a PIL image from the clipboard, or raise ClipboardImageError."""
    image = _grab_with_appkit()
    if image is not None:
        return image

    image = _grab_with_pngpaste()
    if image is not None:
        return image

    image = _grab_with_imagegrab()
    if image is not None:
        return image

    raise ClipboardImageError(
        "Copy a screenshot first (Cmd+Ctrl+Shift+4), then try again."
    )


def _grab_with_appkit() -> PIL.Image.Image | None:
    try:
        from AppKit import (  # type: ignore
            NSImage,
            NSPasteboard,
            NSPasteboardTypeFileURL,
            NSPasteboardTypePNG,
            NSPasteboardTypeTIFF,
        )
        from Foundation import NSURL  # type: ignore
    except ImportError:
        return None

    pasteboard = NSPasteboard.generalPasteboard()

    for pasteboard_type in (NSPasteboardTypePNG, NSPasteboardTypeTIFF):
        data = pasteboard.dataForType_(pasteboard_type)
        if data is not None:
            return PIL.Image.open(io.BytesIO(_nsdata_to_bytes(data)))

    file_url = pasteboard.stringForType_(NSPasteboardTypeFileURL)
    if file_url:
        path = NSURL.URLWithString_(file_url).path()
        if path and os.path.isfile(path):
            return PIL.Image.open(path)

    ns_image = NSImage.alloc().initWithPasteboard_(pasteboard)
    if ns_image is None:
        return None
    tiff = ns_image.TIFFRepresentation()
    if tiff is None:
        return None
    return PIL.Image.open(io.BytesIO(_nsdata_to_bytes(tiff)))


def _grab_with_pngpaste() -> PIL.Image.Image | None:
    pngpaste = shutil.which("pngpaste") or "/opt/homebrew/bin/pngpaste"
    if not os.path.isfile(pngpaste):
        return None

    handle, path = tempfile.mkstemp(suffix=".png")
    os.close(handle)
    try:
        result = subprocess.run(
            [pngpaste, path],
            capture_output=True,
            text=True,
            env=_path_env(),
        )
        if result.returncode != 0 or not os.path.getsize(path):
            return None
        return PIL.Image.open(path).copy()
    finally:
        if os.path.exists(path):
            os.unlink(path)


def _grab_with_imagegrab() -> PIL.Image.Image | None:
    try:
        from PIL import ImageGrab
    except ImportError:
        return None

    grabbed = ImageGrab.grabclipboard()
    if isinstance(grabbed, PIL.Image.Image):
        return grabbed
    if isinstance(grabbed, list):
        for path in grabbed:
            if os.path.isfile(path):
                return PIL.Image.open(path)
    return None


def _path_env() -> dict[str, str]:
    env = os.environ.copy()
    env["PATH"] = f"{HOMEBREW_PATHS}:{env.get('PATH', '')}"
    return env


def configure_tesseract() -> str:
    os.environ["PATH"] = f"{HOMEBREW_PATHS}:{os.environ.get('PATH', '')}"
    for candidate in (
        shutil.which("tesseract"),
        "/opt/homebrew/bin/tesseract",
        "/usr/local/bin/tesseract",
    ):
        if candidate and os.path.isfile(candidate) and os.access(candidate, os.X_OK):
            pytesseract.pytesseract.tesseract_cmd = candidate
            return candidate
    raise TesseractMissingError(
        "Install Tesseract with Homebrew:\n\nbrew install tesseract"
    )


def ocr_clipboard() -> str:
    configure_tesseract()
    image = grab_clipboard_image()
    return pytesseract.image_to_string(image)


class Snippet2TextApp(rumps.App):
    def __init__(self):
        super().__init__(
            "Snippet2Text",
            title="Aa",
            quit_button="Quit Snippet2Text",
        )

    @rumps.clicked("Extract Text from Clipboard")
    def extract(self, _):
        previous_title = self.title
        self.title = "…"
        try:
            text = ocr_clipboard()
        except ClipboardImageError as exc:
            rumps.alert("No image on the clipboard", str(exc))
            return
        except TesseractMissingError as exc:
            rumps.alert("Tesseract not found", str(exc))
            return
        except Exception as exc:
            rumps.alert("OCR failed", str(exc))
            return
        finally:
            self.title = previous_title

        import pyperclip

        pyperclip.copy(text)
        preview = text.strip() or "(no text found)"
        if len(preview) > 220:
            preview = preview[:220] + "…"
        rumps.notification(
            title="Snippet2Text",
            subtitle="Copied to clipboard",
            message=preview,
        )


def _run_once() -> int:
    try:
        text = ocr_clipboard()
    except (ClipboardImageError, TesseractMissingError) as exc:
        print(exc, file=sys.stderr)
        return 1

    import pyperclip

    pyperclip.copy(text)
    print(text)
    return 0


if __name__ == "__main__":
    if "--once" in sys.argv:
        sys.exit(_run_once())
    Snippet2TextApp().run()
