import AppKit

enum NotchGeometry {
    /// Visible lip under the camera housing. The housing itself has no pixels,
    /// so a window that only covers it never appears.
    static let chin: CGFloat = 22

    static func preferredScreen() -> NSScreen? {
        NSScreen.screens.first { notchBand($0) != nil } ?? NSScreen.main
    }

    /// The camera housing, in screen coordinates.
    static func notchBand(_ screen: NSScreen) -> CGRect? {
        guard #available(macOS 12.0, *),
              let left = screen.auxiliaryTopLeftArea,
              let right = screen.auxiliaryTopRightArea,
              left.width > 0,
              right.width > 0
        else {
            return nil
        }

        let height = max(left.height, right.height, 1)
        let width = abs(right.minX - left.maxX)
        guard width > 1 else {
            return nil
        }
        let x = min(left.maxX, right.minX)
        return CGRect(x: x, y: screen.frame.maxY - height, width: width, height: height)
    }

    static func panelFrame(screen: NSScreen, expanded: Bool, meterCount: Int) -> CGRect {
        if let notch = notchBand(screen) {
            if expanded {
                let width: CGFloat = 340
                // The top of the frame still fills the housing. The 220 points of
                // content room start where the housing ends, so text is not drawn
                // into the part of the screen that has no pixels.
                let height = 220 + notch.height
                return CGRect(
                    x: notch.midX - width / 2,
                    y: screen.frame.maxY - height,
                    width: width,
                    height: height)
            }
            return CGRect(
                x: notch.minX,
                y: notch.minY - chin,
                width: notch.width,
                height: notch.height + chin)
        }

        let menuBar = max(screen.frame.maxY - screen.visibleFrame.maxY, 24)
        let width: CGFloat = expanded ? 340 : CGFloat(max(meterCount, 1)) * 44 + 20
        let height: CGFloat = expanded ? 220 : menuBar
        return CGRect(
            x: screen.frame.midX - width / 2,
            y: screen.frame.maxY - height,
            width: width,
            height: height)
    }
}
