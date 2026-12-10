import XCTest
@testable import ComandoPC

/// Compatibilidade com o PC: os vetores abaixo são os mesmos de
/// desktop/tests/ComandoPC.Tests/ProtocolTests.cs (Proofs_match_cross_platform_test_vectors).
final class ProofsTests: XCTestCase {
    private func sequence(from start: Int) -> Data {
        Data((start..<start + 32).map { UInt8($0) })
    }

    func testPairingProofMatchesDesktopVector() {
        let proof = Proofs.pairing(key: Data("123456".utf8), fingerprint: sequence(from: 0),
                                   serverNonce: sequence(from: 32), clientNonce: sequence(from: 64))
        XCTAssertEqual(proof.hexString, "dbbefd46fc26232c5e402b4dbaf4bc0eceaa3c93dc1d2254708a2677bd65c96c")
    }

    func testAuthProofMatchesDesktopVector() {
        let mac = Proofs.auth(secret: sequence(from: 160), fingerprint: sequence(from: 0), serverNonce: sequence(from: 32))
        XCTAssertEqual(mac.hexString, "e6a85aa00ca778b33300bc474bd9e8d6345bf8ed4e4c26f3af82c89246c48949")
    }

    func testFingerprintIsSha256AndFormatsLikeDesktop() {
        XCTAssertEqual(Proofs.fingerprint(der: Data("abc".utf8)).hexString,
                       "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad")
        XCTAssertEqual(Proofs.format(Data([0xAB, 0x01, 0xFF])), "AB:01:FF")
    }

    func testRandomBytesHaveRequestedLength() throws {
        let a = try Proofs.randomBytes(32)
        let b = try Proofs.randomBytes(32)
        XCTAssertEqual(a.count, 32)
        XCTAssertNotEqual(a, b)
    }
}

final class ProtocolCodecTests: XCTestCase {
    private func object(_ data: Data) throws -> [String: Any] {
        try XCTUnwrap(JSONSerialization.jsonObject(with: data) as? [String: Any])
    }

    func testSignalWithoutPayloadOmitsP() throws {
        let json = try object(ProtocolCodec.encode(id: 7, type: MessageType.ping, payload: EmptyPayload?.none))
        XCTAssertEqual(json["v"] as? Int, 1)
        XCTAssertEqual(json["id"] as? Int, 7)
        XCTAssertEqual(json["t"] as? String, "ping")
        XCTAssertNil(json["p"])
    }

    func testCommandPayloadUsesDesktopFieldNames() throws {
        let move = try object(ProtocolCodec.encode(id: 1, type: MessageType.mouseMove, payload: MouseMovePayload(dx: 1.5, dy: -2)))
        let p = try XCTUnwrap(move["p"] as? [String: Any])
        XCTAssertEqual(p["dx"] as? Double, 1.5)
        XCTAssertEqual(p["dy"] as? Double, -2)

        let press = try object(ProtocolCodec.encode(id: 2, type: MessageType.keyPress, payload: KeyPressPayload(key: "a", mods: nil)))
        let pressPayload = try XCTUnwrap(press["p"] as? [String: Any])
        XCTAssertEqual(pressPayload["key"] as? String, "a")
        XCTAssertNil(pressPayload["mods"])

        let pair = try object(ProtocolCodec.encode(id: 3, type: MessageType.pairRequest,
            payload: PairRequestPayload(method: "code", deviceName: "iPhone", clientNonce: "n", proof: "x")))
        let pairPayload = try XCTUnwrap(pair["p"] as? [String: Any])
        XCTAssertEqual(Set(pairPayload.keys), ["method", "deviceName", "clientNonce", "proof"])
    }

    func testDecodesHelloSentByDesktop() throws {
        let nonce = Data(repeating: 1, count: 32).base64EncodedString()
        let json = #"{"v":1,"id":0,"t":"hello","p":{"serverId":"7f1d9c1e-1a2b-4c3d-8e9f-001122334455","name":"PC da sala","version":1,"nonce":"\#(nonce)"}}"#
        let message = try ProtocolCodec.decode(Data(json.utf8))
        XCTAssertEqual(message.type, MessageType.hello)
        let hello = try message.payload(HelloPayload.self)
        XCTAssertEqual(hello.name, "PC da sala")
        XCTAssertEqual(Data(base64Encoded: hello.nonce)?.count, 32)
    }

    func testDecodesAuthFailAndPong() throws {
        let fail = try ProtocolCodec.decode(Data(#"{"v":1,"id":3,"t":"auth.fail","p":{"reason":"invalid_code","retryAfterSeconds":0}}"#.utf8))
        XCTAssertEqual(try fail.payload(AuthFailPayload.self).reason, ErrorCode.invalidCode)
        let pong = try ProtocolCodec.decode(Data(#"{"v":1,"id":42,"t":"pong"}"#.utf8))
        XCTAssertEqual(pong.id, 42)
    }

    func testRejectsOtherProtocolVersions() {
        XCTAssertThrowsError(try ProtocolCodec.decode(Data(#"{"v":2,"id":1,"t":"hello"}"#.utf8)))
        XCTAssertThrowsError(try ProtocolCodec.decode(Data("not json".utf8)))
    }

    func testFrameHasBigEndianLengthPrefix() {
        let frame = ProtocolCodec.frame(Data(repeating: 0x41, count: 300))
        XCTAssertEqual(Array(frame.prefix(4)), [0, 0, 1, 44])
        XCTAssertEqual(ProtocolCodec.frameLength(frame.prefix(4)), 300)
        XCTAssertEqual(frame.count, 304)
    }

    func testTextChunkerRespectsDesktopLimitsAndAccents() {
        XCTAssertEqual(TextChunker.chunks("Olá, ação!\r\nfim"), ["Olá, ação!\nfim"])
        XCTAssertEqual(TextChunker.chunks("a\u{0007}b\tc"), ["ab\tc"])
        let long = String(repeating: "ç", count: 1200)
        let chunks = TextChunker.chunks(long)
        XCTAssertEqual(chunks.joined(), long)
        XCTAssertTrue(chunks.allSatisfy { $0.utf16.count <= ProtocolConstants.maxTextUTF16 })
    }
}

final class MessageInboxTests: XCTestCase {
    private func message(_ id: Int64) -> IncomingMessage {
        IncomingMessage(id: id, type: "pong", json: Data())
    }

    func testDeliversBufferedAndWaitingMessagesInOrder() async throws {
        let inbox = MessageInbox()
        inbox.push(message(1))
        let first = try await inbox.next(timeout: 1)
        XCTAssertEqual(first.id, 1)

        async let second = inbox.next(timeout: 2)
        try await Task.sleep(nanoseconds: 50_000_000)
        inbox.push(message(2))
        let received = try await second
        XCTAssertEqual(received.id, 2)
    }

    func testTimesOutAndReportsClose() async {
        let inbox = MessageInbox()
        do {
            _ = try await inbox.next(timeout: 0.1)
            XCTFail("deveria expirar")
        } catch {
            XCTAssertEqual(error as? RemoteError, .timeout)
        }
        inbox.close(RemoteError.closedByComputer)
        do {
            _ = try await inbox.next(timeout: 1)
            XCTFail("deveria falhar")
        } catch {
            XCTAssertEqual(error as? RemoteError, .closedByComputer)
        }
    }
}
