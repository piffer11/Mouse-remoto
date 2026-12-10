import SwiftUI

/// Barra de digitação: o teclado do iOS só abre quando a pessoa toca no campo.
/// Cada alteração é enviada ao PC de forma incremental (só o que mudou).
struct TypingBar: View {
    @EnvironmentObject private var session: RemoteSession
    @EnvironmentObject private var keyboard: KeyboardController
    @EnvironmentObject private var settings: AppSettings

    @State private var isFocused = false
    @State private var receiving = false
    @State private var receivingReset: Task<Void, Never>?

    var body: some View {
        VStack(spacing: 8) {
            HStack(spacing: 8) {
                TypingField(
                    isFocused: $isFocused,
                    isEnabled: session.isConnected,
                    autocorrect: settings.typingAutocorrect,
                    autocapitalize: settings.typingAutocapitalize,
                    smartPunctuation: settings.typingSmartPunctuation,
                    onDelta: { keyboard.apply($0) },
                    onReturn: { keyboard.typedReturn() },
                    onEmptyBackspace: { keyboard.typedBackspaceOnEmptyField() })
                    .frame(height: 44)
                    .padding(.horizontal, 12)
                    .background(RoundedRectangle(cornerRadius: 12, style: .continuous).fill(Theme.surfaceStrong))
                    .overlay(
                        RoundedRectangle(cornerRadius: 12, style: .continuous)
                            .stroke(isFocused ? Theme.accent : Color.clear, lineWidth: 1.5))

                if isFocused {
                    Button {
                        isFocused = false
                    } label: {
                        Image(systemName: "keyboard.chevron.compact.down")
                            .font(.body.weight(.semibold))
                            .frame(width: 44, height: 44)
                    }
                    .buttonStyle(KeyButtonStyle())
                    .accessibilityLabel("Ocultar teclado")
                }
            }

            HStack(spacing: 6) {
                Circle()
                    .fill(indicatorColor)
                    .frame(width: 8, height: 8)
                    .scaleEffect(receiving ? 1.5 : 1)
                    .animation(.easeOut(duration: 0.15), value: receiving)
                Text(indicatorText)
                    .font(.caption)
                    .foregroundStyle(.secondary)
                Spacer()
                if !keyboard.activeModifiers.isEmpty {
                    Text(keyboard.activeModifiers.map(\.title).joined(separator: " + ") + " ativo")
                        .font(.caption.weight(.semibold))
                        .foregroundStyle(Theme.accent)
                }
            }
            .accessibilityElement(children: .combine)
        }
        .onChange(of: keyboard.sendCount) { _, _ in flashReceiving() }
        .onDisappear { isFocused = false }
    }

    private var indicatorColor: Color {
        guard session.isConnected else { return Theme.warning }
        return receiving ? Theme.online : Theme.online.opacity(0.45)
    }

    private var indicatorText: String {
        guard session.isConnected else { return "Sem conexão: aguarde a reconexão para digitar" }
        if receiving { return "Enviado ao computador" }
        return isFocused ? "O computador recebe cada letra digitada" : "Toque no campo para abrir o teclado"
    }

    private func flashReceiving() {
        receiving = true
        receivingReset?.cancel()
        receivingReset = Task { @MainActor in
            try? await Task.sleep(nanoseconds: 600_000_000)
            if !Task.isCancelled { receiving = false }
        }
    }
}
