import Network
import SwiftUI

/// Lista de computadores: pareados, encontrados na rede e adição manual pelo IP.
struct ComputersView: View {
    @EnvironmentObject private var store: ComputerStore
    @EnvironmentObject private var discovery: Discovery
    @EnvironmentObject private var session: RemoteSession
    @EnvironmentObject private var settings: AppSettings

    @State private var showSettings = false
    @State private var showManual = false
    @State private var manualTarget: (host: String, port: UInt16)?
    @State private var pendingRemoval: SavedComputer?
    @State private var triedAutoConnect = false

    private var unpaired: [Discovery.Found] {
        discovery.computers.filter { found in
            !store.computers.contains { $0.serverId == found.serverId }
        }
    }

    var body: some View {
        NavigationStack {
            List {
                if !session.isPairing { statusSection }

                Section("Meus computadores") {
                    if store.computers.isEmpty {
                        Text("Nenhum computador pareado. Escolha um computador abaixo para parear.")
                            .foregroundStyle(.secondary)
                    }
                    ForEach(store.computers) { computer in
                        Button {
                            session.connect(to: computer)
                        } label: {
                            ComputerRow(name: computer.name, detail: detail(for: computer), online: isOnline(computer))
                        }
                        .swipeActions {
                            Button("Esquecer", role: .destructive) { pendingRemoval = computer }
                        }
                    }
                }

                Section {
                    ForEach(unpaired) { found in
                        Button {
                            session.beginPairing(endpoint: found.endpoint, displayName: found.name)
                        } label: {
                            ComputerRow(name: found.name, detail: "Toque para parear", online: true)
                        }
                    }
                    if unpaired.isEmpty, discovery.status == .searching {
                        Text("Procurando computadores com o ComandoPC aberto…").foregroundStyle(.secondary)
                    }
                } header: {
                    HStack {
                        Text("Na rede")
                        Spacer()
                        if discovery.status == .searching { ProgressView().controlSize(.small) }
                    }
                } footer: {
                    discoveryFooter
                }

                Section {
                    Button {
                        showManual = true
                    } label: {
                        Label("Adicionar pelo endereço IP", systemImage: "plus.circle")
                    }
                }
            }
            .navigationTitle("Computadores")
            .refreshable { discovery.start() }
            .sheet(isPresented: $session.isPairing, onDismiss: { session.cancelPairing() }) {
                PairingSheet()
            }
            .sheet(isPresented: $showManual, onDismiss: startManualPairing) {
                ManualAddSheet { host, port in
                    manualTarget = (host, port)
                    showManual = false
                }
            }
            .confirmationDialog("Esquecer este computador?", isPresented: removalBinding, titleVisibility: .visible,
                                presenting: pendingRemoval) { computer in
                Button("Esquecer \(computer.name)", role: .destructive) { store.remove(computer) }
            } message: { _ in
                Text("A credencial é apagada deste iPhone. Para revogar também no computador, use \"Dispositivos autorizados\" no ComandoPC.")
            }
            .task {
                // Reconecta sozinho ao último computador usado (uma vez por abertura do app).
                guard !triedAutoConnect else { return }
                triedAutoConnect = true
                guard settings.autoConnectOnLaunch else { return }
                if let last = store.lastUsed, session.phase == .idle { session.connect(to: last) }
            }
            .toolbar {
                ToolbarItem(placement: .topBarTrailing) {
                    Button { showSettings = true } label: { Image(systemName: "gearshape") }
                        .accessibilityLabel("Ajustes")
                }
            }
            .sheet(isPresented: $showSettings) { SettingsView() }
        }
    }

    @ViewBuilder
    private var statusSection: some View {
        switch session.phase {
        case .connecting(let name):
            Section {
                HStack(spacing: 12) {
                    ProgressView()
                    Text("Conectando a \(name)…")
                }
            }
        case .failed(let message):
            Section {
                VStack(alignment: .leading, spacing: 8) {
                    Label(message, systemImage: "exclamationmark.triangle.fill")
                        .foregroundStyle(.red)
                    Button("OK") { session.clearFailure() }
                }
            }
        default:
            EmptyView()
        }
    }

    @ViewBuilder
    private var discoveryFooter: some View {
        switch discovery.status {
        case .denied:
            Text("O acesso à rede local está bloqueado. Ative em Ajustes > Privacidade e Segurança > Rede Local > ComandoPC.")
                .foregroundStyle(.red)
        case .failed(let message):
            Text("A procura falhou: \(message). Puxe a lista para baixo para tentar de novo.")
        default:
            Text("O iPhone e o computador precisam estar na mesma rede Wi-Fi, com o ComandoPC aberto no computador.")
        }
    }

    private var removalBinding: Binding<Bool> {
        Binding(get: { pendingRemoval != nil }, set: { if !$0 { pendingRemoval = nil } })
    }

    private func isOnline(_ computer: SavedComputer) -> Bool {
        discovery.computers.contains { $0.serverId == computer.serverId }
    }

    private func detail(for computer: SavedComputer) -> String {
        if isOnline(computer) { return "Disponível na rede" }
        if let host = computer.host { return "Último endereço: \(host)" }
        return "Não encontrado na rede"
    }

    private func startManualPairing() {
        guard let target = manualTarget, let port = NWEndpoint.Port(rawValue: target.port) else { return }
        manualTarget = nil
        session.beginPairing(endpoint: .hostPort(host: NWEndpoint.Host(target.host), port: port), displayName: target.host)
    }
}

private struct ComputerRow: View {
    let name: String
    let detail: String
    let online: Bool

    var body: some View {
        HStack(spacing: 14) {
            Image(systemName: "desktopcomputer")
                .font(.title2)
                .foregroundStyle(Theme.accent)
                .frame(width: 36)
            VStack(alignment: .leading, spacing: 2) {
                Text(name).font(.body.weight(.medium)).foregroundStyle(.primary)
                Text(detail).font(.footnote).foregroundStyle(.secondary)
            }
            Spacer()
            Circle()
                .fill(online ? Theme.online : Color.secondary.opacity(0.4))
                .frame(width: 10, height: 10)
                .accessibilityLabel(online ? "Disponível" : "Indisponível")
        }
        .padding(.vertical, 4)
    }
}

private struct ManualAddSheet: View {
    let onSubmit: (String, UInt16) -> Void
    @Environment(\.dismiss) private var dismiss
    @State private var host = ""
    @State private var port = String(ProtocolConstants.defaultPort)

    init(onSubmit: @escaping (String, UInt16) -> Void) {
        self.onSubmit = onSubmit
    }

    private var target: (String, UInt16)? {
        let trimmed = host.trimmingCharacters(in: .whitespaces)
        guard !trimmed.isEmpty, trimmed.count <= 253, !trimmed.contains(" "),
              let number = UInt16(port), number > 0 else { return nil }
        return (trimmed, number)
    }

    var body: some View {
        NavigationStack {
            Form {
                Section {
                    TextField("Endereço IP (ex.: 192.168.0.10)", text: $host)
                        .keyboardType(.numbersAndPunctuation)
                        .textInputAutocapitalization(.never)
                        .autocorrectionDisabled()
                    TextField("Porta", text: $port)
                        .keyboardType(.numberPad)
                } footer: {
                    Text("O endereço e a porta aparecem em \"Configurações e diagnóstico\" no ComandoPC do computador.")
                }
            }
            .navigationTitle("Adicionar computador")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Cancelar") { dismiss() } }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Parear") {
                        if let target { onSubmit(target.0, target.1) }
                    }
                    .disabled(target == nil)
                }
            }
        }
        .presentationDetents([.medium])
    }
}
