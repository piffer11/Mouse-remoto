import CryptoKit
import Foundation
import Security

/// Provas HMAC-SHA256, idênticas às do PC (desktop/src/ComandoPC.Protocol/Proofs.cs):
/// HMAC(chave, rótulo ‖ 0x00 ‖ fingerprint ‖ serverNonce ‖ clientNonce).
enum Proofs {
    static func pairing(key: Data, fingerprint: Data, serverNonce: Data, clientNonce: Data) -> Data {
        compute(key: key, label: "comandopc-pair-v1", parts: [fingerprint, serverNonce, clientNonce])
    }

    static func auth(secret: Data, fingerprint: Data, serverNonce: Data) -> Data {
        compute(key: secret, label: "comandopc-auth-v1", parts: [fingerprint, serverNonce])
    }

    /// SHA-256 do certificado (DER): é o que fica fixado após o pareamento.
    static func fingerprint(der: Data) -> Data {
        Data(SHA256.hash(data: der))
    }

    static func format(_ fingerprint: Data) -> String {
        fingerprint.map { String(format: "%02X", $0) }.joined(separator: ":")
    }

    static func randomBytes(_ count: Int) throws -> Data {
        var data = Data(count: count)
        let status = data.withUnsafeMutableBytes { SecRandomCopyBytes(kSecRandomDefault, count, $0.baseAddress!) }
        guard status == errSecSuccess else { throw RemoteError.protocolViolation("gerador aleatório indisponível") }
        return data
    }

    private static func compute(key: Data, label: String, parts: [Data]) -> Data {
        var message = Data(label.utf8)
        message.append(0)
        parts.forEach { message.append($0) }
        let code = HMAC<SHA256>.authenticationCode(for: message, using: SymmetricKey(data: key))
        return Data(code)
    }
}

extension Data {
    var hexString: String { map { String(format: "%02x", $0) }.joined() }
}
