import AppKit

enum NotchGeometry {
    static func preferredScreen() -> NSScreen? {
        NSScreen.screens.first { $0.safeAreaInsets.top > 0 } ?? NSScreen.main
    }

    static func panelFrame(screen: NSScreen, expanded: Bool) -> CGRect {
        let hasNotch = screen.safeAreaInsets.top > 0
        let width: CGFloat = expanded ? 360 : (hasNotch ? 250 : 300)
        let height: CGFloat
        if expanded {
            height = 300
        } else if hasNotch {
            height = max(screen.safeAreaInsets.top + 10, 40)
        } else {
            height = 36
        }

        let x = screen.frame.midX - width / 2
        let y = hasNotch
            ? screen.frame.maxY - height
            : screen.visibleFrame.maxY - height - 6
        return CGRect(x: x, y: y, width: width, height: height)
    }
}
