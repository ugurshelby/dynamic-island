import SwiftUI
import AppKit

enum Page: String {
    case home = "Kenar", focus = "Odak", note = "Hızlı not", calc = "Hesap makinesi", settings = "Tercihler"
}

final class Surface: ObservableObject {
    let island: Bool
    @Published var open = false
    @Published var page: Page = .home
    private var hover: DispatchWorkItem?
    private var blocked = Date.distantPast
    var layout: (() -> Void)?
    var keyboard: (() -> Void)?
    var pin = false

    init(_ island: Bool) { self.island = island }
    func show(_ page: Page = .home, pin: Bool = false) {
        hover?.cancel()
        self.page = page
        self.pin = pin
        open = true
        layout?()
        if [.note, .calc, .focus].contains(page) { keyboard?() }
    }
    func close() {
        hover?.cancel()
        blocked = Date().addingTimeInterval(0.45)
        open = false
        pin = false
        page = .home
        layout?()
    }
    func enter(_ inside: Bool) {
        hover?.cancel()
        guard inside != open, !pin, Date() >= blocked else { return }
        let task = DispatchWorkItem { [weak self] in
            if inside { self?.show() } else { self?.close() }
        }
        hover = task
        DispatchQueue.main.asyncAfter(deadline: .now() + (inside ? 0.18 : 0.55), execute: task)
    }
    func size(_ state: KenarState) -> CGSize {
        if open { return CGSize(width: 348, height: island && page == .home ? 220 : 484) }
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
struct Panel: View {
    @ObservedObject var state: KenarState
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
        let size = surface.size(state)
        ZStack {
            RoundedRectangle(cornerRadius: surface.open ? 32 : 20, style: .continuous)
                .fill(Color(white: 0.025))
                .padding(.leading, !island && !right ? -40 : 0)
                .padding(.trailing, !island && right ? -40 : 0)
            if surface.open {
                VStack(spacing: 14) {
                    if surface.page == .home {
                        if island { islandHome } else { home }
                    } else {
                        HStack {
                            icon("chevron.left", "Geri") { surface.show() }
                            Text(surface.page.rawValue).font(.title3.bold())
                            Spacer()
                            close
                        }
                        detail.frame(maxHeight: .infinity)
                    }
                }.padding(21).transition(.opacity)
            } else if island {
                compact.padding(.horizontal, 14).onTapGesture { surface.show(pin: true) }
            } else {
                Capsule().fill(.white.opacity(0.67)).frame(width: 4, height: 42)
            }
        }
        .frame(width: size.width, height: size.height)
        .contentShape(Rectangle())
        .onHover { surface.enter($0) }
        .overlay { if !surface.open { Color.clear.contentShape(Rectangle()).onTapGesture { surface.show(pin: true) } } }
        .onExitCommand { if surface.page == .home { surface.close() } else { surface.show() } }
        .animation(reduce ? nil : .easeOut(duration: 0.16), value: surface.page)
        .buttonStyle(KeyStyle())
        .foregroundColor(.white)
        .environment(\.locale, Locale(identifier: "tr_TR"))
        .preferredColorScheme(.dark)
        .tint(sky)
    }

    func icon(_ name: String, _ help: String, _ action: @escaping () -> Void) -> some View {
        Button(action: action) { Image(systemName: name) }.help(help).accessibilityLabel(help)
    }
    var close: some View { icon("chevron.down", "Küçült") { surface.close() } }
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
                Text(Date(), style: .time).monospacedDigit()
                Spacer()
                Image(systemName: state.mute ? "speaker.slash.fill" : "speaker.wave.2.fill")
            }
        }.font(.system(size: 13, weight: .semibold)).lineLimit(1)
            .foregroundColor(state.focus.active ? .orange : .white)
    }
    var audio: some View {
        HStack {
            icon(state.mute ? "speaker.slash.fill" : "speaker.wave.2.fill", "Sessiz") {
                state.setVolume(state.volume, muted: !state.mute)
            }
            Slider(value: Binding(get: { state.volume }, set: { state.setVolume($0) }), in: 0...100)
                .accessibilityLabel("Ses")
            Text(state.volumeEnabled ? "%\(Int(state.volume))" : "—").monospacedDigit().frame(width: 42)
        }.disabled(!state.volumeEnabled)
    }
    var media: some View {
        VStack(spacing: 8) {
            HStack(spacing: 7) {
                Menu {
                    ForEach(Player.allCases, id: \.rawValue) { source in
                        Button(source.rawValue) { state.select(source) }
                    }
                } label: {
                    Image(systemName: "music.note").font(.title2.bold()).foregroundStyle(.pink)
                        .frame(width: 36,height: 40).background(.pink.opacity(0.16), in: RoundedRectangle(cornerRadius: 10))
                }.menuStyle(.borderlessButton).menuIndicator(.hidden).fixedSize().help("Medya kaynağı")
                if state.track.title.isEmpty {
                    Button { surface.show(.settings, pin: true) } label: {
                        VStack(alignment: .leading,spacing: 3) {
                            Text(state.player == .none ? "Medya" : state.player.rawValue).font(.headline)
                            Text(state.playerHelp).foregroundStyle(.secondary)
                        }.frame(maxWidth: .infinity, alignment: .leading)
                    }.buttonStyle(.plain)
                    Image(systemName: "chevron.right").foregroundStyle(.secondary)
                } else {
                    VStack(alignment: .leading, spacing: 4) {
                        Text(state.track.title).bold()
                        Text(state.track.artist).foregroundStyle(.secondary)
                    }.lineLimit(1).frame(maxWidth: .infinity, alignment: .leading)
                    icon("backward.end.fill","Önceki") { state.transport(.back) }
                    icon(state.track.playing ? "pause.fill" : "play.fill","Oynat veya duraklat") { state.transport(.toggle) }
                    icon("forward.end.fill","Sonraki") { state.transport(.next) }
                }
            }
            if state.track.length > 0 {
                HStack {
                    Text(Focus.time(Int(seek ?? state.track.elapsed)))
                    Slider(value: Binding(get: { min(seek ?? state.track.elapsed, state.track.length) }, set: { seek = $0 }),
                           in: 0...max(1,state.track.length), onEditingChanged: { editing in
                        if !editing, let target = seek { seek = nil; state.seek(target) }
                    }).controlSize(.small).tint(.pink).accessibilityLabel("Parçada konum")
                    Text(Focus.time(Int(state.track.length)))
                }.font(.caption.monospacedDigit())
            }
        }.padding(12).background(tile, in: RoundedRectangle(cornerRadius: 18))
        .onChange(of: state.track.title) { _ in seek = nil }
    }

    var quickFocus: some View {
        Button { surface.show(.focus, pin: true) } label: {
            HStack {
                Image(systemName: "moon.fill").foregroundStyle(lilac)
                Text("Odak")
                Spacer()
                Text(Focus.time(state.focus.remaining)).monospacedDigit().foregroundStyle(lilac)
            }.padding(.horizontal, 12).frame(height: island ? 34 : 46)
        }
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
            Text(Date(), style: .time).font(.system(size: 30, weight: .semibold, design: .rounded))
            Spacer()
            Text(state.battery).foregroundStyle(.mint).bold()
            close
        }
        HStack {
            Label("Wi-Fi", systemImage: "wifi").foregroundStyle(sky)
            Text(state.wifi).foregroundStyle(.secondary)
            Spacer()
            Text(Date(), format: .dateTime.day().month(.wide).locale(Locale(identifier: "tr_TR"))).foregroundStyle(.secondary)
        }
        quickFocus
        VStack(spacing: 12) {
            audio
            HStack {
                icon("sun.max.fill","Ekran filtresini sıfırla") { state.dim = 0 }
                Slider(value: $state.dim, in: 0...70).tint(.orange).accessibilityLabel("Karartma filtresi")
                Text("%\(Int(state.dim))").monospacedDigit().frame(width: 42)
            }.help("Yazılımsal ekran karartma")
        }.padding(12).background(tile, in: RoundedRectangle(cornerRadius: 18))
        media
        Spacer(minLength: 0)
        HStack {
            tool("note.text", "Not", .note)
            tool("function", "Hesap", .calc)
            tool("slider.horizontal.3", "Ayarlar", .settings)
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
                Text("Bu Mac’te otomatik kaydedilir").foregroundStyle(.secondary)
            }
        case .calc: Calculator()
        case .settings:
            VStack(alignment: .leading, spacing: 20) {
                Toggle("Sağ kenara taşı", isOn: $right).toggleStyle(.switch)
                    .onChange(of: right) { _ in state.refreshLayout?() }
                Divider()
                Text("Medya kaynağı").font(.headline)
                Picker("", selection: Binding(get: { state.player }, set: { state.select($0) })) {
                    ForEach(Player.allCases, id: \.rawValue) { p in Text(p.rawValue).tag(p) }
                }.pickerStyle(.segmented).labelsHidden()
                Text("Yalnızca açık masaüstü oynatıcıları denetlenir. İlk kullanımda macOS Otomasyon izni isteyebilir.")
                Text("Güneş sürgüsü ekranın üzerine karartma filtresi uygular. Sıfırlamak için güneşe tıkla.")
                Spacer()
                Button("Kenar’dan çık") { NSApp.terminate(nil) }
            }.foregroundStyle(.secondary)
        case .home: EmptyView()
        }
    }
    var focusPage: some View {
        let total = (Int(minutes) ?? -1) * 60 + (Int(seconds) ?? -1)
        let valid = !minutes.isEmpty && !seconds.isEmpty && (Int(seconds) ?? 60) < 60 && (1...86399).contains(total)
        return VStack(spacing: 20) {
            Spacer()
            Text(Focus.time(state.focus.remaining)).font(.system(size: 55,weight: .medium,design: .rounded))
                .monospacedDigit().minimumScaleFactor(0.75).lineLimit(1)
            ProgressView(value: Double(state.focus.remaining)/Double(state.focus.length)).tint(lilac)
            if !state.focus.active {
                HStack {
                    field("Dakika", $minutes, 4)
                    field("Saniye", $seconds, 2)
                }.onChange(of: total) { value in
                    if valid && !state.focus.active { state.focus.reset(value) }
                }
                HStack {
                    ForEach([15,25,50], id: \.self) { m in
                        Button { minutes = String(m); seconds = "00"; state.focus.reset(m*60) } label: {
                            Text("\(m) dk").frame(maxWidth: .infinity)
                        }
                    }
                }
            }
            HStack {
                Button {
                    if !state.focus.active { duration = total; state.focus.reset(total) }
                    state.focus.toggle()
                } label: {
                    Text(!state.focus.active ? "Başlat" : state.focus.end == nil ? "Sürdür" : "Duraklat")
                        .frame(maxWidth: .infinity).frame(height: 46)
                }.buttonStyle(KeyStyle(color: .indigo)).disabled(!state.focus.active && !valid)
                if state.focus.active { icon("stop.fill","Bitir") { state.focus.reset(duration) } }
            }
            Spacer()
        }.onAppear {
            minutes = String(state.focus.length/60)
            seconds = String(format:"%02d", state.focus.length%60)
        }
    }
    func field(_ label: String, _ value: Binding<String>, _ limit: Int) -> some View {
        VStack {
            Text(label).foregroundStyle(.secondary)
            TextField(label,text: Binding(get: {value.wrappedValue},set: {
                value.wrappedValue = String($0.filter { $0.isASCII && $0.isNumber }.prefix(limit))
            })).multilineTextAlignment(.center).textFieldStyle(.plain).font(.title2).padding(8)
                .background(tile, in: RoundedRectangle(cornerRadius: 10))
        }
    }
}
