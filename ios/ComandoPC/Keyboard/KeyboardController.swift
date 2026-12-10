import Combine
import Foundation

/// Todo envio de teclado do app passa por aqui: barra de digitação, atalhos, teclas auxiliares.
/// Mantém o estado das modificadoras travadas e garante que sejam soltas
/// (após a próxima tecla, se configurado, ao desconectar, ou antes do limite de segurança do PC).
@MainActor
final class KeyboardController: ObservableObject {
    @Published private(set) var activeModifiers: [Modifier] = []
    /// Muda a cada envio do teclado: a interface usa para indicar que o PC está recebendo.
    @Published private(set) var sendCount = 0

    private let session: RemoteSession
    private let settings: AppSettings
    private var cancellables = Set<AnyCancellable>()
    private var watchdog: Task<Void, Never>?

    /// O PC solta teclas presas após 30 s sem comandos; o app solta antes, para a tela não mentir.
    private static let heldLimit: TimeInterval = 27
    private static let lettersAndDigits = Set("abcdefghijklmnopqrstuvwxyz0123456789".map(String.init))

    init(session: RemoteSession, settings: AppSettings) {
        self.session = session
        self.settings = settings
        session.$phase
            .sink { [weak self] phase in
                if case .connected = phase { return }
                self?.activeModifiers = [] // o PC já soltou tudo ao perder a sessão
            }
            .store(in: &cancellables)
        watchdog = Task { [weak self] in
            while !Task.isCancelled {
                try? await Task.sleep(nanoseconds: 1_000_000_000)
                self?.releaseIfIdle()
            }
        }
    }

    // MARK: - Modificadoras

    func isActive(_ modifier: Modifier) -> Bool { activeModifiers.contains(modifier) }

    func toggle(_ modifier: Modifier) {
        guard session.isConnected else { return }
        if let index = activeModifiers.firstIndex(of: modifier) {
            activeModifiers.remove(at: index)
            session.keyUp(modifier.rawValue)
        } else {
            activeModifiers.append(modifier)
            session.keyDown(modifier.rawValue)
        }
    }

    func releaseAll() {
        guard !activeModifiers.isEmpty else { return }
        for modifier in activeModifiers.reversed() { session.keyUp(modifier.rawValue) }
        activeModifiers = []
    }

    private func releaseIfIdle() {
        guard !activeModifiers.isEmpty, Date().timeIntervalSince(session.lastCommandAt) > Self.heldLimit else { return }
        releaseAll()
    }

    // MARK: - Teclas e atalhos

    func send(_ combo: KeyCombo) {
        guard session.isConnected else { return }
        switch combo.target {
        case .key(let name): session.press(name, mods: combo.mods)
        case .character(let character): session.pressChar(character, mods: combo.mods)
        }
        didSendKey()
    }

    func press(_ key: String) { send(.key(key)) }

    // MARK: - Barra de digitação

    /// Aplica no PC exatamente o que mudou no campo: apagar N caracteres e digitar o novo trecho.
    /// Retorna false quando o texto foi enviado como atalho (havia modificadora travada).
    @discardableResult
    func apply(_ delta: TypingDelta) -> Bool {
        guard session.isConnected, !delta.isEmpty else { return true }
        let asShortcut = !activeModifiers.isEmpty
        for _ in 0..<delta.backspaces { session.press("backspace") }
        if !delta.text.isEmpty {
            if asShortcut {
                // Com Ctrl/Alt/Win travados, texto Unicode não forma atalho: envia as teclas reais.
                delta.text.forEach(sendCharacterAsKey)
            } else {
                session.type(delta.text)
            }
        }
        didSendKey()
        return !asShortcut
    }

    func typedReturn() { press("enter") }

    func typedBackspaceOnEmptyField() { press("backspace") }

    private func sendCharacterAsKey(_ character: Character) {
        switch character {
        case "\n": session.press("enter")
        case "\t": session.press("tab")
        case " ": session.press("space")
        default:
            let lower = character.lowercased()
            if Self.lettersAndDigits.contains(lower) {
                session.press(lower)
            } else if String(character).utf16.count == 1 {
                session.pressChar(String(character), mods: [])
            } else {
                session.type(String(character))
            }
        }
    }

    private func didSendKey() {
        sendCount &+= 1
        if settings.releaseModifiersAfterKey { releaseAll() }
    }
}

/// Uma edição no campo de digitação, traduzida para o PC.
struct TypingDelta: Equatable {
    var backspaces: Int
    var text: String
    var isEmpty: Bool { backspaces == 0 && text.isEmpty }
}

enum TypingDiff {
    /// Compara o texto já sincronizado com o novo. O cursor do campo fica sempre no fim
    /// (como o cursor do PC), então basta apagar o que difere depois do prefixo comum
    /// e digitar o restante. Cobre digitação, apagar, correção automática, sugestões e colar.
    static func delta(from old: String, to new: String) -> TypingDelta {
        let oldCharacters = Array(old)
        let newCharacters = Array(new)
        var common = 0
        while common < oldCharacters.count, common < newCharacters.count, oldCharacters[common] == newCharacters[common] {
            common += 1
        }
        return TypingDelta(backspaces: oldCharacters.count - common, text: String(newCharacters[common...]))
    }
}
