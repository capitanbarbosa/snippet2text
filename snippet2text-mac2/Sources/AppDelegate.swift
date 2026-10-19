import AppKit
import UserNotifications

final class AppDelegate: NSObject, NSApplicationDelegate {
    private var statusItem: NSStatusItem?
    private var statusMenu: NSMenu?
    private var restoreWorkItem: DispatchWorkItem?

    func applicationDidFinishLaunching(_ notification: Notification) {
        NSApp.setActivationPolicy(.accessory)
        setupStatusItem()
        UNUserNotificationCenter.current().requestAuthorization(options: [.alert]) { _, _ in }
    }

    private func setupStatusItem() {
        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        if let button = item.button {
            let image = NSImage(
                systemSymbolName: "text.viewfinder",
                accessibilityDescription: "Snippet2Text"
            )
            image?.isTemplate = true
            button.image = image
            if image == nil {
                button.title = "Aa"
            }
            button.toolTip = "Snippet2Text — click to copy text from the clipboard image"
            button.target = self
            button.action = #selector(statusItemClicked)
            button.sendAction(on: [.leftMouseUp, .rightMouseUp])
        }

        let menu = NSMenu()
        menu.addItem(NSMenuItem(
            title: "Extract Text from Clipboard",
            action: #selector(extractClicked),
            keyEquivalent: ""
        ))
        menu.addItem(.separator())
        menu.addItem(NSMenuItem(
            title: "Quit Snippet2Text",
            action: #selector(quit),
            keyEquivalent: "q"
        ))
        statusMenu = menu
        statusItem = item
    }

    @objc private func statusItemClicked() {
        if NSApp.currentEvent?.type == .rightMouseUp {
            showMenu()
        } else {
            extractClicked()
        }
    }

    private func showMenu() {
        guard let statusItem, let button = statusItem.button, let statusMenu else { return }
        statusItem.menu = statusMenu
        button.performClick(nil)
        statusItem.menu = nil
    }

    @objc private func extractClicked() {
        showStatus("…")
        do {
            let text = try ClipboardOCR.extract()
            ClipboardOCR.copyToClipboard(text)
            showStatus("✓", restoreAfter: 1.2)
            notify(title: "Copied to clipboard", body: preview(text))
        } catch {
            NSSound.beep()
            showStatus("!", restoreAfter: 1.6)
            notify(title: "Snippet2Text", body: error.localizedDescription)
        }
    }

    @objc private func quit() {
        NSApp.terminate(nil)
    }

    private func showStatus(_ title: String, restoreAfter: TimeInterval? = nil) {
        guard let button = statusItem?.button else { return }
        restoreWorkItem?.cancel()
        button.image = nil
        button.title = title

        guard let restoreAfter else { return }
        let work = DispatchWorkItem { [weak self] in
            self?.restoreIcon()
        }
        restoreWorkItem = work
        DispatchQueue.main.asyncAfter(deadline: .now() + restoreAfter, execute: work)
    }

    private func restoreIcon() {
        guard let button = statusItem?.button else { return }
        button.title = ""
        let image = NSImage(
            systemSymbolName: "text.viewfinder",
            accessibilityDescription: "Snippet2Text"
        )
        image?.isTemplate = true
        button.image = image
        if image == nil {
            button.title = "Aa"
        }
    }

    private func preview(_ text: String) -> String {
        if text.count <= 220 {
            return text
        }
        return String(text.prefix(220)) + "…"
    }

    private func notify(title: String, body: String) {
        let content = UNMutableNotificationContent()
        content.title = title
        content.body = body
        let request = UNNotificationRequest(
            identifier: UUID().uuidString,
            content: content,
            trigger: nil
        )
        UNUserNotificationCenter.current().add(request)
    }
}
