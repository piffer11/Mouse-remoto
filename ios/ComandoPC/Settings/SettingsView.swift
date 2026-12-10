import SwiftUI
import UIKit

/// Ajustes do app. Todas as opções são reais e ficam salvas no iPhone.
struct SettingsView: View {
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        NavigationStack {
            List {
                NavigationLink { ConnectionSettings() } label: {
                    Label("Conexão", systemImage: "wifi")
                }
                NavigationLink { TrackpadSettings() } label: {
                    Label("Trackpad", systemImage: "rectangle.and.hand.point.up.left")
                }
                NavigationLink { KeyboardSettings() } label: {
                    Label("Teclado e atalhos", systemImage: "keyboard")
                }
                NavigationLink { InterfaceSettings() } label: {
                    Label("Interface", systemImage: "paintbrush")
                }
                NavigationLink { SystemInfoView() } label: {
                    Label("Sistema e diagnóstico", systemImage: "info.circle")
                }
            }
            .navigationTitle("Ajustes")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .confirmationAction) { Button("OK") { dismiss() } }
            }
        }
    }
}

// MARK: - Conexão

struct ConnectionSettings: View {
    @EnvironmentObject private var settings: AppSettings
    @EnvironmentObject private var session: RemoteSession
    @EnvironmentObject private var store: ComputerStore
    @State private var pendingRemoval: SavedComputer?

    var body: some View {
        Form {
            Section("Computador atual") {
                LabeledContent("Estado", value: session.statusDescription)
                if let info = session.serverInfo, session.isConnected {
                    LabeledContent("Computador", value: info.name)
                    if let address = info.address { LabeledContent("Endereço", value: address) }
                }
                if session.isConnected {
                    Button("Desconectar", role: .destructive) { session.disconnect() }
                } else if store.lastUsed != nil {
                    Button("Conectar ao último computador") { session.reconnectNow() }
                }
            }

            Section {
                Toggle("Conectar ao abrir o app", isOn: $settings.autoConnectOnLaunch)
                Toggle("Reconectar automaticamente", isOn: $settings.autoReconnect)
            } footer: {
                Text("Com a reconexão automática, o app tenta voltar sozinho quando o Wi-Fi oscila. Desligada, a queda leva de volta à lista de computadores.")
            }

            Section {
                if store.computers.isEmpty {
                    Text("Nenhum computador pareado.").foregroundStyle(.secondary)
                }
                ForEach(store.computers) { computer in
                    VStack(alignment: .leading, spacing: 2) {
                        Text(computer.name)
                        Text(detail(computer)).font(.caption).foregroundStyle(.secondary)
                    }
                    .swipeActions {
                        Button("Esquecer", role: .destructive) { pendingRemoval = computer }
                    }
                }
            } header: {
                Text("Computadores pareados")
            } footer: {
                Text("Deslize para esquecer. A credencial é apagada deste iPhone; para revogar também no computador, use \"Dispositivos autorizados\" no ComandoPC.")
            }
        }
        .navigationTitle("Conexão")
        .confirmationDialog("Esquecer este computador?",
                            isPresented: Binding(get: { pendingRemoval != nil }, set: { if !$0 { pendingRemoval = nil } }),
                            titleVisibility: .visible, presenting: pendingRemoval) { computer in
            Button("Esquecer \(computer.name)", role: .destructive) {
                if session.currentServerId == computer.serverId { session.disconnect() }
                store.remove(computer)
            }
        }
    }

    private func detail(_ computer: SavedComputer) -> String {
        var parts: [String] = []
        if let host = computer.host { parts.append("\(host):\(computer.port)") }
        if let last = computer.lastConnected {
            parts.append("último uso " + last.formatted(date: .abbreviated, time: .shortened))
        }
        return parts.isEmpty ? "Sem conexões registradas" : parts.joined(separator: " · ")
    }
}

// MARK: - Trackpad

struct TrackpadSettings: View {
    @EnvironmentObject private var settings: AppSettings

    var body: some View {
        Form {
            Section("Cursor") {
                SliderRow(title: "Sensibilidade", value: $settings.pointerSensitivity,
                          range: AppSettings.sensitivityRange, format: "%.1f×")
                SliderRow(title: "Aceleração", value: $settings.pointerAcceleration,
                          range: AppSettings.accelerationRange, format: "%.2f")
            }
            Section("Rolagem") {
                SliderRow(title: "Velocidade", value: $settings.scrollSpeed,
                          range: AppSettings.scrollRange, format: "%.1f×")
                Toggle("Rolagem natural (2 dedos)", isOn: $settings.naturalScrolling)
                Toggle("Inverter barra de rolagem", isOn: $settings.invertScrollStrip)
            }
            Section("Gestos") {
                Toggle("Tocar para clicar", isOn: $settings.tapToClick)
                Toggle("Toque com 2 dedos = botão direito", isOn: $settings.twoFingerTapRightClick)
            }
            Section {
                Button("Restaurar padrões do trackpad") { settings.resetTrackpad() }
            }
        }
        .navigationTitle("Trackpad")
    }
}

private struct SliderRow: View {
    let title: String
    @Binding var value: Double
    let range: ClosedRange<Double>
    let format: String

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack {
                Text(title)
                Spacer()
                Text(String(format: format, value)).foregroundStyle(.secondary).monospacedDigit()
            }
            Slider(value: $value, in: range)
        }
    }
}

// MARK: - Teclado

struct KeyboardSettings: View {
    @EnvironmentObject private var settings: AppSettings

    var body: some View {
        Form {
            Section {
                Toggle("Correção automática", isOn: $settings.typingAutocorrect)
                Toggle("Maiúscula automática", isOn: $settings.typingAutocapitalize)
                Toggle("Aspas e travessões inteligentes", isOn: $settings.typingSmartPunctuation)
            } header: {
                Text("Barra de digitação")
            } footer: {
                Text("Desligadas, o computador recebe exatamente as teclas tocadas. Ligadas, as correções do iOS também são aplicadas no computador.")
            }

            Section {
                Toggle("Soltar modificadoras após a próxima tecla", isOn: $settings.releaseModifiersAfterKey)
            } header: {
                Text("Comportamento das teclas")
            } footer: {
                Text("Ligado: travar Ctrl e tocar em C envia Ctrl + C e solta o Ctrl. Desligado: Ctrl fica pressionado até ser tocado de novo. Por segurança, o computador solta teclas presas após 30 segundos sem comandos ou quando a conexão cai.")
            }

            Section {
                Picker("Player padrão", selection: $settings.mediaProfile) {
                    ForEach(MediaProfile.allCases) { Text($0.title).tag($0) }
                }
            } header: {
                Text("Mídia")
            } footer: {
                Text(settings.mediaProfile.hint)
            }

            Section {
                ForEach(NamedShortcut.catalog) { shortcut in
                    Toggle(isOn: visibility(shortcut)) {
                        VStack(alignment: .leading, spacing: 2) {
                            Text(shortcut.title)
                            Text(shortcut.combo.label).font(.caption).foregroundStyle(.secondary)
                        }
                    }
                }
            } header: {
                Text("Atalhos exibidos no painel Atalhos")
            }
        }
        .navigationTitle("Teclado e atalhos")
    }

    private func visibility(_ shortcut: NamedShortcut) -> Binding<Bool> {
        Binding(
            get: { !settings.hiddenShortcuts.contains(shortcut.id) },
            set: { visible in
                if visible { settings.hiddenShortcuts.remove(shortcut.id) } else { settings.hiddenShortcuts.insert(shortcut.id) }
            })
    }
}

// MARK: - Interface

struct InterfaceSettings: View {
    @EnvironmentObject private var settings: AppSettings

    var body: some View {
        Form {
            Section("Aparência") {
                Picker("Tema", selection: $settings.theme) {
                    ForEach(ThemeChoice.allCases) { Text($0.title).tag($0) }
                }
                Toggle("Vibração ao tocar", isOn: $settings.haptics)
                Toggle("Mostrar dicas na tela", isOn: $settings.showHints)
            }

            Section {
                ForEach(settings.panelOrder) { kind in
                    Toggle(isOn: visibility(kind)) {
                        Label(kind.title, systemImage: kind.icon)
                    }
                }
                .onMove { from, to in settings.panelOrder.move(fromOffsets: from, toOffset: to) }
            } header: {
                Text("Painéis da tela de controle")
            } footer: {
                Text("Toque em Editar e arraste para mudar a ordem. Painéis desligados somem da barra inferior.")
            }
        }
        .navigationTitle("Interface")
        .toolbar { EditButton() }
    }

    private func visibility(_ kind: PanelKind) -> Binding<Bool> {
        Binding(
            get: { !settings.hiddenPanels.contains(kind) },
            set: { visible in
                if visible { settings.hiddenPanels.remove(kind) } else { settings.hiddenPanels.insert(kind) }
            })
    }
}

// MARK: - Sistema

struct SystemInfoView: View {
    @EnvironmentObject private var session: RemoteSession
    @EnvironmentObject private var discovery: Discovery
    @EnvironmentObject private var store: ComputerStore

    private var appVersion: String {
        let info = Bundle.main.infoDictionary
        let version = info?["CFBundleShortVersionString"] as? String ?? "?"
        let build = info?["CFBundleVersion"] as? String ?? "?"
        return "\(version) (\(build))"
    }

    var body: some View {
        Form {
            Section("Aplicativo") {
                LabeledContent("Versão", value: appVersion)
                LabeledContent("Protocolo", value: "v\(ProtocolConstants.version)")
                LabeledContent("iOS", value: UIDevice.current.systemVersion)
            }

            Section("Conexão") {
                LabeledContent("Estado", value: session.statusDescription)
                if let latency = session.latencyMs { LabeledContent("Latência", value: "\(latency) ms") }
                LabeledContent("Descoberta na rede", value: discoveryText)
                LabeledContent("Computadores encontrados", value: "\(discovery.computers.count)")
                LabeledContent("Computadores pareados", value: "\(store.computers.count)")
                if let error = session.lastError {
                    VStack(alignment: .leading, spacing: 4) {
                        Text("Último erro").font(.caption).foregroundStyle(.secondary)
                        Text(error).font(.footnote)
                    }
                }
            }

            Section {
                if let info = session.serverInfo {
                    LabeledContent("Nome", value: info.name)
                    LabeledContent("ComandoPC", value: info.appVersion ?? "anterior à 0.2")
                    if let os = info.os { LabeledContent("Sistema", value: os) }
                    if let address = info.address { LabeledContent("Endereço", value: address) }
                    LabeledContent("Protocolo", value: "v\(info.protocolVersion)")
                    if let fingerprint = info.fingerprint {
                        VStack(alignment: .leading, spacing: 4) {
                            Text("Certificado (SHA-256, fixado)").font(.caption).foregroundStyle(.secondary)
                            Text(fingerprint).font(.caption.monospaced()).textSelection(.enabled)
                        }
                    }
                } else {
                    Text("Conecte-se a um computador para ver os dados dele.").foregroundStyle(.secondary)
                }
            } header: {
                Text("Computador")
            } footer: {
                if session.serverInfo != nil, !session.isConnected {
                    Text("Dados da última conexão.")
                }
            }
        }
        .navigationTitle("Sistema")
    }

    private var discoveryText: String {
        switch discovery.status {
        case .idle: return "Parada"
        case .searching: return "Procurando"
        case .denied: return "Sem permissão de rede local"
        case .failed(let message): return "Falhou: \(message)"
        }
    }
}
