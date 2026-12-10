import Foundation
import SwiftUI

enum ThemeChoice: String, CaseIterable, Identifiable {
    case system, light, dark

    var id: String { rawValue }
    var title: String {
        switch self {
        case .system: return "Automático (sistema)"
        case .light: return "Claro"
        case .dark: return "Escuro"
        }
    }
    var colorScheme: ColorScheme? {
        switch self {
        case .system: return nil
        case .light: return .light
        case .dark: return .dark
        }
    }
}

/// Preferências do app, salvas em UserDefaults (nenhuma é sensível).
@MainActor
final class AppSettings: ObservableObject {
    enum Defaults {
        static let pointerSensitivity = 1.6
        static let pointerAcceleration = 0.08
        static let scrollSpeed = 1.0
    }

    private let defaults: UserDefaults

    // Conexão
    @Published var autoConnectOnLaunch: Bool { didSet { defaults.set(autoConnectOnLaunch, forKey: "autoConnectOnLaunch") } }
    @Published var autoReconnect: Bool { didSet { defaults.set(autoReconnect, forKey: "autoReconnect") } }

    // Trackpad
    @Published var pointerSensitivity: Double { didSet { defaults.set(pointerSensitivity, forKey: "pointerSensitivity") } }
    @Published var pointerAcceleration: Double { didSet { defaults.set(pointerAcceleration, forKey: "pointerAcceleration") } }
    @Published var scrollSpeed: Double { didSet { defaults.set(scrollSpeed, forKey: "scrollSpeed") } }
    @Published var naturalScrolling: Bool { didSet { defaults.set(naturalScrolling, forKey: "naturalScrolling") } }
    @Published var invertScrollStrip: Bool { didSet { defaults.set(invertScrollStrip, forKey: "invertScrollStrip") } }
    @Published var tapToClick: Bool { didSet { defaults.set(tapToClick, forKey: "tapToClick") } }
    @Published var twoFingerTapRightClick: Bool { didSet { defaults.set(twoFingerTapRightClick, forKey: "twoFingerTapRightClick") } }

    // Teclado
    @Published var typingAutocorrect: Bool { didSet { defaults.set(typingAutocorrect, forKey: "typingAutocorrect") } }
    @Published var typingAutocapitalize: Bool { didSet { defaults.set(typingAutocapitalize, forKey: "typingAutocapitalize") } }
    @Published var typingSmartPunctuation: Bool { didSet { defaults.set(typingSmartPunctuation, forKey: "typingSmartPunctuation") } }
    @Published var releaseModifiersAfterKey: Bool { didSet { defaults.set(releaseModifiersAfterKey, forKey: "releaseModifiersAfterKey") } }
    @Published var mediaProfile: MediaProfile { didSet { defaults.set(mediaProfile.rawValue, forKey: "mediaProfile") } }
    @Published var hiddenShortcuts: Set<String> { didSet { defaults.set(Array(hiddenShortcuts), forKey: "hiddenShortcuts") } }

    // Interface
    @Published var theme: ThemeChoice { didSet { defaults.set(theme.rawValue, forKey: "theme") } }
    @Published var haptics: Bool {
        didSet {
            defaults.set(haptics, forKey: "haptics")
            Haptics.enabled = haptics
        }
    }
    @Published var showHints: Bool { didSet { defaults.set(showHints, forKey: "showHints") } }
    @Published var panelOrder: [PanelKind] { didSet { defaults.set(panelOrder.map(\.rawValue), forKey: "panelOrder") } }
    @Published var hiddenPanels: Set<PanelKind> { didSet { defaults.set(hiddenPanels.map(\.rawValue), forKey: "hiddenPanels") } }

    init(defaults: UserDefaults = .standard) {
        self.defaults = defaults
        func bool(_ key: String, _ fallback: Bool) -> Bool { defaults.object(forKey: key) as? Bool ?? fallback }
        func double(_ key: String, _ fallback: Double, _ range: ClosedRange<Double>) -> Double {
            let value = defaults.object(forKey: key) as? Double ?? fallback
            return min(max(value, range.lowerBound), range.upperBound)
        }

        autoConnectOnLaunch = bool("autoConnectOnLaunch", true)
        autoReconnect = bool("autoReconnect", true)

        pointerSensitivity = double("pointerSensitivity", Defaults.pointerSensitivity, AppSettings.sensitivityRange)
        pointerAcceleration = double("pointerAcceleration", Defaults.pointerAcceleration, AppSettings.accelerationRange)
        scrollSpeed = double("scrollSpeed", Defaults.scrollSpeed, AppSettings.scrollRange)
        naturalScrolling = bool("naturalScrolling", true)
        invertScrollStrip = bool("invertScrollStrip", false)
        tapToClick = bool("tapToClick", true)
        twoFingerTapRightClick = bool("twoFingerTapRightClick", true)

        typingAutocorrect = bool("typingAutocorrect", false)
        typingAutocapitalize = bool("typingAutocapitalize", false)
        typingSmartPunctuation = bool("typingSmartPunctuation", false)
        releaseModifiersAfterKey = bool("releaseModifiersAfterKey", true)
        mediaProfile = MediaProfile(rawValue: defaults.string(forKey: "mediaProfile") ?? "") ?? .browser
        hiddenShortcuts = Set(defaults.stringArray(forKey: "hiddenShortcuts") ?? [])

        theme = ThemeChoice(rawValue: defaults.string(forKey: "theme") ?? "") ?? .dark
        haptics = bool("haptics", true)
        showHints = bool("showHints", true)

        // Ordem salva + painéis novos que ainda não estavam na lista (versões futuras).
        let savedOrder = (defaults.stringArray(forKey: "panelOrder") ?? []).compactMap(PanelKind.init(rawValue:))
        panelOrder = savedOrder + PanelKind.allCases.filter { !savedOrder.contains($0) }
        hiddenPanels = Set((defaults.stringArray(forKey: "hiddenPanels") ?? []).compactMap(PanelKind.init(rawValue:)))

        Haptics.enabled = haptics
    }

    static let sensitivityRange: ClosedRange<Double> = 0.5...4
    static let accelerationRange: ClosedRange<Double> = 0...0.25
    static let scrollRange: ClosedRange<Double> = 0.3...3

    var visiblePanels: [PanelKind] { panelOrder.filter { !hiddenPanels.contains($0) } }

    func resetTrackpad() {
        pointerSensitivity = Defaults.pointerSensitivity
        pointerAcceleration = Defaults.pointerAcceleration
        scrollSpeed = Defaults.scrollSpeed
        naturalScrolling = true
        invertScrollStrip = false
        tapToClick = true
        twoFingerTapRightClick = true
    }
}
