import Foundation
import Network
import UIKit

/// Sessão com um PC: pareamento, autenticação, heartbeat, reconexão e envio de comandos.
@MainActor
final class RemoteSession: ObservableObject {
    enum Phase: Equatable {
        case idle
        case connecting(String)
        case enterCode(computer: String, expiresAt: Date, error: String?)
        case awaitingApproval(String)
        case connected(String)
        case reconnecting(String)
        case failed(String)
    }

    enum MouseButton: String {
        case left, right, middle
    }

    @Published private(set) var phase: Phase = .idle
    @Published private(set) var latencyMs: Int?
    /// Controla a folha de pareamento na lista de computadores.
    @Published var isPairing = false

    private let store: ComputerStore
    private let discovery: Discovery

    private var connection: FrameConnection?
    private var helloNonce = Data()
    private var hello: HelloPayload?
    private var nextId: Int64 = 0
    private var readTask: Task<Void, Never>?
    private var heartbeatTask: Task<Void, Never>?
    private var reconnectTask: Task<Void, Never>?
    private var pendingPings: [Int64: Date] = [:]
    private var currentComputer: SavedComputer?
    private var wantsConnection = false
    private var resumeOnForeground = false
    private var reconnectAttempt = 0
    /// Incrementado a cada nova tentativa: tarefas antigas descobrem que perderam a vez.
    private var generation = 0

    private static let heartbeatInterval: UInt64 = 2_000_000_000
    private static let silenceLimit: TimeInterval = 6
    private static let reconnectDelays: [Double] = [0.5, 1, 2, 3, 5, 8]

    init(store: ComputerStore, discovery: Discovery) {
        self.store = store
        self.discovery = discovery
    }

    var showsControl: Bool {
        switch phase {
        case .connected, .reconnecting: return true
        default: return false
        }
    }

    var computerName: String? { currentComputer?.name }

    private var deviceName: String {
        let name = UIDevice.current.name.trimmingCharacters(in: .whitespacesAndNewlines)
        return String((name.isEmpty ? "iPhone" : name).prefix(64))
    }

    // MARK: - Conectar a um computador já pareado

    func connect(to computer: SavedComputer) {
        generation += 1
        let gen = generation
        reconnectTask?.cancel()
        currentComputer = computer
        wantsConnection = true
        resumeOnForeground = false
        reconnectAttempt = 0
        isPairing = false
        phase = .connecting(computer.name)
        Task { await self.authenticate(computer, generation: gen, isReconnect: false) }
    }

    func disconnect() {
        generation += 1
        wantsConnection = false
        resumeOnForeground = false
        reconnectTask?.cancel()
        sayGoodbye()
        teardown()
        phase = .idle
    }

    /// Envia "bye" e deixa a própria conexão fechar depois do envio.
    private func sayGoodbye() {
        guard let conn = connection else { return }
        connection = nil
        if let json = try? ProtocolCodec.encode(id: nextMessageId(), type: MessageType.bye, payload: EmptyPayload?.none) {
            conn.sendAndClose(json)
        } else {
            conn.fail(RemoteError.closed)
        }
    }

    func clearFailure() {
        if case .failed = phase { phase = .idle }
    }

    private func authenticate(_ computer: SavedComputer, generation gen: Int, isReconnect: Bool) async {
        do {
            guard let credentials = store.credentials(for: computer.serverId) else { throw RemoteError.missingCredentials }
            let target = try endpoint(for: computer)
            let conn = try await open(target, pin: credentials.fingerprint, generation: gen)
            guard let fingerprint = conn.serverFingerprint else { throw RemoteError.pinMismatch }

            let mac = Proofs.auth(secret: credentials.deviceSecret, fingerprint: fingerprint, serverNonce: helloNonce)
            try sendMessage(MessageType.auth, AuthPayload(deviceId: credentials.deviceId, mac: mac.base64EncodedString()), on: conn)
            let reply = try await conn.inbox.next(timeout: 10)
            try throwIfRejected(reply)
            guard reply.type == MessageType.authOk else { throw RemoteError.protocolViolation("esperado auth.ok") }
            let ok = try reply.payload(AuthOkPayload.self)
            guard gen == generation else { conn.fail(RemoteError.closed); return }

            currentComputer = store.recordConnection(serverId: computer.serverId, name: ok.serverName, endpoint: conn.remoteHostPort) ?? computer
            becomeConnected(conn, name: ok.serverName, generation: gen)
        } catch {
            guard gen == generation else { return }
            teardown()
            let permanent = (error as? RemoteError)?.isPermanent ?? false
            if isReconnect, wantsConnection, !permanent {
                scheduleReconnect(computer)
            } else {
                wantsConnection = false
                phase = .failed(message(for: error))
            }
        }
    }

    private func endpoint(for computer: SavedComputer) throws -> NWEndpoint {
        if let found = discovery.computers.first(where: { $0.serverId == computer.serverId }) {
            return found.endpoint
        }
        if let host = computer.host, let port = NWEndpoint.Port(rawValue: computer.port) {
            return .hostPort(host: NWEndpoint.Host(host), port: port)
        }
        throw RemoteError.notFound
    }

    // MARK: - Pareamento

    func beginPairing(endpoint: NWEndpoint, displayName: String) {
        generation += 1
        let gen = generation
        reconnectTask?.cancel()
        wantsConnection = false
        resumeOnForeground = false
        isPairing = true
        phase = .connecting(displayName)
        Task {
            do {
                let conn = try await open(endpoint, pin: nil, generation: gen)
                try sendSignal(MessageType.pairBegin, on: conn)
                let reply = try await conn.inbox.next(timeout: 10)
                try throwIfRejected(reply)
                guard reply.type == MessageType.pairReady else { throw RemoteError.protocolViolation("esperado pair.ready") }
                let ready = try reply.payload(PairReadyPayload.self)
                guard gen == generation else { return }
                let expiresAt = Date().addingTimeInterval(TimeInterval(ready.expiresInSeconds))
                phase = .enterCode(computer: hello?.name ?? displayName, expiresAt: expiresAt, error: nil)
            } catch {
                guard gen == generation else { return }
                teardown()
                phase = .failed(message(for: error))
            }
        }
    }

    func submitCode(_ code: String) {
        guard case let .enterCode(name, expiresAt, _) = phase,
              let conn = connection, let hello, let fingerprint = conn.serverFingerprint else { return }
        let gen = generation
        let nonce = helloNonce
        phase = .awaitingApproval(name)
        Task {
            do {
                let clientNonce = try Proofs.randomBytes(ProtocolConstants.nonceBytes)
                let proof = Proofs.pairing(key: Data(code.utf8), fingerprint: fingerprint, serverNonce: nonce, clientNonce: clientNonce)
                try sendMessage(MessageType.pairRequest, PairRequestPayload(method: "code", deviceName: deviceName,
                    clientNonce: clientNonce.base64EncodedString(), proof: proof.base64EncodedString()), on: conn)

                // Inclui o tempo para a pessoa aprovar no PC (até 60 s).
                let reply = try await conn.inbox.next(timeout: 90)
                guard gen == generation else { return }
                if reply.type == MessageType.authFail {
                    let fail = try reply.payload(AuthFailPayload.self)
                    if fail.reason == ErrorCode.invalidCode {
                        // A conexão continua aberta: dá para digitar de novo.
                        phase = .enterCode(computer: name, expiresAt: expiresAt, error: "Código incorreto. Confira o número na tela do computador.")
                        return
                    }
                    throw RemoteError.rejected(reason: fail.reason, retryAfter: fail.retryAfterSeconds)
                }
                try throwIfRejected(reply)
                guard reply.type == MessageType.pairOk else { throw RemoteError.protocolViolation("esperado pair.ok") }
                let ok = try reply.payload(PairOkPayload.self)
                guard let secret = Data(base64Encoded: ok.deviceSecret), secret.count == ProtocolConstants.deviceSecretBytes,
                      UUID(uuidString: ok.deviceId) != nil else { throw RemoteError.protocolViolation("credencial inválida") }

                let address = conn.remoteHostPort
                let computer = SavedComputer(serverId: hello.serverId, name: hello.name, host: address?.host,
                                             port: address?.port ?? ProtocolConstants.defaultPort, lastConnected: Date())
                try store.save(computer, credentials: DeviceCredentials(deviceId: ok.deviceId, deviceSecret: secret, fingerprint: fingerprint))

                let authOk = try await conn.inbox.next(timeout: 10)
                try throwIfRejected(authOk)
                guard authOk.type == MessageType.authOk else { throw RemoteError.protocolViolation("esperado auth.ok") }
                guard gen == generation else { return }
                currentComputer = computer
                wantsConnection = true
                becomeConnected(conn, name: hello.name, generation: gen)
            } catch {
                guard gen == generation else { return }
                teardown()
                phase = .failed(message(for: error))
            }
        }
    }

    func cancelPairing() {
        isPairing = false
        switch phase {
        case .connected, .reconnecting, .idle:
            return
        case .failed:
            phase = .idle
        default:
            generation += 1
            teardown()
            phase = .idle
        }
    }

    // MARK: - Ciclo de vida do app

    func enterBackground() {
        guard wantsConnection, let computer = currentComputer else { return }
        generation += 1
        reconnectTask?.cancel()
        sayGoodbye()
        teardown()
        resumeOnForeground = true
        phase = .reconnecting(computer.name)
    }

    func enterForeground() {
        guard resumeOnForeground, wantsConnection, let computer = currentComputer else { return }
        resumeOnForeground = false
        reconnectAttempt = 0
        scheduleReconnect(computer)
    }

    // MARK: - Comandos (só com a sessão autenticada)

    func moveCursor(dx: Double, dy: Double) {
        guard dx.isFinite, dy.isFinite, dx != 0 || dy != 0 else { return }
        command(MessageType.mouseMove, MouseMovePayload(dx: clamp(dx, 2000), dy: clamp(dy, 2000)))
    }

    /// Rolagem em entalhes de roda; positivo rola para baixo.
    func scroll(notches: Double) {
        guard notches.isFinite, notches != 0 else { return }
        command(MessageType.mouseScroll, MouseScrollPayload(dx: 0, dy: clamp(notches, 100)))
    }

    func click(_ button: MouseButton) {
        command(MessageType.mouseButton, MouseButtonPayload(button: button.rawValue, action: "click"))
    }

    func setButton(_ button: MouseButton, pressed: Bool) {
        command(MessageType.mouseButton, MouseButtonPayload(button: button.rawValue, action: pressed ? "down" : "up"))
    }

    func type(_ text: String) {
        for chunk in TextChunker.chunks(text) {
            command(MessageType.keyText, KeyTextPayload(text: chunk))
        }
    }

    func press(_ key: String, mods: [String] = []) {
        command(MessageType.keyPress, KeyPressPayload(key: key, mods: mods.isEmpty ? nil : mods))
    }

    private func command<P: Encodable>(_ type: String, _ payload: P) {
        guard case .connected = phase, let conn = connection else { return }
        try? sendMessage(type, payload, on: conn)
    }

    // MARK: - Internos

    private func open(_ endpoint: NWEndpoint, pin: Data?, generation gen: Int) async throws -> FrameConnection {
        teardown()
        let conn = FrameConnection(endpoint: endpoint, pinnedFingerprint: pin)
        connection = conn
        try await conn.start(timeout: 8)
        let first = try await conn.inbox.next(timeout: 8)
        guard first.type == MessageType.hello else { throw RemoteError.protocolViolation("esperado hello") }
        let hello = try first.payload(HelloPayload.self)
        guard hello.version == ProtocolConstants.version,
              let nonce = Data(base64Encoded: hello.nonce), nonce.count == ProtocolConstants.nonceBytes else {
            throw RemoteError.protocolViolation("hello inválido")
        }
        guard gen == generation else {
            conn.fail(RemoteError.closed)
            throw RemoteError.closed
        }
        self.hello = hello
        helloNonce = nonce
        return conn
    }

    private func becomeConnected(_ conn: FrameConnection, name: String, generation gen: Int) {
        reconnectAttempt = 0
        isPairing = false
        pendingPings.removeAll()
        phase = .connected(name)

        readTask = Task { [weak self] in
            do {
                while true {
                    let message = try await conn.inbox.next(timeout: nil)
                    self?.handle(message)
                }
            } catch {
                self?.connectionLost(error, generation: gen)
            }
        }

        heartbeatTask = Task { [weak self] in
            while !Task.isCancelled {
                try? await Task.sleep(nanoseconds: Self.heartbeatInterval)
                guard let self, !Task.isCancelled, gen == self.generation else { return }
                if conn.inbox.secondsSinceLastMessage > Self.silenceLimit {
                    conn.fail(RemoteError.timeout)
                    return
                }
                if let id = try? self.sendSignal(MessageType.ping, on: conn) {
                    let now = Date()
                    self.pendingPings = self.pendingPings.filter { now.timeIntervalSince($0.value) < 10 }
                    self.pendingPings[id] = now
                }
            }
        }
    }

    private func handle(_ message: IncomingMessage) {
        switch message.type {
        case MessageType.pong:
            if let sent = pendingPings.removeValue(forKey: message.id) {
                latencyMs = Int((Date().timeIntervalSince(sent) * 1000).rounded())
            }
        case MessageType.bye:
            connection?.fail(RemoteError.closedByComputer)
        default:
            break // "error" de um comando isolado não derruba a sessão
        }
    }

    private func connectionLost(_ error: Error, generation gen: Int) {
        guard gen == generation else { return }
        teardown()
        let permanent = (error as? RemoteError)?.isPermanent ?? false
        guard wantsConnection, let computer = currentComputer, !permanent else {
            wantsConnection = false
            phase = .failed(message(for: error))
            return
        }
        reconnectAttempt = 0
        scheduleReconnect(computer)
    }

    private func scheduleReconnect(_ computer: SavedComputer) {
        guard reconnectAttempt < Self.reconnectDelays.count else {
            wantsConnection = false
            phase = .failed("A conexão com \(computer.name) foi perdida. Confira se o computador está ligado e na mesma rede.")
            return
        }
        let delay = Self.reconnectDelays[reconnectAttempt]
        reconnectAttempt += 1
        generation += 1
        let gen = generation
        phase = .reconnecting(computer.name)
        reconnectTask = Task { [weak self] in
            try? await Task.sleep(nanoseconds: UInt64(delay * 1_000_000_000))
            guard let self, !Task.isCancelled, gen == self.generation else { return }
            await self.authenticate(computer, generation: gen, isReconnect: true)
        }
    }

    private func teardown() {
        readTask?.cancel()
        readTask = nil
        heartbeatTask?.cancel()
        heartbeatTask = nil
        connection?.fail(RemoteError.closed)
        connection = nil
        hello = nil
        latencyMs = nil
    }

    private func nextMessageId() -> Int64 {
        nextId += 1
        return nextId
    }

    @discardableResult
    private func sendMessage<P: Encodable>(_ type: String, _ payload: P, on conn: FrameConnection) throws -> Int64 {
        let id = nextMessageId()
        conn.send(try ProtocolCodec.encode(id: id, type: type, payload: payload))
        return id
    }

    @discardableResult
    private func sendSignal(_ type: String, on conn: FrameConnection) throws -> Int64 {
        let id = nextMessageId()
        conn.send(try ProtocolCodec.encode(id: id, type: type, payload: EmptyPayload?.none))
        return id
    }

    private func throwIfRejected(_ message: IncomingMessage) throws {
        switch message.type {
        case MessageType.authFail:
            let fail = try message.payload(AuthFailPayload.self)
            throw RemoteError.rejected(reason: fail.reason, retryAfter: fail.retryAfterSeconds)
        case MessageType.error:
            let error = try message.payload(ErrorPayload.self)
            throw RemoteError.protocolViolation(error.code)
        default:
            return
        }
    }

    private func message(for error: Error) -> String {
        (error as? LocalizedError)?.errorDescription ?? error.localizedDescription
    }

    private func clamp(_ value: Double, _ limit: Double) -> Double {
        min(max(value, -limit), limit)
    }
}
