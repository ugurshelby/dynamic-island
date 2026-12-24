import AppKit

for size in [16, 32, 128, 256, 512] {
    for factor in [1,2] {
        let pixels = size * factor
        let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: pixels, pixelsHigh: pixels,
            bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
            colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
        let scale = CGFloat(pixels)/1024
        NSGraphicsContext.current!.cgContext.scaleBy(x: scale, y: scale)
        let path = NSBezierPath(roundedRect: NSRect(x: 87,y: 87,width: 850,height: 850), xRadius: 192, yRadius: 192)
        NSGradient(starting: NSColor(calibratedRed: 0.19, green: 0.21, blue: 0.26, alpha: 1), ending: .black)!.draw(in: path, angle: -90)
        NSColor.white.setFill()
        NSBezierPath(roundedRect: NSRect(x: 253, y: 405, width: 518, height: 214), xRadius: 107,yRadius: 107).fill()
        NSColor(calibratedRed: 0.06, green: 0.51, blue: 1, alpha: 1).setFill()
        NSBezierPath(ovalIn: NSRect(x: 301,y: 453,width: 118,height: 118)).fill()
        NSGraphicsContext.restoreGraphicsState()
        let suffix = factor == 2 ? "@2x" : ""
        try rep.representation(using: .png, properties: [:])!.write(to:
            URL(fileURLWithPath: "Isoletta.iconset/icon_\(size)x\(size)\(suffix).png"))
    }
}
