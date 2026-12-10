import SwiftUI

/// Modificadoras travadas pelo app (pressionadas no PC até tocar de novo) e atalhos prontos.
struct ModifiersPanel: View {
    @EnvironmentObject private var keyboard: KeyboardController
    @EnvironmentObject private var settings: AppSettings

    private var shortcuts: [NamedShortcut] {
        NamedShortcut.catalog.filter { !settings.hiddenShortcuts.contains($0.id) }
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            PanelSection(title: "Modificadoras (toque para travar)") {
                KeyGrid(columns: 5) {
                    ForEach(Modifier.allCases) { modifier in
                        KeyButton(title: modifier.title, isActive: keyboard.isActive(modifier)) {
                            keyboard.toggle(modifier)
                        }
                    }
                }
                if !keyboard.activeModifiers.isEmpty {
                    HStack {
                        Text(keyboard.activeModifiers.map(\.title).joined(separator: " + ") + " pressionada no computador")
                            .font(.caption.weight(.semibold))
                            .foregroundStyle(Theme.accent)
                        Spacer()
                        Button("Soltar todas") { keyboard.releaseAll() }
                            .font(.caption.weight(.semibold))
                    }
                }
                if settings.showHints {
                    Text(settings.releaseModifiersAfterKey
                         ? "Trave uma modificadora e toque numa tecla (aqui, em Teclas ou digitando): ela é solta logo depois."
                         : "As modificadoras ficam travadas até você tocar de novo nelas.")
                        .font(.caption)
                        .foregroundStyle(.secondary)
                }
            }

            PanelSection(title: "Atalhos") {
                if shortcuts.isEmpty {
                    Text("Nenhum atalho visível. Escolha os atalhos em Ajustes → Teclado.")
                        .font(.footnote)
                        .foregroundStyle(.secondary)
                } else {
                    KeyGrid(columns: 3) {
                        ForEach(shortcuts) { shortcut in
                            KeyButton(title: shortcut.title, caption: shortcut.combo.label) {
                                keyboard.send(shortcut.combo)
                            }
                        }
                    }
                }
            }
        }
    }
}
