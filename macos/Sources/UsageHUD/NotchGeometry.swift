import AppKit

enum NotchGeometry {
    struct Metrics {
        var menuBarHeight: CGFloat
        var notchWidth: CGFloat
        var hasNotch: Bool
    }

    static func preferredScreen() -> NSScreen? {
        NSScreen.screens.first { metrics($0).hasNotch } ?? NSScreen.main
    }

    static func metrics(_ screen: NSScreen) -> Metrics {
        let inset = screen.frame.maxY - screen.visibleFrame.maxY
        let menuBarHeight = inset > 1 ? inset : 24
        if #available(macOS 12.0, *) {
            let left = screen.auxiliaryTopLeftArea?.width ?? 0
            let right = screen.auxiliaryTopRightArea?.width ?? 0
            if left > 0, right > 0 {
                let notch = screen.frame.width - left - right
                return Metrics(menuBarHeight: menuBarHeight, notchWidth: max(notch, 160), hasNotch: true)
            }
        }
        if screen.safeAreaInsets.top > 0 {
            return Metrics(menuBarHeight: menuBarHeight, notchWidth: 200, hasNotch: true)
        }
        return Metrics(menuBarHeight: menuBarHeight, notchWidth: 0, hasNotch: false)
    }

    static func panelFrame(screen: NSScreen, expanded: Bool, meterCount: Int, hasHeadline: Bool) -> CGRect {
        let metrics = metrics(screen)
        let width: CGFloat
        let height: CGFloat
        if expanded {
            width = 340
            height = 220
        } else if metrics.hasNotch {
            let needed: CGFloat = hasHeadline ? 220 : CGFloat(max(meterCount, 1)) * 78 + 20
            width = min(max(metrics.notchWidth, needed), metrics.notchWidth + 64)
            height = metrics.menuBarHeight
        } else {
            width = hasHeadline ? 240 : CGFloat(max(meterCount, 1)) * 78 + 20
            height = metrics.menuBarHeight
        }

        return CGRect(
            x: screen.frame.midX - width / 2,
            y: screen.frame.maxY - height,
            width: width,
            height: height)
    }
}
