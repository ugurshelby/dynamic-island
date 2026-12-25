import AppKit
import ServiceManagement
import SwiftUI

@MainActor
struct SettingsView: View {
    @ObservedObject var state: IsolettaState
    @AppStorage("right") private var right = false
    @AppStorage("hoverOpen") private var hoverOpen = true
    @AppStorage("showIsland") private var showIsland = true
    @AppStorage("hideInFullScreen") private var hideInFullScreen = true
    @AppStorage("hotkeys") private var hotkeys = true
    @State private var loginStatus: SMAppService.Status = .notRegistered
    @State private var loginError: String?

    private let tile = Color.white.opacity(0.095)

    var body: some View {
        let _ = state.language
        ScrollView {
            VStack(alignment: .leading, spacing: 14) {
                VStack(alignment: .leading, spacing: 10) {
                    toggleRow(Tr("Sağ kenara taşı", "Move to right edge"), isOn: $right)
                        .onChange(of: right) { _ in state.refreshLayout?() }
                    Divider().overlay(.white.opacity(0.1))
                    toggleRow(Tr("Üzerine gelince aç", "Open on hover"), isOn: $hoverOpen)
                    Divider().overlay(.white.opacity(0.1))
                    toggleRow(Tr("Ada’yı göster", "Show Ada"), isOn: $showIsland)
                        .onChange(of: showIsland) { _ in state.onAppearanceChange?() }
                    Divider().overlay(.white.opacity(0.1))
                    toggleRow(Tr("Tam ekranda gizle", "Hide in full screen"), isOn: $hideInFullScreen)
                        .onChange(of: hideInFullScreen) { _ in state.onAppearanceChange?() }
                    Divider().overlay(.white.opacity(0.1))
                    toggleRow(Tr("Klavye kısayolları", "Keyboard shortcuts"), isOn: $hotkeys)
                        .onChange(of: hotkeys) { _ in state.onAppearanceChange?() }
                    Text(Tr("⌃⌥K paneli, ⌃⌥A Ada’yı açar.", "⌃⌥K opens the panel, ⌃⌥A opens Ada."))
                        .font(.caption)
                        .foregroundStyle(.secondary)
                }
                .padding(12)
                .background(tile, in: RoundedRectangle(cornerRadius: 16, style: .continuous))

                VStack(alignment: .leading, spacing: 8) {
                    Text(Tr("Dil", "Language")).font(.headline)
                    Picker(Tr("Dil", "Language"), selection: Binding(
                        get: { state.language },
                        set: { state.setLanguage($0) }
                    )) {
                        Text(Tr("Otomatik", "Automatic")).tag("auto")
                        Text("Türkçe").tag("tr")
                        Text("English").tag("en")
                    }
                    .pickerStyle(.segmented)
                    .labelsHidden()
                    .accessibilityLabel(Tr("Dil", "Language"))
                }
                .padding(12)
                .background(tile, in: RoundedRectangle(cornerRadius: 16, style: .continuous))

                VStack(alignment: .leading, spacing: 6) {
                    toggleRow(Tr("Oturum açıldığında başlat", "Open at login"), isOn: Binding(
                        get: { loginStatus == .enabled || loginStatus == .requiresApproval },
                        set: { setLoginItem($0) }
                    ))
                    if loginStatus == .requiresApproval {
                        Text(Tr("Sistem Ayarları > Giriş Öğeleri’nden onayla.",
                                "Approve in System Settings > Login Items."))
                            .font(.caption)
                            .foregroundStyle(.orange)
                    }
                    if let loginError, !loginError.isEmpty {
                        Text(loginError)
                            .font(.caption)
                            .foregroundStyle(.red)
                    }
                }
                .padding(12)
                .background(tile, in: RoundedRectangle(cornerRadius: 16, style: .continuous))

                VStack(alignment: .leading, spacing: 8) {
                    Text(Tr("Medya kaynağı", "Media source")).font(.headline)
                    Picker(Tr("Medya kaynağı", "Media source"), selection: Binding(
                        get: { state.player },
                        set: { state.select($0) }
                    )) {
                        ForEach(Player.allCases, id: \.self) { source in
                            Text(source.title).tag(source)
                        }
                    }
                    .pickerStyle(.segmented)
                    .labelsHidden()
                    .accessibilityLabel(Tr("Medya kaynağı", "Media source"))
                    Text(Tr("Yalnızca açık masaüstü oynatıcıları denetlenir. İlk kullanımda macOS Otomasyon izni isteyebilir.",
                            "Only open desktop players are controlled. macOS may ask for Automation permission on first use."))
                        .font(.caption)
                        .foregroundStyle(.secondary)
                    Text(Tr("Güneş sürgüsü ekranın üzerine karartma filtresi uygular. Sıfırlamak için güneşe tıkla.",
                            "The sun slider applies a screen dim overlay. Click the sun to reset."))
                        .font(.caption)
                        .foregroundStyle(.secondary)
                }
                .padding(12)
                .background(tile, in: RoundedRectangle(cornerRadius: 16, style: .continuous))

                Button {
                    NSApp.terminate(nil)
                } label: {
                    Text(Tr("Isoletta’dan çık", "Quit Isoletta"))
                        .frame(maxWidth: .infinity)
                        .frame(height: 38)
                }
            }
            .padding(.bottom, 4)
        }
        .foregroundColor(.white)
        .onAppear { refreshLoginStatus() }
    }

    private func toggleRow(_ title: String, isOn: Binding<Bool>) -> some View {
        Toggle(isOn: isOn) {
            Text(title).frame(maxWidth: .infinity, alignment: .leading)
        }
        .toggleStyle(.switch)
    }

    private func refreshLoginStatus() {
        loginStatus = SMAppService.mainApp.status
    }

    private func setLoginItem(_ enable: Bool) {
        do {
            if enable {
                try SMAppService.mainApp.register()
            } else {
                try SMAppService.mainApp.unregister()
            }
            loginError = nil
        } catch {
            loginError = error.localizedDescription
        }
        refreshLoginStatus()
    }
}
