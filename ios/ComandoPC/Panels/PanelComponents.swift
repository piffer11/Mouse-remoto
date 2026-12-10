import SwiftUI

/// Painéis da barra inferior da tela de controle.
enum PanelKind: String, CaseIterable, Identifiable, Codable {
    case keyboard, browser, media, taskbar, keys, modifiers, power

    var id: String { rawValue }

    var title: String {
        switch self {
        case .keyboard: return "Teclado"
        case .browser: return "Navegador"
        case .media: return "Mídia"
        case .taskbar: return "Janelas"
        case .keys: return "Teclas"
        case .modifiers: return "Atalhos"
        case .power: return "Energia"
        }
    }

    var icon: String {
        switch self {
        case .keyboard: return "keyboard"
        case .browser: return "globe"
        case .media: return "play.rectangle"
        case .taskbar: return "macwindow.on.rectangle"
        case .keys: return "square.grid.3x3"
        case .modifiers: return "command"
        case .power: return "power"
        }
    }
}

/// Botão de tecla com a aparência comum a todos os painéis.
struct KeyButton: View {
    let title: String
    var systemImage: String?
    var caption: String?
    var isActive = false
    var isDestructive = false
    let action: () -> Void

    var body: some View {
        Button {
            Haptics.tap()
            action()
        } label: {
            VStack(spacing: 3) {
                if let systemImage {
                    Image(systemName: systemImage).font(.body.weight(.semibold))
                }
                Text(title)
                    .font(systemImage == nil ? .subheadline.weight(.medium) : .caption2)
                    .lineLimit(1)
                    .minimumScaleFactor(0.7)
                if let caption {
                    Text(caption).font(.system(size: 9)).foregroundStyle(.secondary).lineLimit(1)
                }
            }
            .frame(maxWidth: .infinity, minHeight: 46)
        }
        .buttonStyle(KeyButtonStyle(isActive: isActive, isDestructive: isDestructive))
        .accessibilityLabel(caption.map { "\(title), \($0)" } ?? title)
        .accessibilityAddTraits(isActive ? .isSelected : [])
    }
}

struct KeyButtonStyle: ButtonStyle {
    var isActive = false
    var isDestructive = false

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .padding(.horizontal, 4)
            .foregroundStyle(isActive ? Color.white : (isDestructive ? Color.red : Color.primary))
            .background(
                RoundedRectangle(cornerRadius: 12, style: .continuous)
                    .fill(isActive ? Theme.accent : Color.primary.opacity(configuration.isPressed ? 0.22 : 0.08)))
            .scaleEffect(configuration.isPressed ? 0.96 : 1)
            .animation(.easeOut(duration: 0.08), value: configuration.isPressed)
    }
}

/// Botão que repete o comando enquanto está pressionado (volume, avançar, setas).
struct RepeatingKeyButton: View {
    let title: String
    var systemImage: String?
    let action: () -> Void

    @State private var isPressed = false
    @State private var repeatTask: Task<Void, Never>?

    init(title: String, systemImage: String? = nil, action: @escaping () -> Void) {
        self.title = title
        self.systemImage = systemImage
        self.action = action
    }

    var body: some View {
        VStack(spacing: 3) {
            if let systemImage { Image(systemName: systemImage).font(.body.weight(.semibold)) }
            Text(title).font(systemImage == nil ? .subheadline.weight(.medium) : .caption2).lineLimit(1).minimumScaleFactor(0.7)
        }
        .frame(maxWidth: .infinity, minHeight: 46)
        .padding(.horizontal, 4)
        .background(RoundedRectangle(cornerRadius: 12, style: .continuous).fill(Color.primary.opacity(isPressed ? 0.22 : 0.08)))
        .contentShape(Rectangle())
        .gesture(
            DragGesture(minimumDistance: 0)
                .onChanged { _ in
                    guard !isPressed else { return }
                    isPressed = true
                    Haptics.tap()
                    action()
                    repeatTask = Task { @MainActor in
                        try? await Task.sleep(nanoseconds: 450_000_000)
                        while !Task.isCancelled {
                            action()
                            try? await Task.sleep(nanoseconds: 120_000_000)
                        }
                    }
                }
                .onEnded { _ in stop() })
        .onDisappear { stop() }
        .accessibilityElement()
        .accessibilityLabel(title)
        .accessibilityAddTraits(.isButton)
        .accessibilityAction { action() }
    }

    private func stop() {
        isPressed = false
        repeatTask?.cancel()
        repeatTask = nil
    }
}

/// Título de seção dentro de um painel.
struct PanelSection<Content: View>: View {
    let title: String
    @ViewBuilder let content: Content

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text(title.uppercased())
                .font(.caption2.weight(.semibold))
                .foregroundStyle(.secondary)
            content
        }
    }
}

/// Grade de botões com colunas iguais.
struct KeyGrid<Content: View>: View {
    let columns: Int
    @ViewBuilder let content: Content

    var body: some View {
        LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 8), count: columns), spacing: 8) {
            content
        }
    }
}

/// Mensagem exibida quando o painel precisa de conexão.
struct PanelOfflineHint: View {
    var body: some View {
        Label("Reconectando… os comandos voltam quando a conexão retornar.", systemImage: "wifi.exclamationmark")
            .font(.footnote)
            .foregroundStyle(.secondary)
    }
}
