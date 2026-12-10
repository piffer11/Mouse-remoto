import SwiftUI
import UIKit

@main
struct ComandoPCApp: App {
    @StateObject private var settings: AppSettings
    @StateObject private var store: ComputerStore
    @StateObject private var discovery: Discovery
    @StateObject private var session: RemoteSession
    @StateObject private var keyboard: KeyboardController

    init() {
        let settings = AppSettings()
        let store = ComputerStore()
        let discovery = Discovery()
        let session = RemoteSession(store: store, discovery: discovery, settings: settings)
        _settings = StateObject(wrappedValue: settings)
        _store = StateObject(wrappedValue: store)
        _discovery = StateObject(wrappedValue: discovery)
        _session = StateObject(wrappedValue: session)
        _keyboard = StateObject(wrappedValue: KeyboardController(session: session, settings: settings))
    }

    var body: some Scene {
        WindowGroup {
            RootView()
                .environmentObject(settings)
                .environmentObject(store)
                .environmentObject(discovery)
                .environmentObject(session)
                .environmentObject(keyboard)
                .tint(Theme.accent)
                .preferredColorScheme(settings.theme.colorScheme)
        }
    }
}

struct RootView: View {
    @EnvironmentObject private var session: RemoteSession
    @EnvironmentObject private var discovery: Discovery
    @EnvironmentObject private var keyboard: KeyboardController
    @Environment(\.scenePhase) private var scenePhase

    var body: some View {
        Group {
            if session.showsControl {
                ControlView()
            } else {
                ComputersView()
            }
        }
        .onChange(of: scenePhase, initial: true) { _, phase in
            switch phase {
            case .active:
                discovery.start()
                session.enterForeground()
            case .background:
                keyboard.releaseAll() // não deixa Ctrl/Shift presos no PC
                session.enterBackground()
                discovery.stop()
            default:
                break
            }
        }
    }
}

enum Theme {
    static let accent = Color(red: 37 / 255, green: 99 / 255, blue: 235 / 255) // #2563EB
    static let online = Color(red: 34 / 255, green: 197 / 255, blue: 94 / 255)
    static let warning = Color(red: 245 / 255, green: 158 / 255, blue: 11 / 255)
    /// Superfícies (trackpad, botões): neutras, funcionam no tema claro e no escuro.
    static let surface = Color.primary.opacity(0.07)
    static let surfaceStrong = Color.primary.opacity(0.11)
    static let hint = Color.primary.opacity(0.38)
}

enum Haptics {
    static var enabled = true
    private static let generator = UIImpactFeedbackGenerator(style: .light)
    private static let warningGenerator = UINotificationFeedbackGenerator()

    static func tap() { if enabled { generator.impactOccurred() } }
    static func warning() { if enabled { warningGenerator.notificationOccurred(.warning) } }
}
