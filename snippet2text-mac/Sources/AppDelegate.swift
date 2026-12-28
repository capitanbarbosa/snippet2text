import AppKit
import ServiceManagement
import UserNotifications

final class AppDelegate: NSObject, NSApplicationDelegate, NSPopoverDelegate {
    private var statusItem: NSStatusItem?
    private var statusMenu: NSMenu?
    private var startupItem: NSMenuItem?
    private var restoreWorkItem: DispatchWorkItem?
    private var messagePopover: NSPopover?
    private var popoverEventMonitors: [Any] = []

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
        let startup = NSMenuItem(
            title: "Run at Startup",
            action: #selector(toggleRunAtStartup),
            keyEquivalent: ""
        )
        menu.addItem(startup)
        startupItem = startup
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
        // Re-read every time: the user can change it in System Settings.
        updateStartupItem()
        statusItem.menu = statusMenu
        button.performClick(nil)
        statusItem.menu = nil
    }

    private func updateStartupItem() {
        switch SMAppService.mainApp.status {
        case .enabled:
            startupItem?.state = .on
        case .requiresApproval:
            startupItem?.state = .mixed
        default:
            startupItem?.state = .off
        }
    }

    @objc private func toggleRunAtStartup() {
        let service = SMAppService.mainApp
        do {
            switch service.status {
            case .enabled:
                try service.unregister()
            case .requiresApproval:
                // Turned off in System Settings; only the user can allow it again.
                SMAppService.openSystemSettingsLoginItems()
            default:
                try service.register()
            }
        } catch {
            NSSound.beep()
            showMessagePopup(title: "Couldn't change Run at Startup", message: error.localizedDescription)
        }
        updateStartupItem()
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
            showErrorPopup(error)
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

    private func showErrorPopup(_ error: Error) {
        let title: String
        let message: String
        if let error = error as? Snippet2TextError {
            title = error.popupTitle
            message = error.localizedDescription
        } else {
            title = "Couldn't extract text"
            message = error.localizedDescription
        }
        showMessagePopup(title: title, message: message)
    }

    private func showMessagePopup(title: String, message: String) {
        closeMessagePopup()

        let titleField = NSTextField(labelWithString: title)
        titleField.font = .systemFont(ofSize: 13, weight: .semibold)
        titleField.lineBreakMode = .byWordWrapping
        titleField.maximumNumberOfLines = 2

        let messageField = NSTextField(wrappingLabelWithString: message)
        messageField.font = .systemFont(ofSize: 12)
        messageField.textColor = .secondaryLabelColor
        messageField.preferredMaxLayoutWidth = 252

        let stack = NSStackView(views: [titleField, messageField])
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 4
        stack.edgeInsets = NSEdgeInsets(top: 12, left: 14, bottom: 12, right: 14)
        stack.frame.size = stack.fittingSize

        let controller = NSViewController()
        controller.view = stack

        let popover = NSPopover()
        popover.contentSize = stack.fittingSize
        popover.contentViewController = controller
        popover.behavior = .transient
        popover.animates = true
        popover.delegate = self

        // Accessory apps don't become key on their own, so AppKit's
        // built-in "click outside" handling never fires. Activate
        // briefly and watch mouse-downs ourselves.
        NSApp.activate(ignoringOtherApps: true)
        if let button = statusItem?.button {
            popover.show(relativeTo: button.bounds, of: button, preferredEdge: .minY)
        }
        messagePopover = popover
        startPopoverDismissMonitors()
    }

    private func closeMessagePopup() {
        stopPopoverDismissMonitors()
        messagePopover?.performClose(nil)
        messagePopover = nil
    }

    func popoverDidClose(_ notification: Notification) {
        stopPopoverDismissMonitors()
        messagePopover = nil
    }

    private func startPopoverDismissMonitors() {
        stopPopoverDismissMonitors()
        let mouseMask: NSEvent.EventTypeMask = [.leftMouseDown, .rightMouseDown, .otherMouseDown]

        let global = NSEvent.addGlobalMonitorForEvents(matching: mouseMask) { [weak self] _ in
            self?.closeMessagePopup()
        }
        if let global {
            popoverEventMonitors.append(global)
        }

        let local = NSEvent.addLocalMonitorForEvents(matching: mouseMask) { [weak self] event in
            guard let self else { return event }
            if self.isEventInsidePopover(event) {
                return event
            }
            self.closeMessagePopup()
            return event
        }
        if let local {
            popoverEventMonitors.append(local)
        }

        let keys = NSEvent.addLocalMonitorForEvents(matching: .keyDown) { [weak self] event in
            if event.keyCode == 53 {
                self?.closeMessagePopup()
                return nil
            }
            return event
        }
        if let keys {
            popoverEventMonitors.append(keys)
        }
    }

    private func stopPopoverDismissMonitors() {
        popoverEventMonitors.forEach { NSEvent.removeMonitor($0) }
        popoverEventMonitors.removeAll()
    }

    private func isEventInsidePopover(_ event: NSEvent) -> Bool {
        event.window === messagePopover?.contentViewController?.view.window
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
