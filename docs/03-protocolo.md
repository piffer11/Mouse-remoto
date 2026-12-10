# 03 — Protocolo de comunicação (rascunho v1)

> Estado: **rascunho**. Vai ser fechado e validado na Etapa 2, com o servidor e o cliente de teste.

## 1. Transporte
- **TCP + TLS 1.2/1.3**. Porta padrão **47800**, configurável. Escuta apenas em interfaces de rede local. Nenhuma porta é exposta à internet (sem UPnP).
- `TCP_NODELAY` ativado nos dois lados, para baixa latência.
- **Quadro (frame)**: 4 bytes big-endian com o tamanho + JSON UTF-8. Tamanho máximo de **256 KiB** (ícones da barra de tarefas). Um quadro maior ou com JSON inválido encerra a sessão.
- **Certificado do PC**: ECDSA P-256 autoassinado, gerado na primeira execução. A chave privada fica protegida com DPAPI. A impressão digital (SHA-256) identifica o PC.

## 2. Descoberta
- Serviço mDNS: `_comandopc._tcp.local`, com o nome do PC.
- Registro TXT: `id=<uuid do servidor>`, `v=1`, `fp=<16 primeiros hex do SHA-256 do certificado>`.
- O iPhone associa um PC salvo pelo `id` (e não pelo IP, que pode mudar com DHCP).
- Alternativa: o usuário informa IP e porta manualmente (botão "+").

## 3. Envelope de mensagem
```json
{ "v": 1, "id": 42, "t": "mouse.move", "p": { "dx": 3.5, "dy": -1.0 } }
```
- `v` versão do protocolo · `id` sequência (para respostas e diagnóstico) · `t` tipo (lista fechada) · `p` carga útil validada por tipo.
- Um tipo desconhecido ou uma carga inválida recebem a resposta `error {code}` e são **ignorados**. Nunca executam ação.

## 4. Handshake
1. O cliente conecta via TLS.
   - Se o PC já estiver pareado, o cliente **fixa** a impressão digital salva e recusa qualquer outra.
2. Servidor → `hello { serverId, name, version, nonce, appVersion?, os? }`. `appVersion` (versão do ComandoPC) e `os` (versão do Windows) existem a partir da 0.2 e servem só para o diagnóstico do iPhone.
3. Cliente → uma das opções:
   - `auth { deviceId, mac }`;
   - `pair.begin` (opcional): o PC abre a janela com o código e responde `pair.ready { expiresInSeconds }`. Depois disso, o cliente tem até 120 s para enviar `pair.request` na mesma conexão;
   - `pair.request { method: "code"|"qr", deviceName, clientNonce, proof }`.

Provas (implementadas em `ComandoPC.Protocol/Proofs.cs`, HMAC-SHA256):
- `proof = HMAC(chave, "comandopc-pair-v1" ‖ 0x00 ‖ fingerprint ‖ serverNonce ‖ clientNonce)`. A chave é o código em UTF-8 ou o segredo do QR.
- `mac = HMAC(deviceSecret, "comandopc-auth-v1" ‖ 0x00 ‖ fingerprint ‖ serverNonce)`.
4. Servidor → `auth.ok { session }` ou `auth.fail { reason, retryAfter }`.

Nenhum comando de controle é aceito antes de `auth.ok`.

## 5. Pareamento
### Código (P04 / C05)
- 6 dígitos, gerados com RNG criptográfico, válidos por **120 s**, no máximo **5 tentativas**. Depois disso, o código é descartado e há uma espera de 30 s.
- `proof = HMAC-SHA256(código, fingerprint ‖ nonce ‖ clientNonce)`. O código nunca trafega em claro e fica vinculado ao certificado que o iPhone está vendo.
- Ao validar, o PC mostra **"Permitir o dispositivo '<nome>'?"** e aguarda confirmação.
- **Risco residual (documentado):** um atacante ativo na mesma rede **exatamente durante o pareamento** poderia se passar pelo PC e descobrir o código por força bruta (10⁶ possibilidades). A confirmação no PC e a validade curta reduzem esse risco; o **QR elimina** o problema.

### QR Code (recomendado)
- Conteúdo: `comandopc://pair?h=<ip>&p=<porta>&id=<serverId>&fp=<sha256 completo>&s=<segredo 128 bits>`.
- O iPhone fixa `fp` antes de conectar, o que impede um intermediário (MITM). `proof = HMAC(s, …)`.

### Resultado
- O servidor gera `deviceId` (UUID) e `deviceSecret` (32 bytes aleatórios) e responde `pair.ok { deviceId, deviceSecret, fingerprint }`.
- iPhone: salva `{serverId, fingerprint, deviceId, deviceSecret}` no **Keychain**.
- PC: salva `{deviceId, nome, deviceSecret, criadoEm, últimoUso}`, cifrado com **DPAPI**.
- Revogar = apagar o registro no PC (e/ou no iPhone). A sessão ativa daquele dispositivo é encerrada na hora.

## 6. Sessão, heartbeat e segurança das teclas
- `ping`/`pong` a cada 2 s. Sem tráfego por 6 s = sessão encerrada.
- O servidor registra **todas as teclas e botões pressionados** pela sessão. Quando a sessão termina (por qualquer motivo), ele **solta tudo** (`key.up`/`mouse.up`). Assim, um Ctrl ou um clique não fica preso após uma queda.
- "Cão de guarda": teclas e botões segurados são soltos após 30 s sem nenhum comando da sessão (pings não contam). O iPhone solta as próprias modificadoras travadas aos 27 s, para a tela não mostrar um estado que o PC já desfez.
- Uma sessão ativa por dispositivo. Uma nova conexão do mesmo dispositivo substitui a anterior.
- O cliente reconecta com recuo exponencial (0,5 s → 8 s) e mostra o estado na pílula.

## 7. Catálogo de comandos (cliente → servidor)
Implementados (v0.2):

| Tipo | Carga | Execução no Windows |
|---|---|---|
| `mouse.move` | `dx, dy` (float, limitado ±2000) | SendInput MOUSEEVENTF_MOVE (sensibilidade e aceleração calculadas no iPhone) |
| `mouse.button` | `button: left/right/middle`, `action: click/down/up/double` | SendInput |
| `mouse.scroll` | `dy`, `dx` (unidades de roda, fracionárias acumuladas) | MOUSEEVENTF_WHEEL / HWHEEL |
| `key.text` | `text` (≤ 512 caracteres) | KEYEVENTF_UNICODE, caractere por caractere (independe do layout) |
| `key.press` | `key` (lista fechada), `mods[]` | Pressiona as modificadoras → tecla → solta na ordem inversa. Modificadoras já seguradas pela sessão não são repetidas |
| `key.down` / `key.up` | `key` | Modificadoras travadas pelo app (Shift/Ctrl/Alt/Win/AltGr) e o alternador Alt+Tab |
| `key.char` (0.2) | `text` (1 caractere UTF-16), `mods[]` | Tecla **física** que produz o caractere no layout da janela em primeiro plano (VkKeyScanEx), com Shift/Ctrl/Alt quando o layout exige. Usado para atalhos de players (`>` `<` `[` `]` `=`) e para letras com Ctrl/Alt/Win travados. Sem tecla no layout → `error unmapped_char` |
| `system.power` (0.2) | `action: lock/sleep/logoff/restart/shutdown` | `LockWorkStation`, `SetSuspendState`, `ExitWindowsEx(EWX_LOGOFF)`, `shutdown.exe /r` e `/s`. Executado 0,4 s depois de aceito (para a resposta sair antes). Recusado com `error power_disabled` se a opção estiver desligada no PC |

Nomes de tecla aceitos por `key.press`: letras, dígitos, `f1`–`f24`, `enter backspace delete tab escape space capslock insert home end pageup pagedown up down left right printscreen pause numlock scrolllock contextmenu`, teclado numérico (`num0`–`num9 numadd numsubtract nummultiply numdivide numdecimal numenter`), `plus minus comma period`, modificadoras e, desde a 0.2, as teclas globais `mediaplaypause medianext mediaprevious mediastop volumeup volumedown volumemute browserback browserforward browserrefresh browserstop browserhome browsersearch`.

**Decisão da 0.2:** os comandos agregados planejados (`media`, `browser`, `system`) não foram criados. Cada botão do iPhone envia a tecla ou o atalho real do Windows com `key.press`/`key.char`. Assim o PC continua com uma lista fechada e pequena de ações, e o mapeamento de cada botão fica visível e testável. O preço é que os atalhos dependentes de player ficam no iPhone, organizados por perfil (ver 04-limitacoes.md).

Planejados (ainda não implementados): `volume.set` (Core Audio), `browser.open`, `taskbar.list`/`taskbar.activate` (ícones dos apps abertos), `clipboard.set`/`clipboard.get`.

Erros de comando (`error {code, refId}`) não encerram a sessão: `unknown_type` (PC de versão anterior), `invalid_payload`, `unmapped_char`, `power_disabled`, `execution_failed`. O iPhone mostra um aviso para cada um.

## 8. Eventos (servidor → cliente)
| Tipo | Carga |
|---|---|
| `state.foreground` | `title`, `appName`, `iconPng?`: alimenta a pílula de status (C06) |
| `taskbar.items` | lista `{itemId, name, iconPng, running}` |
| `volume.state` | `level`, `muted` |
| `error` | `code`, `refId` |
