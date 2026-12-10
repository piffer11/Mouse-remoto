import SwiftUI

@main
struct ComandoPCApp: App {
    @StateObject private var store: ComputerStore
    @StateObject private var discovery: Discovery
    @StateObject private var session: RemoteSession

    init() {
        let store = ComputerStore()
        let discovery = Discovery()
        _store = StateObject(wrappedValue: store)
        _discovery = StateObject(wrappedValue: discovery)
        _session = StateObject(wrappedValue: RemoteSession(store: store, discovery: discovery))
    }

    var body: some Scene {
        WindowGroup {
            RootView()
                .environmentObject(store)
                .environmentObject(discovery)
                .environmentObject(session)
                .tint(Theme.accent)
        }
    }
}

struct RootView: View {
    @EnvironmentObject private var session: RemoteSession
    @EnvironmentObject private var discovery: Discovery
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
}
