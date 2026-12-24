import AppKit
import SwiftUI
import IOKit.ps
import CoreWLAN

struct Focus {
    var length = 1500
    var remaining = 1500
    var end: Date?
    var active = false
    mutating func reset(_ seconds: Int) {
        length = min(max(1, seconds), 86399)
        remaining = length
        end = nil
        active = false
    }
    mutating func toggle(_ now: Date = Date()) {
        if end != nil {
            _ = tick(now)
            end = nil
        } else {
            if remaining == 0 { remaining = length }
            end = now.addingTimeInterval(Double(remaining))
            active = true
        }
    }
    mutating func tick(_ now: Date) -> Bool {
        guard let end else { return false }
        remaining = max(0, Int(ceil(end.timeIntervalSince(now))))
        if remaining == 0 {
            self.end = nil
            active = false
            return true
        }
        return false
    }
    static func time(_ s: Int) -> String {
        s >= 3600 ? String(format: "%d:%02d:%02d", s/3600, s/60%60, s%60) :
            String(format: "%02d:%02d", s/60, s%60)
    }
}

struct Track: Equatable {
    var title = ""
    var artist = ""
    var playing = false
    var elapsed = 0.0
    var length = 0.0
}

enum Player: String, CaseIterable {
    case none = "Kapalı", music = "Music", spotify = "Spotify"
    var id: String { self == .spotify ? "com.spotify.client" : "com.apple.Music" }
    var running: Bool {
        self != .none && !NSRunningApplication.runningApplications(withBundleIdentifier: id).isEmpty
    }
}

private func batteryReading() -> String {
    guard let info = IOPSCopyPowerSourcesInfo()?.takeRetainedValue(),
          let list = IOPSCopyPowerSourcesList(info)?.takeRetainedValue() as? [CFTypeRef] else { return "" }
    for item in list {
        guard let desc = IOPSGetPowerSourceDescription(info, item)?.takeUnretainedValue() as? [String: Any],
              let charge = desc["Current Capacity"] as? Int, let capacity = desc["Max Capacity"] as? Int, capacity > 0 else { continue }
        return (desc["Is Charging"] as? Bool == true ? "ϟ " : "") + "%\(100 * charge / capacity)"
    }
    return ""
}

// AppleScript is confined to the main thread. Only enum values and bounded numbers enter scripts.
private func script(_ source: String) -> NSAppleEventDescriptor? {
    var failure: NSDictionary?
    let result = NSAppleScript(source: source)?.executeAndReturnError(&failure)
    return failure == nil ? result : nil
}

enum Transport: String {
    case back = "previous track", toggle = "playpause", next = "next track"
}

final class KenarState: ObservableObject {
    @Published var focus = Focus()
    @Published var volume = 0.0
    @Published var mute = false
    @Published var volumeEnabled = false
    @Published var battery = ""
    @Published var wifi = ""
    @Published var track = Track()
    @Published var message = ""
    @Published var remainingMessage = ""
    @Published var symbol = ""
    @Published var player = Player(rawValue: UserDefaults.standard.string(forKey: "player") ?? "") ?? .none
    @Published var playerHelp = ""
    @Published var dim = 0.0 { didSet { onDim?(dim) } }
    var onDim: ((Double) -> Void)?
    var refreshLayout: (() -> Void)?
    var expires = Date.distantPast
    var timer: Timer?
    var initialized = false
    var poll = 0

    func flash(_ text: String, _ icon: String, _ value: String = "") {
        message = text
        symbol = icon
        remainingMessage = value
        expires = Date().addingTimeInterval(2.5)
        refreshLayout?()
    }

    func start() {
        update()
        timer = Timer(timeInterval: 1, repeats: true) { [weak self] _ in self?.update() }
        RunLoop.main.add(timer!, forMode: .common)
    }

    func update() {
        if !message.isEmpty && Date() >= expires {
            message = ""
            refreshLayout?()
        }
        if poll % 10 == 0 {
            let percent = batteryReading()
            if initialized && battery != percent && ["%20","%10","%5"].contains(percent) {
                flash("Pil azalıyor", "battery.25", percent)
            }
            battery = percent
            var status = "Yok"
            if let network = CWWiFiClient.shared().interface() {
                status = !network.powerOn() ? "Kapalı" : network.serviceActive() && network.rssiValue() < 0 ? "Bağlı" : "Açık"
            }
            if initialized && wifi != status { flash("Wi-Fi", "wifi", status) }
            wifi = status
        }
        poll += 1
        let result = script("set v to get volume settings\nreturn {(output volume of v) as text, output muted of v}")
        volumeEnabled = result != nil
        if volumeEnabled, let raw = result?.atIndex(1)?.stringValue, let level = Double(raw) {
            let silent = result?.atIndex(2)?.booleanValue == true
            if initialized && (level != volume || silent != mute) {
                flash("Ses", silent ? "speaker.slash.fill" : "speaker.wave.2.fill", silent ? "Sessiz" : "%\(Int(level))")
            }
            mute = silent
            volume = level
        } else {
            volumeEnabled = false
        }
        readPlayer()
        initialized = true
        if focus.tick(Date()) { flash("Odak tamamlandı", "checkmark.circle.fill") }
    }

    func setVolume(_ level: Double, muted: Bool = false) {
        let amount = Int(min(100, max(0, level.rounded())))
        if amount == Int(volume), mute == muted { return }
        let command = "set volume output volume \(amount) \(muted ? "with" : "without") output muted"
        guard script(command) != nil else { flash("Ses değiştirilemedi", "speaker.slash"); return }
        volume = Double(amount)
        mute = muted
        flash("Ses", muted ? "speaker.slash.fill" : "speaker.wave.2.fill", muted ? "Sessiz" : "%\(amount)")
    }

    func select(_ source: Player) {
        player = source
        UserDefaults.standard.set(player.rawValue, forKey: "player")
        track = Track()
        readPlayer()
    }
    func readPlayer() {
        guard player.running else {
            if track.playing { flash("Oynatma bitti", "music.note") }
            track = Track()
            playerHelp = player == .none ? "Medya kaynağı seç" : "\(player.rawValue) kapalı"
            return
        }
        let request = """
        tell application id "\(player.id)"
          if player state is stopped then return {}
          set t to current track
          return {name of t, artist of t, player state is playing, player position, duration of t}
        end tell
        """
        let result = script(request)
        guard let response = result, response.numberOfItems == 5 else {
            if track.playing { flash("Oynatma bitti", "music.note") }
            track = Track()
            playerHelp = result == nil ? "Otomasyon iznini kontrol et" : "Bir parça başlat"
            return
        }
        let duration = (response.atIndex(5)?.doubleValue ?? 0) / (player == .spotify ? 1000 : 1)
        let position = response.atIndex(4)?.doubleValue ?? 0
        let current = Track(title: response.atIndex(1)?.stringValue ?? "",
                            artist: response.atIndex(2)?.stringValue ?? "",
                            playing: response.atIndex(3)?.booleanValue == true,
                            elapsed: position.isFinite ? min(864000, max(0,position)) : 0,
                            length: duration.isFinite ? min(864000, max(0,duration)) : 0)
        if track.title != current.title { flash(current.title, "music.note") }
        track = current
    }
    func transport(_ action: Transport) {
        guard player.running else { return }
        _ = script("tell application id \"\(player.id)\" to \(action.rawValue)")
        readPlayer()
    }
    func seek(_ value: Double) {
        guard player.running, value.isFinite else { return }
        let seconds = min(max(0, value), track.length)
        _ = script("tell application id \"\(player.id)\" to set player position to \(seconds)")
        track.elapsed = seconds
    }
}
