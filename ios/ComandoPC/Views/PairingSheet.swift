import SwiftUI

/// Pareamento por código: o PC mostra 6 dígitos, a pessoa digita aqui e confirma no PC.
struct PairingSheet: View {
    @EnvironmentObject private var session: RemoteSession
    @State private var code = ""
    @FocusState private var codeFocused: Bool

    var body: some View {
        NavigationStack {
            VStack(spacing: 24) {
                content
                Spacer()
            }
            .padding(24)
            .navigationTitle("Parear computador")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) {
                    Button("Cancelar") { session.cancelPairing() }
                }
            }
        }
        .interactiveDismissDisabled(isWaitingApproval)
    }

    private var isWaitingApproval: Bool {
        if case .awaitingApproval = session.phase { return true }
        return false
    }

    @ViewBuilder
    private var content: some View {
        switch session.phase {
        case .connecting(let name):
            ProgressView("Conectando a \(name)…")
                .padding(.top, 40)

        case let .enterCode(name, expiresAt, error):
            VStack(spacing: 8) {
                Image(systemName: "number.square")
                    .font(.system(size: 44))
                    .foregroundStyle(Theme.accent)
                Text("Digite o código exibido em \(name)")
                    .font(.headline)
                    .multilineTextAlignment(.center)
            }
            .padding(.top, 16)

            TextField("000000", text: $code)
                .keyboardType(.numberPad)
                .textContentType(.oneTimeCode)
                .font(.system(size: 40, weight: .semibold, design: .monospaced))
                .multilineTextAlignment(.center)
                .focused($codeFocused)
                .onAppear { codeFocused = true }
                .onChange(of: code) { _, newValue in
                    let digits = String(newValue.filter(\.isNumber).prefix(6))
                    if digits != newValue { code = digits }
                    if digits.count == 6 {
                        session.submitCode(digits)
                        code = ""
                    }
                }

            TimelineView(.periodic(from: .now, by: 1)) { context in
                let left = max(0, Int(expiresAt.timeIntervalSince(context.date)))
                Text(left > 0 ? "Válido por \(left / 60):\(String(format: "%02d", left % 60))" : "Código expirado. Cancele e tente de novo.")
                    .font(.footnote)
                    .foregroundStyle(left > 0 ? Color.secondary : Color.red)
            }

            if let error {
                Label(error, systemImage: "xmark.octagon.fill")
                    .foregroundStyle(.red)
                    .multilineTextAlignment(.center)
            }

        case .awaitingApproval(let name):
            VStack(spacing: 16) {
                ProgressView()
                Text("Confirme o pareamento em \(name)")
                    .font(.headline)
                Text("Uma janela apareceu no computador. Clique em \"Permitir\" para autorizar este iPhone.")
                    .font(.subheadline)
                    .foregroundStyle(.secondary)
                    .multilineTextAlignment(.center)
            }
            .padding(.top, 40)

        case .failed(let message):
            VStack(spacing: 16) {
                Image(systemName: "exclamationmark.triangle.fill")
                    .font(.system(size: 40))
                    .foregroundStyle(.red)
                Text(message)
                    .multilineTextAlignment(.center)
                Button("Fechar") { session.cancelPairing() }
                    .buttonStyle(.borderedProminent)
            }
            .padding(.top, 40)

        default:
            EmptyView()
        }
    }
}
