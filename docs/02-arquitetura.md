# 02 — Arquitetura e decisões técnicas

## Visão geral

```
┌──────────────────────── iPhone 11 ────────────────────────┐        ┌──────────────────── PC Windows 10/11 ────────────────────┐
│ SwiftUI (Features: Conexão, Controle, Painéis, Config.)    │        │ App de bandeja (WPF): assistente, código/QR, config.      │
│        │                                                   │        │        │                                                  │
│ Core: ConnectionManager ── Protocol (Codable) ── Keychain  │  TLS   │ Server: Listener TLS ── Sessões ── Pareamento/Auth       │
│       Discovery (NWBrowser/Bonjour)   Settings (Defaults)  │◄──────►│         Discovery (mDNS, DnsServiceRegister)             │
│                                                            │  LAN   │ Platform.Windows: Input (SendInput), Mídia, Janelas,     │
│                                                            │        │   Energia, DPAPI, Inicialização automática               │
└────────────────────────────────────────────────────────────┘        └──────────────────────────────────────────────────────────┘
```

## Decisões principais

| Decisão | Escolha | Justificativa |
|---|---|---|
| App iOS | **Swift + SwiftUI**, iOS 17+ | Experiência nativa; `Network.framework` traz TLS, Bonjour e sockets sem dependências; Keychain, CoreMotion (gyro) e háptica nativos |
| Projeto Xcode | **XcodeGen** (`project.yml`) | O `.xcodeproj` é gerado a partir de um arquivo de texto legível, o que permite editar o projeto a partir do Windows e compilar em CI. É dependência só de build |
| App desktop | **C# / .NET 10 (LTS) + WPF**, com ícone na bandeja | Acesso direto às APIs Win32 (SendInput, janelas, energia, DPAPI), sem precisar de runtime de terceiros; WPF permite as janelas do assistente e do código com visual moderno |
| Transporte | **TCP + TLS 1.2/1.3**, mensagens JSON com prefixo de tamanho | Baixa latência (TCP_NODELAY), criptografia padrão, nativo nos dois lados (`NWConnection`/`SslStream`). WebSocket não traria vantagem real numa conexão ponto-a-ponto na LAN e acrescentaria uma camada HTTP |
| Descoberta | **Bonjour/mDNS** (`_comandopc._tcp`) | É o padrão nativo do iOS (`NWBrowser`). No Windows, a API `DnsServiceRegister` (Win10 1809+) anuncia o serviço sem bibliotecas externas. Alternativa: IP/porta manual ou QR |
| Pareamento | Código de 6 dígitos **ou** QR Code; depois, credencial por dispositivo | Detalhes no documento [03-protocolo.md](03-protocolo.md) |
| Credenciais | iOS: **Keychain**. Windows: **DPAPI** (escopo do usuário) | Requisito da seção 15 da especificação; nada em texto puro |
| Injeção de entrada | `SendInput`; texto via `KEYEVENTF_UNICODE` | Unicode garante acentuação em português **independente do layout do teclado do PC** (ABNT2, US etc.) |
| Mídia/volume | Teclas multimídia globais (VK_MEDIA_*, VK_VOLUME_*) + Core Audio para nível de volume | Funcionam em qualquer player que respeite as teclas do sistema |
| Energia | `ExitWindowsEx`/`InitiateShutdown`, `SetSuspendState`, `LockWorkStation` | Usam o privilégio de desligamento que o próprio usuário já tem, então **não precisa de administrador** |
| Início automático | Chave `HKCU\…\Run` | Por usuário, sem administrador, configurável |
| Logs | Estruturados (JSON por linha) em `%LOCALAPPDATA%\ComandoPC\logs` / `os.Logger` no iOS | Diagnóstico sem expor dados sensíveis (o texto digitado nunca é registrado em log) |

## Estrutura de pastas planejada

```
projeto mouse/
├── README.md
├── docs/                       ← documentação (análise, arquitetura, protocolo, acompanhamento)
├── Prints/                     ← referências visuais
├── desktop/                    ← solução .NET
│   ├── ComandoPC.sln
│   ├── src/
│   │   ├── ComandoPC.Protocol/         contrato: mensagens, validação, serialização
│   │   ├── ComandoPC.Server/           listener TLS, framing, sessões, heartbeat, pareamento, auth, mDNS
│   │   ├── ComandoPC.Platform.Windows/ executores: mouse, teclado, mídia, janelas/barra, energia, DPAPI, autostart
│   │   └── ComandoPC.App/              WPF: bandeja, assistente, código/QR, configurações, diagnóstico (composition root)
│   └── tests/
│       ├── ComandoPC.Tests/            testes unitários (protocolo, pareamento, validação, mapeamento de teclas)
│       └── ComandoPC.TestClient/       cliente de linha de comando que fala o protocolo (teste ponta a ponta sem iPhone)
└── ios/
    ├── project.yml                     XcodeGen
    └── ComandoPC/
        ├── App/                        entrada, injeção de dependências, estado global
        ├── Core/Protocol/              mensagens Codable (espelho do contrato)
        ├── Core/Connection/            Discovery, ConnectionManager, reconexão, heartbeat
        ├── Core/Security/              Keychain, fixação de certificado (pinning)
        ├── Core/Settings/              preferências persistentes
        ├── DesignSystem/               cores, tipografia, estilos de botão, háptica
        ├── Features/Connection/        lista, pareamento, adição manual, leitor de QR
        ├── Features/Control/           pílula de status, trackpad, rolagem, botões do mouse, barra de painéis
        ├── Features/Panels/            Media, Taskbar, Web, Keyboard, FunctionKeys, Modifiers, Power, Clipboard
        └── Features/Settings/
```

Cada painel é um módulo isolado que só depende de `ConnectionManager` (para enviar comandos) e do `DesignSystem`. Para incluir um painel novo, basta criar uma pasta e registrá-lo na barra de painéis. No PC, cada família de comandos tem seu **executor** registrado num despachante; um comando novo = uma mensagem no contrato + um executor.

## Limitações técnicas identificadas

| # | Limitação | Consequência | Alternativa proposta |
|---|---|---|---|
| L1 | **Não há Mac neste ambiente.** O app iOS só pode ser compilado e assinado com Xcode no macOS | Não consigo compilar nem testar o app iOS daqui | (a) Usar um Mac, se você tiver acesso a um; ou (b) compilar em CI macOS na nuvem (GitHub Actions) e instalar pelo Windows com Sideloadly/AltStore usando um Apple ID. Com Apple ID gratuito, o app expira a cada **7 dias** e precisa ser reinstalado; com a conta paga de desenvolvedor (US$ 99/ano), dura 1 ano |
| L1 — **decidido** | Sem Mac (confirmado em 10/12/2026) | — | **Build em CI macOS (GitHub Actions)** gera um `.ipa` sem assinatura, e a instalação no iPhone é feita pelo Windows com **Sideloadly** e Apple ID. O código Swift é escrito aqui; os erros de compilação aparecem no log do CI. Repositório **público**: minutos de macOS ilimitados. Repositório **privado**: cota mensal limitada (o macOS consome 10× mais) |
| L2 | Bluetooth (seção vista em C04) | O iOS não pode agir como mouse/teclado Bluetooth para o PC | Wi-Fi primeiro; BLE com canal próprio fica como evolução futura |
| L3 | **UIPI do Windows**: um app comum não injeta entrada em janelas executadas como administrador (Gerenciador de Tarefas, instaladores) | Mouse e teclado "param" sobre essas janelas | Documentar. Opção futura: modo opcional executando elevado (via Tarefa Agendada), com aviso de segurança |
| L4 | Área de trabalho segura (UAC, Ctrl+Alt+Del, tela de login) | Nenhum app consegue controlá-la | Documentar |
| L5 | Tecla **Fn** física | O Windows não enxerga a tecla Fn (ela é tratada no hardware do teclado) | O painel "Fn" oferece F1–F12 e teclas de mídia, não a tecla física |
| L6 | **Velocidade de reprodução** | Não existe comando global do Windows | Atalhos por player (YouTube: Shift+> / Shift+<; VLC: ] / [) com seletor de perfil, e tentar via SMTC (`TryChangePlaybackRateAsync`) nos apps compatíveis. O controle só aparece como funcional quando o perfil escolhido tiver suporte |
| L7 | "Usar botões de volume" do iPhone | O iOS não tem API oficial para capturar esses botões | Observar a mudança de volume do sistema (`AVAudioSession.outputVolume`). Funciona, mas com ressalvas (para de funcionar no limite 0%/100% sem compensação). Implementar como recurso experimental |
| L8 | Firewall do Windows | Na primeira execução, o Windows pergunta se deve liberar o app | O instalador cria uma regra **somente para redes privadas** |
| L10 — **resolvido em 10/12/2026 (opção a)** | **Controle Inteligente de Aplicativos** (Smart App Control) está em modo de imposição neste PC | O Windows bloqueia executáveis e DLLs sem assinatura reconhecida, incluindo o que compilamos (eventos 3033/3077 no log CodeIntegrity). Isso impede os testes locais e, no futuro, impediria o próprio ComandoPC instalado neste PC | (a) desativar o Controle Inteligente em Segurança do Windows (feito pelo usuário); ou (b) assinar os binários com um certificado de assinatura de código reconhecido pela Microsoft (pago; necessário de qualquer forma para distribuir a outros PCs com o recurso ligado); ou (c) desenvolver e testar em outro PC |
| L9 | Pasta no **OneDrive** | Pastas de build (`bin/`, `obj/`, DerivedData) seriam sincronizadas | Ignorar essas pastas na sincronização ou mover o projeto para fora do OneDrive (recomendado) |
