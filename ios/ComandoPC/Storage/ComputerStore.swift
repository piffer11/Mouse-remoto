import Foundation
import Security

/// Computador pareado. Dados não sensíveis ficam em UserDefaults; o segredo fica no Keychain.
struct SavedComputer: Codable, Identifiable, Hashable {
    let serverId: String
    var name: String
    var host: String?
    var port: UInt16
    var lastConnected: Date?

    var id: String { serverId }
}

/// Credencial deste iPhone para um computador (guardada só no Keychain).
struct DeviceCredentials: Codable {
    let deviceId: String
    let deviceSecret: Data
    let fingerprint: Data
}

@MainActor
final class ComputerStore: ObservableObject {
    @Published private(set) var computers: [SavedComputer] = []

    private let defaults: UserDefaults
    private let defaultsKey = "computers.v1"
    private let keychainService = "ComandoPC.credentials"

    init(defaults: UserDefaults = .standard) {
        self.defaults = defaults
        if let data = defaults.data(forKey: defaultsKey),
           let saved = try? JSONDecoder().decode([SavedComputer].self, from: data) {
            computers = saved
        }
    }

    var lastUsed: SavedComputer? {
        computers.filter { $0.lastConnected != nil }.max { $0.lastConnected! < $1.lastConnected! }
    }

    func credentials(for serverId: String) -> DeviceCredentials? {
        guard let data = Keychain.read(service: keychainService, account: serverId) else { return nil }
        return try? JSONDecoder().decode(DeviceCredentials.self, from: data)
    }

    func save(_ computer: SavedComputer, credentials: DeviceCredentials) throws {
        try Keychain.write(try JSONEncoder().encode(credentials), service: keychainService, account: computer.serverId)
        computers.removeAll { $0.serverId == computer.serverId }
        computers.append(computer)
        persist()
    }

    @discardableResult
    func recordConnection(serverId: String, name: String, endpoint: (host: String, port: UInt16)?) -> SavedComputer? {
        guard let index = computers.firstIndex(where: { $0.serverId == serverId }) else { return nil }
        computers[index].name = name
        computers[index].lastConnected = Date()
        if let endpoint {
            computers[index].host = endpoint.host
            computers[index].port = endpoint.port
        }
        persist()
        return computers[index]
    }

    func remove(_ computer: SavedComputer) {
        Keychain.delete(service: keychainService, account: computer.serverId)
        computers.removeAll { $0.serverId == computer.serverId }
        persist()
    }

    private func persist() {
        if let data = try? JSONEncoder().encode(computers) { defaults.set(data, forKey: defaultsKey) }
    }
}

enum Keychain {
    struct Failure: LocalizedError {
        let status: OSStatus
        var errorDescription: String? { "Não foi possível guardar a credencial no Keychain (erro \(status))." }
    }

    static func write(_ data: Data, service: String, account: String) throws {
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: account,
        ]
        SecItemDelete(query as CFDictionary)
        var attributes = query
        attributes[kSecValueData as String] = data
        attributes[kSecAttrAccessible as String] = kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly
        let status = SecItemAdd(attributes as CFDictionary, nil)
        guard status == errSecSuccess else { throw Failure(status: status) }
    }

    static func read(service: String, account: String) -> Data? {
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: account,
            kSecReturnData as String: true,
            kSecMatchLimit as String: kSecMatchLimitOne,
        ]
        var item: CFTypeRef?
        guard SecItemCopyMatching(query as CFDictionary, &item) == errSecSuccess else { return nil }
        return item as? Data
    }

    static func delete(service: String, account: String) {
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: account,
        ]
        SecItemDelete(query as CFDictionary)
    }
}
