# Snippet2Text for Windows

A tray app that reads an image on the clipboard and puts the text back, ready to paste. It is the Windows version of [`snippet2text-mac`](../snippet2text-mac), packaged as an MSIX so it can be submitted to the Microsoft Store.

It uses the Windows OCR engine (`Windows.Media.Ocr`), the same on-device recognizer Windows ships for the display language. There is no Tesseract install and no network call.

## What it does

The icon sits in the notification area on the taskbar (the corner by the clock).

- **Left-click** it to open the app window, with a Read button and the options. Click again, or elsewhere, to close it.
- **Right-click** it for the menu: open, extract, letters and numbers only, Run at startup, and Quit.
- **Keyboard shortcut** reads the clipboard image without opening the window. The default is `Ctrl+Shift+O`; change it in the app window.
- **Letters and numbers only** removes spaces, hyphens, and punctuation, so `sample-213213-000-323*111` becomes `sample213213000323111`. When it is off, line breaks and punctuation stay.
- **Run at startup** is off until you turn it on.

Windows OCR can confuse similar characters, such as zero and the letter O. Check long reference numbers after pasting.

Copy a screenshot with `Win+Shift+S`, press the shortcut, then paste. A small balloon confirms what was copied. If the clipboard has no image, the previous clipboard contents are left alone.

Windows may hide a new tray icon behind the overflow arrow (`^`). Drag Snippet2Text onto the taskbar if you want it always visible.

## Run it from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download) and Windows 10 version 2004 or later.

```powershell
cd snippet2text\windows
dotnet run --project Snippet2Text
```

The first launch opens the options window and registers `Ctrl+Shift+O`. Later launches stay in the tray.

```powershell
dotnet run --project Snippet2Text -- --self-test
dotnet run --project Snippet2Text -- --once
dotnet run --project Snippet2Text -- --once --clean
```

`--once` reads the clipboard image, prints the text, and copies it. `--clean` applies the letters-and-numbers filter. `--self-test` checks that filter.

## Store package

Normal builds are unpackaged so `dotnet run` works on a dev machine. A Store submission is an MSIX. Build one architecture at a time:

```powershell
dotnet publish Snippet2Text\Snippet2Text.csproj -c Release -p:Platform=x64 -p:RuntimeIdentifier=win-x64 -p:StoreBuild=true
dotnet publish Snippet2Text\Snippet2Text.csproj -c Release -p:Platform=ARM64 -p:RuntimeIdentifier=win-arm64 -p:StoreBuild=true
```

To build the single file you upload (both architectures, with .NET included):

```powershell
powershell -ExecutionPolicy Bypass -File tools\package.ps1
```

It writes `Snippet2Text\AppPackages\Snippet2Text_<version>.msixbundle`. Partner Center signs it for you. Listing text, screenshot and privacy policy are in [`store`](store).

Before you submit:

1. Reserve the name **Snippet2Text** in [Partner Center](https://partner.microsoft.com/dashboard).
2. In `Snippet2Text\Package.appxmanifest`, replace the `Identity` `Name` with the package name Partner Center assigns, and `Publisher="CN=Snippet2Text"` with the publisher identity it shows (it looks like `CN=xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx`). Set `PublisherDisplayName` to the name on the account.
3. Bump `Version` in the manifest and in `Snippet2Text.csproj` together (`1.0.0.0` is four numbers in the manifest).
4. Upload the x64 and ARM64 packages, or a bundle of both.
5. The app does not collect or send data. OCR runs on the PC. The Store listing still needs a privacy policy URL; a page that says the app stays offline is enough.
6. Category: Productivity. Age rating: the app has no user content, ads, or network.

The package requests `runFullTrust`, which desktop WinUI apps need for a tray icon, a global shortcut, and clipboard access while another app is in front. Declare that in the submission notes if the form asks.

Windows OCR has to be installed for the language you read. That feature is included with a display language. If it is missing, the app says so and points at Settings, Time & language, Language & region, Optical character recognition.

## Project layout

| Piece | Role |
| --- | --- |
| `OptionsWindow` | Options: shortcut, cleanup mode, startup, and a Read button |
| `TrayHotkey` | Taskbar icon, right-click menu, and global shortcut |
| `ClipboardOcr` | Clipboard bitmap in, Windows OCR text out |
| `TextCleaner` | The letters-and-numbers cleanup |
| `Package.appxmanifest` | Store identity, logos, and the startup task |
