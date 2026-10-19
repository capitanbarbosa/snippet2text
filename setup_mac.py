from setuptools import setup

APP = ["snippet2text_menubar.py"]
DATA_FILES = []
OPTIONS = {
    "argv_emulation": False,
    "plist": {
        "CFBundleName": "Snippet2Text",
        "CFBundleDisplayName": "Snippet2Text",
        "CFBundleIdentifier": "com.snippet2text.menubar",
        "CFBundleShortVersionString": "1.0.0",
        "CFBundleVersion": "1.0.0",
        "LSMinimumSystemVersion": "12.0",
        "LSUIElement": True,
        "NSHighResolutionCapable": True,
        "NSAppleEventsUsageDescription": (
            "Snippet2Text reads screenshot images from the clipboard to convert them to text."
        ),
    },
    "packages": [
        "rumps",
        "PIL",
        "pytesseract",
        "pyperclip",
        "objc",
        "AppKit",
        "Foundation",
        "Cocoa",
        "CoreFoundation",
    ],
}

setup(
    app=APP,
    name="Snippet2Text",
    data_files=DATA_FILES,
    options={"py2app": OPTIONS},
    setup_requires=["py2app"],
)
