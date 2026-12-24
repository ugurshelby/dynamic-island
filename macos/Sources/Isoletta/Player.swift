import AppKit
import Foundation

struct Track: Equatable, Sendable {
    var title = ""
    var artist = ""
    var playing = false
    var elapsed = 0.0
    var length = 0.0
}

enum Player: String, CaseIterable, Sendable {
    case none = "none"
    case music = "music"
    case spotify = "spotify"

    static func fromStored(_ raw: String?) -> Player {
        switch raw {
        case "music", "Music": return .music
        case "spotify", "Spotify": return .spotify
        default: return .none
        }
    }

    var id: String { self == .spotify ? "com.spotify.client" : "com.apple.Music" }

    var title: String {
        switch self {
        case .none: return Tr("Kapalı", "Off")
        case .music: return Tr("Müzik", "Music")
        case .spotify: return "Spotify"
        }
    }

    var running: Bool {
        self != .none && !NSRunningApplication.runningApplications(withBundleIdentifier: id).isEmpty
    }
}

enum Transport: String, Sendable {
    case back = "previous track"
    case toggle = "playpause"
    case next = "next track"
}

enum PlayerStatus: Equatable, Sendable {
    case disabled
    case notRunning
    case idle
    case permissionDenied
    case active
}

struct PlayerSnapshot: Equatable, Sendable {
    var player: Player
    var generation: UInt64
    var track: Track
    var status: PlayerStatus
}

// All NSAppleScript creation and execution stays on this single serial queue.
final class PlayerController: @unchecked Sendable {
    private let queue = DispatchQueue(label: "isoletta.player", qos: .userInitiated)
    private let lock = NSLock()
    private var pollActive = false
    private var pendingSeek: (Player, Double, UInt64)?
    private var seekScheduled = false

    func poll(player: Player, generation: UInt64, completion: @escaping @Sendable (PlayerSnapshot) -> Void) {
        lock.lock()
        if pollActive {
            lock.unlock()
            return
        }
        pollActive = true
        lock.unlock()

        queue.async { [weak self] in
            defer {
                self?.lock.lock()
                self?.pollActive = false
                self?.lock.unlock()
            }
            guard let self else { return }
            let (track, status) = self.read(player: player)
            completion(PlayerSnapshot(player: player, generation: generation, track: track, status: status))
        }
    }

    func transport(player: Player, action: Transport, generation: UInt64, completion: @escaping @Sendable (PlayerSnapshot) -> Void) {
        queue.async { [weak self] in
            guard let self else { return }
            let command = """
            with timeout of 2 seconds
              tell application id "\(player.id)" to \(action.rawValue)
            end timeout
            """
            _ = self.runScript(command)
            let (track, status) = self.read(player: player)
            completion(PlayerSnapshot(player: player, generation: generation, track: track, status: status))
        }
    }

    func seek(player: Player, seconds: Double, generation: UInt64, completion: @escaping @Sendable (PlayerSnapshot) -> Void) {
        lock.lock()
        pendingSeek = (player, seconds, generation)
        let shouldSchedule = !seekScheduled
        if shouldSchedule { seekScheduled = true }
        lock.unlock()

        guard shouldSchedule else { return }
        queue.async { [weak self] in
            self?.drainSeeks(completion: completion)
        }
    }

    private func drainSeeks(completion: @escaping @Sendable (PlayerSnapshot) -> Void) {
        while true {
            lock.lock()
            guard let request = pendingSeek else {
                seekScheduled = false
                lock.unlock()
                return
            }
            pendingSeek = nil
            lock.unlock()

            let command = """
            with timeout of 2 seconds
              tell application id "\(request.0.id)" to set player position to \(request.1)
            end timeout
            """
            _ = runScript(command)
            lock.lock()
            let hasMore = pendingSeek != nil
            lock.unlock()
            if !hasMore {
                let (track, status) = read(player: request.0)
                completion(PlayerSnapshot(player: request.0, generation: request.2, track: track, status: status))
            }
        }
    }

    private func read(player: Player) -> (Track, PlayerStatus) {
        guard player != .none else { return (Track(), .disabled) }
        guard player.running else { return (Track(), .notRunning) }

        let request = """
        with timeout of 2 seconds
          tell application id "\(player.id)"
            if player state is stopped then return {}
            set t to current track
            return {name of t, artist of t, player state is playing, player position, duration of t}
          end tell
        end timeout
        """
        let result = runScript(request)
        if let code = result.errorCode {
            return (Track(), code == -1743 ? .permissionDenied : .idle)
        }
        guard let response = result.descriptor, response.numberOfItems == 5 else {
            return (Track(), .idle)
        }
        let duration = (response.atIndex(5)?.doubleValue ?? 0) / (player == .spotify ? 1000 : 1)
        let position = response.atIndex(4)?.doubleValue ?? 0
        let track = Track(
            title: response.atIndex(1)?.stringValue ?? "",
            artist: response.atIndex(2)?.stringValue ?? "",
            playing: response.atIndex(3)?.booleanValue == true,
            elapsed: position.isFinite ? min(864000, max(0, position)) : 0,
            length: duration.isFinite ? min(864000, max(0, duration)) : 0
        )
        return (track, track.title.isEmpty ? .idle : .active)
    }

    private func runScript(_ source: String) -> (descriptor: NSAppleEventDescriptor?, errorCode: Int?) {
        var error: NSDictionary?
        let descriptor = NSAppleScript(source: source)?.executeAndReturnError(&error)
        if let error {
            let code = error[NSAppleScript.errorNumber] as? Int ?? -1
            return (nil, code)
        }
        return (descriptor, nil)
    }
}
