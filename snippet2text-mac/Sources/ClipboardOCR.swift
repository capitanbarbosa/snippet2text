import AppKit
import Vision

enum Snippet2TextError: LocalizedError {
    case noImage
    case unreadableImage
    case noText
    case vision(Error)

    var popupTitle: String {
        switch self {
        case .noImage:
            return "No image on the clipboard"
        case .unreadableImage:
            return "Couldn't read that image"
        case .noText:
            return "No text found"
        case .vision:
            return "Couldn't extract text"
        }
    }

    var errorDescription: String? {
        switch self {
        case .noImage:
            return "Copy a screenshot with Cmd+Ctrl+Shift+4, then click the icon again."
        case .unreadableImage:
            return "The clipboard did not contain a usable image."
        case .noText:
            return "Vision did not find any text in the screenshot."
        case .vision(let error):
            return error.localizedDescription
        }
    }
}

enum ClipboardOCR {
    static func extract() throws -> String {
        guard let image = imageFromClipboard() else {
            throw Snippet2TextError.noImage
        }
        guard let cgImage = cgImage(from: image) else {
            throw Snippet2TextError.unreadableImage
        }
        return try recognizeText(in: cgImage)
    }

    static func copyToClipboard(_ string: String) {
        let pasteboard = NSPasteboard.general
        pasteboard.clearContents()
        pasteboard.setString(string, forType: .string)
    }

    private static func imageFromClipboard() -> NSImage? {
        let pasteboard = NSPasteboard.general
        if let image = NSImage(pasteboard: pasteboard) {
            return image
        }

        let urls = pasteboard.readObjects(forClasses: [NSURL.self], options: nil) as? [URL] ?? []
        for url in urls {
            if let image = NSImage(contentsOf: url) {
                return image
            }
        }
        return nil
    }

    private static func cgImage(from image: NSImage) -> CGImage? {
        guard let tiff = image.tiffRepresentation,
              let bitmap = NSBitmapImageRep(data: tiff)
        else {
            return nil
        }
        return bitmap.cgImage
    }

    private static func recognizeText(in cgImage: CGImage) throws -> String {
        let request = VNRecognizeTextRequest()
        request.recognitionLevel = .accurate
        request.usesLanguageCorrection = true
        if #available(macOS 14.0, *) {
            request.automaticallyDetectsLanguage = true
        }

        do {
            try VNImageRequestHandler(cgImage: cgImage, options: [:]).perform([request])
        } catch {
            throw Snippet2TextError.vision(error)
        }

        let lines = (request.results ?? []).compactMap { observation in
            observation.topCandidates(1).first?.string
        }
        let text = lines
            .joined(separator: "\n")
            .trimmingCharacters(in: .whitespacesAndNewlines)
        guard !text.isEmpty else {
            throw Snippet2TextError.noText
        }
        return text
    }
}
