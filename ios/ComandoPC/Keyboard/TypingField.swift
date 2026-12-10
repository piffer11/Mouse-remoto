import SwiftUI
import UIKit

/// Campo nativo do iOS usado pela barra de digitação.
/// O teclado só abre quando a pessoa toca no campo (comportamento padrão do UITextField).
final class TypingTextField: UITextField {
    var onEmptyBackspace: (() -> Void)?

    override func deleteBackward() {
        // Com o campo vazio, o iOS não gera alteração; mesmo assim a pessoa quer apagar no PC.
        if (text ?? "").isEmpty { onEmptyBackspace?() }
        super.deleteBackward()
    }
}

struct TypingField: UIViewRepresentable {
    @Binding var isFocused: Bool
    /// Sem conexão o campo fica bloqueado e vazio: o que não chegou ao PC não pode ficar "sincronizado".
    let isEnabled: Bool
    let autocorrect: Bool
    let autocapitalize: Bool
    let smartPunctuation: Bool
    /// Retorna false quando o texto virou atalho (modificadora travada) e não deve ficar no campo.
    let onDelta: (TypingDelta) -> Bool
    let onReturn: () -> Void
    let onEmptyBackspace: () -> Void

    func makeCoordinator() -> Coordinator { Coordinator(parent: self) }

    func makeUIView(context: Context) -> TypingTextField {
        let field = TypingTextField()
        field.delegate = context.coordinator
        field.placeholder = "Digite aqui para enviar ao computador"
        field.font = .preferredFont(forTextStyle: .body)
        field.adjustsFontForContentSizeCategory = true
        field.returnKeyType = .default
        field.enablesReturnKeyAutomatically = false
        field.setContentHuggingPriority(.defaultLow, for: .horizontal)
        field.setContentCompressionResistancePriority(.defaultLow, for: .horizontal)
        field.addTarget(context.coordinator, action: #selector(Coordinator.textChanged(_:)), for: .editingChanged)
        field.addTarget(context.coordinator, action: #selector(Coordinator.editingBegan), for: .editingDidBegin)
        field.addTarget(context.coordinator, action: #selector(Coordinator.editingEnded), for: .editingDidEnd)
        field.accessibilityLabel = "Campo de digitação para o computador"
        field.isEnabled = isEnabled
        applyTraits(field)
        return field
    }

    func updateUIView(_ field: TypingTextField, context: Context) {
        context.coordinator.parent = self
        field.onEmptyBackspace = onEmptyBackspace
        if field.isEnabled != isEnabled {
            field.isEnabled = isEnabled
            if !isEnabled { context.coordinator.reset(field) }
        }
        if applyTraits(field), field.isFirstResponder { field.reloadInputViews() }
        if !isFocused, field.isFirstResponder {
            DispatchQueue.main.async { field.resignFirstResponder() }
        }
    }

    /// Retorna true se algo mudou.
    @discardableResult
    private func applyTraits(_ field: UITextField) -> Bool {
        let correction: UITextAutocorrectionType = autocorrect ? .yes : .no
        let spelling: UITextSpellCheckingType = autocorrect ? .yes : .no
        let capitalization: UITextAutocapitalizationType = autocapitalize ? .sentences : .none
        let quotes: UITextSmartQuotesType = smartPunctuation ? .yes : .no
        let dashes: UITextSmartDashesType = smartPunctuation ? .yes : .no
        guard field.autocorrectionType != correction || field.autocapitalizationType != capitalization
                || field.smartQuotesType != quotes else { return false }
        field.autocorrectionType = correction
        field.spellCheckingType = spelling
        field.autocapitalizationType = capitalization
        field.smartQuotesType = quotes
        field.smartDashesType = dashes
        field.smartInsertDeleteType = .no
        return true
    }

    final class Coordinator: NSObject, UITextFieldDelegate {
        var parent: TypingField
        /// Texto que o PC já recebeu (o PC tem exatamente estes caracteres antes do cursor).
        private var synced = ""

        init(parent: TypingField) { self.parent = parent }

        func reset(_ field: UITextField) {
            field.text = ""
            synced = ""
            if field.isFirstResponder { field.resignFirstResponder() }
        }

        @objc func textChanged(_ field: UITextField) {
            // Durante composição (teclados com texto "marcado"), espera o texto final.
            guard field.markedTextRange == nil else { return }
            let current = field.text ?? ""
            let previous = synced
            let delta = TypingDiff.delta(from: previous, to: current)
            guard !delta.isEmpty else { return }
            synced = current
            if !parent.onDelta(delta), delta.backspaces == 0 {
                // A letra foi usada como atalho (ex.: Ctrl + C): não fica no campo.
                field.text = previous
                synced = previous
            }
            trimIfLong(field)
        }

        func textFieldShouldReturn(_ field: UITextField) -> Bool {
            parent.onReturn()
            field.text = ""
            synced = ""
            return false // mantém o teclado aberto
        }

        /// Mantém o cursor sempre no fim: assim o campo e o PC continuam alinhados.
        func textFieldDidChangeSelection(_ field: UITextField) {
            let end = field.endOfDocument
            guard let selection = field.selectedTextRange, selection.start != end || selection.end != end else { return }
            field.selectedTextRange = field.textRange(from: end, to: end)
        }

        @objc func editingBegan() { if !parent.isFocused { parent.isFocused = true } }
        @objc func editingEnded() { if parent.isFocused { parent.isFocused = false } }

        /// O campo mostra só o trecho recente; apagar daqui não afeta o PC.
        private func trimIfLong(_ field: UITextField) {
            guard synced.count > 400 else { return }
            let kept = String(synced.suffix(120))
            field.text = kept
            synced = kept
        }
    }
}
