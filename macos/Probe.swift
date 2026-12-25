// Looks at the running app from outside, the way a person at the Mac would. Used by live.sh.
import AppKit

// Connects a command line tool to the window server.
_ = NSApplication.shared
let arguments = CommandLine.arguments
switch arguments.count > 1 ? arguments[1] : "" {
case "windows":
    // Window bounds do not need the Screen Recording permission.
    let list = CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as? [[String: Any]] ?? []
    for window in list where window[kCGWindowOwnerName as String] as? String == "Isoletta" {
        guard let box = window[kCGWindowBounds as String] as? [String: Any],
              let bounds = CGRect(dictionaryRepresentation: box as CFDictionary) else { continue }
        print(Int(bounds.minX), Int(bounds.minY), Int(bounds.width), Int(bounds.height))
    }
case "screen":
    guard let screen = NSScreen.screens.first else {
        print("No screen")
        exit(1)
    }
    let top = max(screen.frame.maxY - screen.visibleFrame.maxY, screen.safeAreaInsets.top, NSStatusBar.system.thickness)
    // Width, height, height kept free at the top, then the edges that a Dock leaves free.
    print(Int(screen.frame.width), Int(screen.frame.height), Int(top), Int(screen.visibleFrame.minX), Int(screen.visibleFrame.maxX))
case "move":
    let point = CGPoint(x: Double(arguments[2]) ?? 0, y: Double(arguments[3]) ?? 0)
    CGWarpMouseCursorPosition(point)
    CGEvent(mouseEventSource: nil, mouseType: .mouseMoved, mouseCursorPosition: point, mouseButton: .left)?.post(tap: .cghidEventTap)
default:
    print("usage: probe windows | screen | move x y")
    exit(2)
}
