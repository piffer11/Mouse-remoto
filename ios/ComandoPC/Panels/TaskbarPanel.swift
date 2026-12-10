import SwiftUI

/// Alternador de janelas como no teclado físico: segura Alt, cada toque envia Tab,
/// e Alt é solto ao tocar em "Escolher" ou após um tempo sem toques.
@MainActor
final class WindowSwitcher: ObservableObject {
    @Published private(set) var isOpen = false

    private let session: RemoteSession
    private var closeTask: Task<Void, Never>?
    private static let idleClose: UInt64 = 1_600_000_000

    init(session: RemoteSession) { self.session = session }

    func step(backwards: Bool) {
        guard session.isConnected else { return }
        if !isOpen {
            session.keyDown("alt")
            isOpen = true
        }
        session.press("tab", mods: backwards ? ["shift"] : [])
        scheduleClose()
    }

    func choose() {
        closeTask?.cancel()
        guard isOpen else { return }
        isOpen = false
        session.keyUp("alt")
    }

    private func scheduleClose() {
        closeTask?.cancel()
        closeTask = Task { [weak self] in
            try? await Task.sleep(nanoseconds: Self.idleClose)
            guard !Task.isCancelled else { return }
            self?.choose()
        }
    }
}

/// Barra de tarefas e recursos do Windows.
struct TaskbarPanel: View {
    @EnvironmentObject private var keyboard: KeyboardController
    @EnvironmentObject private var session: RemoteSession
    @EnvironmentObject private var settings: AppSettings
    @StateObject private var switcherHolder = SwitcherHolder()

    var body: some View {
        let switcher = switcherHolder.switcher(for: session)
        VStack(alignment: .leading, spacing: 14) {
            PanelSection(title: "Alternar janelas (Alt + Tab)") {
                SwitcherRow(switcher: switcher)
            }
            PanelSection(title: "Janelas") {
                KeyGrid(columns: 4) {
                    KeyButton(title: "Iniciar", systemImage: "square.grid.2x2") { keyboard.press("win") }
                    KeyButton(title: "Área de trab.", systemImage: "menubar.dock.rectangle") { keyboard.send(.key("d", .win)) }
                    KeyButton(title: "Apps abertos", systemImage: "rectangle.stack") { keyboard.send(.key("tab", .win)) }
                    KeyButton(title: "Minimizar", systemImage: "arrow.down.right.and.arrow.up.left") { keyboard.send(.key("down", .win)) }
                    KeyButton(title: "Maximizar", systemImage: "arrow.up.left.and.arrow.down.right") { keyboard.send(.key("up", .win)) }
                    KeyButton(title: "Minim. todas", systemImage: "rectangle.compress.vertical") { keyboard.send(.key("m", .win)) }
                    KeyButton(title: "Fechar janela", systemImage: "xmark.rectangle", isDestructive: true) { keyboard.send(.key("f4", .alt)) }
                    KeyButton(title: "Gerenciador", systemImage: "chart.bar.doc.horizontal") { keyboard.send(.key("escape", .ctrl, .shift)) }
                }
            }
            PanelSection(title: "Recursos do Windows") {
                KeyGrid(columns: 4) {
                    KeyButton(title: "Explorador", systemImage: "folder") { keyboard.send(.key("e", .win)) }
                    KeyButton(title: "Configurações", systemImage: "gearshape") { keyboard.send(.key("i", .win)) }
                    KeyButton(title: "Pesquisar", systemImage: "magnifyingglass") { keyboard.send(.key("s", .win)) }
                    KeyButton(title: "Executar", systemImage: "terminal") { keyboard.send(.key("r", .win)) }
                    KeyButton(title: "Notificações", systemImage: "bell") { keyboard.send(.key("n", .win)) }
                    KeyButton(title: "Config. rápidas", systemImage: "switch.2") { keyboard.send(.key("a", .win)) }
                    KeyButton(title: "Captura", systemImage: "camera.viewfinder") { keyboard.send(.key("s", .win, .shift)) }
                    KeyButton(title: "Área transf.", systemImage: "doc.on.clipboard") { keyboard.send(.key("v", .win)) }
                }
            }
            if settings.showHints {
                Text("O Windows não aceita Win + L enviado por programas: para bloquear, use o painel Energia. Janelas abertas como administrador (ex.: Gerenciador de Tarefas elevado) não recebem comandos do ComandoPC.")
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }
        }
        .onDisappear { switcher.choose() }
    }
}

private struct SwitcherRow: View {
    @ObservedObject var switcher: WindowSwitcher

    var body: some View {
        KeyGrid(columns: 3) {
            KeyButton(title: "Anterior", systemImage: "arrow.left") { switcher.step(backwards: true) }
            KeyButton(title: "Próxima", systemImage: "arrow.right", isActive: switcher.isOpen) { switcher.step(backwards: false) }
            if switcher.isOpen {
                KeyButton(title: "Escolher", systemImage: "checkmark", isActive: true) { switcher.choose() }
            } else {
                KeyButton(title: "Último app", systemImage: "arrow.left.arrow.right") {
                    switcher.step(backwards: false)
                    switcher.choose()
                }
            }
        }
    }
}

/// Cria o alternador uma vez por painel (precisa da sessão do ambiente).
@MainActor
private final class SwitcherHolder: ObservableObject {
    private var instance: WindowSwitcher?

    func switcher(for session: RemoteSession) -> WindowSwitcher {
        if let instance { return instance }
        let created = WindowSwitcher(session: session)
        instance = created
        return created
    }
}
