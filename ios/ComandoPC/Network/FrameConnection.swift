import Foundation
import Network
import Security

/// Conexão TLS (1.2+) com o PC. Mensagens em quadros: 4 bytes de tamanho (big-endian) + JSON.
/// O certificado do PC é autoassinado; a confiança vem da fixação do SHA-256 (fingerprint)
/// registrado no pareamento. Sem fingerprint fixado (primeiro pareamento), a prova HMAC
/// do código amarra o pareamento a este certificado.
final class FrameConnection {
    let inbox = MessageInbox()

    private let connection: NWConnection
    private let queue: DispatchQueue
    private let trust: TrustState
    private var finished = false

    private final class TrustState {
        let pinned: Data?
        var observed: Data?
        var mismatch = false
        init(pinned: Data?) { self.pinned = pinned }
    }

    init(endpoint: NWEndpoint, pinnedFingerprint: Data?) {
        let queue = DispatchQueue(label: "comandopc.connection")
        let trust = TrustState(pinned: pinnedFingerprint)

        let tls = NWProtocolTLS.Options()
        let security = tls.securityProtocolOptions
        sec_protocol_options_set_min_tls_protocol_version(security, .TLSv12)
        sec_protocol_options_set_tls_server_name(security, ProtocolConstants.tlsServerName)
        sec_protocol_options_set_verify_block(security, { _, secTrust, complete in
            let trustRef = sec_trust_copy_ref(secTrust).takeRetainedValue()
            guard let chain = SecTrustCopyCertificateChain(trustRef) as? [SecCertificate], let leaf = chain.first else {
                complete(false)
                return
            }
            let fingerprint = Proofs.fingerprint(der: SecCertificateCopyData(leaf) as Data)
            trust.observed = fingerprint
            if let pinned = trust.pinned, pinned != fingerprint {
                trust.mismatch = true
                complete(false)
                return
            }
            complete(true)
        }, queue)

        let tcp = NWProtocolTCP.Options()
        tcp.noDelay = true
        tcp.connectionTimeout = 6
        tcp.enableKeepalive = true
        tcp.keepaliveIdle = 5

        let parameters = NWParameters(tls: tls, tcp: tcp)
        parameters.prohibitedInterfaceTypes = [.cellular] // apenas rede local
        parameters.includePeerToPeer = false

        self.queue = queue
        self.trust = trust
        self.connection = NWConnection(to: endpoint, using: parameters)
    }

    /// SHA-256 do certificado apresentado pelo PC (disponível após `start`).
    var serverFingerprint: Data? { trust.observed }

    /// Endereço efetivo do PC (para reconectar sem depender da descoberta).
    var remoteHostPort: (host: String, port: UInt16)? {
        guard case let .hostPort(host, port)? = connection.currentPath?.remoteEndpoint else { return nil }
        switch host {
        case .ipv4(let address): return ("\(address)", port.rawValue)
        case .ipv6(let address): return ("\(address)", port.rawValue)
        case .name(let name, _): return (name, port.rawValue)
        @unknown default: return nil
        }
    }

    func start(timeout: TimeInterval) async throws {
        try await withCheckedThrowingContinuation { (continuation: CheckedContinuation<Void, Error>) in
            var resumed = false
            let resume: (Result<Void, Error>) -> Void = { result in
                guard !resumed else { return }
                resumed = true
                continuation.resume(with: result)
            }
            connection.stateUpdateHandler = { [weak self] state in
                guard let self else { return }
                switch state {
                case .ready:
                    resume(.success(()))
                    self.receiveHeader()
                case .waiting(let error), .failed(let error):
                    let translated = self.translate(error)
                    resume(.failure(translated))
                    self.close(translated)
                case .cancelled:
                    resume(.failure(RemoteError.closed))
                    self.close(RemoteError.closed)
                default:
                    break
                }
            }
            connection.start(queue: queue)
            queue.asyncAfter(deadline: .now() + timeout) { [weak self] in
                guard !resumed else { return }
                resume(.failure(RemoteError.timeout))
                self?.close(RemoteError.timeout)
            }
        }
    }

    func send(_ json: Data) {
        connection.send(content: ProtocolCodec.frame(json), completion: .contentProcessed { [weak self] error in
            guard let self, let error else { return }
            self.close(self.translate(error))
        })
    }

    /// Envia a última mensagem (ex.: "bye") e fecha depois que ela sair.
    func sendAndClose(_ json: Data) {
        connection.send(content: ProtocolCodec.frame(json), completion: .contentProcessed { [weak self] _ in
            self?.close(RemoteError.closed)
        })
        queue.asyncAfter(deadline: .now() + 1) { [weak self] in self?.close(RemoteError.closed) }
    }

    /// Encerra a conexão; quem estiver aguardando mensagens recebe `error`.
    func fail(_ error: Error) {
        queue.async { self.close(error) }
    }

    // MARK: - Recepção (sempre na fila da conexão)

    private func receiveHeader() {
        connection.receive(minimumIncompleteLength: 4, maximumLength: 4) { [weak self] data, _, _, error in
            guard let self else { return }
            if let error { self.close(self.translate(error)); return }
            guard let data, data.count == 4 else { self.close(RemoteError.closedByComputer); return }
            let length = ProtocolCodec.frameLength(data)
            guard length > 0, length <= ProtocolConstants.maxFrameBytes else {
                self.close(RemoteError.protocolViolation("quadro de \(length) bytes"))
                return
            }
            self.receiveBody(length)
        }
    }

    private func receiveBody(_ length: Int) {
        connection.receive(minimumIncompleteLength: length, maximumLength: length) { [weak self] data, _, _, error in
            guard let self else { return }
            if let error { self.close(self.translate(error)); return }
            guard let data, data.count == length else { self.close(RemoteError.closedByComputer); return }
            do {
                self.inbox.push(try ProtocolCodec.decode(Data(data)))
                self.receiveHeader()
            } catch {
                self.close(error)
            }
        }
    }

    private func close(_ error: Error) {
        guard !finished else { return }
        finished = true
        inbox.close(error)
        connection.cancel() // o estado .cancelled também libera quem aguarda o `start`
    }

    private func translate(_ error: NWError) -> RemoteError {
        if trust.mismatch { return .pinMismatch }
        return .unreachable(error.localizedDescription)
    }
}

/// Fila de mensagens recebidas com espera assíncrona (um consumidor por vez).
final class MessageInbox {
    private let lock = NSLock()
    private var buffer: [IncomingMessage] = []
    private var waiter: (token: Int, continuation: CheckedContinuation<IncomingMessage, Error>)?
    private var nextToken = 0
    private var closedError: Error?
    private var lastMessageAt = Date()

    var secondsSinceLastMessage: TimeInterval {
        lock.lock(); defer { lock.unlock() }
        return Date().timeIntervalSince(lastMessageAt)
    }

    func push(_ message: IncomingMessage) {
        lock.lock()
        lastMessageAt = Date()
        if let waiting = waiter {
            waiter = nil
            lock.unlock()
            waiting.continuation.resume(returning: message)
        } else {
            buffer.append(message)
            lock.unlock()
        }
    }

    func close(_ error: Error) {
        lock.lock()
        if closedError == nil { closedError = error }
        let waiting = waiter
        waiter = nil
        lock.unlock()
        waiting?.continuation.resume(throwing: error)
    }

    /// Próxima mensagem; `timeout` nil espera indefinidamente (até a conexão fechar).
    func next(timeout: TimeInterval?) async throws -> IncomingMessage {
        try await withCheckedThrowingContinuation { continuation in
            lock.lock()
            if !buffer.isEmpty {
                let message = buffer.removeFirst()
                lock.unlock()
                continuation.resume(returning: message)
                return
            }
            if let error = closedError {
                lock.unlock()
                continuation.resume(throwing: error)
                return
            }
            nextToken += 1
            let token = nextToken
            waiter = (token, continuation)
            lock.unlock()
            if let timeout {
                DispatchQueue.global().asyncAfter(deadline: .now() + timeout) { [weak self] in self?.expire(token) }
            }
        }
    }

    private func expire(_ token: Int) {
        lock.lock()
        guard let waiting = waiter, waiting.token == token else { lock.unlock(); return }
        waiter = nil
        lock.unlock()
        waiting.continuation.resume(throwing: RemoteError.timeout)
    }
}
