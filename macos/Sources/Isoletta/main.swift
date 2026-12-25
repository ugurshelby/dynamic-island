import AppKit
import QuartzCore
import SwiftUI

final class FloatingPanel: NSPanel {
    override var canBecomeKey: Bool { true }
    override var canBecomeMain: Bool { false }
    override func cancelOperation(_ sender: Any?) { collapse?() }
    var collapse: (() -> Void)?
}

@MainActor
final class Desktop: NSObject, NSApplicationDelegate {
    let state = IsolettaState()
    let edge = Surface(false)
    let island = Surface(true)
    var panels: [FloatingPanel] = []
    var shades: [NSWindow] = []
    var item: NSStatusItem?
    var shown = true
    private let hotKeys = HotKeys()

    private var primaryScreen: NSScreen? { NSScreen.screens.first }

    private func edgeScreen(right: Bool) -> NSScreen? {
        let screens = NSScreen.screens
        guard let primary = screens.first else { return nil }
        if right {
            return screens.max { a, b in
                if a.frame.maxX != b.frame.maxX { return a.frame.maxX < b.frame.maxX }
                return a != primary && b == primary
            }
        }
        return screens.min { a, b in
            if a.frame.minX != b.frame.minX { return a.frame.minX < b.frame.minX }
            return a == primary && b != primary
        }
    }

    private func panelBehavior() -> NSWindow.CollectionBehavior {
        let hideInFullScreen = UserDefaults.standard.object(forKey: "hideInFullScreen") as? Bool ?? true
        var behavior: NSWindow.CollectionBehavior = [.canJoinAllSpaces, .ignoresCycle, .stationary]
        if !hideInFullScreen {
            behavior.insert(.fullScreenAuxiliary)
        }
        return behavior
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        UserDefaults.standard.register(defaults: [
            "right": false,
            "hoverOpen": true,
            "showIsland": true,
            "hideInFullScreen": true,
            "hotkeys": true
        ])

        let args = CommandLine.arguments
        let isCapture = args.contains("--capture")
        let isSmoke = args.contains("--smoke")

        if isCapture {
            capture(args)
            return
        }

        if let bundleID = Bundle.main.bundleIdentifier,
           NSRunningApplication.runningApplications(withBundleIdentifier: bundleID).count > 1 {
            if !isSmoke {
                DistributedNotificationCenter.default().post(
                    name: Notification.Name("\(bundleID).reveal"),
                    object: nil
                )
            }
            NSApp.terminate(nil)
            return
        }

        if isSmoke {
            var domain = UserDefaults.standard.volatileDomain(forName: UserDefaults.argumentDomain)
            domain["showIsland"] = true
            UserDefaults.standard.setVolatileDomain(domain, forName: UserDefaults.argumentDomain)
        }

        if let seconds = UserDefaults.standard.object(forKey: "duration") as? Int {
            state.focus.reset(seconds)
        }

        buildMainMenu()

        state.onDim = { [weak self] _ in self?.syncShades() }
        state.refreshLayout = { [weak self] in self?.place() }
        state.onLanguageChange = { [weak self] in
            self?.buildMainMenu()
            self?.buildStatusMenu()
        }
        state.onAwakeChange = { [weak self] in self?.buildStatusMenu() }
        state.onAppearanceChange = { [weak self] in self?.applyAppearance() }

        let panelLevel = NSWindow.Level(rawValue: NSWindow.Level.statusBar.rawValue + 1)
        let behavior = panelBehavior()

        for surface in [edge, island] {
            let window = FloatingPanel(
                contentRect: .zero,
                styleMask: [.borderless, .nonactivatingPanel],
                backing: .buffered,
                defer: false
            )
            window.isOpaque = false
            window.backgroundColor = .clear
            window.level = panelLevel
            window.hidesOnDeactivate = false
            window.hasShadow = false
            window.isMovable = false
            window.acceptsMouseMovedEvents = true
            window.collectionBehavior = behavior
            window.collapse = { [weak surface] in
                guard let surface else { return }
                if surface.page == .home {
                    surface.close()
                } else {
                    surface.show(.home, pin: surface.pin)
                }
            }
            let host = NSHostingView(rootView: Panel(state: state, surface: surface))
            host.sizingOptions = []
            window.contentView = host
            panels.append(window)
            surface.layout = { [weak self] in self?.place() }
            surface.keyboard = { [weak window] in window?.makeKey() }
        }

        item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        buildStatusMenu()

        let nc = NotificationCenter.default
        nc.addObserver(self, selector: #selector(menuDidBeginTracking),
                       name: NSMenu.didBeginTrackingNotification, object: nil)
        nc.addObserver(self, selector: #selector(menuDidEndTracking),
                       name: NSMenu.didEndTrackingNotification, object: nil)
        nc.addObserver(self, selector: #selector(hotKeyPressed(_:)), name: .isolettaHotKey, object: nil)
        NSWorkspace.shared.notificationCenter.addObserver(
            self, selector: #selector(didWake),
            name: NSWorkspace.didWakeNotification, object: nil
        )
        if !isSmoke, let bundleID = Bundle.main.bundleIdentifier {
            DistributedNotificationCenter.default().addObserver(
                self, selector: #selector(reveal),
                name: Notification.Name("\(bundleID).reveal"), object: nil
            )
        }

        place(false)
        applyAppearance()
        syncShades()
        state.start()

        if !isSmoke && !UserDefaults.standard.bool(forKey: "introduced") {
            edge.show(pin: true)
            UserDefaults.standard.set(true, forKey: "introduced")
        }

        if isSmoke {
            edge.show(.calc)
            island.show()
            Task { @MainActor [weak self] in
                try? await Task.sleep(nanoseconds: 1_000_000_000)
                guard let self else { return }
                precondition(self.panels.count == 2 && self.panels.allSatisfy { $0.isVisible && $0.frame.width == 348 })
                self.edge.close()
                self.island.close()
                print("Isoletta panels OK")
                NSApp.terminate(nil)
            }
        }
    }

    func applicationWillTerminate(_ notification: Notification) {
        state.stop()
    }

    func applicationDidChangeScreenParameters(_ notification: Notification) {
        place(false)
        syncShades()
    }

    private func buildMainMenu() {
        let main = NSMenu()

        let appItem = NSMenuItem()
        let appMenu = NSMenu()
        appMenu.addItem(
            withTitle: Tr("Isoletta’dan çık", "Quit Isoletta"),
            action: #selector(NSApplication.terminate(_:)),
            keyEquivalent: "q"
        )
        appItem.submenu = appMenu
        main.addItem(appItem)

        let editItem = NSMenuItem()
        let editMenu = NSMenu(title: Tr("Düzen", "Edit"))
        editMenu.addItem(withTitle: Tr("Geri al", "Undo"), action: Selector(("undo:")), keyEquivalent: "z")
        let redo = editMenu.addItem(withTitle: Tr("Yinele", "Redo"), action: Selector(("redo:")), keyEquivalent: "z")
        redo.keyEquivalentModifierMask = [.command, .shift]
        editMenu.addItem(.separator())
        editMenu.addItem(withTitle: Tr("Kes", "Cut"), action: #selector(NSText.cut(_:)), keyEquivalent: "x")
        editMenu.addItem(withTitle: Tr("Kopyala", "Copy"), action: #selector(NSText.copy(_:)), keyEquivalent: "c")
        editMenu.addItem(withTitle: Tr("Yapıştır", "Paste"), action: #selector(NSText.paste(_:)), keyEquivalent: "v")
        editMenu.addItem(withTitle: Tr("Tümünü seç", "Select All"), action: #selector(NSText.selectAll(_:)), keyEquivalent: "a")
        editItem.submenu = editMenu
        main.addItem(editItem)

        NSApp.mainMenu = main
    }

    private func buildStatusMenu() {
        item?.button?.image = NSImage(systemSymbolName: "sidebar.left", accessibilityDescription: "Isoletta")
        let menu = NSMenu()
        for (title, action) in [
            (Tr("Paneli aç", "Open panel"), #selector(reveal)),
            (Tr("Göster / Gizle", "Show / Hide"), #selector(toggle)),
            (Tr("Karartmayı sıfırla", "Reset dim"), #selector(resetShade)),
            (Tr("Isoletta’dan çık", "Quit Isoletta"), #selector(quit))
        ] {
            menu.addItem(withTitle: title, action: action, keyEquivalent: "").target = self
        }
        let awake = NSMenuItem(title: Tr("Ekranı açık tut", "Keep screen on"), action: #selector(toggleAwake), keyEquivalent: "")
        awake.target = self
        awake.state = state.awake ? .on : .off
        menu.insertItem(awake, at: 2)
        item?.menu = menu
    }

    private func syncShades() {
        let screens = NSScreen.screens
        while shades.count < screens.count {
            let tint = NSWindow(contentRect: .zero, styleMask: .borderless, backing: .buffered, defer: false)
            tint.level = .statusBar
            tint.backgroundColor = .black
            tint.isOpaque = false
            tint.ignoresMouseEvents = true
            tint.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle]
            shades.append(tint)
        }
        while shades.count > screens.count {
            shades.removeLast().orderOut(nil)
        }
        let alpha = state.dim / 100
        for (shade, screen) in zip(shades, screens) {
            if shade.frame != screen.frame {
                shade.setFrame(screen.frame, display: true)
            }
            shade.alphaValue = alpha
            if state.dim > 0 {
                shade.orderFrontRegardless()
            } else {
                shade.orderOut(nil)
            }
        }
    }

    private func applyAppearance() {
        let behavior = panelBehavior()
        let showIsland = UserDefaults.standard.object(forKey: "showIsland") as? Bool ?? true
        hotKeys.apply(UserDefaults.standard.bool(forKey: "hotkeys"))
        place(false)
        for (surface, window) in zip([edge, island], panels) {
            window.collectionBehavior = behavior
            let visible = shown && (!surface.island || showIsland)
            if visible {
                window.orderFrontRegardless()
            } else {
                if surface.open { surface.close() }
                window.orderOut(nil)
            }
        }
    }

    func place(_ animate: Bool = true) {
        guard panels.count == 2 else { return }
        let right = UserDefaults.standard.bool(forKey: "right")
        let reduce = NSWorkspace.shared.accessibilityDisplayShouldReduceMotion

        for (surface, window) in zip([edge, island], panels) {
            guard let target = surface.island ? primaryScreen : edgeScreen(right: right) else { continue }
            let size = surface.size(state)
            // The visible frame leaves out a Dock that is on this edge.
            let x = surface.island ? target.frame.midX - size.width / 2 :
                right ? target.visibleFrame.maxX - size.width : target.visibleFrame.minX
            let y: CGFloat
            if surface.island {
                // Stay below the camera housing, and below a menu bar that hides itself.
                let reserved = max(target.safeAreaInsets.top, NSStatusBar.system.thickness)
                y = min(target.visibleFrame.maxY, target.frame.maxY - reserved) - 5 - size.height
            } else {
                y = target.visibleFrame.midY - size.height / 2
            }
            if !surface.open && window.isKeyWindow {
                // Give the keyboard back to the app the user was working in.
                window.orderOut(nil)
                window.orderFrontRegardless()
            }
            let rect = CGRect(origin: CGPoint(x: x.rounded(), y: y.rounded()), size: size)
            if rect != window.frame {
                if animate && !reduce {
                    NSAnimationContext.runAnimationGroup { context in
                        context.duration = 0.16
                        context.timingFunction = CAMediaTimingFunction(name: .easeOut)
                        window.animator().setFrame(rect, display: true)
                    }
                } else {
                    window.setFrame(rect, display: true, animate: false)
                }
            }
        }
    }

    @objc func menuDidBeginTracking() {
        edge.menuOpen = true
        island.menuOpen = true
    }

    @objc func menuDidEndTracking() {
        edge.menuOpen = false
        island.menuOpen = false
    }

    @objc func didWake() {
        state.handleWake()
    }

    @objc func toggle() {
        shown.toggle()
        applyAppearance()
    }

    @objc func reveal() {
        if !shown {
            shown = true
            applyAppearance()
        }
        edge.show(pin: true)
    }

    @objc func hotKeyPressed(_ notification: Notification) {
        guard let id = (notification.object as? NSNumber)?.uint32Value else { return }
        let surface = id == HotKeys.island ? island : edge
        if shown && surface.open {
            surface.close()
            return
        }
        if surface.island && !UserDefaults.standard.bool(forKey: "showIsland") { return }
        if !shown {
            shown = true
            applyAppearance()
        }
        surface.show(pin: true)
    }

    @objc func toggleAwake() { state.setAwake(!state.awake) }
    @objc func resetShade() { state.dim = 0 }
    @objc func quit() { NSApp.terminate(nil) }

    func capture(_ args: [String]) {
        var domain = UserDefaults.standard.volatileDomain(forName: UserDefaults.argumentDomain)
        if let idx = args.firstIndex(of: "--lang"), idx + 1 < args.count {
            let lang = args[idx + 1]
            if lang == "tr" || lang == "en" {
                domain[Localization.key] = lang
            }
        }
        domain["right"] = false
        domain["hoverOpen"] = true
        domain["showIsland"] = true
        domain["hideInFullScreen"] = true
        UserDefaults.standard.setVolatileDomain(domain, forName: UserDefaults.argumentDomain)

        state.language = Localization.choice
        domain["note"] = Tr(
            "Toplantı notları\n• Tasarım incelemesi 15:00\n• Sürüm notlarını hazırla",
            "Meeting notes\n• Design review at 15:00\n• Prepare release notes"
        )
        UserDefaults.standard.setVolatileDomain(domain, forName: UserDefaults.argumentDomain)

        state.batteryInfo = BatteryInfo(percent: 84, charging: false)
        state.wifiStatus = .connected
        state.volumeEnabled = true
        state.volume = 62
        state.player = .music
        state.playerStatus = .active
        state.track = Track(
            title: Tr("Gün Batımı", "Golden Hour"),
            artist: "Ada Deniz",
            playing: true,
            elapsed: 93,
            length: 245
        )
        state.focus.reset(1500)

        let shots: [(String, Surface, Page)] = [
            ("mac", edge, .home),
            ("focus", island, .focus),
            ("calc", edge, .calc),
            ("media", island, .home),
            ("note", edge, .note),
            ("settings", edge, .settings)
        ]

        for (name, view, page) in shots {
            view.show(page)
            let size = view.size(state)
            let host = NSHostingView(rootView: Panel(state: state, surface: view))
            host.frame = CGRect(origin: .zero, size: size)
            let window = NSWindow(
                contentRect: CGRect(origin: .zero, size: size),
                styleMask: .borderless,
                backing: .buffered,
                defer: false
            )
            window.backgroundColor = .clear
            window.isOpaque = false
            window.appearance = NSAppearance(named: .darkAqua)
            window.contentView = host
            window.orderFrontRegardless()
            window.displayIfNeeded()
            host.appearance = NSAppearance(named: .darkAqua)
            host.layoutSubtreeIfNeeded()

            let pixelsWide = Int(size.width) * 2
            let pixelsHigh = Int(size.height) * 2
            guard let bitmap = NSBitmapImageRep(
                bitmapDataPlanes: nil,
                pixelsWide: pixelsWide,
                pixelsHigh: pixelsHigh,
                bitsPerSample: 8,
                samplesPerPixel: 4,
                hasAlpha: true,
                isPlanar: false,
                colorSpaceName: .deviceRGB,
                bytesPerRow: 0,
                bitsPerPixel: 0
            ) else { exit(1) }
            bitmap.size = size
            host.cacheDisplay(in: host.bounds, to: bitmap)
            window.orderOut(nil)
            guard let data = bitmap.representation(using: .png, properties: [:]) else { exit(1) }
            try! data.write(to: URL(fileURLWithPath: "\(name).png"))
        }
        NSApp.terminate(nil)
    }
}

let app = NSApplication.shared
let desktop = MainActor.assumeIsolated { Desktop() }
app.setActivationPolicy(.accessory)
app.delegate = desktop
app.run()
