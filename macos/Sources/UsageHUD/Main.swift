import AppKit
import SwiftUI

@main
enum Main {
    static func main() {
        let app = NSApplication.shared
        let delegate = AppDelegate()
        app.delegate = delegate
        AppDelegate.shared = delegate
        app.setActivationPolicy(.accessory)
        app.run()
    }
}

final class AppDelegate: NSObject, NSApplicationDelegate {
    static var shared: AppDelegate?

    private var statusItem: NSStatusItem!
    private var panel: NotchPanel!
    private var settings: SettingsWindow?
    private let client = WorkerClient()
    private var timer: Timer?

    func applicationDidFinishLaunching(_ notification: Notification) {
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        statusItem.button?.title = "HUD"
        let menu = NSMenu()
        menu.addItem(NSMenuItem(title: "Settings", action: #selector(showSettings), keyEquivalent: ","))
        menu.addItem(NSMenuItem(title: "Quit", action: #selector(quit), keyEquivalent: "q"))
        statusItem.menu = menu

        panel = NotchPanel(client: client)
        panel.orderFrontRegardless()

        client.start()
        timer = Timer.scheduledTimer(withTimeInterval: 1, repeats: true) { [weak self] _ in
            self?.client.refresh()
            self?.panel.render()
        }

        NotificationCenter.default.addObserver(
            self,
            selector: #selector(screenChanged),
            name: NSApplication.didChangeScreenParametersNotification,
            object: nil)
    }

    @objc private func screenChanged() {
        panel.render()
    }

    @objc func showSettings() {
        if settings == nil {
            settings = SettingsWindow(client: client)
        }
        settings?.show()
        NSApp.activate(ignoringOtherApps: true)
    }

    @objc func quit() {
        client.stop()
        NSApp.terminate(nil)
    }
}
