import AppKit
import Carbon.HIToolbox

extension Notification.Name {
    static let isolettaHotKey = Notification.Name("io.github.ugurshelby.Isoletta.hotkey")
}

// Carbon hot keys work in every app and need no Accessibility permission.
@MainActor
final class HotKeys {
    static let panel: UInt32 = 1
    static let island: UInt32 = 2
    private var registered: [UInt32: EventHotKeyRef] = [:]
    private var handler: EventHandlerRef?

    func apply(_ enabled: Bool) {
        guard enabled else {
            for key in registered.values { UnregisterEventHotKey(key) }
            registered = [:]
            return
        }
        installHandler()
        for (id, code) in [(HotKeys.panel, kVK_ANSI_K), (HotKeys.island, kVK_ANSI_A)] where registered[id] == nil {
            var reference: EventHotKeyRef?
            let status = RegisterEventHotKey(
                UInt32(code), UInt32(controlKey | optionKey),
                EventHotKeyID(signature: OSType(0x49534F4C), id: id),
                GetApplicationEventTarget(), 0, &reference
            )
            // Another app can hold a shortcut. The next call tries that one again.
            if status == noErr, let reference { registered[id] = reference }
        }
    }

    private func installHandler() {
        guard handler == nil else { return }
        var type = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
        InstallEventHandler(GetApplicationEventTarget(), hotKeyHandler, 1, &type, nil, &handler)
    }
}

// A plain function, because Carbon calls it through a C pointer. It runs on the main thread.
private func hotKeyHandler(_: EventHandlerCallRef?, event: EventRef?, _: UnsafeMutableRawPointer?) -> OSStatus {
    var key = EventHotKeyID()
    let status = GetEventParameter(
        event, EventParamName(kEventParamDirectObject), EventParamType(typeEventHotKeyID),
        nil, MemoryLayout<EventHotKeyID>.size, nil, &key
    )
    guard status == noErr else { return status }
    NotificationCenter.default.post(name: .isolettaHotKey, object: NSNumber(value: key.id))
    return noErr
}
