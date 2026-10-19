import AppKit
import Darwin
import Foundation

/// Strong reference: NSApplication.delegate is weak.
final class AppRuntime {
    static let shared = AppRuntime()
    let delegate = AppDelegate()
}

@main
enum Snippet2TextMain {
    static func main() {
        if CommandLine.arguments.contains("--once") {
            runOnce()
            return
        }

        let runtime = AppRuntime.shared
        let app = NSApplication.shared
        app.delegate = runtime.delegate
        app.setActivationPolicy(.accessory)
        app.run()
    }

    private static func runOnce() {
        do {
            let text = try ClipboardOCR.extract()
            ClipboardOCR.copyToClipboard(text)
            FileHandle.standardOutput.write(Data((text + "\n").utf8))
            exit(0)
        } catch {
            fputs("\(error.localizedDescription)\n", stderr)
            exit(1)
        }
    }
}
