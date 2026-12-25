import AppKit
import CoreWLAN
import IOKit.ps
import IOKit.pwr_mgt
import SwiftUI
import UserNotifications

struct Focus: Equatable {
    var length = 1500
    var remaining = 1500
    var end: Date?
    var active = false
    var finished = false

    mutating func reset(_ seconds: Int) {
        length = min(max(1, seconds), 86399)
        remaining = length
        end = nil
        active = false
        finished = false
    }

    mutating func toggle(_ now: Date = Date()) {
        finished = false
        if end != nil {
            _ = tick(now)
            end = nil
        } else {
            if remaining == 0 { remaining = length }
            end = now.addingTimeInterval(Double(remaining))
            active = true
        }
    }

    mutating func adjust(by delta: Int, now: Date = Date()) {
        guard active else { return }
        finished = false
        if let currentEnd = end {
            let left = max(0, Int(ceil(currentEnd.timeIntervalSince(now))))
            let updated = min(max(1, left + delta), 86399)
            remaining = updated
            length = max(length, updated)
            end = now.addingTimeInterval(Double(updated))
        } else {
            let updated = min(max(1, remaining + delta), 86399)
            remaining = updated
            length = max(length, updated)
        }
    }

    mutating func tick(_ now: Date) -> Bool {
        guard let end else { return false }
        remaining = max(0, Int(ceil(end.timeIntervalSince(now))))
        if remaining == 0 {
            self.end = nil
            active = false
            finished = true
            return true
        }
        return false
    }

    static func time(_ s: Int) -> String {
        s >= 3600 ? String(format: "%d:%02d:%02d", s / 3600, s / 60 % 60, s % 60) :
            String(format: "%02d:%02d", s / 60, s % 60)
    }
}

struct BatteryInfo: Equatable {
    var percent: Int
    var charging: Bool
}

enum WifiStatus: Equatable {
    case unavailable
    case off
    case on
    case connected

    var label: String {
        switch self {
        case .unavailable: return Tr("Yok", "None")
        case .off: return Tr("Kapalı", "Off")
        case .on: return Tr("Açık", "On")
        case .connected: return Tr("Bağlı", "Connected")
        }
    }
}

private func batteryReading() -> BatteryInfo? {
    guard let info = IOPSCopyPowerSourcesInfo()?.takeRetainedValue(),
          let list = IOPSCopyPowerSourcesList(info)?.takeRetainedValue() as? [CFTypeRef] else { return nil }
    for item in list {
        guard let desc = IOPSGetPowerSourceDescription(info, item)?.takeUnretainedValue() as? [String: Any],
              let charge = desc["Current Capacity"] as? Int,
              let capacity = desc["Max Capacity"] as? Int,
              capacity > 0 else { continue }
        let percent = min(100, max(0, 100 * charge / capacity))
        let charging = desc["Is Charging"] as? Bool == true
        return BatteryInfo(percent: percent, charging: charging)
    }
    return nil
}

private func wifiReading() -> WifiStatus {
    guard let network = CWWiFiClient.shared().interface() else { return .unavailable }
    if !network.powerOn() { return .off }
    return network.serviceActive() && network.rssiValue() < 0 ? .connected : .on
}

@MainActor
final class IsolettaState: ObservableObject {
    let calculator = CalculatorViewModel()

    @Published var focus = Focus()
    @Published var volume = 0.0
    @Published var mute = false
    @Published var volumeEnabled = false
    @Published var batteryInfo: BatteryInfo?
    @Published var wifiStatus: WifiStatus = .unavailable
    @Published var track = Track()
    @Published var message = ""
    @Published var remainingMessage = ""
    @Published var symbol = ""
    @Published var player = Player.fromStored(UserDefaults.standard.string(forKey: "player"))
    @Published var playerStatus: PlayerStatus = .disabled
    @Published var language = Localization.choice
    @Published var dim = 0.0 {
        didSet {
            if oldValue != dim { onDim?(dim) }
        }
    }

    var onDim: ((Double) -> Void)?
    var refreshLayout: (() -> Void)?
    var onLanguageChange: (() -> Void)?
    var onAppearanceChange: (() -> Void)?
    var onAwakeChange: (() -> Void)?
    private(set) var awake = false
    private var awakeID = IOPMAssertionID(0)

    var battery: String {
        guard let info = batteryInfo else { return "" }
        return (info.charging ? "ϟ " : "") + Localization.percent(info.percent)
    }

    var wifi: String { wifiStatus.label }

    var playerHelp: String {
        switch playerStatus {
        case .disabled: return Tr("Medya kaynağı seç", "Choose a media source")
        case .notRunning: return Tr("\(player.title) kapalı", "\(player.title) is closed")
        case .permissionDenied: return Tr("Otomasyon iznini kontrol et", "Check Automation permission")
        case .idle: return Tr("Bir parça başlat", "Start a track")
        case .active: return ""
        }
    }

    private let audio = AudioController()
    private let media = PlayerController()
    private var expires = Date.distantPast
    private var timer: Timer?
    private var initialized = false
    private var audioInitialized = false
    private var playerInitialized = false
    private var playerGeneration: UInt64 = 0
    private var pollCount = 0
    private var askedNotificationPermission = false
    private let focusNotificationID = "isoletta.focus.done"

    private var notificationsAvailable: Bool {
        Bundle.main.bundleIdentifier != nil && Bundle.main.bundleURL.pathExtension == "app"
    }

    func flash(_ text: String, _ icon: String, _ value: String = "") {
        message = text
        symbol = icon
        remainingMessage = value
        expires = Date().addingTimeInterval(2.5)
        refreshLayout?()
    }

    func start() {
        audio.onChange = { [weak self] reading, ok in
            Task { @MainActor [weak self] in
                self?.applyAudio(reading, ok: ok)
            }
        }
        audio.start()

        playerStatus = player == .none ? .disabled : (player.running ? .idle : .notRunning)
        update()

        let tickTimer = Timer(timeInterval: 1, repeats: true) { [weak self] _ in
            Task { @MainActor [weak self] in
                self?.update()
            }
        }
        timer = tickTimer
        RunLoop.main.add(tickTimer, forMode: .common)
    }

    func stop() {
        timer?.invalidate()
        timer = nil
        audio.stop()
        setAwake(false)
        cancelFocusNotification()
    }

    func setAwake(_ on: Bool) {
        guard on != awake else { return }
        if on {
            let result = IOPMAssertionCreateWithName(
                kIOPMAssertionTypePreventUserIdleDisplaySleep as CFString,
                IOPMAssertionLevel(kIOPMAssertionLevelOn),
                "Isoletta" as CFString,
                &awakeID
            )
            guard result == kIOReturnSuccess else { return }
        } else {
            IOPMAssertionRelease(awakeID)
        }
        awake = on
        flash(on ? Tr("Ekran açık kalacak", "Screen stays on") : Tr("Ekran kapanabilir", "Screen can turn off"), "cup.and.saucer.fill")
        onAwakeChange?()
    }

    func setLanguage(_ choice: String) {
        let valid = ["auto", "tr", "en"].contains(choice) ? choice : "auto"
        UserDefaults.standard.set(valid, forKey: Localization.key)
        if language != valid {
            language = valid
        } else {
            objectWillChange.send()
        }
        onLanguageChange?()
    }

    func update() {
        let now = Date()
        if !message.isEmpty && now >= expires {
            message = ""
            remainingMessage = ""
            symbol = ""
            refreshLayout?()
        }
        if pollCount % 10 == 0 {
            refreshSystemStatus()
        }
        pollCount += 1
        pollPlayer()
        initialized = true
        tickFocus(now)
    }

    func handleWake() {
        tickFocus(Date())
        refreshSystemStatus()
        audio.refresh()
        pollPlayer()
    }

    func setVolume(_ level: Double, muted: Bool = false) {
        let amount = Double(Int(min(100, max(0, level.rounded()))))
        if amount == volume && mute == muted { return }
        volume = amount
        mute = muted
        flash(
            Tr("Ses", "Volume"),
            muted ? "speaker.slash.fill" : "speaker.wave.2.fill",
            muted ? Tr("Sessiz", "Muted") : Localization.percent(Int(amount))
        )
        audio.set(level: amount, muted: muted)
    }

    func select(_ source: Player) {
        player = source
        UserDefaults.standard.set(player.rawValue, forKey: "player")
        playerGeneration &+= 1
        playerInitialized = false
        let hadSeekBar = track.length > 0
        if track != Track() { track = Track() }
        if hadSeekBar { refreshLayout?() }
        let nextStatus: PlayerStatus = source == .none ? .disabled : (source.running ? .idle : .notRunning)
        if playerStatus != nextStatus { playerStatus = nextStatus }
        pollPlayer()
    }

    func transport(_ action: Transport) {
        guard player.running else { return }
        let currentPlayer = player
        let gen = playerGeneration
        media.transport(player: currentPlayer, action: action, generation: gen) { [weak self] snapshot in
            Task { @MainActor [weak self] in
                self?.applyPlayer(snapshot)
            }
        }
    }

    func seek(_ value: Double) {
        guard player.running, value.isFinite else { return }
        let seconds = min(max(0, value), track.length)
        if track.elapsed != seconds { track.elapsed = seconds }
        let currentPlayer = player
        let gen = playerGeneration
        media.seek(player: currentPlayer, seconds: seconds, generation: gen) { [weak self] snapshot in
            Task { @MainActor [weak self] in
                self?.applyPlayer(snapshot)
            }
        }
    }

    func toggleFocus(_ now: Date = Date()) {
        if !focus.active {
            requestNotificationAuthorizationIfNeeded()
        }
        var next = focus
        next.toggle(now)
        if next != focus { focus = next }
        if let end = focus.end {
            scheduleFocusNotification(for: end, now: now)
        } else {
            cancelFocusNotification()
        }
    }

    func resetFocus(_ seconds: Int) {
        cancelFocusNotification()
        var next = focus
        next.reset(seconds)
        if next != focus { focus = next }
    }

    func adjustFocus(by delta: Int, _ now: Date = Date()) {
        guard focus.active else { return }
        var next = focus
        next.adjust(by: delta, now: now)
        if next != focus { focus = next }
        if let end = focus.end {
            scheduleFocusNotification(for: end, now: now)
        }
    }

    private func refreshSystemStatus() {
        let nextBattery = batteryReading()
        if initialized, let prev = batteryInfo, let curr = nextBattery, !curr.charging, curr.percent < prev.percent {
            for threshold in [5, 10, 20] {
                if prev.percent > threshold && curr.percent <= threshold {
                    flash(Tr("Pil azalıyor", "Battery low"), "battery.25", Localization.percent(curr.percent))
                    break
                }
            }
        }
        if batteryInfo != nextBattery { batteryInfo = nextBattery }
        // A forgotten request must not empty the battery.
        if awake, let info = nextBattery, !info.charging, info.percent <= 20 { setAwake(false) }

        let nextWifi = wifiReading()
        if initialized && wifiStatus != nextWifi {
            flash("Wi-Fi", "wifi", nextWifi.label)
        }
        if wifiStatus != nextWifi { wifiStatus = nextWifi }
    }

    private func applyAudio(_ reading: AudioReading, ok: Bool) {
        if !ok {
            flash(Tr("Ses değiştirilemedi", "Couldn’t change volume"), "speaker.slash")
        }
        let changed = reading.enabled && (reading.volume != volume || reading.muted != mute)
        if volumeEnabled != reading.enabled { volumeEnabled = reading.enabled }
        if volume != reading.volume { volume = reading.volume }
        if mute != reading.muted { mute = reading.muted }
        if audioInitialized && ok && changed {
            flash(
                Tr("Ses", "Volume"),
                reading.muted ? "speaker.slash.fill" : "speaker.wave.2.fill",
                reading.muted ? Tr("Sessiz", "Muted") : Localization.percent(Int(reading.volume))
            )
        }
        audioInitialized = true
    }

    private func pollPlayer() {
        if player == .none {
            let hadSeekBar = track.length > 0
            if track != Track() { track = Track() }
            if hadSeekBar { refreshLayout?() }
            if playerStatus != .disabled { playerStatus = .disabled }
            return
        }
        if !player.running {
            if track.playing { flash(Tr("Oynatma bitti", "Playback ended"), "music.note") }
            let hadSeekBar = track.length > 0
            if track != Track() { track = Track() }
            if hadSeekBar { refreshLayout?() }
            if playerStatus != .notRunning { playerStatus = .notRunning }
            playerInitialized = true
            return
        }
        // After a refusal macOS does not ask again, so look for a new permission only now and then.
        if playerStatus == .permissionDenied && pollCount % 30 != 0 { return }
        let currentPlayer = player
        let gen = playerGeneration
        media.poll(player: currentPlayer, generation: gen) { [weak self] snapshot in
            Task { @MainActor [weak self] in
                self?.applyPlayer(snapshot)
            }
        }
    }

    private func applyPlayer(_ snapshot: PlayerSnapshot) {
        guard snapshot.generation == playerGeneration, snapshot.player == player else { return }
        let status: PlayerStatus = snapshot.player.running ? snapshot.status : .notRunning
        let nextTrack = status == .active ? snapshot.track : Track()
        if status != .active && track.playing {
            flash(Tr("Oynatma bitti", "Playback ended"), "music.note")
        } else if playerInitialized && !nextTrack.title.isEmpty && track.title != nextTrack.title {
            flash(nextTrack.title, "music.note")
        }
        let seekBarChanged = (track.length > 0) != (nextTrack.length > 0)
        if track != nextTrack { track = nextTrack }
        if playerStatus != status { playerStatus = status }
        if seekBarChanged { refreshLayout?() }
        playerInitialized = true
    }

    private func tickFocus(_ now: Date) {
        guard focus.end != nil else { return }
        var next = focus
        let completed = next.tick(now)
        if next != focus { focus = next }
        if completed { completeFocus() }
    }

    private func completeFocus() {
        NSSound(named: NSSound.Name("Glass"))?.play()
        flash(Tr("Odak tamamlandı", "Focus complete"), "checkmark.circle.fill")
    }

    private func requestNotificationAuthorizationIfNeeded() {
        guard notificationsAvailable, !askedNotificationPermission else { return }
        askedNotificationPermission = true
        UNUserNotificationCenter.current().requestAuthorization(options: [.alert, .sound]) { _, _ in }
    }

    private func scheduleFocusNotification(for end: Date, now: Date) {
        guard notificationsAvailable else { return }
        let center = UNUserNotificationCenter.current()
        center.removePendingNotificationRequests(withIdentifiers: [focusNotificationID])
        let content = UNMutableNotificationContent()
        content.title = Tr("Odak tamamlandı", "Focus complete")
        content.body = Tr("Süren doldu.", "Your timer finished.")
        let interval = max(1, end.timeIntervalSince(now))
        let trigger = UNTimeIntervalNotificationTrigger(timeInterval: interval, repeats: false)
        let request = UNNotificationRequest(identifier: focusNotificationID, content: content, trigger: trigger)
        center.add(request)
    }

    private func cancelFocusNotification() {
        guard notificationsAvailable else { return }
        UNUserNotificationCenter.current().removePendingNotificationRequests(withIdentifiers: [focusNotificationID])
    }
}
