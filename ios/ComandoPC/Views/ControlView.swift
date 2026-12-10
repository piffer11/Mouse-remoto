import SwiftUI
import UIKit

/// Tela principal de controle (Etapa 2: trackpad, rolagem, botões do mouse e teclado).
/// Os painéis de multimídia, barra de tarefas etc. entram na Etapa 3/4.
struct ControlView: View {
    @EnvironmentObject private var session: RemoteSession
    @State private var keyboardActive = false
    @State private var showDisconnect = false

    // Sensibilidade do ponteiro: pontos do iPhone → pixels do PC, com aceleração leve.
    private static let pointerGain = 1.6
    private static let pointerAcceleration = 0.08
    private static let pointsPerNotch = 14.0

    var body: some View {
        VStack(spacing: 12) {
            statusBar

            ZStack {
                HStack(spacing: 10) {
                    TrackpadSurface(
                        onMove: { dx, dy in move(dx, dy) },
                        onScroll: { dy in session.scroll(notches: -Double(dy) / Self.pointsPerNotch) },
                        onTap: { fingers in
                            Haptics.tap()
                            session.click(fingers >= 2 ? .right : .left)
                        })
                        .background(
                            RoundedRectangle(cornerRadius: 24, style: .continuous)
                                .fill(Color.white.opacity(0.06)))
                        .overlay(alignment: .bottom) {
                            Text("1 dedo: mover e clicar · 2 dedos: rolar e botão direito")
                                .font(.caption2)
                                .foregroundStyle(.white.opacity(0.35))
                                .padding(.bottom, 12)
                                .allowsHitTesting(false)
                        }

                    ScrollStrip { dy in session.scroll(notches: Double(dy) / Self.pointsPerNotch) }
                        .frame(width: 42)
                        .background(Capsule().fill(Color.white.opacity(0.06)))
                        .overlay {
                            VStack {
                                Image(systemName: "chevron.up")
                                Spacer()
                                Image(systemName: "chevron.down")
                            }
                            .font(.caption)
                            .foregroundStyle(.white.opacity(0.35))
                            .padding(.vertical, 16)
                            .allowsHitTesting(false)
                        }
                }

                if case .reconnecting(let name) = session.phase {
                    reconnectingOverlay(name)
                }
            }

            HStack(spacing: 10) {
                MouseButtonView(title: "Esquerdo") { session.setButton(.left, pressed: $0) }
                MouseButtonView(title: "Meio") { session.setButton(.middle, pressed: $0) }
                    .frame(width: 76)
                MouseButtonView(title: "Direito") { session.setButton(.right, pressed: $0) }
            }
            .frame(height: 62)

            Button {
                keyboardActive.toggle()
            } label: {
                Label(keyboardActive ? "Ocultar teclado" : "Teclado", systemImage: keyboardActive ? "keyboard.chevron.compact.down" : "keyboard")
                    .frame(maxWidth: .infinity)
                    .frame(height: 44)
            }
            .buttonStyle(.bordered)
        }
        .padding(.horizontal, 14)
        .padding(.bottom, 8)
        .background(Color.black.ignoresSafeArea())
        .background(
            KeyCapture(isActive: $keyboardActive,
                       onText: { session.type($0) },
                       onBackspace: { session.press("backspace") })
                .frame(width: 1, height: 1)
                .opacity(0.01))
        .preferredColorScheme(.dark)
        .confirmationDialog("Desconectar do computador?", isPresented: $showDisconnect, titleVisibility: .visible) {
            Button("Desconectar", role: .destructive) {
                keyboardActive = false
                session.disconnect()
            }
        }
    }

    private var statusBar: some View {
        HStack(spacing: 10) {
            Circle()
                .fill(isConnected ? Theme.online : Theme.warning)
                .frame(width: 10, height: 10)
            VStack(alignment: .leading, spacing: 1) {
                Text(session.computerName ?? "Computador")
                    .font(.subheadline.weight(.semibold))
                    .lineLimit(1)
                Text(statusDetail)
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }
            Spacer()
            Button {
                showDisconnect = true
            } label: {
                Image(systemName: "power")
                    .font(.body.weight(.semibold))
                    .frame(width: 40, height: 40)
            }
            .accessibilityLabel("Desconectar")
        }
        .padding(.horizontal, 14)
        .padding(.vertical, 8)
        .background(Capsule().fill(Color.white.opacity(0.08)))
        .padding(.top, 6)
    }

    private var isConnected: Bool {
        if case .connected = session.phase { return true }
        return false
    }

    private var statusDetail: String {
        if !isConnected { return "Reconectando…" }
        if let latency = session.latencyMs { return "Conectado · \(latency) ms" }
        return "Conectado"
    }

    private func reconnectingOverlay(_ name: String) -> some View {
        VStack(spacing: 12) {
            ProgressView()
            Text("Reconectando a \(name)…")
                .font(.subheadline)
            Button("Voltar à lista") { session.disconnect() }
                .buttonStyle(.bordered)
        }
        .padding(24)
        .background(RoundedRectangle(cornerRadius: 18).fill(.ultraThinMaterial))
    }

    private func move(_ dx: CGFloat, _ dy: CGFloat) {
        let speed = Double(hypot(dx, dy))
        let gain = Self.pointerGain * (1 + Self.pointerAcceleration * min(speed, 30))
        session.moveCursor(dx: Double(dx) * gain, dy: Double(dy) * gain)
    }
}

/// Botão do mouse com semântica real: pressiona ao tocar e solta ao levantar o dedo
/// (permite arrastar segurando o botão).
private struct MouseButtonView: View {
    let title: String
    let onChange: (Bool) -> Void
    @State private var isDown = false

    init(title: String, onChange: @escaping (Bool) -> Void) {
        self.title = title
        self.onChange = onChange
    }

    var body: some View {
        RoundedRectangle(cornerRadius: 16, style: .continuous)
            .fill(isDown ? Theme.accent : Color.white.opacity(0.1))
            .overlay(Text(title).font(.subheadline.weight(.medium)))
            .contentShape(Rectangle())
            .gesture(
                DragGesture(minimumDistance: 0)
                    .onChanged { _ in
                        guard !isDown else { return }
                        isDown = true
                        Haptics.tap()
                        onChange(true)
                    }
                    .onEnded { _ in
                        isDown = false
                        onChange(false)
                    })
            .onDisappear {
                if isDown {
                    isDown = false
                    onChange(false)
                }
            }
            .accessibilityElement()
            .accessibilityLabel("Botão \(title.lowercased())")
            .accessibilityAddTraits(.isButton)
            .accessibilityAction {
                onChange(true)
                onChange(false)
            }
    }
}

enum Haptics {
    private static let generator = UIImpactFeedbackGenerator(style: .light)
    static func tap() { generator.impactOccurred() }
}
