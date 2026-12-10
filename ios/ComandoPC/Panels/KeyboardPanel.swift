import SwiftUI

/// Painel "Teclado": barra de digitação + teclas que o teclado do iOS não tem.
struct KeyboardPanel: View {
    @EnvironmentObject private var keyboard: KeyboardController

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            TypingBar()
            KeyGrid(columns: 6) {
                KeyButton(title: "Esc") { keyboard.press("escape") }
                KeyButton(title: "Tab") { keyboard.press("tab") }
                KeyButton(title: "Enter") { keyboard.press("enter") }
                KeyButton(title: "Del") { keyboard.press("delete") }
                KeyButton(title: "Home") { keyboard.press("home") }
                KeyButton(title: "End") { keyboard.press("end") }
            }
            KeyGrid(columns: 6) {
                RepeatingKeyButton(title: "⌫") { keyboard.press("backspace") }
                RepeatingKeyButton(title: "←") { keyboard.press("left") }
                RepeatingKeyButton(title: "↑") { keyboard.press("up") }
                RepeatingKeyButton(title: "↓") { keyboard.press("down") }
                RepeatingKeyButton(title: "→") { keyboard.press("right") }
                KeyButton(title: "Espaço") { keyboard.press("space") }
            }
        }
    }
}
