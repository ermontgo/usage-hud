import AppKit
import SwiftUI

final class NotchPanel {
    private let panel: NSPanel
    private let host: TrackingHost
    private let client: WorkerClient
    private var hovering = false
    private var pinned = false

    init(client: WorkerClient) {
        self.client = client
        let screen = NotchGeometry.preferredScreen() ?? NSScreen.screens[0]
        let frame = NotchGeometry.panelFrame(screen: screen, expanded: false)
        panel = NSPanel(
            contentRect: frame,
            styleMask: [.borderless, .nonactivatingPanel],
            backing: .buffered,
            defer: false)
        panel.level = .screenSaver
        panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary]
        panel.isFloatingPanel = true
        panel.hidesOnDeactivate = false
        panel.backgroundColor = .clear
        panel.isOpaque = false
        panel.hasShadow = false
        panel.ignoresMouseEvents = false
        host = TrackingHost(rootView: NotchRoot(snapshot: client.snapshot, expanded: false))
        host.onHover = { [weak self] inside in
            self?.hovering = inside
            self?.render()
        }
        host.onClick = { [weak self] in
            self?.pinned.toggle()
            self?.render()
        }
        panel.contentView = host
        render()
    }

    func orderFrontRegardless() {
        panel.orderFrontRegardless()
    }

    func render() {
        let snapshot = client.snapshot
        let expanded = hovering || pinned || snapshot.headline != nil
        guard let screen = NotchGeometry.preferredScreen() ?? panel.screen ?? NSScreen.main else {
            return
        }
        let frame = NotchGeometry.panelFrame(screen: screen, expanded: expanded)
        panel.setFrame(frame, display: true)
        host.rootView = NotchRoot(snapshot: snapshot, expanded: expanded)
    }
}

final class TrackingHost: NSHostingView<NotchRoot> {
    var onHover: ((Bool) -> Void)?
    var onClick: (() -> Void)?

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
        onHover?(false)
    }

    override func mouseUp(with event: NSEvent) {
        onClick?()
    }
}

struct NotchRoot: View {
    var snapshot: Snapshot
    var expanded: Bool

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            if let headline = snapshot.headline {
                Text(headline)
                    .font(.headline)
                    .foregroundStyle(.white)
            }
            HStack(spacing: 12) {
                MeterColumn(title: "Cursor", meter: snapshot.cursor)
                MeterColumn(title: "Copilot", meter: snapshot.copilot)
                MeterColumn(title: "Claude", meter: snapshot.claude)
                Text(agentCount)
                    .font(.caption.weight(.semibold))
                    .foregroundStyle(.white.opacity(0.85))
            }
            if expanded {
                ForEach([("Cursor", snapshot.cursor), ("Copilot", snapshot.copilot), ("Claude", snapshot.claude)], id: \.0) { item in
                    if let detail = item.1.detail, !detail.isEmpty {
                        Text("\(item.0): \(detail)")
                            .font(.caption)
                            .foregroundStyle(.white.opacity(0.75))
                    }
                }
                if !snapshot.claude.windows.isEmpty {
                    ForEach(snapshot.claude.windows, id: \.name) { window in
                        Text("\(window.name) \(Int(window.percentUsed.rounded()))%")
                            .font(.caption)
                            .foregroundStyle(.white.opacity(0.8))
                    }
                }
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
        }
        .padding(.horizontal, 16)
        .padding(.vertical, expanded ? 14 : 6)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: expanded ? .topLeading : .center)
        .background(Color.black)
        .clipShape(RoundedRectangle(cornerRadius: expanded ? 22 : 18, style: .continuous))
    }

    private var agentCount: String {
        let running = snapshot.agents.filter { $0.state == "Running" }.count
        return running == 1 ? "1" : "\(running)"
    }
}

private struct MeterColumn: View {
    var title: String
    var meter: UsageMeter

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            Text(title)
                .font(.system(size: 9, weight: .medium))
                .foregroundStyle(.white.opacity(0.55))
            Text(meter.summary)
                .font(.system(size: 13, weight: .semibold))
                .foregroundStyle(meter.freshness == "Stale" ? Color.orange : Color.white)
        }
    }
}
