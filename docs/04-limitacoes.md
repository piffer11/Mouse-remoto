# 04 — Limitações conhecidas e alternativas

Limites técnicos encontrados na v0.2. Para cada um: o problema, a consequência e o caminho adotado.

## Teclado

| # | Limitação | Consequência | Alternativa adotada |
|---|---|---|---|
| K1 | O campo de digitação do iPhone e o cursor do PC só ficam alinhados se o cursor estiver no fim do texto | Mover o cursor no meio do campo faria o PC apagar o trecho errado | O cursor do campo fica preso no fim. A edição no meio do texto é feita com as setas do painel Teclado |
| K2 | O PC não sabe o que já estava escrito antes de a barra ser usada | Apagar além do que foi digitado pela barra apaga texto que já existia no PC | É o mesmo comportamento de um teclado físico: Backspace no campo vazio continua apagando no PC, de propósito |
| K3 | Emojis compostos (ex.: 👍🏽) são um caractere no iPhone, mas várias unidades no Windows | Um Backspace pode apagar só parte do emoji em alguns programas | Sem solução genérica: depende do programa no PC |
| K4 | Com correção automática ligada, o iOS troca palavras depois de digitadas | O PC recebe Backspace + a palavra corrigida (o resultado final é igual ao campo) | Correção automática vem desligada; pode ser ligada em Ajustes → Teclado |
| K5 | Com Ctrl/Alt/Win travados, texto Unicode não forma atalho | Digitar "c" com Ctrl travado não copiaria | Nesses casos o iPhone envia a tecla física (`key.press` / `key.char`) e o caractere não fica no campo |
| K6 | Não existe tecla "Fn" no Windows: ela é tratada pelo firmware do teclado físico | Não dá para simular Fn | As funções que a Fn costuma dar (mídia, volume, F1–F12) estão nos painéis Mídia e Teclas |
| K7 | Teclas mortas (´ ~ ^) do layout ABNT2 | Enviadas como texto Unicode, não dependem do layout e funcionam. Via `key.char`, a tecla morta espera a próxima letra | `key.char` só é usado para atalhos; o texto vai por `key.text` |

## Janelas e sistema

| # | Limitação | Consequência | Alternativa adotada |
|---|---|---|---|
| S1 | O Windows ignora Win + L enviado por programas | Bloquear pelo atalho não funcionaria | Bloquear usa `LockWorkStation` (painel Energia) |
| S2 | UIPI: um programa comum não envia teclas para janelas abertas como administrador | Gerenciador de Tarefas elevado, instaladores e prompts do UAC não recebem comandos | O ComandoPC não pede administrador (regra do projeto). Limitação mostrada nas dicas do painel Janelas |
| S3 | A tela de bloqueio e o UAC rodam numa área de trabalho segura | Não dá para digitar a senha do Windows pelo iPhone | Nenhuma: é uma proteção do Windows |
| S4 | `SetSuspendState` suspende ou hiberna conforme a configuração de energia do PC | Em PCs com hibernação forçada, "Suspender" pode hibernar | Documentado. A conexão cai e o iPhone tenta reconectar ao voltar |
| S5 | Depois de desligar, o PC não pode ser ligado pelo iPhone | Wake-on-LAN exigiria configuração na BIOS e na placa de rede | Fora do escopo da v0.2. A confirmação de desligar avisa |
| S6 | Alt + Tab precisa que Alt fique pressionado enquanto se escolhe | — | O painel Janelas segura Alt, envia Tab a cada toque e solta Alt ao tocar em "Escolher" ou após 1,6 s sem toques |

## Mídia e navegador

As teclas globais do Windows (play/pausa, anterior, próxima, parar, volume, mudo e voltar/avançar do navegador) funcionam com qualquer player que as aceite: YouTube no Chrome/Edge/Firefox, Spotify, VLC, Filmes e TV, Windows Media Player.

Velocidade, avançar/voltar alguns segundos, tela cheia e fechar **não têm tecla global**. Cada player usa atalhos próprios, por isso o painel Mídia tem perfis:

| Ação | YouTube / navegador | VLC | Outro player |
|---|---|---|---|
| Voltar / avançar | ← / → (5 s) | Alt + ← / Alt + → (10 s) | ← / → |
| Mais lento / mais rápido | Shift + , / Shift + . (`<` `>`) | `[` / `]` | Não oferecido: sem atalho padrão |
| Velocidade normal | — (não há atalho no YouTube) | `=` | — |
| Tela cheia | F | F | F11 |
| Fechar | Ctrl + W (fecha a aba) | Ctrl + Q | Alt + F4 |

Requisitos e limites:
- O player precisa estar em **primeiro plano** e com o foco (no navegador, clique uma vez no vídeo com o trackpad).
- Netflix, Prime Video e outros sites usam atalhos diferentes; o perfil "YouTube" pode não funcionar neles para velocidade.
- Os caracteres `<` `>` `[` `]` são enviados pela tecla física do layout do PC (`key.char`), o que funciona em ABNT2, US e outros layouts.
- Saber qual player está em primeiro plano exigiria ler as janelas do PC (evento `state.foreground`, planejado). Por enquanto o perfil é escolhido no iPhone e fica salvo.

O painel Navegador usa os atalhos padrão do Windows (Alt + ←, F5, Ctrl + T, Ctrl + L…), aceitos por Chrome, Edge, Firefox e Opera.

## Conexão

| # | Limitação | Consequência | Alternativa adotada |
|---|---|---|---|
| C1 | O iOS encerra conexões de rede de apps em segundo plano | Ao sair do app, a sessão fecha | O app envia "bye", solta as teclas travadas e reconecta sozinho ao voltar |
| C2 | Por segurança, teclas presas são soltas após 30 s sem comandos | Uma modificadora travada e esquecida é solta pelo PC | O iPhone solta antes (27 s) e atualiza a tela |
| C3 | Sem Mac, o app só é compilado no GitHub Actions e instalado com Sideloadly | Cada versão nova exige reinstalar; com Apple ID gratuito, o app expira em 7 dias | Documentado no README |
