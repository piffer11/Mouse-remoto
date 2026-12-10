import SwiftUI

extension PowerAction {
    var title: String {
        switch self {
        case .lock: return "Bloquear"
        case .sleep: return "Suspender"
        case .logoff: return "Sair da conta"
        case .restart: return "Reiniciar"
        case .shutdown: return "Desligar"
        }
    }

    var icon: String {
        switch self {
        case .lock: return "lock.fill"
        case .sleep: return "moon.fill"
        case .logoff: return "rectangle.portrait.and.arrow.right"
        case .restart: return "arrow.clockwise.circle.fill"
        case .shutdown: return "power"
        }
    }

    var confirmation: String {
        switch self {
        case .lock:
            return "O computador volta à tela de bloqueio. Os programas continuam abertos."
        case .sleep:
            return "O computador entra em suspensão e a conexão com o iPhone cai até ele acordar."
        case .logoff:
            return "Todos os programas da sua conta serão fechados. Trabalhos não salvos podem ser perdidos."
        case .restart:
            return "O computador será reiniciado agora. Trabalhos não salvos podem ser perdidos."
        case .shutdown:
            return "O computador será desligado agora. Trabalhos não salvos podem ser perdidos e não será possível ligá-lo pelo iPhone."
        }
    }

    var question: String {
        switch self {
        case .lock: return "Bloquear o computador?"
        case .sleep: return "Suspender o computador?"
        case .logoff: return "Sair da conta do Windows?"
        case .restart: return "Reiniciar o computador?"
        case .shutdown: return "Desligar o computador?"
        }
    }

    var isDestructive: Bool { self != .lock }
}

/// Energia: cada ação pede confirmação antes de ser enviada ao PC.
struct PowerPanel: View {
    @EnvironmentObject private var session: RemoteSession
    @State private var pending: PowerAction?

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            KeyGrid(columns: 3) {
                ForEach(PowerAction.allCases) { action in
                    KeyButton(title: action.title, systemImage: action.icon, isDestructive: action.isDestructive) {
                        Haptics.warning()
                        pending = action
                    }
                }
            }
            Text("Executado pelo ComandoPC no computador com os recursos do próprio Windows. Pode ser desativado no computador em ComandoPC → Configurações.")
                .font(.caption)
                .foregroundStyle(.secondary)
        }
        .confirmationDialog(pending?.question ?? "",
                            isPresented: Binding(get: { pending != nil }, set: { if !$0 { pending = nil } }),
                            titleVisibility: .visible,
                            presenting: pending) { action in
            Button(action.title, role: action.isDestructive ? .destructive : nil) {
                session.power(action)
                pending = nil
            }
            Button("Cancelar", role: .cancel) { pending = nil }
        } message: { action in
            Text(action.confirmation)
        }
    }
}
