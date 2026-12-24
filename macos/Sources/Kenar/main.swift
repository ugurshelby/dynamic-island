import AppKit
import SwiftUI

final class FloatingPanel: NSPanel {
    override var canBecomeKey: Bool { true }
    override var canBecomeMain: Bool { false }
    override func animationResizeTime(_ newFrame: NSRect) -> TimeInterval { 0.18 }
    override func cancelOperation(_ sender: Any?) { collapse?() }
    var collapse: (() -> Void)?
}

final class Desktop: NSObject, NSApplicationDelegate {
    let state = KenarState()
    let edge = Surface(false)
    let island = Surface(true)
    var panels: [FloatingPanel] = []
    var shade: NSWindow?
    var item: NSStatusItem?
    var shown = true
    var screen: NSScreen? { NSScreen.screens.first }

    func applicationDidFinishLaunching(_ notification: Notification) {
        if CommandLine.arguments.contains("--capture") {
            capture()
            return
        }
        if let seconds = UserDefaults.standard.object(forKey: "duration") as? Int {
            state.focus.reset(seconds)
        }
        let tint = NSWindow(contentRect: .zero, styleMask: .borderless, backing: .buffered, defer: false)
        tint.level = NSWindow.Level(rawValue: NSWindow.Level.floating.rawValue - 1)
        tint.backgroundColor = .black
        tint.isOpaque = false
        tint.ignoresMouseEvents = true
        tint.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle]
        shade = tint
        state.onDim = { [weak self] value in
            guard let self, let screen = self.screen else { return }
            tint.setFrame(screen.frame, display: true)
            tint.alphaValue = value / 100
            if value > 0 && self.shown { tint.orderFrontRegardless() } else { tint.orderOut(nil) }
        }
        for surface in [edge, island] {
            let window = FloatingPanel(contentRect: .zero, styleMask: [.borderless, .nonactivatingPanel],
                                       backing: .buffered, defer: false)
            window.isOpaque = false
            window.backgroundColor = .clear
            window.level = .floating
            window.hidesOnDeactivate = false
            window.hasShadow = false
            window.isMovable = false
            window.acceptsMouseMovedEvents = true
            window.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle, .stationary]
            window.collapse = { [weak surface] in surface?.close() }
            let host = NSHostingView(rootView: Panel(state: state, surface: surface))
            host.sizingOptions = []
            window.contentView = host
            panels.append(window)
            surface.layout = { [weak self] in self?.place() }
            surface.keyboard = { [weak window] in window?.makeKey() }
        }
        state.refreshLayout = { [weak self] in self?.place() }
        item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        item?.button?.image = NSImage(systemSymbolName: "sidebar.left", accessibilityDescription: "Kenar")
        let menu = NSMenu()
        for (title, action, key) in [
            ("Paneli aç", #selector(reveal), "k"),
            ("Göster / Gizle", #selector(toggle), "h"),
            ("Karartmayı sıfırla", #selector(resetShade), "0"),
            ("Kenar’dan çık", #selector(quit), "q")
        ] {
            menu.addItem(withTitle: title, action: action, keyEquivalent: key).target = self
        }
        item?.menu = menu
        place(false)
        for window in panels { window.orderFrontRegardless() }
        state.start()
        if !UserDefaults.standard.bool(forKey: "introduced") {
            edge.show(pin: true)
            UserDefaults.standard.set(true, forKey: "introduced")
        }
        if CommandLine.arguments.contains("--smoke") {
            edge.show(.calc)
            island.show()
            DispatchQueue.main.asyncAfter(deadline: .now() + 1) { [self] in
                precondition(panels.count == 2 && panels.allSatisfy { $0.isVisible && $0.frame.width == 348 })
                edge.close()
                island.close()
                print("Kenar panels OK")
                NSApp.terminate(nil)
            }
        }
    }

    func applicationDidChangeScreenParameters(_ notification: Notification) {
        place(false)
        state.onDim?(state.dim)
    }

    func place(_ animate: Bool = true) {
        guard let screen, panels.count == 2 else { return }
        let right = UserDefaults.standard.bool(forKey: "right")
        for (surface, window) in zip([edge, island], panels) {
            let size = surface.size(state)
            let x = surface.island ? screen.frame.midX - size.width/2 :
                right ? screen.frame.maxX - size.width : screen.frame.minX
            let y = surface.island ?
                min(screen.frame.maxY - screen.safeAreaInsets.top, screen.visibleFrame.maxY) - 5 - size.height :
                screen.visibleFrame.midY - size.height / 2
            let rect = CGRect(origin: CGPoint(x: x.rounded(), y: y.rounded()), size: size)
            if rect != window.frame {
                window.setFrame(rect, display: true, animate: animate && !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion)
            }
        }
    }

    @objc func toggle() {
        shown.toggle()
        for window in panels {
            if shown { window.orderFrontRegardless() } else { window.orderOut(nil) }
        }
        state.onDim?(state.dim)
    }
    @objc func reveal() {
        if !shown { toggle() }
        edge.show(pin: true)
    }
    @objc func resetShade() { state.dim = 0 }
    @objc func quit() { NSApp.terminate(nil) }

    func capture() {
        state.battery = "%84"
        state.wifi = "Bağlı"
        state.volumeEnabled = true
        state.volume = 62
        state.track = Track(title: "Gün Batımı", artist: "Ada Deniz", playing: true, elapsed: 93, length: 245)
        for (name, view, page) in [("mac", edge, Page.home), ("focus", island, .focus),
                                   ("calc", edge, .calc), ("media", island, .home)] {
            view.show(page)
            let host = NSHostingView(rootView: Panel(state: state, surface: view))
            let window = NSWindow(contentRect: CGRect(origin: .zero, size: view.size(state)),
                                  styleMask: .borderless, backing: .buffered, defer: false)
            window.backgroundColor = .clear
            window.isOpaque = false
            window.contentView = host
            window.orderFrontRegardless()
            window.displayIfNeeded()
            host.appearance = NSAppearance(named: .darkAqua)
            host.layoutSubtreeIfNeeded()
            guard let bitmap = host.bitmapImageRepForCachingDisplay(in: host.bounds) else { exit(1) }
            host.cacheDisplay(in: host.bounds, to: bitmap)
            window.orderOut(nil)
            let data = bitmap.representation(using: .png, properties: [:])!
            try! data.write(to: URL(fileURLWithPath: "\(name).png"))
        }
        NSApp.terminate(nil)
    }
}

let app = NSApplication.shared
let desktop = Desktop()
app.setActivationPolicy(.accessory)
app.delegate = desktop
app.run()
