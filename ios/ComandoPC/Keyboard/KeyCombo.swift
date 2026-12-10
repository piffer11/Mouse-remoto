import Foundation

/// Teclas modificadoras que podem ficar travadas pelo app (pressionadas no PC até serem soltas).
enum Modifier: String, CaseIterable, Identifiable {
    case ctrl, shift, alt, win, altgr

    var id: String { rawValue }
    var title: String {
        switch self {
        case .ctrl: return "Ctrl"
        case .shift: return "Shift"
        case .alt: return "Alt"
        case .win: return "Win"
        case .altgr: return "AltGr"
        }
    }
}

/// Uma tecla (pelo nome do protocolo) ou um caractere (pela tecla física do layout do PC), com modificadoras.
struct KeyCombo: Hashable {
    enum Target: Hashable {
        case key(String)
        case character(String)
    }

    let target: Target
    let mods: [String]

    static func key(_ name: String, _ mods: Modifier...) -> KeyCombo {
        KeyCombo(target: .key(name), mods: mods.map(\.rawValue))
    }

    static func char(_ character: String, _ mods: Modifier...) -> KeyCombo {
        KeyCombo(target: .character(character), mods: mods.map(\.rawValue))
    }

    /// Texto legível, ex.: "Ctrl + Shift + T".
    var label: String {
        let keyTitle: String
        switch target {
        case .key(let name): keyTitle = KeyCombo.displayName(for: name)
        case .character(let character): keyTitle = character
        }
        let modTitles = mods.compactMap { Modifier(rawValue: $0)?.title }
        return (modTitles + [keyTitle]).joined(separator: " + ")
    }

    static func displayName(for key: String) -> String {
        switch key {
        case "escape": return "Esc"
        case "enter": return "Enter"
        case "tab": return "Tab"
        case "backspace": return "⌫"
        case "delete": return "Delete"
        case "left": return "←"
        case "right": return "→"
        case "up": return "↑"
        case "down": return "↓"
        case "plus": return "="
        case "minus": return "-"
        case "period": return "."
        case "comma": return ","
        case "space": return "Espaço"
        case "home": return "Home"
        case "end": return "End"
        case "win": return "Win"
        default:
            if key.count <= 3 { return key.uppercased() }
            return key.prefix(1).uppercased() + key.dropFirst()
        }
    }
}

/// Atalhos prontos do painel de modificadoras (a pessoa escolhe quais aparecem em Ajustes).
struct NamedShortcut: Identifiable, Hashable {
    let id: String
    let title: String
    let combo: KeyCombo

    static let catalog: [NamedShortcut] = [
        NamedShortcut(id: "copy", title: "Copiar", combo: .key("c", .ctrl)),
        NamedShortcut(id: "paste", title: "Colar", combo: .key("v", .ctrl)),
        NamedShortcut(id: "cut", title: "Recortar", combo: .key("x", .ctrl)),
        NamedShortcut(id: "undo", title: "Desfazer", combo: .key("z", .ctrl)),
        NamedShortcut(id: "redo", title: "Refazer", combo: .key("y", .ctrl)),
        NamedShortcut(id: "selectAll", title: "Selecionar tudo", combo: .key("a", .ctrl)),
        NamedShortcut(id: "save", title: "Salvar", combo: .key("s", .ctrl)),
        NamedShortcut(id: "find", title: "Localizar", combo: .key("f", .ctrl)),
        NamedShortcut(id: "print", title: "Imprimir", combo: .key("p", .ctrl)),
        NamedShortcut(id: "altTab", title: "Último app", combo: .key("tab", .alt)),
        NamedShortcut(id: "altF4", title: "Fechar janela", combo: .key("f4", .alt)),
        NamedShortcut(id: "winD", title: "Área de trabalho", combo: .key("d", .win)),
        NamedShortcut(id: "winE", title: "Explorador", combo: .key("e", .win)),
        NamedShortcut(id: "taskManager", title: "Gerenciador de tarefas", combo: .key("escape", .ctrl, .shift)),
        NamedShortcut(id: "rename", title: "Renomear", combo: .key("f2")),
        NamedShortcut(id: "refresh", title: "Atualizar", combo: .key("f5")),
    ]
}
