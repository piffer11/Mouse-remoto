# ComandoPC (nome de trabalho)

Controle remoto completo do PC Windows pelo iPhone 11: trackpad, teclado, navegação, multimídia, barra de tarefas, teclas auxiliares, modificadoras e energia, via Wi-Fi local com pareamento autenticado e comunicação criptografada.

O projeto tem duas aplicações:
- `ios/`: app do iPhone (Swift/SwiftUI)
- `desktop/`: software do PC (C#/.NET 10, WPF, bandeja do sistema)

## Documentação
| Documento | Conteúdo |
|---|---|
| [docs/01-analise-referencias.md](docs/01-analise-referencias.md) | Análise individual dos prints, telas consolidadas, exclusões e dúvidas |
| [docs/02-arquitetura.md](docs/02-arquitetura.md) | Decisões técnicas, estrutura de pastas e limitações |
| [docs/03-protocolo.md](docs/03-protocolo.md) | Transporte, descoberta, pareamento, mensagens e segurança |
| [docs/04-limitacoes.md](docs/04-limitacoes.md) | Limites técnicos (players, janelas de administrador, Win+L, Fn…) e as alternativas adotadas |
| [docs/acompanhamento.md](docs/acompanhamento.md) | Estado de cada funcionalidade e dos testes |

## Software desktop (Windows)

### Usar em outro computador (sem instalar nada)
1. Baixe o artefato **ComandoPC-windows-exe** da execução mais recente do workflow "Desktop (Windows)" no GitHub Actions (ou gere com o comando abaixo).
2. Descompacte e copie o `ComandoPC.exe` (~67 MB) para uma pasta fixa do PC, por exemplo `Documentos\ComandoPC`. Não precisa instalar o .NET: ele já vem dentro do arquivo.
3. Abra o `ComandoPC.exe`. Na primeira vez:
   - o Windows SmartScreen pode avisar "o Windows protegeu o computador" (o arquivo ainda não tem assinatura digital): clique em **Mais informações → Executar assim mesmo**. Com o Controle Inteligente de Aplicativos ligado, o Windows bloqueia (L10);
   - libere o acesso no firewall para **redes privadas** e confira se a rede Wi-Fi do PC está como **Privada**.
4. No iPhone, o PC aparece em "Na rede": toque e digite o código. Cada computador é pareado uma vez.

Requisitos: Windows 10 1809+ ou 11, 64 bits (x64). PCs com processador ARM não são atendidos por este .exe.

### Desenvolvimento
Requisitos: Windows 10 1809+ ou 11 e .NET 10 SDK. Veja a limitação L10 (Controle Inteligente de Aplicativos) em [docs/02-arquitetura.md](docs/02-arquitetura.md).

| Ação | Comando (na pasta `desktop/`) |
|---|---|
| Compilar tudo | `dotnet build ComandoPC.slnx` |
| Testes automatizados | `dotnet test tests/ComandoPC.Tests` |
| Autoteste ponta a ponta (efeitos reais no Windows) | `dotnet run --project tests/ComandoPC.TestClient -- selftest` |
| Executar o app de bandeja | `dotnet run --project src/ComandoPC.App` |
| Gerar o `ComandoPC.exe` único (sem .NET no PC de destino) | `dotnet publish src/ComandoPC.App -p:PublishProfile=ExeUnico` → `desktop/dist/ComandoPC.exe` |
| Simular o iPhone contra o app em execução | `dotnet run --project tests/ComandoPC.TestClient -- pair 127.0.0.1` e depois `-- connect` |

Estrutura:
- `src/ComandoPC.Protocol`: contrato (mensagens, validação, framing, provas HMAC, cliente de referência)
- `src/ComandoPC.Server`: servidor TLS, sessões, pareamento, autenticação, despacho de comandos
- `src/ComandoPC.Platform.Windows`: DPAPI, armazenamento, mDNS, SendInput, início automático
- `src/ComandoPC.App`: app de bandeja (WPF), com assistente, código, dispositivos e configurações
- `tests/`: testes automatizados e cliente de teste

## App do iPhone (sem Mac)

O projeto fica em `ios/` e é descrito em `ios/project.yml` (XcodeGen). O `.xcodeproj` é gerado no CI.

1. A cada envio para o GitHub que altera `ios/`, o workflow **iOS** (macOS na nuvem) gera o projeto, roda os testes no simulador e compila o app sem assinatura.
2. Baixe o artefato **ComandoPC-ipa** na página da execução, em Actions → iOS.
3. No Windows, instale com o **Sideloadly** usando o seu Apple ID. Com uma conta gratuita, o app vale 7 dias e precisa ser reinstalado depois disso.
4. No iPhone, ative o **Modo de Desenvolvedor** (Ajustes → Privacidade e Segurança) e confie no perfil (Ajustes → Geral → VPN e Gerenciamento de Dispositivos).
5. Na primeira abertura, permita o acesso à **Rede Local**.

Dados do app: `%LOCALAPPDATA%\ComandoPC` (`identity.dat` e `devices.dat` cifrados com DPAPI; `settings.json`; `logs/`).
