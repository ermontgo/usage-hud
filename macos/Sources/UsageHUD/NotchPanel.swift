import AppKit
import SwiftUI

final class IslandWindow: NSPanel {
    override var canBecomeKey: Bool { true }
    override var canBecomeMain: Bool { false }

    /// AppKit otherwise slides the window down into the visible frame, which
    /// places it under the notch instead of in the camera housing.
    override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect {
        frameRect
    }
}

final class NotchPanel {
    private let panel: IslandWindow
    private let host: TrackingHost
    private let client: WorkerClient
    private var hovering = false
    private var pinned = false
    var onSettings: (() -> Void)?
    var onQuit: (() -> Void)?

    init(client: WorkerClient) {
        self.client = client
        let screen = NotchGeometry.preferredScreen() ?? NSScreen.screens[0]
        let frame = NotchGeometry.panelFrame(screen: screen, expanded: false, meterCount: 0)
        panel = IslandWindow(
            contentRect: frame,
            styleMask: [.borderless, .nonactivatingPanel, .fullSizeContentView],
            backing: .buffered,
            defer: false)
        panel.level = .statusBar
        panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        panel.isFloatingPanel = true
        panel.hidesOnDeactivate = false
        panel.isMovable = false
        panel.backgroundColor = .clear
        panel.isOpaque = false
        panel.hasShadow = false
        panel.ignoresMouseEvents = false
        panel.titleVisibility = .hidden
        panel.titlebarAppearsTransparent = true
        host = TrackingHost(rootView: NotchRoot(
            snapshot: client.snapshot,
            ready: false,
            expanded: false,
            notchVoid: 0,
            onPin: {},
            onSettings: {},
            onQuit: {}))
        if #available(macOS 13.0, *) {
            host.sizingOptions = []
            host.safeAreaRegions = []
        }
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
        let frame = NotchGeometry.panelFrame(
            screen: screen,
            expanded: expanded,
            meterCount: snapshot.configuredMeters.count)
        host.rootView = NotchRoot(
            snapshot: snapshot,
            ready: client.ready,
            expanded: expanded,
            notchVoid: NotchGeometry.notchBand(screen)?.height ?? 0,
            onPin: { [weak self] in self?.togglePin() },
            onSettings: { [weak self] in self?.onSettings?() },
            onQuit: { [weak self] in self?.onQuit?() })
        panel.setFrame(frame, display: true)
        host.frame = CGRect(origin: .zero, size: frame.size)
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

    override var intrinsicContentSize: NSSize {
        guard let window else {
            return super.intrinsicContentSize
        }
        return window.frame.size
    }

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
    /// Height of the camera housing. Expanded text starts below it; the black frame still fills it.
    var notchVoid: CGFloat
    var onPin: () -> Void
    var onSettings: () -> Void
    var onQuit: () -> Void

    var body: some View {
        Group {
            if ready {
                if expanded {
                    expandedBody
                } else {
                    collapsedBody
                }
            }
        }
        .padding(.horizontal, expanded ? 14 : 4)
        .padding(.top, expanded ? expandedTop : 0)
        .padding(.bottom, expanded ? 12 : 4)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: expanded ? .topLeading : .bottom)
        .background(Color.black)
        .clipShape(RoundedRectangle(cornerRadius: expanded ? 16 : 6, style: .continuous))
        .ignoresSafeArea()
    }

    private var expandedTop: CGFloat {
        notchVoid > 0 ? notchVoid + 4 : 12
    }

    private var collapsedBody: some View {
        Group {
            if readouts.isEmpty {
                Image(systemName: "gearshape.fill")
                    .font(.system(size: 12, weight: .semibold))
                    .foregroundStyle(.white)
                    .frame(maxWidth: .infinity)
                    .onTapGesture(perform: onSettings)
            } else {
                HStack(spacing: 0) {
                    ForEach(Array(readouts.enumerated()), id: \.element.id) { index, readout in
                        if index > 0 {
                            Spacer(minLength: 0)
                        }
                        readoutView(readout)
                    }
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                .onTapGesture(perform: onPin)
            }
        }
    }

    private var readouts: [Readout] {
        var items: [Readout] = []
        if snapshot.headline != nil {
            items.append(.done)
        }
        items.append(contentsOf: snapshot.configuredMeters.map(Readout.meter))
        if snapshot.showAgents {
            items.append(.agents(runningAgents))
        }
        return items
    }

    private func readoutView(_ readout: Readout) -> some View {
        HStack(spacing: 3) {
            switch readout {
            case .done:
                Image(systemName: "checkmark.circle.fill")
                    .font(.system(size: 12, weight: .semibold))
                    .foregroundStyle(.white)
            case .meter(let meter):
                SourceIcon(title: meter.title)
                Text(meter.meter.summary)
                    .font(.system(size: 11, weight: .semibold))
                    .foregroundStyle(meter.meter.freshness == "Stale" ? Color.orange : Color.white)
                    .lineLimit(1)
            case .agents(let running):
                AgentIcon(running: running)
            }
        }
    }

    private var expandedBody: some View {
        VStack(alignment: .leading, spacing: 6) {
            if let headline = snapshot.headline {
                Text(headline)
                    .font(.system(size: 13, weight: .semibold))
                    .foregroundStyle(.white)
                    .lineLimit(1)
            }
            ForEach(snapshot.configuredMeters) { meter in
                VStack(alignment: .leading, spacing: 0) {
                    HStack(spacing: 4) {
                        SourceIcon(title: meter.title)
                        Text(meter.title)
                            .font(.system(size: 9, weight: .medium))
                            .foregroundStyle(.white.opacity(0.55))
                    }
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
                    Label("No recent agents", systemImage: "person.2")
                        .font(.caption)
                        .foregroundStyle(.white.opacity(0.7))
                } else {
                    ForEach(snapshot.agents.prefix(6)) { agent in
                        Label(agent.name, systemImage: agent.state == "Running" ? "person.2.fill" : "checkmark.circle")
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

    private var runningAgents: Int {
        snapshot.agents.filter { $0.state == "Running" }.count
    }
}

private enum Readout: Identifiable {
    case done
    case meter(NamedMeter)
    case agents(Int)

    var id: String {
        switch self {
        case .done:
            "done"
        case .meter(let meter):
            meter.id
        case .agents:
            "agents"
        }
    }
}

private struct SourceIcon: View {
    var title: String

    var body: some View {
        let logo: BrandLogo = switch title {
        case "Cursor": .cursor
        case "Copilot": .copilot
        default: .claude
        }
        BrandMark(data: logo.path)
            .fill(logo.color)
            .frame(width: 13, height: 13)
    }
}

private struct AgentIcon: View {
    var running: Int

    var body: some View {
        Image(systemName: running > 0 ? "person.2.fill" : "person.2")
            .font(.system(size: 12, weight: .semibold))
            .foregroundStyle(running > 0 ? Color.white : Color.white.opacity(0.55))
            .frame(width: 14, height: 12)
            .accessibilityLabel(running == 1 ? "1 agent running" : "\(running) agents running")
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
