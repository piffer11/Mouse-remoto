import SwiftUI

/// Navegação: atalhos padrão do Windows aceitos por Chrome, Edge, Firefox e Opera.
struct BrowserPanel: View {
    @EnvironmentObject private var keyboard: KeyboardController

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            PanelSection(title: "Página") {
                KeyGrid(columns: 4) {
                    KeyButton(title: "Voltar", systemImage: "chevron.backward") { keyboard.send(.key("left", .alt)) }
                    KeyButton(title: "Avançar", systemImage: "chevron.forward") { keyboard.send(.key("right", .alt)) }
                    KeyButton(title: "Atualizar", systemImage: "arrow.clockwise") { keyboard.press("f5") }
                    KeyButton(title: "Parar", systemImage: "xmark") { keyboard.press("escape") }
                }
            }
            PanelSection(title: "Abas") {
                KeyGrid(columns: 4) {
                    KeyButton(title: "Nova aba", systemImage: "plus.square") { keyboard.send(.key("t", .ctrl)) }
                    KeyButton(title: "Fechar aba", systemImage: "xmark.square") { keyboard.send(.key("w", .ctrl)) }
                    KeyButton(title: "Anterior", systemImage: "arrow.left.square") { keyboard.send(.key("tab", .ctrl, .shift)) }
                    KeyButton(title: "Próxima", systemImage: "arrow.right.square") { keyboard.send(.key("tab", .ctrl)) }
                    KeyButton(title: "Reabrir", systemImage: "arrow.uturn.backward.square") { keyboard.send(.key("t", .ctrl, .shift)) }
                    KeyButton(title: "Endereço", systemImage: "link") { keyboard.send(.key("l", .ctrl)) }
                    KeyButton(title: "Nova janela", systemImage: "macwindow.badge.plus") { keyboard.send(.key("n", .ctrl)) }
                    KeyButton(title: "Tela cheia", systemImage: "arrow.up.left.and.arrow.down.right") { keyboard.press("f11") }
                }
            }
            PanelSection(title: "Visualização") {
                KeyGrid(columns: 4) {
                    KeyButton(title: "Zoom +", systemImage: "plus.magnifyingglass") { keyboard.send(.key("plus", .ctrl)) }
                    KeyButton(title: "Zoom −", systemImage: "minus.magnifyingglass") { keyboard.send(.key("minus", .ctrl)) }
                    KeyButton(title: "100%", systemImage: "1.magnifyingglass") { keyboard.send(.key("0", .ctrl)) }
                    KeyButton(title: "Buscar", systemImage: "magnifyingglass") { keyboard.send(.key("f", .ctrl)) }
                }
            }
        }
    }
}
