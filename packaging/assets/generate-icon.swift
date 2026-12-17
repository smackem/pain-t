import AppKit
import CoreGraphics
import Foundation

private let canvasSize: CGFloat = 1024

private func color(_ hex: UInt32) -> CGColor {
    let red = CGFloat((hex >> 16) & 0xff) / 255
    let green = CGFloat((hex >> 8) & 0xff) / 255
    let blue = CGFloat(hex & 0xff) / 255
    return CGColor(red: red, green: green, blue: blue, alpha: 1)
}

private func drawIcon(size: Int) -> Data {
    let colorSpace = CGColorSpace(name: CGColorSpace.sRGB)!
    let bitmapInfo = CGBitmapInfo.byteOrder32Big.union(
        CGBitmapInfo(rawValue: CGImageAlphaInfo.premultipliedLast.rawValue))
    let context = CGContext(
        data: nil,
        width: size,
        height: size,
        bitsPerComponent: 8,
        bytesPerRow: size * 4,
        space: colorSpace,
        bitmapInfo: bitmapInfo.rawValue)!

    context.clear(CGRect(x: 0, y: 0, width: size, height: size))
    context.translateBy(x: 0, y: CGFloat(size))
    context.scaleBy(x: 1, y: -1)
    context.scaleBy(x: CGFloat(size) / canvasSize, y: CGFloat(size) / canvasSize)

    let background = CGPath(
        roundedRect: CGRect(x: 20, y: 20, width: 984, height: 984),
        cornerWidth: 218,
        cornerHeight: 218,
        transform: nil)
    context.addPath(background)
    context.clip()

    let gradientColors = [
        color(0x102744),
        color(0x27316f),
        color(0x542554),
        color(0x0d4c50),
    ] as CFArray
    let gradient = CGGradient(
        colorsSpace: colorSpace,
        colors: gradientColors,
        locations: [0, 0.34, 0.69, 1])!
    context.drawLinearGradient(
        gradient,
        start: CGPoint(x: 0, y: 70),
        end: CGPoint(x: 1024, y: 940),
        options: [])

    let letter = CGMutablePath()
    letter.move(to: CGPoint(x: 232, y: 872))
    letter.addLine(to: CGPoint(x: 232, y: 152))
    letter.addLine(to: CGPoint(x: 550, y: 152))
    letter.addCurve(
        to: CGPoint(x: 838, y: 378),
        control1: CGPoint(x: 754, y: 152),
        control2: CGPoint(x: 838, y: 232))
    letter.addCurve(
        to: CGPoint(x: 570, y: 600),
        control1: CGPoint(x: 838, y: 526),
        control2: CGPoint(x: 746, y: 600))
    letter.addLine(to: CGPoint(x: 482, y: 600))
    letter.addLine(to: CGPoint(x: 482, y: 872))
    letter.closeSubpath()

    letter.move(to: CGPoint(x: 482, y: 262))
    letter.addLine(to: CGPoint(x: 482, y: 490))
    letter.addLine(to: CGPoint(x: 554, y: 490))
    letter.addCurve(
        to: CGPoint(x: 726, y: 378),
        control1: CGPoint(x: 686, y: 490),
        control2: CGPoint(x: 726, y: 452))
    letter.addCurve(
        to: CGPoint(x: 554, y: 262),
        control1: CGPoint(x: 726, y: 304),
        control2: CGPoint(x: 686, y: 262))
    letter.closeSubpath()

    context.addPath(letter)
    context.setFillColor(color(0xffffff))
    context.drawPath(using: .eoFill)

    context.addPath(letter)
    context.setStrokeColor(color(0x080a12))
    context.setLineWidth(28)
    context.setLineJoin(.round)
    context.drawPath(using: .stroke)

    let image = context.makeImage()!
    let bitmap = NSBitmapImageRep(cgImage: image)
    return bitmap.representation(using: .png, properties: [:])!
}

private func appendUInt16(_ value: UInt16, to data: inout Data) {
    data.append(UInt8(value & 0xff))
    data.append(UInt8((value >> 8) & 0xff))
}

private func appendUInt32(_ value: UInt32, to data: inout Data) {
    data.append(UInt8(value & 0xff))
    data.append(UInt8((value >> 8) & 0xff))
    data.append(UInt8((value >> 16) & 0xff))
    data.append(UInt8((value >> 24) & 0xff))
}

private func makeWindowsIcon(png: Data) -> Data {
    var icon = Data([0, 0, 1, 0, 1, 0])
    icon.append(contentsOf: [0, 0, 0, 0])
    appendUInt16(1, to: &icon)
    appendUInt16(32, to: &icon)
    appendUInt32(UInt32(png.count), to: &icon)
    appendUInt32(22, to: &icon)
    icon.append(png)
    return icon
}

let assets = URL(fileURLWithPath: #filePath).deletingLastPathComponent()
let repository = assets.deletingLastPathComponent().deletingLastPathComponent()
let appAssets = repository.appendingPathComponent("src/PainT.App/Assets", isDirectory: true)
let masterPNG = drawIcon(size: 1024)
let appPNG = drawIcon(size: 256)

try masterPNG.write(to: assets.appendingPathComponent("icon-1024.png"))
try appPNG.write(to: appAssets.appendingPathComponent("icon.png"))
try makeWindowsIcon(png: appPNG).write(to: appAssets.appendingPathComponent("icon.ico"))

print("Generated 1024px, 256px, and Windows ICO PainT icons.")