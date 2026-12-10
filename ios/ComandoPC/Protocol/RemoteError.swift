import Foundation

enum RemoteError: LocalizedError, Equatable {
    case rejected(reason: String, retryAfter: Int)
    case timeout
    case closed
    case closedByComputer
    case pinMismatch
    case protocolViolation(String)
    case unreachable(String)
    case notFound
    case missingCredentials

    /// Erros em que tentar de novo automaticamente não adianta.
    var isPermanent: Bool {
        switch self {
        case .rejected(let reason, _):
            return [ErrorCode.unknownDevice, ErrorCode.invalidCredentials, ErrorCode.denied].contains(reason)
        case .pinMismatch, .missingCredentials, .protocolViolation:
            return true
        default:
            return false
        }
    }

    var errorDescription: String? {
        switch self {
        case .rejected(let reason, let retryAfter):
            switch reason {
            case ErrorCode.unknownDevice, ErrorCode.invalidCredentials:
                return "Este iPhone não está mais autorizado nesse computador. Deslize o computador para a esquerda, toque em Esquecer e pareie de novo."
            case ErrorCode.noActiveCode:
                return "Não há código ativo no computador. Tente parear novamente."
            case ErrorCode.invalidCode:
                return "Código incorreto."
            case ErrorCode.codeExpired:
                return "O código expirou. Tente parear novamente para receber um novo."
            case ErrorCode.tooManyAttempts:
                return "Tentativas esgotadas. Aguarde \(max(retryAfter, 1)) s e tente de novo."
            case ErrorCode.rateLimited:
                return "Muitas tentativas seguidas. Aguarde \(max(retryAfter, 1)) s."
            case ErrorCode.denied:
                return "O pareamento foi recusado no computador."
            case ErrorCode.handshakeTimeout:
                return "O computador encerrou a conexão por demora na resposta."
            default:
                return "O computador recusou a conexão (\(reason))."
            }
        case .timeout:
            return "O computador não respondeu a tempo."
        case .closed:
            return "A conexão foi encerrada."
        case .closedByComputer:
            return "O computador encerrou a conexão."
        case .pinMismatch:
            return "A identidade do computador mudou e a conexão foi bloqueada por segurança. Se você reinstalou o ComandoPC no computador, esqueça-o aqui e pareie de novo."
        case .protocolViolation(let detail):
            return "Resposta inválida do computador (\(detail)). Verifique se as versões do app e do ComandoPC são compatíveis."
        case .unreachable(let detail):
            return "Não foi possível alcançar o computador. Confira se ele está ligado, com o ComandoPC aberto e na mesma rede Wi-Fi. (\(detail))"
        case .notFound:
            return "O computador não foi encontrado na rede."
        case .missingCredentials:
            return "As credenciais deste computador não foram encontradas. Esqueça-o e pareie de novo."
        }
    }
}
