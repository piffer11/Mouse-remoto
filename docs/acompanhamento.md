# Acompanhamento do projeto

Estados: **Pendente** · **Em desenvolvimento** · **Implementado** · **Em testes** · **Validado** · **Bloqueado**

> "Validado" exige teste real entre o iPhone e o PC. Testes feitos só com o cliente de teste do Windows ficam marcados como "Em testes", com observação.

## Etapas
| Etapa | Estado | Observação |
|---|---|---|
| 1 — Análise e planejamento | Implementado | Análise dos 17 prints, arquitetura e protocolo. Ainda aguarda respostas às dúvidas D1–D13 |
| 2 — Comunicação (lado PC) | Em testes | 38 testes automatizados e autoteste ponta a ponta (14/14) passaram em 10/12/2026. O bloqueio L10 foi resolvido pelo usuário. Falta o teste com o iPhone real |
| 2 — Comunicação (lado iPhone) | Implementado | App escrito (descoberta, pareamento, Keychain, reconexão, trackpad, teclado). Compilação e testes rodam no GitHub Actions (L1). Falta instalar no iPhone e testar com o PC |
| 3 — Interface principal | Pendente | |
| 4 — Controles | Pendente | Mouse e teclado básicos já existem no PC (para validar a Etapa 2) |
| 5 — Integração e testes | Pendente | |
| 6 — Finalização | Pendente | Instalador, regra de firewall (rede privada), assinatura de código |

## Funcionalidades — software desktop
| Funcionalidade | Ref. | Estado | Testes |
|---|---|---|---|
| Protocolo: envelope, framing, validação, lista fechada de teclas | 03-protocolo | Implementado | `ProtocolTests`: passou (10/12) |
| TLS 1.2/1.3, certificado ECDSA autoassinado persistente | 4.5, 15 | Implementado | Testes de integração com TLS real: passou (10/12) |
| Pareamento por código (6 dígitos, 120 s, 5 tentativas, espera de 30 s, uso único) | P04, 4.2 | Implementado | `PairingManagerTests` + integração: passou (10/12) |
| Código errado pode ser redigitado sem reconectar (conta como tentativa) | 4.2 | Implementado | Integração: passou (10/12) |
| Vetores de teste das provas HMAC, iguais no C# e no Swift | 03-protocolo | Implementado | C# e Swift (CI): passou (10/12) |
| `pair.begin`: o PC abre a janela do código quando o celular pede | 4.2 passos 6–7 | Implementado | Integração: passou (10/12) |
| Pareamento por QR (segredo + fingerprint fixado) | 4.2 | Implementado (servidor) | Integração: passou. Falta gerar o QR na janela e o leitor no iOS |
| Aprovação do novo dispositivo no PC | 15 | Implementado | Integração (aprovar/recusar): passou. Janela WPF não testada |
| Credencial por dispositivo, autenticação HMAC, certificado fixado | 4.3, 15 | Implementado | Integração: passou |
| Limite de falhas por IP, aceite só de rede local | 15 | Implementado | Integração: passou |
| Heartbeat, sessão ociosa, uma sessão por dispositivo | 4.5 | Implementado | Integração: passou |
| Liberação de teclas/botões presos após queda ou inatividade | 12 | Implementado | Autoteste com SendInput real: Shift solto após a queda (10/12) |
| Revogação de dispositivo encerra a sessão na hora | 15 | Implementado | Integração e autoteste: passou |
| Dispositivos e identidade cifrados com DPAPI | 15 | Implementado | Autoteste: passou (arquivo sem texto legível, recarregado do disco) |
| Anúncio mDNS (DnsServiceRegister) + navegador de teste | 4.4 | Implementado | Autoteste: encontrado em ~4 s com TXT correto |
| Injeção: mover, clicar, segurar, rolar, texto Unicode, teclas, atalhos | 6, 7 | Implementado | Autoteste: cursor, 3 botões + segurar/soltar, acentos/€/✓/Enter/Tab, Backspace, Ctrl+A, Home: passou. Rolagem: só integração |
| Latência no PC (loopback) | 4.5 | Medido | Média 0,19 ms, p95 0,38 ms (100 pings). Latência real via Wi-Fi: falta medir |
| Ícone na bandeja + menu (estado, iniciar/parar/reiniciar) | 3.2, 4.1 | Implementado | App abre e escuta na porta 47800. Menu ainda não conferido visualmente |
| Início automático (HKCU\Run) | 4.1 | Implementado | Não testado |
| Assistente de primeira execução (3 passos) | P01–P03 | Implementado | Página 1 conferida em captura. Corrigido erro de estilo que impedia a abertura |
| Janela de código (contagem regressiva, tentativas, renovação) | P04 | Implementado | Aberta por `pair.begin` do cliente de teste e conferida em captura (código, 1:54, tentativas) |
| Dispositivos autorizados (lista, conectado, revogar) | 14, 15 | Implementado | Não testado visualmente |
| Configurações e diagnóstico (nome, porta, IPs, mDNS, teste de descoberta, logs) | 14 | Implementado | Não testado visualmente |
| Logs estruturados JSON com rotação de 7 dias | 17 | Implementado | — |

## Funcionalidades — iPhone
| Módulo | Funcionalidade | Ref. | Estado |
|---|---|---|---|
| Conexão | Lista, descoberta Bonjour, adição manual pelo IP, pareamento por código, Keychain, fixação do certificado, reconexão automática, heartbeat | C04, C05, 4 | Implementado (sem teste no aparelho) |
| Controle | Pílula de status com latência, trackpad (1 dedo move/clica, 2 dedos rolam/botão direito), barra de rolagem, 3 botões com segurar, teclado do iOS | C01 | Implementado (sem teste no aparelho). Barra de painéis: Etapa 3 |
| Pareamento por QR | Leitor de QR no iPhone + QR na janela do PC | 4.2 | Pendente |
| Painéis | Multimídia, barra de tarefas, web, teclado, Fn, modificadoras, energia, área de transferência | C02–C10 | Pendente |
| Configurações | Categorias da seção 14 + opções C11–C13 | 14 | Pendente |

## Testes executados
| Data | Teste | Resultado |
|---|---|---|
| 10/12/2026 | `dotnet test` — 36 testes (protocolo, pareamento, TLS ponta a ponta em loopback, revogação, queda, ociosidade, limite de tentativas) | 36/36 passaram |
| 10/12/2026 | `dotnet test` depois da camada Windows + autoteste `ComandoPC.TestClient selftest` | Não executado: bloqueado pelo Controle Inteligente de Aplicativos (L10) |
| 10/12/2026 | Mesmo teste, com o Controle Inteligente desativado pelo usuário | `dotnet test` 36/36. Autoteste 13/14: cliques falharam porque a janela de teste usava coordenadas com escala de DPI. Corrigido (janela PerMonitorV2 + checagem do cursor), resultado 14/14 |
| 10/12/2026 | App de bandeja `ComandoPC.exe` | Primeiro início falhou: "WindowStartupLocation" definido por estilo não é permitido no WPF. Corrigido. Assistente e janela de código conferidos em captura |
| 10/12/2026 | `dotnet test` após redigitação de código e vetores cruzados | 38/38 |
| 10/12/2026 | GitHub Actions: workflow **iOS** (macOS 15, XcodeGen, testes no simulador, build Release para iPhone sem assinatura) | Sucesso na primeira execução. Testes Swift passaram, incluindo os vetores HMAC iguais aos do PC. Artefato `ComandoPC-ipa` (~290 KB) gerado |
