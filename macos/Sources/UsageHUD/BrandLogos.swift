import SwiftUI

/// Monochrome marks from Simple Icons (CC0), traced from the product logos.
enum BrandLogo: String {
    case cursor
    case copilot
    case claude

    var path: String {
        switch self {
        case .cursor:
            "M11.503.131 1.891 5.678a.84.84 0 0 0-.42.726v11.188c0 .3.162.575.42.724l9.609 5.55a1 1 0 0 0 .998 0l9.61-5.55a.84.84 0 0 0 .42-.724V6.404a.84.84 0 0 0-.42-.726L12.497.131a1.01 1.01 0 0 0-.996 0M2.657 6.338h18.55c.263 0 .43.287.297.515L12.23 22.918c-.062.107-.229.064-.229-.06V12.335a.59.59 0 0 0-.295-.51l-9.11-5.257c-.109-.063-.064-.23.061-.23"
        case .copilot:
            "M23.922 16.997C23.061 18.492 18.063 22.02 12 22.02 5.937 22.02.939 18.492.078 16.997A.641.641 0 0 1 0 16.741v-2.869a.883.883 0 0 1 .053-.22c.372-.935 1.347-2.292 2.605-2.656.167-.429.414-1.055.644-1.517a10.098 10.098 0 0 1-.052-1.086c0-1.331.282-2.499 1.132-3.368.397-.406.89-.717 1.474-.952C7.255 2.937 9.248 1.98 11.978 1.98c2.731 0 4.767.957 6.166 2.093.584.235 1.077.546 1.474.952.85.869 1.132 2.037 1.132 3.368 0 .368-.014.733-.052 1.086.23.462.477 1.088.644 1.517 1.258.364 2.233 1.721 2.605 2.656a.841.841 0 0 1 .053.22v2.869a.641.641 0 0 1-.078.256Zm-11.75-5.992h-.344a4.359 4.359 0 0 1-.355.508c-.77.947-1.918 1.492-3.508 1.492-1.725 0-2.989-.359-3.782-1.259a2.137 2.137 0 0 1-.085-.104L4 11.746v6.585c1.435.779 4.514 2.179 8 2.179 3.486 0 6.565-1.4 8-2.179v-6.585l-.098-.104s-.033.045-.085.104c-.793.9-2.057 1.259-3.782 1.259-1.59 0-2.738-.545-3.508-1.492a4.359 4.359 0 0 1-.355-.508Zm2.328 3.25c.549 0 1 .451 1 1v2c0 .549-.451 1-1 1-.549 0-1-.451-1-1v-2c0-.549.451-1 1-1Zm-5 0c.549 0 1 .451 1 1v2c0 .549-.451 1-1 1-.549 0-1-.451-1-1v-2c0-.549.451-1 1-1Zm3.313-6.185c.136 1.057.403 1.913.878 2.497.442.544 1.134.938 2.344.938 1.573 0 2.292-.337 2.657-.751.384-.435.558-1.15.558-2.361 0-1.14-.243-1.847-.705-2.319-.477-.488-1.319-.862-2.824-1.025-1.487-.161-2.192.138-2.533.529-.269.307-.437.808-.438 1.578v.021c0 .265.021.562.063.893Zm-1.626 0c.042-.331.063-.628.063-.894v-.02c-.001-.77-.169-1.271-.438-1.578-.341-.391-1.046-.69-2.533-.529-1.505.163-2.347.537-2.824 1.025-.462.472-.705 1.179-.705 2.319 0 1.211.175 1.926.558 2.361.365.414 1.084.751 2.657.751 1.21 0 1.902-.394 2.344-.938.475-.584.742-1.44.878-2.497Z"
        case .claude:
            "m4.7144 15.9555 4.7174-2.6471.079-.2307-.079-.1275h-.2307l-.7893-.0486-2.6956-.0729-2.3375-.0971-2.2646-.1214-.5707-.1215-.5343-.7042.0546-.3522.4797-.3218.686.0608 1.5179.1032 2.2767.1578 1.6514.0972 2.4468.255h.3886l.0546-.1579-.1336-.0971-.1032-.0972L6.973 9.8356l-2.55-1.6879-1.3356-.9714-.7225-.4918-.3643-.4614-.1578-1.0078.6557-.7225.8803.0607.2246.0607.8925.686 1.9064 1.4754 2.4893 1.8336.3643.3035.1457-.1032.0182-.0728-.164-.2733-1.3539-2.4467-1.445-2.4893-.6435-1.032-.17-.6194c-.0607-.255-.1032-.4674-.1032-.7285L6.287.1335 6.6997 0l.9957.1336.419.3642.6192 1.4147 1.0018 2.2282 1.5543 3.0296.4553.8985.2429.8318.091.255h.1579v-.1457l.1275-1.706.2368-2.0947.2307-2.6957.0789-.7589.3764-.9107.7468-.4918.5828.2793.4797.686-.0668.4433-.2853 1.8517-.5586 2.9021-.3643 1.9429h.2125l.2429-.2429.9835-1.3053 1.6514-2.0643.7286-.8196.85-.9046.5464-.4311h1.0321l.759 1.1293-.34 1.1657-1.0625 1.3478-.8804 1.1414-1.2628 1.7-.7893 1.36.0729.1093.1882-.0183 2.8535-.607 1.5421-.2794 1.8396-.3157.8318.3886.091.3946-.3278.8075-1.967.4857-2.3072.4614-3.4364.8136-.0425.0304.0486.0607 1.5482.1457.6618.0364h1.621l3.0175.2247.7892.522.4736.6376-.079.4857-1.2142.6193-1.6393-.3886-3.825-.9107-1.3113-.3279h-.1822v.1093l1.0929 1.0686 2.0035 1.8092 2.5075 2.3314.1275.5768-.3218.4554-.34-.0486-2.2039-1.6575-.85-.7468-1.9246-1.621h-.1275v.17l.4432.6496 2.3436 3.5214.1214 1.0807-.17.3521-.6071.2125-.6679-.1214-1.3721-1.9246L14.38 17.959l-1.1414-1.9428-.1397.079-.674 7.2552-.3156.3703-.7286.2793-.6071-.4614-.3218-.7468.3218-1.4753.3886-1.9246.3157-1.53.2853-1.9004.17-.6314-.0121-.0425-.1397.0182-1.4328 1.9672-2.1796 2.9446-1.7243 1.8456-.4128.164-.7164-.3704.0667-.6618.4008-.5889 2.386-3.0357 1.4389-1.882.929-1.0868-.0062-.1579h-.0546l-6.3385 4.1164-1.1293.1457-.4857-.4554.0608-.7467.2307-.2429 1.9064-1.3114Z"
        }
    }

    var color: Color {
        switch self {
        case .claude:
            Color(red: 0.851, green: 0.467, blue: 0.341)
        case .cursor, .copilot:
            .white
        }
    }
}

struct BrandMark: Shape {
    var data: String
    var animatableData: CGFloat {
        get { 0 }
        set {}
    }

    func path(in rect: CGRect) -> Path {
        let parsed = SVGPath.parse(data)
        let scale = min(rect.width, rect.height) / 24
        let scaled = parsed.applying(CGAffineTransform(scaleX: scale, y: scale))
        let shift = CGAffineTransform(
            translationX: (rect.width - 24 * scale) / 2,
            y: (rect.height - 24 * scale) / 2)
        return scaled.applying(shift)
    }
}

enum SVGPath {
    static func parse(_ data: String) -> Path {
        var path = Path()
        let values = Array(data)
        var index = 0
        var command: Character?
        var current = CGPoint.zero
        var start = CGPoint.zero
        var cubicControl = CGPoint.zero
        var firstPair = true

        func skip() {
            while index < values.count, values[index] == "," || values[index].isWhitespace {
                index += 1
            }
        }

        func number() -> CGFloat? {
            skip()
            guard index < values.count else { return nil }
            let character = values[index]
            if character.isLetter { return nil }
            let begin = index
            if character == "+" || character == "-" { index += 1 }
            var dotted = false
            var digits = false
            while index < values.count {
                let next = values[index]
                if next.isNumber {
                    digits = true
                    index += 1
                } else if next == ".", !dotted {
                    dotted = true
                    index += 1
                } else {
                    break
                }
            }
            guard digits, let value = Double(String(values[begin..<index])) else {
                index = begin
                return nil
            }
            return CGFloat(value)
        }

        func point(relative: Bool) -> CGPoint? {
            guard let x = number(), let y = number() else { return nil }
            return relative ? CGPoint(x: current.x + x, y: current.y + y) : CGPoint(x: x, y: y)
        }

        func flag() -> Bool {
            guard let value = number() else { return false }
            return value != 0
        }

        while index < values.count {
            skip()
            guard index < values.count else { break }
            if values[index].isLetter {
                let letter = values[index]
                index += 1
                if letter == "Z" || letter == "z" {
                    path.closeSubpath()
                    current = start
                    command = nil
                } else {
                    command = letter
                    firstPair = true
                }
                continue
            }
            guard let command else { break }
            let relative = command.isLowercase
            switch command.lowercased() {
            case "m":
                guard let next = point(relative: relative) else { return path }
                if firstPair {
                    path.move(to: next)
                    start = next
                } else {
                    path.addLine(to: next)
                }
                current = next
                cubicControl = next
                firstPair = false
            case "l":
                guard let next = point(relative: relative) else { return path }
                path.addLine(to: next)
                current = next
                cubicControl = next
            case "h":
                guard let x = number() else { return path }
                current.x = relative ? current.x + x : x
                path.addLine(to: current)
                cubicControl = current
            case "v":
                guard let y = number() else { return path }
                current.y = relative ? current.y + y : y
                path.addLine(to: current)
                cubicControl = current
            case "c":
                guard let c1 = point(relative: relative), let c2 = point(relative: relative), let next = point(relative: relative) else {
                    return path
                }
                path.addCurve(to: next, control1: c1, control2: c2)
                cubicControl = c2
                current = next
            case "s":
                guard let c2 = point(relative: relative), let next = point(relative: relative) else { return path }
                let reflected = CGPoint(x: 2 * current.x - cubicControl.x, y: 2 * current.y - cubicControl.y)
                path.addCurve(to: next, control1: reflected, control2: c2)
                cubicControl = c2
                current = next
            case "a":
                guard let rx = number(), let ry = number(), let rotation = number() else { return path }
                let large = flag()
                let sweep = flag()
                guard let next = point(relative: relative) else { return path }
                addArc(to: &path, from: current, rx: rx, ry: ry, rotation: rotation, large: large, sweep: sweep, to: next)
                current = next
                cubicControl = next
            default:
                return path
            }
        }
        return path
    }

    private static func addArc(to path: inout Path, from start: CGPoint, rx rx0: CGFloat, ry ry0: CGFloat, rotation: CGFloat, large: Bool, sweep: Bool, to end: CGPoint) {
        var rx = abs(rx0)
        var ry = abs(ry0)
        if rx == 0 || ry == 0 || start == end {
            path.addLine(to: end)
            return
        }
        let phi = rotation * .pi / 180
        let cosPhi = cos(phi)
        let sinPhi = sin(phi)
        let dx = (start.x - end.x) / 2
        let dy = (start.y - end.y) / 2
        let x1p = cosPhi * dx + sinPhi * dy
        let y1p = -sinPhi * dx + cosPhi * dy
        var rxsq = rx * rx
        var rysq = ry * ry
        let lambda = x1p * x1p / rxsq + y1p * y1p / rysq
        if lambda > 1 {
            let scale = sqrt(lambda)
            rx *= scale
            ry *= scale
            rxsq = rx * rx
            rysq = ry * ry
        }
        let sign: CGFloat = large == sweep ? -1 : 1
        let numerator = max(0, rxsq * rysq - rxsq * y1p * y1p - rysq * x1p * x1p)
        let denominator = rxsq * y1p * y1p + rysq * x1p * x1p
        let coefficient = sign * sqrt(numerator / max(denominator, 0.000_000_1))
        let cxp = coefficient * rx * y1p / ry
        let cyp = coefficient * -ry * x1p / rx
        let center = CGPoint(
            x: cosPhi * cxp - sinPhi * cyp + (start.x + end.x) / 2,
            y: sinPhi * cxp + cosPhi * cyp + (start.y + end.y) / 2)
        func vectorAngle(_ ux: CGFloat, _ uy: CGFloat, _ vx: CGFloat, _ vy: CGFloat) -> CGFloat {
            let dot = ux * vx + uy * vy
            let lengths = sqrt(ux * ux + uy * uy) * sqrt(vx * vx + vy * vy)
            var angle = acos(min(1, max(-1, dot / max(lengths, 0.000_000_1))))
            if ux * vy - uy * vx < 0 { angle = -angle }
            return angle
        }
        let theta = vectorAngle(1, 0, (x1p - cxp) / rx, (y1p - cyp) / ry)
        var delta = vectorAngle((x1p - cxp) / rx, (y1p - cyp) / ry, (-x1p - cxp) / rx, (-y1p - cyp) / ry)
        if !sweep, delta > 0 { delta -= 2 * .pi }
        if sweep, delta < 0 { delta += 2 * .pi }
        let segments = max(1, Int(ceil(abs(delta) / (.pi / 2))))
        let step = delta / CGFloat(segments)
        func point(_ angle: CGFloat) -> CGPoint {
            CGPoint(
                x: center.x + rx * cos(angle) * cosPhi - ry * sin(angle) * sinPhi,
                y: center.y + rx * cos(angle) * sinPhi + ry * sin(angle) * cosPhi)
        }
        func derivative(_ angle: CGFloat) -> CGPoint {
            CGPoint(
                x: -rx * sin(angle) * cosPhi - ry * cos(angle) * sinPhi,
                y: -rx * sin(angle) * sinPhi + ry * cos(angle) * cosPhi)
        }
        var angle = theta
        for _ in 0..<segments {
            let next = angle + step
            let alpha = sin(step) * (sqrt(4 + 3 * pow(tan(step / 2), 2)) - 1) / 3
            let p0 = point(angle)
            let p1 = point(next)
            let d0 = derivative(angle)
            let d1 = derivative(next)
            path.addCurve(
                to: p1,
                control1: CGPoint(x: p0.x + alpha * d0.x, y: p0.y + alpha * d0.y),
                control2: CGPoint(x: p1.x - alpha * d1.x, y: p1.y - alpha * d1.y))
            angle = next
        }
    }
}
