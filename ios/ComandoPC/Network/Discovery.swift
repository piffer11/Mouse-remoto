import Foundation
import Network

/// Procura PCs com o ComandoPC na rede local (Bonjour `_comandopc._tcp`, TXT id/v/fp).
@MainActor
final class Discovery: ObservableObject {
    enum Status: Equatable {
        case idle
        case searching
        case denied
        case failed(String)
    }

    struct Found: Identifiable, Hashable {
        let id: String
        let name: String
        let serverId: String?
        let endpoint: NWEndpoint
    }

    @Published private(set) var computers: [Found] = []
    @Published private(set) var status: Status = .idle

    private var browser: NWBrowser?

    func start() {
        stop()
        let parameters = NWParameters()
        parameters.includePeerToPeer = false
        let browser = NWBrowser(for: .bonjourWithTXTRecord(type: ProtocolConstants.serviceType, domain: nil), using: parameters)
        browser.stateUpdateHandler = { [weak self] state in
            Task { @MainActor in self?.handle(state) }
        }
        browser.browseResultsChangedHandler = { [weak self] results, _ in
            Task { @MainActor in self?.update(results) }
        }
        self.browser = browser
        status = .searching
        browser.start(queue: .main)
    }

    func stop() {
        browser?.cancel()
        browser = nil
        status = .idle
    }

    private func handle(_ state: NWBrowser.State) {
        switch state {
        case .ready:
            status = .searching
        case .waiting(let error), .failed(let error):
            // kDNSServiceErr_PolicyDenied: o usuário negou o acesso à rede local.
            if case .dns(let code) = error, code == -65570 {
                status = .denied
            } else {
                status = .failed(error.localizedDescription)
            }
        default:
            break
        }
    }

    private func update(_ results: Set<NWBrowser.Result>) {
        var unique: [String: Found] = [:]
        for result in results {
            guard case let .service(name, _, _, _) = result.endpoint else { continue }
            var serverId: String?
            if case let .bonjour(txt) = result.metadata { serverId = txt.dictionary["id"] }
            let id = serverId ?? name
            if unique[id] == nil { unique[id] = Found(id: id, name: name, serverId: serverId, endpoint: result.endpoint) }
        }
        computers = unique.values.sorted { $0.name.localizedCaseInsensitiveCompare($1.name) == .orderedAscending }
    }
}
