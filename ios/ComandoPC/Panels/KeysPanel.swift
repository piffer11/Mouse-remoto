import SwiftUI

/// Teclas auxiliares organizadas como no teclado físico: bloco de edição, setas,
/// teclado numérico e teclas de função.
struct KeysPanel: View {
    @EnvironmentObject private var keyboard: KeyboardController

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            PanelSection(title: "Sistema") {
                KeyGrid(columns: 4) {
                    KeyButton(title: "Esc") { keyboard.press("escape") }
                    KeyButton(title: "PrtSc") { keyboard.press("printscreen") }
                    KeyButton(title: "ScrLk") { keyboard.press("scrolllock") }
                    KeyButton(title: "Pause") { keyboard.press("pause") }
                }
            }

            HStack(alignment: .top, spacing: 14) {
                // Bloco de edição + setas (lado direito do teclado físico, sem o numérico)
                PanelSection(title: "Edição e setas") {
                    VStack(spacing: 8) {
                        KeyGrid(columns: 3) {
                            KeyButton(title: "Ins") { keyboard.press("insert") }
                            KeyButton(title: "Home") { keyboard.press("home") }
                            KeyButton(title: "PgUp") { keyboard.press("pageup") }
                            KeyButton(title: "Del") { keyboard.press("delete") }
                            KeyButton(title: "End") { keyboard.press("end") }
                            KeyButton(title: "PgDn") { keyboard.press("pagedown") }
                        }
                        KeyGrid(columns: 3) {
                            Color.clear.frame(height: 46)
                            RepeatingKeyButton(title: "↑") { keyboard.press("up") }
                            Color.clear.frame(height: 46)
                            RepeatingKeyButton(title: "←") { keyboard.press("left") }
                            RepeatingKeyButton(title: "↓") { keyboard.press("down") }
                            RepeatingKeyButton(title: "→") { keyboard.press("right") }
                        }
                    }
                }

                PanelSection(title: "Numérico") {
                    NumpadView()
                }
            }

            PanelSection(title: "Teclas de função") {
                KeyGrid(columns: 6) {
                    ForEach(1...12, id: \.self) { n in
                        KeyButton(title: "F\(n)") { keyboard.press("f\(n)") }
                    }
                }
            }

            PanelSection(title: "Outras") {
                KeyGrid(columns: 4) {
                    KeyButton(title: "Tab") { keyboard.press("tab") }
                    KeyButton(title: "Caps Lock") { keyboard.press("capslock") }
                    KeyButton(title: "Menu", systemImage: "contextualmenu.and.cursorarrow") { keyboard.press("contextmenu") }
                    KeyButton(title: "Espaço") { keyboard.press("space") }
                }
            }
        }
    }
}

/// Teclado numérico na disposição física (Num Lock, operadores, Enter alto e 0 largo).
private struct NumpadView: View {
    @EnvironmentObject private var keyboard: KeyboardController
    private let spacing: CGFloat = 6
    private let keyHeight: CGFloat = 40

    var body: some View {
        HStack(alignment: .top, spacing: spacing) {
            VStack(spacing: spacing) {
                row(["numlock", "numdivide", "nummultiply"], ["Num", "/", "*"])
                row(["num7", "num8", "num9"], ["7", "8", "9"])
                row(["num4", "num5", "num6"], ["4", "5", "6"])
                row(["num1", "num2", "num3"], ["1", "2", "3"])
                HStack(spacing: spacing) {
                    key("num0", "0").frame(maxWidth: .infinity)
                        .layoutPriority(2)
                    key("numdecimal", ",")
                        .frame(width: 34)
                }
            }
            VStack(spacing: spacing) {
                key("numsubtract", "−")
                key("numadd", "+", tall: true)
                key("numenter", "⏎", tall: true)
            }
            .frame(width: 34)
        }
    }

    private func row(_ keys: [String], _ titles: [String]) -> some View {
        HStack(spacing: spacing) {
            ForEach(keys.indices, id: \.self) { index in key(keys[index], titles[index]) }
        }
    }

    private func key(_ name: String, _ title: String, tall: Bool = false) -> some View {
        Button {
            Haptics.tap()
            keyboard.press(name)
        } label: {
            Text(title)
                .font(.subheadline.weight(.medium))
                .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
        .frame(height: tall ? keyHeight * 2 + spacing : keyHeight)
        .buttonStyle(KeyButtonStyle())
        .accessibilityLabel("Numérico \(title)")
    }
}
