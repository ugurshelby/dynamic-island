import AudioToolbox
import CoreAudio
import Foundation

struct AudioReading: Equatable, Sendable {
    var enabled: Bool
    var volume: Double
    var muted: Bool
}

final class AudioController: @unchecked Sendable {
    private let queue = DispatchQueue(label: "isoletta.audio", qos: .userInitiated)
    private let lock = NSLock()
    private var pendingWrite: (Double, Bool)?
    private var writeScheduled = false

    private var started = false
    private var deviceID = AudioDeviceID(kAudioObjectUnknown)
    private var attachedAddresses: [AudioObjectPropertyAddress] = []
    private var systemListener: AudioObjectPropertyListenerBlock?
    private var deviceListener: AudioObjectPropertyListenerBlock?

    var onChange: (@Sendable (AudioReading, Bool) -> Void)?

    func start() {
        queue.async { [weak self] in
            guard let self, !self.started else { return }
            self.started = true
            self.attachSystemListener()
            self.rebindDevice()
            let reading = self.readCurrent()
            self.onChange?(reading, true)
        }
    }

    func stop() {
        queue.async { [weak self] in
            guard let self, self.started else { return }
            self.started = false
            self.detachDeviceListeners()
            self.detachSystemListener()
        }
    }

    func refresh() {
        queue.async { [weak self] in
            guard let self else { return }
            let current = self.defaultOutputDevice()
            if current != self.deviceID {
                self.rebindDevice()
            }
            let reading = self.readCurrent()
            self.onChange?(reading, true)
        }
    }

    func set(level: Double, muted: Bool) {
        lock.lock()
        pendingWrite = (level, muted)
        let shouldSchedule = !writeScheduled
        if shouldSchedule { writeScheduled = true }
        lock.unlock()

        guard shouldSchedule else { return }
        queue.async { [weak self] in
            self?.drainWrites()
        }
    }

    deinit {
        if started {
            detachDeviceListeners()
            detachSystemListener()
        }
    }

    private func drainWrites() {
        while true {
            lock.lock()
            guard let request = pendingWrite else {
                writeScheduled = false
                lock.unlock()
                return
            }
            pendingWrite = nil
            lock.unlock()

            let ok = applyWrite(level: request.0, muted: request.1)
            lock.lock()
            let hasMore = pendingWrite != nil
            lock.unlock()
            if !ok || !hasMore {
                let reading = readCurrent()
                onChange?(reading, ok)
            }
        }
    }

    private func attachSystemListener() {
        var address = AudioObjectPropertyAddress(
            mSelector: kAudioHardwarePropertyDefaultOutputDevice,
            mScope: kAudioObjectPropertyScopeGlobal,
            mElement: kAudioObjectPropertyElementMain
        )
        let listener: AudioObjectPropertyListenerBlock = { [weak self] _, _ in
            guard let self else { return }
            self.rebindDevice()
            let reading = self.readCurrent()
            self.onChange?(reading, true)
        }
        systemListener = listener
        _ = AudioObjectAddPropertyListenerBlock(
            AudioObjectID(kAudioObjectSystemObject),
            &address,
            queue,
            listener
        )
    }

    private func detachSystemListener() {
        guard let listener = systemListener else { return }
        var address = AudioObjectPropertyAddress(
            mSelector: kAudioHardwarePropertyDefaultOutputDevice,
            mScope: kAudioObjectPropertyScopeGlobal,
            mElement: kAudioObjectPropertyElementMain
        )
        _ = AudioObjectRemovePropertyListenerBlock(
            AudioObjectID(kAudioObjectSystemObject),
            &address,
            queue,
            listener
        )
        systemListener = nil
    }

    private func rebindDevice() {
        detachDeviceListeners()
        let next = defaultOutputDevice()
        deviceID = next
        guard next != AudioDeviceID(kAudioObjectUnknown) else { return }

        let listener: AudioObjectPropertyListenerBlock = { [weak self] _, _ in
            guard let self else { return }
            let reading = self.readCurrent()
            self.onChange?(reading, true)
        }
        deviceListener = listener

        let candidates: [AudioObjectPropertyAddress] = [
            AudioObjectPropertyAddress(
                mSelector: kAudioHardwareServiceDeviceProperty_VirtualMainVolume,
                mScope: kAudioDevicePropertyScopeOutput,
                mElement: kAudioObjectPropertyElementMain
            ),
            AudioObjectPropertyAddress(
                mSelector: kAudioDevicePropertyVolumeScalar,
                mScope: kAudioDevicePropertyScopeOutput,
                mElement: kAudioObjectPropertyElementMain
            ),
            AudioObjectPropertyAddress(
                mSelector: kAudioDevicePropertyVolumeScalar,
                mScope: kAudioDevicePropertyScopeOutput,
                mElement: 1
            ),
            AudioObjectPropertyAddress(
                mSelector: kAudioDevicePropertyMute,
                mScope: kAudioDevicePropertyScopeOutput,
                mElement: kAudioObjectPropertyElementMain
            ),
            AudioObjectPropertyAddress(
                mSelector: kAudioDevicePropertyMute,
                mScope: kAudioDevicePropertyScopeOutput,
                mElement: 1
            )
        ]

        for var address in candidates {
            if AudioObjectHasProperty(next, &address) {
                let status = AudioObjectAddPropertyListenerBlock(next, &address, queue, listener)
                if status == noErr {
                    attachedAddresses.append(address)
                }
            }
        }
    }

    private func detachDeviceListeners() {
        guard let listener = deviceListener, deviceID != AudioDeviceID(kAudioObjectUnknown) else {
            attachedAddresses.removeAll()
            deviceListener = nil
            return
        }
        for var address in attachedAddresses {
            _ = AudioObjectRemovePropertyListenerBlock(deviceID, &address, queue, listener)
        }
        attachedAddresses.removeAll()
        deviceListener = nil
    }

    private func defaultOutputDevice() -> AudioDeviceID {
        var address = AudioObjectPropertyAddress(
            mSelector: kAudioHardwarePropertyDefaultOutputDevice,
            mScope: kAudioObjectPropertyScopeGlobal,
            mElement: kAudioObjectPropertyElementMain
        )
        var device = AudioDeviceID(kAudioObjectUnknown)
        var size = UInt32(MemoryLayout<AudioDeviceID>.size)
        let status = AudioObjectGetPropertyData(
            AudioObjectID(kAudioObjectSystemObject),
            &address,
            0,
            nil,
            &size,
            &device
        )
        return status == noErr ? device : AudioDeviceID(kAudioObjectUnknown)
    }

    private func isSettable(_ device: AudioDeviceID, _ address: inout AudioObjectPropertyAddress) -> Bool {
        guard AudioObjectHasProperty(device, &address) else { return false }
        var settable: DarwinBoolean = false
        let status = AudioObjectIsPropertySettable(device, &address, &settable)
        return status == noErr && settable.boolValue
    }

    private func getFloat(_ device: AudioDeviceID, _ address: inout AudioObjectPropertyAddress) -> Float32? {
        guard AudioObjectHasProperty(device, &address) else { return nil }
        var value: Float32 = 0
        var size = UInt32(MemoryLayout<Float32>.size)
        let status = AudioObjectGetPropertyData(device, &address, 0, nil, &size, &value)
        return status == noErr && value.isFinite ? value : nil
    }

    private func setFloat(_ device: AudioDeviceID, _ address: inout AudioObjectPropertyAddress, _ value: Float32) -> Bool {
        guard isSettable(device, &address) else { return false }
        var scalar = value
        let size = UInt32(MemoryLayout<Float32>.size)
        return AudioObjectSetPropertyData(device, &address, 0, nil, size, &scalar) == noErr
    }

    private func getMute(_ device: AudioDeviceID, _ element: AudioObjectPropertyElement) -> Bool? {
        var address = AudioObjectPropertyAddress(
            mSelector: kAudioDevicePropertyMute,
            mScope: kAudioDevicePropertyScopeOutput,
            mElement: element
        )
        guard AudioObjectHasProperty(device, &address) else { return nil }
        var value: UInt32 = 0
        var size = UInt32(MemoryLayout<UInt32>.size)
        let status = AudioObjectGetPropertyData(device, &address, 0, nil, &size, &value)
        return status == noErr ? value != 0 : nil
    }

    private func setMute(_ device: AudioDeviceID, _ element: AudioObjectPropertyElement, _ muted: Bool) -> Bool {
        var address = AudioObjectPropertyAddress(
            mSelector: kAudioDevicePropertyMute,
            mScope: kAudioDevicePropertyScopeOutput,
            mElement: element
        )
        guard isSettable(device, &address) else { return false }
        var value: UInt32 = muted ? 1 : 0
        let size = UInt32(MemoryLayout<UInt32>.size)
        return AudioObjectSetPropertyData(device, &address, 0, nil, size, &value) == noErr
    }

    private func readCurrent() -> AudioReading {
        let device = deviceID != AudioDeviceID(kAudioObjectUnknown) ? deviceID : defaultOutputDevice()
        guard device != AudioDeviceID(kAudioObjectUnknown) else {
            return AudioReading(enabled: false, volume: 0, muted: false)
        }

        let muted = getMute(device, kAudioObjectPropertyElementMain) ?? getMute(device, 1) ?? false

        var virtualAddress = AudioObjectPropertyAddress(
            mSelector: kAudioHardwareServiceDeviceProperty_VirtualMainVolume,
            mScope: kAudioDevicePropertyScopeOutput,
            mElement: kAudioObjectPropertyElementMain
        )
        if isSettable(device, &virtualAddress), let scalar = getFloat(device, &virtualAddress) {
            let level = Double(min(100, max(0, Int((Double(scalar) * 100).rounded()))))
            return AudioReading(enabled: true, volume: level, muted: muted)
        }

        var mainAddress = AudioObjectPropertyAddress(
            mSelector: kAudioDevicePropertyVolumeScalar,
            mScope: kAudioDevicePropertyScopeOutput,
            mElement: kAudioObjectPropertyElementMain
        )
        if isSettable(device, &mainAddress), let scalar = getFloat(device, &mainAddress) {
            let level = Double(min(100, max(0, Int((Double(scalar) * 100).rounded()))))
            return AudioReading(enabled: true, volume: level, muted: muted)
        }

        var channels: [Float32] = []
        for element: AudioObjectPropertyElement in [1, 2] {
            var address = AudioObjectPropertyAddress(
                mSelector: kAudioDevicePropertyVolumeScalar,
                mScope: kAudioDevicePropertyScopeOutput,
                mElement: element
            )
            if isSettable(device, &address), let scalar = getFloat(device, &address) {
                channels.append(scalar)
            }
        }
        if !channels.isEmpty {
            let average = Double(channels.reduce(0, +)) / Double(channels.count)
            let level = Double(min(100, max(0, Int((average * 100).rounded()))))
            return AudioReading(enabled: true, volume: level, muted: muted)
        }

        return AudioReading(enabled: false, volume: 0, muted: muted)
    }

    private func applyWrite(level: Double, muted: Bool) -> Bool {
        let device = deviceID != AudioDeviceID(kAudioObjectUnknown) ? deviceID : defaultOutputDevice()
        guard device != AudioDeviceID(kAudioObjectUnknown) else { return false }

        let scalar = Float32(min(100, max(0, level)) / 100.0)
        var volumeOK = false

        var virtualAddress = AudioObjectPropertyAddress(
            mSelector: kAudioHardwareServiceDeviceProperty_VirtualMainVolume,
            mScope: kAudioDevicePropertyScopeOutput,
            mElement: kAudioObjectPropertyElementMain
        )
        if setFloat(device, &virtualAddress, scalar) {
            volumeOK = true
        } else {
            var mainAddress = AudioObjectPropertyAddress(
                mSelector: kAudioDevicePropertyVolumeScalar,
                mScope: kAudioDevicePropertyScopeOutput,
                mElement: kAudioObjectPropertyElementMain
            )
            if setFloat(device, &mainAddress, scalar) {
                volumeOK = true
            } else {
                for element: AudioObjectPropertyElement in [1, 2] {
                    var address = AudioObjectPropertyAddress(
                        mSelector: kAudioDevicePropertyVolumeScalar,
                        mScope: kAudioDevicePropertyScopeOutput,
                        mElement: element
                    )
                    if setFloat(device, &address, scalar) {
                        volumeOK = true
                    }
                }
            }
        }

        var muteOK = setMute(device, kAudioObjectPropertyElementMain, muted)
        if !muteOK {
            let left = setMute(device, 1, muted)
            let right = setMute(device, 2, muted)
            muteOK = left || right
        }

        return volumeOK || muteOK
    }
}
