import XCTest
@testable import ComandoPC

/// Barra de digitação: o PC deve receber só a diferença, sem duplicar nem perder caracteres.
final class TypingDiffTests: XCTestCase {
    private func delta(_ old: String, _ new: String) -> TypingDelta { TypingDiff.delta(from: old, to: new) }

    func testTypingAppendsOnlyNewCharacters() {
        XCTAssertEqual(delta("", "O"), TypingDelta(backspaces: 0, text: "O"))
        XCTAssertEqual(delta("Ol", "Olá"), TypingDelta(backspaces: 0, text: "á"))
        XCTAssertEqual(delta("Olá", "Olá, mundo!"), TypingDelta(backspaces: 0, text: ", mundo!"))
    }

    func testBackspaceRemovesWholeCharactersIncludingAccentsAndEmoji() {
        XCTAssertEqual(delta("ação", "açã"), TypingDelta(backspaces: 1, text: ""))
        XCTAssertEqual(delta("oi 👍🏽", "oi "), TypingDelta(backspaces: 1, text: ""))
        XCTAssertEqual(delta("abc", ""), TypingDelta(backspaces: 3, text: ""))
    }

    func testAutocorrectionReplacesOnlyTheChangedTail() {
        // "voce " → "você " (correção do iOS): mantém "voc", apaga "e " e digita "ê ".
        XCTAssertEqual(delta("voce ", "você "), TypingDelta(backspaces: 2, text: "ê "))
    }

    func testPasteAndUnchangedText() {
        XCTAssertEqual(delta("a", "a colado"), TypingDelta(backspaces: 0, text: " colado"))
        XCTAssertTrue(delta("igual", "igual").isEmpty)
    }

    func testApplyingDeltasReproducesTheField() {
        // Simula o PC: aplica cada delta e confere que o texto final é idêntico ao campo.
        let edits = ["O", "Ol", "Olá", "Olá ", "Olá m", "Olá", "Olá, Coração", "Olá, Coraçãoo", "Olá, Coração!", ""]
        var field = ""
        var computer = ""
        for edit in edits {
            let d = TypingDiff.delta(from: field, to: edit)
            computer = String(computer.dropLast(d.backspaces)) + d.text
            field = edit
            XCTAssertEqual(computer, field)
        }
    }
}

final class CommandPayloadTests: XCTestCase {
    private func payload(_ data: Data) throws -> [String: Any] {
        let json = try XCTUnwrap(JSONSerialization.jsonObject(with: data) as? [String: Any])
        return try XCTUnwrap(json["p"] as? [String: Any])
    }

    func testKeyCharAndPowerUseDesktopNames() throws {
        let char = try payload(ProtocolCodec.encode(id: 1, type: MessageType.keyChar, payload: KeyCharPayload(text: ">", mods: nil)))
        XCTAssertEqual(char["text"] as? String, ">")
        XCTAssertNil(char["mods"])
        let power = try payload(ProtocolCodec.encode(id: 2, type: MessageType.systemPower, payload: PowerPayload(action: PowerAction.lock.rawValue)))
        XCTAssertEqual(power["action"] as? String, "lock")
        XCTAssertEqual(MessageType.keyChar, "key.char")
        XCTAssertEqual(MessageType.systemPower, "system.power")
    }

    func testPowerActionsMatchDesktop() {
        XCTAssertEqual(Set(PowerAction.allCases.map(\.rawValue)), ["shutdown", "restart", "logoff", "sleep", "lock"])
    }

    func testHelloWithDesktopInfoIsDecoded() throws {
        let nonce = Data(repeating: 1, count: 32).base64EncodedString()
        let json = #"{"v":1,"id":0,"t":"hello","p":{"serverId":"s","name":"PC","version":1,"nonce":"\#(nonce)","appVersion":"0.2.0","os":"Windows 10.0.26100"}}"#
        let hello = try ProtocolCodec.decode(Data(json.utf8)).payload(HelloPayload.self)
        XCTAssertEqual(hello.appVersion, "0.2.0")
        XCTAssertEqual(hello.os, "Windows 10.0.26100")
    }

    func testCommandErrorsHaveFriendlyMessages() {
        XCTAssertTrue(RemoteSession.describeCommandError(ErrorCode.powerDisabled).contains("desativados"))
        XCTAssertTrue(RemoteSession.describeCommandError(ErrorCode.unknownType).contains("versão anterior"))
        XCTAssertTrue(RemoteSession.describeCommandError("algo_novo").contains("algo_novo"))
    }
}

final class KeyComboTests: XCTestCase {
    func testLabelsAndModifierNames() {
        XCTAssertEqual(KeyCombo.key("t", .ctrl, .shift).label, "Ctrl + Shift + T")
        XCTAssertEqual(KeyCombo.key("escape", .ctrl, .shift).mods, ["ctrl", "shift"])
        XCTAssertEqual(KeyCombo.char(">").label, ">")
        XCTAssertEqual(Set(Modifier.allCases.map(\.rawValue)), ["ctrl", "shift", "alt", "win", "altgr"])
    }

    func testShortcutCatalogHasUniqueIds() {
        let ids = NamedShortcut.catalog.map(\.id)
        XCTAssertEqual(ids.count, Set(ids).count)
    }

    func testMediaProfilesOnlyOfferSpeedWhenThePlayerHasIt() {
        XCTAssertEqual(MediaProfile.browser.faster, .char(">"))
        XCTAssertEqual(MediaProfile.vlc.slower, .char("["))
        XCTAssertNil(MediaProfile.generic.faster)
        XCTAssertNil(MediaProfile.generic.slower)
    }
}

@MainActor
final class AppSettingsTests: XCTestCase {
    private var suiteName = ""
    private var defaults: UserDefaults!

    override func setUp() async throws {
        suiteName = "ComandoPCTests.\(UUID().uuidString)"
        defaults = UserDefaults(suiteName: suiteName)
    }

    override func tearDown() async throws {
        defaults.removePersistentDomain(forName: suiteName)
    }

    func testDefaultsKeepTheCurrentBehavior() {
        let settings = AppSettings(defaults: defaults)
        XCTAssertEqual(settings.pointerSensitivity, 1.6)
        XCTAssertEqual(settings.pointerAcceleration, 0.08)
        XCTAssertEqual(settings.theme, .dark)
        XCTAssertTrue(settings.autoReconnect)
        XCTAssertFalse(settings.typingAutocorrect)
        XCTAssertEqual(settings.visiblePanels, PanelKind.allCases)
    }

    func testChangesPersistAndInvalidValuesAreClamped() {
        let settings = AppSettings(defaults: defaults)
        settings.theme = .light
        settings.scrollSpeed = 2
        settings.hiddenPanels = [.power]
        settings.panelOrder = [.media] + PanelKind.allCases.filter { $0 != .media }
        settings.hiddenShortcuts = ["print"]
        defaults.set(99.0, forKey: "pointerSensitivity")

        let reloaded = AppSettings(defaults: defaults)
        XCTAssertEqual(reloaded.theme, .light)
        XCTAssertEqual(reloaded.scrollSpeed, 2)
        XCTAssertEqual(reloaded.visiblePanels.first, .media)
        XCTAssertFalse(reloaded.visiblePanels.contains(.power))
        XCTAssertEqual(reloaded.hiddenShortcuts, ["print"])
        XCTAssertEqual(reloaded.pointerSensitivity, AppSettings.sensitivityRange.upperBound)
    }
}
