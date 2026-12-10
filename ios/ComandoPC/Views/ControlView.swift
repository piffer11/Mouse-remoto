import SwiftUI
import UIKit

/// Tela principal de controle: trackpad, rolagem, botões do mouse e os painéis
/// (teclado, navegador, mídia, janelas, teclas, atalhos, energia).
struct ControlView: View {
    @EnvironmentObject private var session: RemoteSession
    @EnvironmentObject private var settings: AppSettings
    @EnvironmentObject private var keyboard: KeyboardController

    @State private var panel: PanelKind?
    @State private var showDisconnect = false
    @State private var showSettings = false

    private static let pointsPerNotch = 14.0

    var body: some View {
        VStack(spacing: 10) {
            statusBar

            if let notice = session.notice {
                NoticeBanner(notice: notice) { session.dismissNotice() }
                    .transition(.move(edge: .top).combined(with: .opacity))
            }

            ZStack {
                HStack(spacing: 10) {
                    trackpad
                    scrollStrip
                }
                if case .reconnecting(let name) = session.phase {
                    reconnectingOverlay(name)
                }
            }
            .frame(minHeight: 90)

            HStack(spacing: 10) {
                MouseButtonView(title: "Esquerdo") { session.setButton(.left, pressed: $0) }
                MouseButtonView(title: "Meio") { session.setButton(.middle, pressed: $0) }
                    .frame(width: 76)
                MouseButtonView(title: "Direito") { session.setButton(.right, pressed: $0) }
            }
            .frame(height: panel == nil ? 62 : 50)

            if let panel, settings.visiblePanels.contains(panel) {
                panelContent(panel)
            }

            panelBar
        }
        .padding(.horizontal, 14)
        .padding(.bottom, 6)
        .background(Color(uiColor: .systemBackground).ignoresSafeArea())
        .animation(.easeInOut(duration: 0.2), value: panel)
        .animation(.easeInOut(duration: 0.2), value: session.notice)
        .confirmationDialog("Desconectar do computador?", isPresented: $showDisconnect, titleVisibility: .visible) {
            Button("Desconectar", role: .destructive) {
                keyboard.releaseAll()
                session.disconnect()
            }
        }
        .sheet(isPresented: $showSettings) { SettingsView() }
    }

    // MARK: - Partes

    private var statusBar: some View {
        HStack(spacing: 10) {
            Circle()
                .fill(session.isConnected ? Theme.online : Theme.warning)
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
                showSettings = true
            } label: {
                Image(systemName: "gearshape")
                    .font(.body.weight(.semibold))
                    .frame(width: 40, height: 40)
            }
            .accessibilityLabel("Ajustes")
            Button {
                showDisconnect = true
            } label: {
                Image(systemName: "xmark.circle")
                    .font(.body.weight(.semibold))
                    .frame(width: 40, height: 40)
            }
            .accessibilityLabel("Desconectar")
        }
        .padding(.leading, 14)
        .padding(.trailing, 4)
        .padding(.vertical, 4)
        .background(Capsule().fill(Theme.surfaceStrong))
        .padding(.top, 6)
    }

    private var trackpad: some View {
        TrackpadSurface(
            onMove: { dx, dy in move(dx, dy) },
            onScroll: { dy in
                let direction = settings.naturalScrolling ? -1.0 : 1.0
                session.scroll(notches: direction * Double(dy) * settings.scrollSpeed / Self.pointsPerNotch)
            },
            onTap: { fingers in
                if fingers >= 2 {
                    guard settings.twoFingerTapRightClick else { return }
                    Haptics.tap()
                    session.click(.right)
                } else {
                    guard settings.tapToClick else { return }
                    Haptics.tap()
                    session.click(.left)
                }
            })
            .background(RoundedRectangle(cornerRadius: 24, style: .continuous).fill(Theme.surface))
            .overlay(alignment: .bottom) {
                if settings.showHints {
                    Text(trackpadHint)
                        .font(.caption2)
                        .foregroundStyle(Theme.hint)
                        .padding(.bottom, 12)
                        .allowsHitTesting(false)
                }
            }
    }

    private var scrollStrip: some View {
        ScrollStrip { dy in
            let direction = settings.invertScrollStrip ? -1.0 : 1.0
            session.scroll(notches: direction * Double(dy) * settings.scrollSpeed / Self.pointsPerNotch)
        }
        .frame(width: 42)
        .background(Capsule().fill(Theme.surface))
        .overlay {
            VStack {
                Image(systemName: "chevron.up")
                Spacer()
                Image(systemName: "chevron.down")
            }
            .font(.caption)
            .foregroundStyle(Theme.hint)
            .padding(.vertical, 16)
            .allowsHitTesting(false)
        }
    }

    private func panelContent(_ panel: PanelKind) -> some View {
        ScrollView {
            Group {
                switch panel {
                case .keyboard: KeyboardPanel()
                case .browser: BrowserPanel()
                case .media: MediaPanel()
                case .taskbar: TaskbarPanel()
                case .keys: KeysPanel()
                case .modifiers: ModifiersPanel()
                case .power: PowerPanel()
                }
            }
            .padding(12)
            .disabled(!session.isConnected)
            .opacity(session.isConnected ? 1 : 0.5)
        }
        .scrollDismissesKeyboard(.never)
        .frame(maxHeight: panel == .keyboard ? 190 : 330)
        .fixedSize(horizontal: false, vertical: panel == .keyboard)
        .background(RoundedRectangle(cornerRadius: 18, style: .continuous).fill(Theme.surface))
        .id(panel)
    }

    private var panelBar: some View {
        HStack(spacing: 4) {
            ForEach(settings.visiblePanels) { kind in
                Button {
                    Haptics.tap()
                    panel = panel == kind ? nil : kind
                } label: {
                    VStack(spacing: 2) {
                        Image(systemName: kind.icon).font(.system(size: 17, weight: .semibold))
                        Text(kind.title).font(.system(size: 9, weight: .medium)).lineLimit(1).minimumScaleFactor(0.8)
                    }
                    .frame(maxWidth: .infinity, minHeight: 44)
                    .foregroundStyle(panel == kind ? Theme.accent : Color.secondary)
                    .overlay(alignment: .topTrailing) {
                        if kind == .modifiers, !keyboard.activeModifiers.isEmpty {
                            Circle().fill(Theme.accent).frame(width: 7, height: 7)
                        }
                    }
                }
                .accessibilityLabel(kind.title)
                .accessibilityAddTraits(panel == kind ? .isSelected : [])
            }
        }
        .padding(.vertical, 2)
    }

    private var trackpadHint: String {
        var parts = ["1 dedo: mover"]
        if settings.tapToClick { parts.append("toque: clique") }
        parts.append("2 dedos: rolar")
        if settings.twoFingerTapRightClick { parts.append("toque com 2: botão direito") }
        return parts.joined(separator: " · ")
    }

    private var statusDetail: String {
        if !session.isConnected { return "Reconectando…" }
        var text = "Conectado"
        if let latency = session.latencyMs { text += " · \(latency) ms" }
        if !keyboard.activeModifiers.isEmpty {
            text += " · " + keyboard.activeModifiers.map(\.title).joined(separator: "+")
        }
        return text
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
        let gain = settings.pointerSensitivity * (1 + settings.pointerAcceleration * min(speed, 30))
        session.moveCursor(dx: Double(dx) * gain, dy: Double(dy) * gain)
    }
}

/// Aviso devolvido pelo PC (ex.: comando de energia desativado) ou confirmação de envio.
private struct NoticeBanner: View {
    let notice: RemoteSession.Notice
    let onDismiss: () -> Void

    var body: some View {
        HStack(alignment: .top, spacing: 10) {
            Image(systemName: notice.isError ? "exclamationmark.triangle.fill" : "checkmark.circle.fill")
                .foregroundStyle(notice.isError ? Theme.warning : Theme.online)
            Text(notice.text)
                .font(.footnote)
                .frame(maxWidth: .infinity, alignment: .leading)
            Button(action: onDismiss) {
                Image(systemName: "xmark").font(.caption.weight(.bold))
            }
            .accessibilityLabel("Fechar aviso")
        }
        .padding(12)
        .background(RoundedRectangle(cornerRadius: 14, style: .continuous).fill(Theme.surfaceStrong))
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
            .fill(isDown ? Theme.accent : Theme.surfaceStrong)
            .overlay(Text(title).font(.subheadline.weight(.medium)).foregroundStyle(isDown ? Color.white : Color.primary))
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
