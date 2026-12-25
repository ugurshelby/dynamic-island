import AppKit
import SwiftUI

enum Page {
    case home, focus, note, calc, settings

    var title: String {
        switch self {
        case .home: return "Isoletta"
        case .focus: return Tr("Odak", "Focus")
        case .note: return Tr("Hızlı not", "Quick note")
        case .calc: return Tr("Hesap makinesi", "Calculator")
        case .settings: return Tr("Ayarlar", "Settings")
        }
    }
}

@MainActor
final class Surface: ObservableObject {
    let island: Bool
    @Published var open = false
    @Published var page: Page = .home
    private var hoverTask: Task<Void, Never>?
    private var hovering = false
    private var blocked = Date.distantPast
    var layout: (() -> Void)?
    var keyboard: (() -> Void)?
    var pin = false
    var menuOpen = false { didSet { checkAutoClose() } }
    var interacting = false { didSet { checkAutoClose() } }

    init(_ island: Bool) { self.island = island }

    func show(_ page: Page = .home, pin: Bool = false) {
        hoverTask?.cancel()
        self.page = page
        self.pin = pin
        open = true
        layout?()
        if pin || page != .home { keyboard?() }
    }

    func close() {
        hoverTask?.cancel()
        blocked = Date().addingTimeInterval(0.45)
        open = false
        pin = false
        page = .home
        interacting = false
        layout?()
    }

    func enter(_ inside: Bool) {
        hovering = inside
        hoverTask?.cancel()
        if inside {
            guard !open, !pin else { return }
            guard UserDefaults.standard.object(forKey: "hoverOpen") as? Bool ?? true else { return }
            guard NSEvent.pressedMouseButtons == 0 else { return }
            let wait = max(0.18, blocked.timeIntervalSinceNow)
            hoverTask = Task { [weak self] in
                try? await Task.sleep(nanoseconds: UInt64(wait * 1_000_000_000))
                guard !Task.isCancelled, let self else { return }
                guard self.hovering, !self.open, !self.pin, NSEvent.pressedMouseButtons == 0 else { return }
                self.show()
            }
        } else {
            scheduleAutoClose()
        }
    }

    private func checkAutoClose() {
        if menuOpen || interacting {
            hoverTask?.cancel()
        } else if !hovering {
            scheduleAutoClose()
        }
    }

    private func scheduleAutoClose() {
        hoverTask?.cancel()
        guard open, !pin, !hovering, !menuOpen, !interacting else { return }
        hoverTask = Task { [weak self] in
            try? await Task.sleep(nanoseconds: 550_000_000)
            guard !Task.isCancelled, let self else { return }
            guard self.open, !self.pin, !self.hovering, !self.menuOpen, !self.interacting else { return }
            self.close()
        }
    }

    func size(_ state: IsolettaState) -> CGSize {
        if open {
            let height: CGFloat = island && page == .home ? (state.track.length > 0 ? 248 : 220) : 484
            return CGSize(width: 348, height: height)
        }
        if island { return CGSize(width: !state.message.isEmpty ? 242 : 178, height: 37) }
        return CGSize(width: 20, height: 124)
    }
}

struct KeyStyle: ButtonStyle {
    @Environment(\.accessibilityReduceMotion) var reduce
    @State private var hover = false
    var color: Color = Color.white.opacity(0.10)

    func makeBody(configuration: Configuration) -> some View {
        configuration.label.font(.system(size: 14, weight: .semibold)).frame(minWidth: 34, minHeight: 34)
            .background(color).background(.white.opacity(hover ? 0.12 : 0))
            .clipShape(RoundedRectangle(cornerRadius: 11, style: .continuous))
            .scaleEffect(configuration.isPressed ? 0.94 : 1)
            .onHover { hover = $0 }
            .animation(reduce ? nil : .easeOut(duration: 0.13), value: configuration.isPressed)
    }
}

@MainActor
struct Panel: View {
    @ObservedObject var state: IsolettaState
    @ObservedObject var surface: Surface
    @AppStorage("right") var right = false
    @AppStorage("note") var note = ""
    @AppStorage("duration") var duration = 1500
    @State var minutes = "25"
    @State var seconds = "00"
    @State var seek: Double?
    @Environment(\.accessibilityReduceMotion) var reduce

    let sky = Color(red: 0.4, green: 0.79, blue: 1)
    let lilac = Color(red: 0.68, green: 0.56, blue: 1)
    let tile = Color.white.opacity(0.095)
    var island: Bool { surface.island }

    var body: some View {
        let _ = state.language
        let size = surface.size(state)
        ZStack {
            RoundedRectangle(cornerRadius: surface.open ? 32 : 20, style: .continuous)
                .fill(Color(white: 0.025))
                .padding(.leading, !island && !right ? -40 : 0)
                .padding(.trailing, !island && right ? -40 : 0)
            if surface.open {
                VStack(spacing: 12) {
                    if surface.page == .home {
                        if island { islandHome } else { home }
                    } else {
                        HStack {
                            icon("chevron.left", Tr("Geri", "Back")) {
                                surface.show(.home, pin: surface.pin)
                            }
                            Text(surface.page.title).font(.title3.bold())
                            Spacer()
                            close
                        }
                        detail.frame(maxHeight: .infinity)
                    }
                }.padding(21).transition(.opacity)
            } else if island {
                Button { surface.show(pin: true) } label: {
                    compact.padding(.horizontal, 14)
                        .frame(maxWidth: .infinity, maxHeight: .infinity)
                        .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
                .accessibilityLabel(Tr("Ada’yı aç", "Open Ada"))
            } else {
                Button { surface.show(pin: true) } label: {
                    Capsule().fill(.white.opacity(0.67)).frame(width: 4, height: 42)
                        .frame(maxWidth: .infinity, maxHeight: .infinity)
                        .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
                .accessibilityLabel(Tr("Isoletta panelini aç", "Open Isoletta panel"))
            }
        }
        .frame(width: size.width, height: size.height)
        .contentShape(Rectangle())
        .onHover { surface.enter($0) }
        .onExitCommand {
            if surface.page == .home {
                surface.close()
            } else {
                surface.show(.home, pin: surface.pin)
            }
        }
        .animation(reduce ? nil : .easeOut(duration: 0.16), value: surface.page)
        .buttonStyle(KeyStyle())
        .foregroundColor(.white)
        .environment(\.locale, Localization.locale)
        .preferredColorScheme(.dark)
        .tint(sky)
    }

    func icon(_ name: String, _ help: String, _ action: @escaping () -> Void) -> some View {
        Button(action: action) { Image(systemName: name) }.help(help).accessibilityLabel(help)
    }

    var close: some View { icon("chevron.down", Tr("Küçült", "Collapse")) { surface.close() } }

    var compact: some View {
        HStack(spacing: 8) {
            if !state.message.isEmpty {
                Image(systemName: state.symbol).foregroundStyle(sky)
                Text(state.message)
                Spacer(minLength: 0)
                Text(state.remainingMessage).foregroundStyle(sky)
            } else if state.focus.active {
                Image(systemName: "timer")
                Text(Focus.time(state.focus.remaining)).monospacedDigit()
                Spacer()
                Image(systemName: state.focus.end == nil ? "pause.fill" : "moon.fill")
            } else if !state.track.title.isEmpty {
                Image(systemName: "music.note").foregroundStyle(.pink)
                Text(state.track.title)
                Spacer(minLength: 0)
                Image(systemName: state.track.playing ? "waveform" : "pause.fill").foregroundStyle(.pink)
            } else {
                Image(systemName: "sidebar.left").foregroundStyle(sky)
                Spacer()
                TimelineView(.everyMinute) { context in
                    Text(context.date, style: .time).monospacedDigit()
                }
                Spacer()
                Image(systemName: state.mute ? "speaker.slash.fill" : "speaker.wave.2.fill")
            }
        }.font(.system(size: 13, weight: .semibold)).lineLimit(1)
            .foregroundColor(state.focus.active ? .orange : .white)
    }

    var audio: some View {
        HStack {
            icon(
                state.mute ? "speaker.slash.fill" : "speaker.wave.2.fill",
                state.mute ? Tr("Sesi aç", "Unmute") : Tr("Sessize al", "Mute")
            ) {
                state.setVolume(state.volume, muted: !state.mute)
            }
            Slider(
                value: Binding(get: { state.volume }, set: { state.setVolume($0) }),
                in: 0...100,
                onEditingChanged: { surface.interacting = $0 }
            )
            .accessibilityLabel(Tr("Ses düzeyi", "Volume"))
            .accessibilityValue(state.volumeEnabled ? Localization.percent(Int(state.volume)) : Tr("Kullanılamıyor", "Unavailable"))
            Text(state.volumeEnabled ? Localization.percent(Int(state.volume)) : "—")
                .monospacedDigit().frame(width: 44, alignment: .trailing)
        }.disabled(!state.volumeEnabled)
            // A slider that disappears during a drag never reports its end.
            .onChange(of: state.volumeEnabled) { if !$0 { surface.interacting = false } }
    }

    var media: some View {
        VStack(spacing: 8) {
            HStack(spacing: 7) {
                Menu {
                    ForEach(Player.allCases, id: \.self) { source in
                        Button(source.title) { state.select(source) }
                    }
                } label: {
                    Image(systemName: "music.note").font(.title2.bold()).foregroundStyle(.pink)
                        .frame(width: 36, height: 40)
                        .background(.pink.opacity(0.16), in: RoundedRectangle(cornerRadius: 10))
                }
                .menuStyle(.borderlessButton)
                .menuIndicator(.hidden)
                .fixedSize()
                .help(Tr("Medya kaynağı", "Media source"))
                .accessibilityLabel(Tr("Medya kaynağı", "Media source"))
                .accessibilityValue(state.player.title)

                if state.track.title.isEmpty {
                    Button { surface.show(.settings, pin: true) } label: {
                        VStack(alignment: .leading, spacing: 3) {
                            Text(state.player == .none ? Tr("Medya", "Media") : state.player.title).font(.headline)
                            Text(state.playerHelp).foregroundStyle(.secondary)
                        }.frame(maxWidth: .infinity, alignment: .leading)
                    }.buttonStyle(.plain)
                    Image(systemName: "chevron.right").foregroundStyle(.secondary)
                } else {
                    VStack(alignment: .leading, spacing: 4) {
                        Text(state.track.title).bold()
                        Text(state.track.artist).foregroundStyle(.secondary)
                    }.lineLimit(1).frame(maxWidth: .infinity, alignment: .leading)
                    icon("backward.end.fill", Tr("Önceki parça", "Previous track")) { state.transport(.back) }
                    icon(
                        state.track.playing ? "pause.fill" : "play.fill",
                        state.track.playing ? Tr("Duraklat", "Pause") : Tr("Oynat", "Play")
                    ) { state.transport(.toggle) }
                    icon("forward.end.fill", Tr("Sonraki parça", "Next track")) { state.transport(.next) }
                }
            }
            if state.track.length > 0 {
                HStack {
                    Text(Focus.time(Int(seek ?? state.track.elapsed)))
                    Slider(
                        value: Binding(get: { min(seek ?? state.track.elapsed, state.track.length) }, set: { seek = $0 }),
                        in: 0...max(1, state.track.length),
                        onEditingChanged: { editing in
                            surface.interacting = editing
                            if !editing, let target = seek {
                                seek = nil
                                state.seek(target)
                            }
                        }
                    )
                    .controlSize(.small)
                    .tint(.pink)
                    .accessibilityLabel(Tr("Parçada konum", "Track position"))
                    Text(Focus.time(Int(state.track.length)))
                }.font(.caption.monospacedDigit())
            }
        }
        .padding(12)
        .background(tile, in: RoundedRectangle(cornerRadius: 18))
        .onChange(of: state.track.title) { _ in seek = nil }
        .onChange(of: state.track.length > 0) { if !$0 { surface.interacting = false } }
    }

    var quickFocus: some View {
        Button { surface.show(.focus, pin: true) } label: {
            HStack {
                Image(systemName: "moon.fill").foregroundStyle(lilac)
                Text(Tr("Odak", "Focus"))
                Spacer()
                Text(state.focus.finished ? Tr("Tamamlandı", "Done") : Focus.time(state.focus.remaining))
                    .monospacedDigit().foregroundStyle(lilac)
            }.padding(.horizontal, 12).frame(height: island ? 34 : 46)
        }
        .accessibilityLabel(Tr("Odak", "Focus"))
        .accessibilityValue(state.focus.finished ? Tr("Tamamlandı", "Done") : Focus.time(state.focus.remaining))
    }

    var islandHome: some View {
        VStack(spacing: 9) {
            HStack { quickFocus; close }
            media
            audio
        }
    }

    @ViewBuilder var home: some View {
        HStack {
            TimelineView(.everyMinute) { context in
                Text(context.date, style: .time)
                    .font(.system(size: 30, weight: .semibold, design: .rounded))
                    .monospacedDigit()
            }
            Spacer()
            Text(state.battery).foregroundStyle(.mint).bold()
            close
        }
        HStack {
            Label("Wi-Fi", systemImage: "wifi").foregroundStyle(sky)
            Text(state.wifi).foregroundStyle(.secondary)
            Spacer()
            TimelineView(.everyMinute) { context in
                Text(context.date, format: .dateTime.day().month(.wide).locale(Localization.locale))
                    .foregroundStyle(.secondary)
            }
        }
        quickFocus
        VStack(spacing: 12) {
            audio
            HStack {
                icon("sun.max.fill", Tr("Ekran filtresini sıfırla", "Reset screen dim")) { state.dim = 0 }
                Slider(
                    value: $state.dim,
                    in: 0...70,
                    onEditingChanged: { surface.interacting = $0 }
                )
                .tint(.orange)
                .accessibilityLabel(Tr("Karartma filtresi", "Screen dim"))
                .accessibilityValue(Localization.percent(Int(state.dim)))
                Text(Localization.percent(Int(state.dim)))
                    .monospacedDigit().frame(width: 44, alignment: .trailing)
            }.help(Tr("Yazılımsal ekran karartma", "Software screen dim"))
        }.padding(12).background(tile, in: RoundedRectangle(cornerRadius: 18))
        media
        Spacer(minLength: 0)
        HStack {
            tool("note.text", Tr("Not", "Note"), .note)
            tool("function", Tr("Hesap", "Calc"), .calc)
            tool("slider.horizontal.3", Tr("Ayarlar", "Settings"), .settings)
        }
    }

    func tool(_ icon: String, _ name: String, _ page: Page) -> some View {
        Button { surface.show(page, pin: true) } label: {
            VStack(spacing: 5) {
                Image(systemName: icon).font(.system(size: 17))
                Text(name).font(.caption)
            }.frame(maxWidth: .infinity).frame(height: 54)
        }
    }

    @ViewBuilder var detail: some View {
        switch surface.page {
        case .focus: focusPage
        case .note:
            VStack {
                TextEditor(text: $note).font(.body).padding(10).scrollContentBackground(.hidden)
                    .background(tile, in: RoundedRectangle(cornerRadius: 16))
                    .accessibilityLabel(Tr("Hızlı not", "Quick note"))
                Text(Tr("Bu Mac’te otomatik kaydedilir", "Saved automatically on this Mac"))
                    .foregroundStyle(.secondary)
            }
        case .calc:
            Calculator(viewModel: state.calculator).id(state.language)
        case .settings:
            SettingsView(state: state)
        case .home:
            EmptyView()
        }
    }

    var focusPage: some View {
        let minVal = Int(minutes) ?? -1
        let secVal = Int(seconds) ?? -1
        let total = minVal * 60 + secVal
        let valid = !minutes.isEmpty && !seconds.isEmpty && minVal >= 0 && (0...59).contains(secVal) && (1...86399).contains(total)
        let validationHint: String? = {
            guard !state.focus.active && !state.focus.finished && !valid else { return nil }
            if !seconds.isEmpty && secVal >= 60 {
                return Tr("Saniye 0–59 arasında olmalı", "Seconds must be 0–59")
            }
            return Tr("En az 1 sn, en fazla 23:59:59", "At least 1 sec, up to 23:59:59")
        }()

        return VStack(spacing: 16) {
            Spacer()
            Text(Focus.time(state.focus.remaining))
                .font(.system(size: 55, weight: .medium, design: .rounded))
                .monospacedDigit().minimumScaleFactor(0.75).lineLimit(1)
            ProgressView(value: min(1, max(0, Double(state.focus.remaining) / Double(max(1, state.focus.length)))))
                .tint(lilac)

            if state.focus.finished {
                HStack(spacing: 6) {
                    Image(systemName: "checkmark.circle.fill").foregroundStyle(.mint)
                    Text(Tr("Odak tamamlandı", "Focus complete")).font(.headline)
                }
                Button {
                    state.resetFocus(duration)
                    minutes = String(state.focus.length / 60)
                    seconds = String(format: "%02d", state.focus.length % 60)
                } label: {
                    Text(Tr("Yeni oturum", "New session"))
                        .frame(maxWidth: .infinity).frame(height: 46)
                }
                .buttonStyle(KeyStyle(color: .indigo))
            } else if !state.focus.active {
                HStack {
                    field(Tr("Dakika", "Minutes"), $minutes, 4)
                    field(Tr("Saniye", "Seconds"), $seconds, 2)
                }.onChange(of: total) { value in
                    if (0...59).contains(Int(seconds) ?? -1) && (1...86399).contains(value) && !state.focus.active { state.resetFocus(value) }
                }
                if let validationHint {
                    Text(validationHint).font(.caption).foregroundStyle(.orange)
                }
                HStack {
                    ForEach([15, 25, 50], id: \.self) { m in
                        Button {
                            minutes = String(m)
                            seconds = "00"
                            state.resetFocus(m * 60)
                        } label: {
                            Text(Tr("\(m) dk", "\(m) min")).frame(maxWidth: .infinity)
                        }
                    }
                }
            } else {
                HStack(spacing: 10) {
                    Button { state.adjustFocus(by: -300) } label: {
                        Text(Tr("-5 dk", "-5 min")).frame(maxWidth: .infinity)
                    }
                    .accessibilityLabel(Tr("5 dakika azalt", "Subtract 5 minutes"))
                    Button { state.adjustFocus(by: 300) } label: {
                        Text(Tr("+5 dk", "+5 min")).frame(maxWidth: .infinity)
                    }
                    .accessibilityLabel(Tr("5 dakika ekle", "Add 5 minutes"))
                }
            }

            if !state.focus.finished {
                HStack {
                    Button {
                        if !state.focus.active {
                            duration = total
                            state.resetFocus(total)
                        }
                        state.toggleFocus()
                    } label: {
                        Text(!state.focus.active ? Tr("Başlat", "Start") :
                                state.focus.end == nil ? Tr("Sürdür", "Resume") : Tr("Duraklat", "Pause"))
                            .frame(maxWidth: .infinity).frame(height: 46)
                    }
                    .buttonStyle(KeyStyle(color: .indigo))
                    .disabled(!state.focus.active && !valid)
                    if state.focus.active {
                        icon("stop.fill", Tr("Odak oturumunu bitir", "End focus session")) {
                            state.resetFocus(duration)
                            minutes = String(state.focus.length / 60)
                            seconds = String(format: "%02d", state.focus.length % 60)
                        }
                    }
                }
            }
            Spacer()
        }.onAppear {
            minutes = String(state.focus.length / 60)
            seconds = String(format: "%02d", state.focus.length % 60)
        }
    }

    func field(_ label: String, _ value: Binding<String>, _ limit: Int) -> some View {
        VStack {
            Text(label).foregroundStyle(.secondary)
            TextField(label, text: Binding(get: { value.wrappedValue }, set: {
                value.wrappedValue = String($0.filter { $0.isASCII && $0.isNumber }.prefix(limit))
            }))
            .multilineTextAlignment(.center)
            .textFieldStyle(.plain)
            .font(.title2)
            .padding(8)
            .background(tile, in: RoundedRectangle(cornerRadius: 10))
            .accessibilityLabel(label)
        }
    }
}
