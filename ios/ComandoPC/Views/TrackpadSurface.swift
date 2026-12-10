import SwiftUI
import UIKit

/// Superfície de trackpad com toques crus (sem atraso de reconhecedores):
/// 1 dedo move; 2 dedos rolam; toque curto com 1 dedo = clique esquerdo, com 2 dedos = clique direito.
final class TrackpadSurfaceView: UIView {
    var onMove: ((CGFloat, CGFloat) -> Void)?
    var onScroll: ((CGFloat) -> Void)?
    var onTap: ((Int) -> Void)?

    private var activeTouches = Set<UITouch>()
    private var maxTouches = 0
    private var startedAt: TimeInterval = 0
    private var travelled: CGFloat = 0

    private static let tapMaxDuration: TimeInterval = 0.25
    private static let tapMaxTravel: CGFloat = 10

    override init(frame: CGRect) {
        super.init(frame: frame)
        isMultipleTouchEnabled = true
        backgroundColor = .clear
        isAccessibilityElement = true
        accessibilityLabel = "Trackpad"
        accessibilityHint = "Arraste um dedo para mover o cursor. Toque para clicar."
    }

    required init?(coder: NSCoder) { fatalError("init(coder:) não suportado") }

    override func touchesBegan(_ touches: Set<UITouch>, with event: UIEvent?) {
        if activeTouches.isEmpty {
            maxTouches = 0
            travelled = 0
            startedAt = event?.timestamp ?? CACurrentMediaTime()
        }
        activeTouches.formUnion(touches)
        maxTouches = max(maxTouches, activeTouches.count)
    }

    override func touchesMoved(_ touches: Set<UITouch>, with event: UIEvent?) {
        let moving = touches.filter { activeTouches.contains($0) }
        guard !moving.isEmpty else { return }
        var dx: CGFloat = 0
        var dy: CGFloat = 0
        for touch in moving {
            let now = touch.location(in: self)
            let before = touch.previousLocation(in: self)
            dx += now.x - before.x
            dy += now.y - before.y
        }
        dx /= CGFloat(moving.count)
        dy /= CGFloat(moving.count)
        travelled += hypot(dx, dy)

        if maxTouches == 1 {
            onMove?(dx, dy)
        } else if activeTouches.count == 2 {
            onScroll?(dy)
        }
    }

    override func touchesEnded(_ touches: Set<UITouch>, with event: UIEvent?) {
        finish(touches, event: event, cancelled: false)
    }

    override func touchesCancelled(_ touches: Set<UITouch>, with event: UIEvent?) {
        finish(touches, event: event, cancelled: true)
    }

    private func finish(_ touches: Set<UITouch>, event: UIEvent?, cancelled: Bool) {
        activeTouches.subtract(touches)
        guard activeTouches.isEmpty else { return }
        let duration = (event?.timestamp ?? CACurrentMediaTime()) - startedAt
        if !cancelled, duration <= Self.tapMaxDuration, travelled <= Self.tapMaxTravel {
            onTap?(maxTouches)
        }
    }
}

struct TrackpadSurface: UIViewRepresentable {
    let onMove: (CGFloat, CGFloat) -> Void
    let onScroll: (CGFloat) -> Void
    let onTap: (Int) -> Void

    func makeUIView(context: Context) -> TrackpadSurfaceView {
        let view = TrackpadSurfaceView()
        updateUIView(view, context: context)
        return view
    }

    func updateUIView(_ view: TrackpadSurfaceView, context: Context) {
        view.onMove = onMove
        view.onScroll = onScroll
        view.onTap = onTap
    }
}

/// Barra de rolagem vertical: arrastar para baixo rola para baixo.
final class ScrollStripView: UIView {
    var onScroll: ((CGFloat) -> Void)?

    override init(frame: CGRect) {
        super.init(frame: frame)
        backgroundColor = .clear
        isAccessibilityElement = true
        accessibilityLabel = "Barra de rolagem"
        accessibilityTraits = .adjustable
    }

    required init?(coder: NSCoder) { fatalError("init(coder:) não suportado") }

    override func touchesMoved(_ touches: Set<UITouch>, with event: UIEvent?) {
        guard let touch = touches.first else { return }
        onScroll?(touch.location(in: self).y - touch.previousLocation(in: self).y)
    }

    override func accessibilityIncrement() { onScroll?(-30) }
    override func accessibilityDecrement() { onScroll?(30) }
}

struct ScrollStrip: UIViewRepresentable {
    let onScroll: (CGFloat) -> Void

    func makeUIView(context: Context) -> ScrollStripView {
        let view = ScrollStripView()
        view.onScroll = onScroll
        return view
    }

    func updateUIView(_ view: ScrollStripView, context: Context) {
        view.onScroll = onScroll
    }
}

/// Recebe o teclado do iOS sem campo de texto visível: cada letra vai direto para o PC.
final class KeyCaptureView: UIView, UIKeyInput {
    var onText: ((String) -> Void)?
    var onBackspace: (() -> Void)?

    var hasText: Bool { true } // mantém a tecla apagar sempre ativa
    func insertText(_ text: String) { onText?(text) }
    func deleteBackward() { onBackspace?() }
    override var canBecomeFirstResponder: Bool { true }

    // UITextInputTraits: sem correção automática, para enviar exatamente o que foi digitado.
    var autocorrectionType: UITextAutocorrectionType = .no
    var autocapitalizationType: UITextAutocapitalizationType = .none
    var spellCheckingType: UITextSpellCheckingType = .no
    var smartQuotesType: UITextSmartQuotesType = .no
    var smartDashesType: UITextSmartDashesType = .no
    var smartInsertDeleteType: UITextSmartInsertDeleteType = .no
    var keyboardType: UIKeyboardType = .default
    var returnKeyType: UIReturnKeyType = .default
}

struct KeyCapture: UIViewRepresentable {
    @Binding var isActive: Bool
    let onText: (String) -> Void
    let onBackspace: () -> Void

    func makeUIView(context: Context) -> KeyCaptureView {
        KeyCaptureView()
    }

    func updateUIView(_ view: KeyCaptureView, context: Context) {
        view.onText = onText
        view.onBackspace = onBackspace
        let shouldBeActive = isActive
        DispatchQueue.main.async {
            if shouldBeActive, !view.isFirstResponder {
                view.becomeFirstResponder()
            } else if !shouldBeActive, view.isFirstResponder {
                view.resignFirstResponder()
            }
        }
    }
}
