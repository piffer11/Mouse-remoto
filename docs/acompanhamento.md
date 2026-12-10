# Acompanhamento do projeto

Estados: **Pendente** · **Em desenvolvimento** · **Implementado** · **Em testes** · **Validado** · **Bloqueado**

> "Validado" exige teste real entre o iPhone e o PC. Testes feitos só com o cliente de teste do Windows ficam marcados como "Em testes", com observação.

## Etapas
| Etapa | Estado | Observação |
|---|---|---|
| 1 — Análise e planejamento | Implementado | Análise dos 17 prints, arquitetura e protocolo. Ainda aguarda respostas às dúvidas D1–D13 |
| 2 — Comunicação (lado PC) | Validado | Pareamento, conexão e comandos básicos confirmados pelo usuário com o iPhone 11 real. 63 testes automatizados e autoteste 17/17 |
| 2 — Comunicação (lado iPhone) | Validado | Instalado com Sideloadly. Usuário confirmou pareamento, trackpad, rolagem, 3 botões e teclado funcionando |
| 3 — Interface principal | Implementado (0.2) | Barra de painéis, barra de digitação, avisos, ajustes. Aguarda teste no iPhone |
| 4 — Controles | Implementado (0.2) | Navegador, mídia, janelas, teclas auxiliares, modificadoras, energia. Lado PC testado no autoteste; aguarda teste no iPhone |
| 5 — Integração e testes | Em andamento | Testes automatizados no PC e no CI; roteiro de teste no iPhone na seção abaixo |
| 6 — Finalização | Em andamento | `ComandoPC.exe` único já gerado (CI: artefato `ComandoPC-windows-exe`). Faltam instalador, regra de firewall (rede privada) e assinatura de código |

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
| `ComandoPC.exe` em arquivo único, autocontido (win-x64, ~67 MB, sem instalar o .NET) | 6 | Em testes | Gerado e iniciado neste PC (inicializou e passou a vez para a instância aberta, código 0). Falta rodar num PC sem .NET |
| `key.char`: caractere pela tecla física do layout ativo (Shift/AltGr automáticos) | 0.2 | Implementado | Unitários + autoteste: `><?@][=/` no layout do PC: passou (10/12) |
| Teclado numérico, operadores, F1–F24, Ins/Del/Home/End/PgUp/PgDn, PrtSc, Pause, NumLock | 0.2 | Implementado | Autoteste: `12+3*,-/0` pelo teclado numérico: passou (10/12) |
| Modificadora travada pelo app (key.down/up) sem repetição em key.press | 0.2 | Implementado | Autoteste: Ctrl travado + A, Ctrl solto: passou (10/12) |
| Teclas globais de mídia, volume e navegador (VK_MEDIA_*, VK_VOLUME_*, VK_BROWSER_*) | 0.2 | Implementado | Unitários (mapeamento). Não testado com player real: o teste automático tocaria/alteraria o volume do usuário |
| Comandos de energia (`system.power`) com opção para desativar no PC | 0.2 | Implementado | Unitários com controlador falso (permitido, desativado, ação inválida). **Não executado de verdade** de propósito: desligaria o PC de teste |
| `hello` com versão do ComandoPC e do Windows | 0.2 | Implementado | Unitários (compatível com clientes antigos) |

## Funcionalidades — iPhone
| Módulo | Funcionalidade | Ref. | Estado |
|---|---|---|---|
| Conexão | Lista, descoberta Bonjour, adição manual pelo IP, pareamento por código, Keychain, fixação do certificado, reconexão automática, heartbeat | C04, C05, 4 | Validado pelo usuário no iPhone 11 (0.1) |
| Controle | Trackpad, barra de rolagem, 3 botões com segurar | C01 | Validado pelo usuário no iPhone 11 (0.1). Na 0.2 passam a usar os ajustes de sensibilidade/rolagem |
| Barra de digitação | Campo "Digite aqui…", teclado só abre ao tocar, envio incremental (só a diferença), acentos, Backspace, Enter, ocultar teclado, indicador de envio | 0.2 | Implementado. `TypingDiffTests` (CI). Falta teste no iPhone |
| Painel Navegador | Voltar, avançar, atualizar, parar, abas (nova, fechar, anterior, próxima, reabrir), endereço, nova janela, tela cheia, zoom, buscar | 0.2 | Implementado. Falta teste no iPhone |
| Painel Mídia | Teclas globais (play/pausa, faixas, parar, volume, mudo) + perfis YouTube/VLC/outro para avançar, velocidade, tela cheia e fechar | 0.2 | Implementado. Falta teste no iPhone. Limites em 04-limitacoes.md |
| Painel Janelas | Iniciar, área de trabalho, Alt+Tab com escolha, Win+Tab, minimizar/maximizar, Gerenciador de Tarefas, Explorador, Configurações, Pesquisa, Executar, notificações, captura, área de transferência | 0.2 | Implementado. Falta teste no iPhone |
| Painel Teclas | Esc, PrtSc, ScrLk, Pause, bloco de edição, setas, teclado numérico físico, F1–F12, Caps Lock, menu de contexto | 0.2 | Implementado. Falta teste no iPhone |
| Painel Atalhos | Ctrl, Shift, Alt, Win, AltGr travados com estado visível; atalhos prontos configuráveis; soltos ao desconectar/sair do app | 0.2 | Implementado. Falta teste no iPhone |
| Painel Energia | Bloquear, suspender, sair, reiniciar, desligar, cada um com confirmação | 0.2 | Implementado. Falta teste no iPhone |
| Ajustes | Conexão (auto conectar/reconectar, computadores pareados), Trackpad, Teclado e atalhos, Interface (tema, vibração, dicas, ordem dos painéis), Sistema e diagnóstico | 14, 0.2 | Implementado. `AppSettingsTests` (CI). Falta teste no iPhone |
| Pareamento por QR | Leitor de QR no iPhone + QR na janela do PC | 4.2 | Pendente |
| Lista de apps abertos com ícones, volume exato, área de transferência | C03, C07 | Pendente (exigem eventos do PC) |

## Testes executados
| Data | Teste | Resultado |
|---|---|---|
| 10/12/2026 | `dotnet test` — 36 testes (protocolo, pareamento, TLS ponta a ponta em loopback, revogação, queda, ociosidade, limite de tentativas) | 36/36 passaram |
| 10/12/2026 | `dotnet test` depois da camada Windows + autoteste `ComandoPC.TestClient selftest` | Não executado: bloqueado pelo Controle Inteligente de Aplicativos (L10) |
| 10/12/2026 | Mesmo teste, com o Controle Inteligente desativado pelo usuário | `dotnet test` 36/36. Autoteste 13/14: cliques falharam porque a janela de teste usava coordenadas com escala de DPI. Corrigido (janela PerMonitorV2 + checagem do cursor), resultado 14/14 |
| 10/12/2026 | App de bandeja `ComandoPC.exe` | Primeiro início falhou: "WindowStartupLocation" definido por estilo não é permitido no WPF. Corrigido. Assistente e janela de código conferidos em captura |
| 10/12/2026 | `dotnet test` após redigitação de código e vetores cruzados | 38/38 |
| 10/12/2026 | GitHub Actions: workflow **iOS** (macOS 15, XcodeGen, testes no simulador, build Release para iPhone sem assinatura) | Sucesso na primeira execução. Testes Swift passaram, incluindo os vetores HMAC iguais aos do PC. Artefato `ComandoPC-ipa` (~290 KB) gerado |
| 10/12/2026 | `dotnet test` com os comandos da 0.2 (key.char, energia, teclas de mídia, hello) | 63/63 |
| 10/12/2026 | Autoteste ponta a ponta 0.2 | 17/17. Ajustado o passo do cursor (começa no centro da tela; antes falhava quando o cursor estava na borda entre monitores) |
| 10/12/2026 | GitHub Actions iOS 0.2 (run 48559749349) | Sucesso: app compila, testes Swift passaram (TypingDiff, payloads novos, KeyCombo, AppSettings, vetores HMAC), IPA 0.2 gerado. Antes: 1 erro de isolamento de thread em teste e 1 expectativa errada em teste, corrigidos |
| 10/12/2026 | GitHub Actions Desktop 0.2 | Sucesso |

## Roteiro de teste no iPhone (0.2)
Para passar cada item de "Implementado" para "Validado". Antes: atualizar o ComandoPC do PC e reinstalar o app do iPhone.

1. **Barra de digitação** (Bloco de Notas aberto no PC): abrir o app e conectar, e o teclado **não** deve abrir sozinho. Tocar no campo e digitar `Olá, ação! Çé 100%`. Apagar 3 letras, digitar de novo, Enter. O texto no PC deve ser idêntico, sem letras duplicadas. Ocultar o teclado e tocar de novo no campo.
2. **Navegador** (Chrome/Edge): nova aba, endereço, digitar um site, Enter, voltar, avançar, atualizar, próxima/anterior aba, fechar aba, reabrir, tela cheia, zoom.
3. **Mídia**: vídeo do YouTube com o foco no player. Play/pausa, volume +/−, mudo, voltar/avançar, mais rápido/lento, tela cheia, fechar aba. Repetir no VLC com o perfil VLC.
4. **Janelas**: Iniciar, área de trabalho, Alt+Tab (tocar "Próxima" 2×, "Escolher"), apps abertos, minimizar, Gerenciador de Tarefas, Explorador, Win+V.
5. **Teclas**: no Bloco de Notas, teclado numérico (com e sem Num Lock), setas, Home/End, PgUp/PgDn, F5, Caps Lock.
6. **Atalhos**: travar Ctrl, tocar "C" no teclado (copia), conferir que Ctrl solta. Copiar/Colar/Desfazer prontos. Travar Shift e desligar o Wi-Fi do iPhone: no PC, o Shift deve ser solto.
7. **Energia**: Bloquear (confirmar), depois desligar a opção no PC e tentar de novo, e o iPhone deve mostrar o aviso de comando desativado. Suspender/reiniciar/desligar só quando puder.
8. **Ajustes**: mudar sensibilidade, tema claro, desligar vibração, esconder um painel e reordenar; fechar e abrir o app; tudo deve continuar como foi deixado. Sistema → conferir versão do ComandoPC e do Windows.
