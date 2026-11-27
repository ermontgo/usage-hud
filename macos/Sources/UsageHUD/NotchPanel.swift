import AppKit
import SwiftUI

final class NotchPanel {
    private let panel: NSPanel
    private let host: TrackingHost
    private let client: WorkerClient
    private var hovering = false
    private var pinned = false
    var onSettings: (() -> Void)?
    var onQuit: (() -> Void)?

    init(client: WorkerClient) {
        self.client = client
        let screen = NotchGeometry.preferredScreen() ?? NSScreen.screens[0]
        let frame = NotchGeometry.panelFrame(screen: screen, expanded: false, meterCount: 0, hasHeadline: false)
        panel = NSPanel(
            contentRect: frame,
            styleMask: [.borderless, .nonactivatingPanel],
            backing: .buffered,
            defer: false)
        panel.level = .statusBar
        panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        panel.isFloatingPanel = true
        panel.hidesOnDeactivate = false
        panel.backgroundColor = .clear
        panel.isOpaque = false
        panel.hasShadow = false
        panel.ignoresMouseEvents = false
        host = TrackingHost(rootView: NotchRoot(
            snapshot: client.snapshot,
            ready: false,
            expanded: false,
            onPin: {},
            onSettings: {},
            onQuit: {}))
        host.onHover = { [weak self] inside in
            self?.hovering = inside
            self?.render()
        }
        host.onRightClick = { [weak self] in
            self?.showMenu()
        }
        panel.contentView = host
        render()
    }

    func orderFrontRegardless() {
        panel.orderFrontRegardless()
    }

    func render() {
        let snapshot = client.snapshot
        let expanded = hovering || pinned
        guard let screen = NotchGeometry.preferredScreen() ?? panel.screen ?? NSScreen.main else {
            return
        }
        let meters = snapshot.configuredMeters.count
        let frame = NotchGeometry.panelFrame(
            screen: screen,
            expanded: expanded,
            meterCount: meters,
            hasHeadline: snapshot.headline != nil)
        panel.setFrame(frame, display: true)
        host.rootView = NotchRoot(
            snapshot: snapshot,
            ready: client.ready,
            expanded: expanded,
            onPin: { [weak self] in self?.togglePin() },
            onSettings: { [weak self] in self?.onSettings?() },
            onQuit: { [weak self] in self?.onQuit?() })
    }

    private func togglePin() {
        let snapshot = client.snapshot
        if !client.ready || (snapshot.configuredMeters.isEmpty && !snapshot.showAgents) {
            onSettings?()
            return
        }
        pinned.toggle()
        render()
    }

    private func showMenu() {
        let menu = NSMenu()
        let settings = NSMenuItem(title: "Settings", action: #selector(AppDelegate.showSettings), keyEquivalent: "")
        settings.target = AppDelegate.shared
        menu.addItem(settings)
        let quit = NSMenuItem(title: "Quit", action: #selector(AppDelegate.quit), keyEquivalent: "q")
        quit.target = AppDelegate.shared
        menu.addItem(quit)
        menu.popUp(positioning: nil, at: NSEvent.mouseLocation, in: nil)
    }
}

final class TrackingHost: NSHostingView<NotchRoot> {
    var onHover: ((Bool) -> Void)?
    var onRightClick: (() -> Void)?

    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        for area in trackingAreas {
            removeTrackingArea(area)
        }
        addTrackingArea(NSTrackingArea(
            rect: bounds,
            options: [.mouseEnteredAndExited, .activeAlways, .inVisibleRect],
            owner: self,
            userInfo: nil))
    }

    override func mouseEntered(with event: NSEvent) {
        onHover?(true)
    }

    override func mouseExited(with event: NSEvent) {
        if bounds.contains(convert(event.locationInWindow, from: nil)) {
            return
        }
        onHover?(false)
    }

    override func rightMouseUp(with event: NSEvent) {
        onRightClick?()
    }
}

struct NotchRoot: View {
    var snapshot: Snapshot
    var ready: Bool
    var expanded: Bool
    var onPin: () -> Void
    var onSettings: () -> Void
    var onQuit: () -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: expanded ? 8 : 0) {
            if ready {
                if let headline = snapshot.headline {
                    Text(headline)
                        .font(.system(size: expanded ? 13 : 12, weight: .semibold))
                        .foregroundStyle(.white)
                        .lineLimit(1)
                        .onTapGesture(perform: onPin)
                }
                if snapshot.configuredMeters.isEmpty && !snapshot.showAgents {
                    Text("Set up")
                        .font(.system(size: 12, weight: .semibold))
                        .foregroundStyle(.white)
                        .onTapGesture(perform: onSettings)
                } else if expanded {
                    expandedBody
                } else {
                    collapsedBody
                }
            }
        }
        .padding(.horizontal, expanded ? 14 : 10)
        .padding(.vertical, expanded ? 12 : 0)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: expanded ? .topLeading : .center)
        .background(Color.black)
        .clipShape(RoundedRectangle(cornerRadius: expanded ? 16 : 8, style: .continuous))
    }

    private var collapsedBody: some View {
        HStack(spacing: 10) {
            ForEach(snapshot.configuredMeters) { meter in
                Text("\(meter.title) \(meter.meter.summary)")
                    .font(.system(size: 12, weight: .semibold))
                    .foregroundStyle(meter.meter.freshness == "Stale" ? Color.orange : Color.white)
                    .lineLimit(1)
            }
            if snapshot.showAgents {
                Text(agentCount)
                    .font(.system(size: 12, weight: .semibold))
                    .foregroundStyle(.white.opacity(0.85))
            }
        }
        .onTapGesture(perform: onPin)
    }

    private var expandedBody: some View {
        VStack(alignment: .leading, spacing: 6) {
            ForEach(snapshot.configuredMeters) { meter in
                VStack(alignment: .leading, spacing: 0) {
                    Text(meter.title)
                        .font(.system(size: 9, weight: .medium))
                        .foregroundStyle(.white.opacity(0.55))
                    Text(meter.meter.summary)
                        .font(.system(size: 13, weight: .semibold))
                        .foregroundStyle(meter.meter.freshness == "Stale" ? Color.orange : Color.white)
                    if let detail = meter.meter.detail, !detail.isEmpty {
                        Text(detail)
                            .font(.caption)
                            .foregroundStyle(.white.opacity(0.75))
                    }
                }
            }
            if snapshot.claude.configured {
                ForEach(snapshot.claude.windows, id: \.name) { window in
                    Text("\(window.name) \(Int(window.percentUsed.rounded()))%")
                        .font(.caption)
                        .foregroundStyle(.white.opacity(0.8))
                }
            }
            if snapshot.showAgents {
                if snapshot.agents.isEmpty {
                    Text("No recent agents")
                        .font(.caption)
                        .foregroundStyle(.white.opacity(0.7))
                } else {
                    ForEach(snapshot.agents.prefix(6)) { agent in
                        Text("\(agent.state == "Running" ? "Running" : "Done") · \(agent.name)")
                            .font(.caption)
                            .foregroundStyle(.white)
                            .lineLimit(1)
                    }
                }
            }
            HStack(spacing: 12) {
                Button("Settings", action: onSettings)
                Button("Quit", action: onQuit)
            }
            .buttonStyle(.plain)
            .font(.caption.weight(.semibold))
            .foregroundStyle(.white.opacity(0.8))
        }
    }

    private var agentCount: String {
        let running = snapshot.agents.filter { $0.state == "Running" }.count
        return running == 1 ? "1 running" : "\(running) running"
    }
}

struct NamedMeter: Identifiable {
    var title: String
    var meter: UsageMeter
    var id: String { title }
}

extension Snapshot {
    var configuredMeters: [NamedMeter] {
        [("Cursor", cursor), ("Copilot", copilot), ("Claude", claude)]
            .filter { $0.1.configured }
            .map { NamedMeter(title: $0.0, meter: $0.1) }
    }
}
