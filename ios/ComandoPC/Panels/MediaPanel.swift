import SwiftUI

/// Perfil de atalhos do player em primeiro plano no PC.
/// Play/pausa, faixas e volume usam as teclas globais de mídia do Windows e funcionam em qualquer perfil;
/// avançar/voltar, velocidade, tela cheia e fechar dependem dos atalhos de cada player.
enum MediaProfile: String, CaseIterable, Identifiable {
    case browser, vlc, generic

    var id: String { rawValue }

    var title: String {
        switch self {
        case .browser: return "YouTube / navegador"
        case .vlc: return "VLC"
        case .generic: return "Outro player"
        }
    }

    var shortTitle: String {
        switch self {
        case .browser: return "YouTube"
        case .vlc: return "VLC"
        case .generic: return "Outro"
        }
    }

    var seekBack: KeyCombo {
        switch self {
        case .browser, .generic: return .key("left")
        case .vlc: return .key("left", .alt) // salto curto (10 s)
        }
    }

    var seekForward: KeyCombo {
        switch self {
        case .browser, .generic: return .key("right")
        case .vlc: return .key("right", .alt)
        }
    }

    /// nil quando o player não tem atalho de velocidade conhecido (o botão não é exibido).
    var slower: KeyCombo? {
        switch self {
        case .browser: return .char("<") // Shift + , no YouTube
        case .vlc: return .char("[")
        case .generic: return nil
        }
    }

    var faster: KeyCombo? {
        switch self {
        case .browser: return .char(">")
        case .vlc: return .char("]")
        case .generic: return nil
        }
    }

    var normalSpeed: KeyCombo? {
        switch self {
        case .vlc: return .char("=")
        case .browser, .generic: return nil
        }
    }

    var fullscreen: KeyCombo {
        switch self {
        case .browser, .vlc: return .key("f")
        case .generic: return .key("f11")
        }
    }

    var close: KeyCombo {
        switch self {
        case .browser: return .key("w", .ctrl) // fecha a aba do vídeo
        case .vlc: return .key("q", .ctrl)
        case .generic: return .key("f4", .alt)
        }
    }

    var closeTitle: String {
        switch self {
        case .browser: return "Fechar aba"
        case .vlc, .generic: return "Fechar player"
        }
    }

    var hint: String {
        switch self {
        case .browser:
            return "Clique uma vez no vídeo para o player receber as teclas. Velocidade: atalhos do YouTube (Shift + < e >)."
        case .vlc:
            return "A janela do VLC precisa estar em primeiro plano. Velocidade: [ e ], normal: =."
        case .generic:
            return "Play/pausa, faixas e volume funcionam em qualquer player. Velocidade não tem atalho padrão no Windows."
        }
    }
}

struct MediaPanel: View {
    @EnvironmentObject private var keyboard: KeyboardController
    @EnvironmentObject private var settings: AppSettings

    var body: some View {
        let profile = settings.mediaProfile
        VStack(alignment: .leading, spacing: 14) {
            Picker("Player", selection: $settings.mediaProfile) {
                ForEach(MediaProfile.allCases) { Text($0.shortTitle).tag($0) }
            }
            .pickerStyle(.segmented)

            PanelSection(title: "Reprodução (teclas de mídia do Windows)") {
                KeyGrid(columns: 4) {
                    KeyButton(title: "Anterior", systemImage: "backward.end.fill") { keyboard.press("mediaprevious") }
                    KeyButton(title: "Play/Pausa", systemImage: "playpause.fill") { keyboard.press("mediaplaypause") }
                    KeyButton(title: "Parar", systemImage: "stop.fill") { keyboard.press("mediastop") }
                    KeyButton(title: "Próxima", systemImage: "forward.end.fill") { keyboard.press("medianext") }
                    RepeatingKeyButton(title: "Volume −", systemImage: "speaker.wave.1.fill") { keyboard.press("volumedown") }
                    KeyButton(title: "Mudo", systemImage: "speaker.slash.fill") { keyboard.press("volumemute") }
                    RepeatingKeyButton(title: "Volume +", systemImage: "speaker.wave.3.fill") { keyboard.press("volumeup") }
                    KeyButton(title: "Tela cheia", systemImage: "arrow.up.left.and.arrow.down.right") { keyboard.send(profile.fullscreen) }
                }
            }

            PanelSection(title: "Player: \(profile.title)") {
                KeyGrid(columns: 4) {
                    RepeatingKeyButton(title: "Voltar", systemImage: "gobackward") { keyboard.send(profile.seekBack) }
                    RepeatingKeyButton(title: "Avançar", systemImage: "goforward") { keyboard.send(profile.seekForward) }
                    if let slower = profile.slower {
                        KeyButton(title: "Mais lento", systemImage: "tortoise.fill") { keyboard.send(slower) }
                    }
                    if let faster = profile.faster {
                        KeyButton(title: "Mais rápido", systemImage: "hare.fill") { keyboard.send(faster) }
                    }
                    if let normal = profile.normalSpeed {
                        KeyButton(title: "Velocidade 1×", systemImage: "speedometer") { keyboard.send(normal) }
                    }
                    KeyButton(title: profile.closeTitle, systemImage: "xmark.circle", isDestructive: true) { keyboard.send(profile.close) }
                }
            }

            if settings.showHints {
                Text(profile.hint).font(.caption).foregroundStyle(.secondary)
            }
        }
    }
}
