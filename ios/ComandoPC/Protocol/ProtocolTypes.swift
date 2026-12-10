import Foundation

// Contrato do protocolo v1. Espelha desktop/src/ComandoPC.Protocol (docs/03-protocolo.md).

enum ProtocolConstants {
    static let version = 1
    static let defaultPort: UInt16 = 47800
    static let maxFrameBytes = 256 * 1024
    static let serviceType = "_comandopc._tcp"
    static let nonceBytes = 32
    static let deviceSecretBytes = 32
    static let tlsServerName = "comandopc"
    static let maxTextUTF16 = 512
}

enum MessageType {
    static let hello = "hello"
    static let auth = "auth"
    static let authOk = "auth.ok"
    static let authFail = "auth.fail"
    static let pairBegin = "pair.begin"
    static let pairReady = "pair.ready"
    static let pairRequest = "pair.request"
    static let pairOk = "pair.ok"
    static let ping = "ping"
    static let pong = "pong"
    static let bye = "bye"
    static let error = "error"
    static let mouseMove = "mouse.move"
    static let mouseButton = "mouse.button"
    static let mouseScroll = "mouse.scroll"
    static let keyText = "key.text"
    static let keyPress = "key.press"
    static let keyDown = "key.down"
    static let keyUp = "key.up"
    static let keyChar = "key.char"
    static let systemPower = "system.power"
}

enum ErrorCode {
    static let unknownDevice = "unknown_device"
    static let invalidCredentials = "invalid_credentials"
    static let noActiveCode = "no_active_code"
    static let invalidCode = "invalid_code"
    static let codeExpired = "code_expired"
    static let tooManyAttempts = "too_many_attempts"
    static let rateLimited = "rate_limited"
    static let denied = "denied"
    static let handshakeTimeout = "handshake_timeout"
    static let unmappedChar = "unmapped_char"
    static let powerDisabled = "power_disabled"
    static let unknownType = "unknown_type"
    static let invalidPayload = "invalid_payload"
    static let executionFailed = "execution_failed"
}

enum PowerAction: String, CaseIterable, Identifiable {
    case lock, sleep, logoff, restart, shutdown
    var id: String { rawValue }
}

// MARK: - Cargas úteis (nomes em camelCase, iguais ao JSON do PC)

struct HelloPayload: Decodable {
    let serverId: String
    let name: String
    let version: Int
    let nonce: String
    let appVersion: String? // PC v0.2+
    let os: String?
}
struct AuthPayload: Encodable { let deviceId: String; let mac: String }
struct AuthOkPayload: Decodable { let session: String; let serverName: String }
struct AuthFailPayload: Decodable { let reason: String; let retryAfterSeconds: Int }
struct PairReadyPayload: Decodable { let expiresInSeconds: Int }
struct PairRequestPayload: Encodable { let method: String; let deviceName: String; let clientNonce: String; let proof: String }
struct PairOkPayload: Decodable { let deviceId: String; let deviceSecret: String; let fingerprint: String }
struct ErrorPayload: Decodable { let code: String; let refId: Int64 }
struct MouseMovePayload: Encodable { let dx: Double; let dy: Double }
struct MouseButtonPayload: Encodable { let button: String; let action: String }
struct MouseScrollPayload: Encodable { let dx: Double; let dy: Double }
struct KeyTextPayload: Encodable { let text: String }
struct KeyPressPayload: Encodable { let key: String; let mods: [String]? }
struct KeyStatePayload: Encodable { let key: String }
/// Caractere enviado como a tecla física do layout do PC (ex.: ">" no YouTube, "]" no VLC).
struct KeyCharPayload: Encodable { let text: String; let mods: [String]? }
struct PowerPayload: Encodable { let action: String }
struct EmptyPayload: Codable {}

// MARK: - Envelope e quadros

private struct EnvelopeHeader: Decodable { let v: Int; let id: Int64; let t: String }
private struct PayloadBox<P: Decodable>: Decodable { let p: P }
private struct OutgoingEnvelope<P: Encodable>: Encodable { let v: Int; let id: Int64; let t: String; let p: P? }

struct IncomingMessage {
    let id: Int64
    let type: String
    let json: Data

    func payload<P: Decodable>(_: P.Type) throws -> P {
        do {
            return try JSONDecoder().decode(PayloadBox<P>.self, from: json).p
        } catch {
            throw RemoteError.protocolViolation("carga inválida em \(type)")
        }
    }
}

enum ProtocolCodec {
    static func encode<P: Encodable>(id: Int64, type: String, payload: P?) throws -> Data {
        try JSONEncoder().encode(OutgoingEnvelope(v: ProtocolConstants.version, id: id, t: type, p: payload))
    }

    static func decode(_ json: Data) throws -> IncomingMessage {
        let header: EnvelopeHeader
        do {
            header = try JSONDecoder().decode(EnvelopeHeader.self, from: json)
        } catch {
            throw RemoteError.protocolViolation("envelope inválido")
        }
        guard header.v == ProtocolConstants.version else {
            throw RemoteError.protocolViolation("versão \(header.v) do protocolo não suportada")
        }
        return IncomingMessage(id: header.id, type: header.t, json: json)
    }

    /// Quadro: 4 bytes de tamanho (big-endian) + JSON UTF-8.
    static func frame(_ json: Data) -> Data {
        var length = UInt32(json.count).bigEndian
        var data = Data(capacity: json.count + 4)
        withUnsafeBytes(of: &length) { data.append(contentsOf: $0) }
        data.append(json)
        return data
    }

    static func frameLength(_ header: Data) -> Int {
        header.reduce(0) { ($0 << 8) | Int($1) }
    }
}

enum TextChunker {
    /// Divide o texto em partes aceitas pelo PC (até 512 unidades UTF-16, sem caracteres de controle além de \n e \t).
    static func chunks(_ text: String, maxUTF16: Int = ProtocolConstants.maxTextUTF16) -> [String] {
        let normalized = text.replacingOccurrences(of: "\r\n", with: "\n").replacingOccurrences(of: "\r", with: "\n")
        let allowed = normalized.filter { character in
            character == "\n" || character == "\t" ||
                !character.unicodeScalars.contains { $0.properties.generalCategory == .control }
        }
        var result: [String] = []
        var current = ""
        for character in allowed {
            if current.utf16.count + String(character).utf16.count > maxUTF16 {
                result.append(current)
                current = ""
            }
            current.append(character)
        }
        if !current.isEmpty { result.append(current) }
        return result
    }
}
