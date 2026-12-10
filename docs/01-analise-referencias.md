# 01 — Análise das referências visuais

> Fonte: pasta `Prints/` (13 prints do iPhone, 4 prints do PC), recebidos em 10/12/2026.
> Medidas convertidas de pixels do print (739×1600 px) para pontos do iPhone 11 (414×896 pt), fator ≈ 1,785 px/pt. Valores aproximados.

## Observação sobre identidade

As referências são do aplicativo comercial **Remote Mouse**. Elas servem como referência concreta de **funcionalidade, organização e comportamento**. O nosso produto terá **nome, ícones e identidade visual próprios** (nome de trabalho: **ComandoPC**, que pode ser trocado). Não vamos reproduzir a marca, o logotipo nem os textos de marketing do app de referência.

## Identificadores dos prints

| ID | Arquivo | Conteúdo |
|----|---------|----------|
| C01 | `prints celular/… 07.23.47.jpeg` | Tela principal, desconectado, nenhum painel aberto |
| C02 | `… 07.23.47 (1).jpeg` | Tela principal + painel **Teclado** (teclado nativo do iOS) |
| C03 | `… 07.23.48.jpeg` | Tela principal + painel **Web/Navegador** |
| C04 | `… 07.23.48 (1).jpeg` | Tela **Conectar ao computador** (lista) |
| C05 | `… 07.23.48 (2).jpeg` | Diálogo **Digite o código ou a senha** |
| C06 | `… 07.23.48 (3).jpeg` | Conectado + painel **Multimídia** |
| C07 | `… 07.23.48 (4).jpeg` | Conectado + painel **Barra de tarefas** |
| C08 | `… 07.23.49.jpeg` | Conectado + painel **Fn / teclado numérico** |
| C09 | `… 07.23.49 (1).jpeg` | Conectado + painel **Ctrl / modificadoras** |
| C10 | `… 07.23.49 (2).jpeg` | Conectado + painel **Energia** |
| C11 | `… 07.23.49 (3).jpeg` | **Configurações** (parte 1) |
| C12 | `… 07.23.49 (4).jpeg` | **Configurações** (parte 2) |
| C13 | `… 07.23.49 (5).jpeg` | **Configurações** (parte 3) |
| P01 | `prints pc/… 071835.png` | Assistente de configuração, passo 1 (boas-vindas) |
| P02 | `… 071844.png` | Assistente, passo 2 (conecte seu telefone) |
| P03 | `… 071853.png` | Assistente, passo 3 (funciona em segundo plano / bandeja) |
| P04 | `… 072128.png` | Janela **Código de Conexão** (código de 6 dígitos) |

---

## Análise individual

### C01 — Tela principal (desconectado, sem painel)
**Finalidade:** tela central de controle. O trackpad ocupa quase toda a tela.

Componentes, de cima para baixo:
1. **Fundo**: degradê desfocado (laranja no canto superior esquerdo, verde-azulado, roxo, preto). É o "papel de parede" escolhido em Configurações → Aparência (C13). A área inteira do fundo é o **trackpad**.
2. **Pílula de status** (y ≈ 108–148 pt, margem lateral ≈ 10 pt, ~40 pt de altura, cantos ≈ 8 pt, fundo cinza translúcido):
   - ícone de monitor com "x" + texto **"Não conectado"**, centralizados;
   - **chevron ">"** à direita, o que indica que tocar abre a tela de conexão (C04).
3. **Barra de rolagem vertical** à direita (~55 pt de largura), com degradê cinza claro, seta **^** no topo e seta **v** na base. Ocupa toda a altura do trackpad.
4. **Botões do mouse** (≈ 52 pt de altura, espaçamento ≈ 3 pt): **esquerdo** largo (~176 pt), **central** estreito (~50 pt), **direito** largo (~176 pt). Cinza-escuro, sem rótulo.
5. **Barra de painéis** (inferior): ícones `≡`, `▶` (multimídia), janela (barra de tarefas), globo (web), teclado, `Fn`, e uma seta `▸` que indica que há mais ícones (rolagem horizontal; ver C08).

Estados: nenhum ícone em destaque, ou seja, nenhum painel está aberto.

### C02 — Painel Teclado
- O ícone de teclado fica **verde** (estado ativo).
- O **teclado nativo do iOS** aparece em português ("espaço", "retorno"), com a barra de sugestões (3 segmentos vazios) acima dele.
- O trackpad **encolhe**: os botões do mouse e a barra de painéis sobem e ficam logo acima do teclado. O trackpad e a rolagem continuam utilizáveis.
- Há um banner de anúncio (Binance) no topo. **Excluído:** é publicidade do app de referência, não uma funcionalidade.
- Implicação: digitar no iOS envia para o PC. A barra de sugestões/autocorreção deve ser **desativada** para que cada tecla seja enviada imediatamente.

### C03 — Painel Web / Navegador
Ícone do globo verde. Grade de 2 linhas × 5 colunas de ícones brancos:
- Linha 1: **← Voltar**, **→ Avançar**, **nova aba** (quadrado com "+"), **quadrado com cantos** (provavelmente tela cheia; ver dúvida D5), **fechar aba** (quadrado com "x" vermelho).
- Linha 2: **zoom −**, **zoom +**, **atualizar** (↻), **página inicial** (casa), **nova janela** (janela com "+").
- **Favoritos** em "chips" arredondados com ícone de marcador: *Youtube*, *Netflix*, *Facebook*. Tocar abre o site no PC.
- Botão circular com **lápis**, para editar os favoritos.

Faltam em relação à especificação (vamos adicionar): interromper carregamento, alternar abas, focar barra de endereço.

### C04 — Conectar ao computador
- Barra de navegação: **"<" verde** (voltar), título **"Conectar ao computador"**, **"+" verde** (adicionar manualmente).
- Seção **Wi-Fi** (ícone), com o item **ícone de monitor verde + nome do PC**. O nome exibido é o do computador do usuário, o que confirma a descoberta automática na rede.
- Seção **Bluetooth** (ícone), vazia.
- Fundo escuro (#1C1C1E, padrão do modo escuro do iOS) com divisórias finas.

### C05 — Código de pareamento
Alerta nativo do iOS sobre a C04: **"Digite o código ou a senha"**, um campo de texto, e os botões **Cancelar** / **OK**. Corresponde ao código de 6 dígitos da P04.

### C06 — Painel Multimídia (conectado)
- A pílula de status mostra o **estado conectado**: ícone de monitor com "✓" + **nome do PC + "·"** + **ícone do app em primeiro plano** + **título da janela ativa** (no print, uma aba do Google Chrome). Ou seja, o PC envia ao celular a janela ativa em tempo real.
- **Controle circular** (anel, ~190 pt de diâmetro): **+** em cima, **−** embaixo (volume), **◀◀** à esquerda, **▶▶** à direita, e um botão central **▶❙❙** (reproduzir/pausar).
- Coluna direita com 3 botões circulares: **lista** (ver D4), **parar** (■) e **x vermelho** (fechar player).
- Faltam em relação à especificação (vamos adicionar): mudo, velocidade de reprodução +/−, tela cheia.

### C07 — Painel Barra de tarefas
- Uma "prateleira" em perspectiva com os **ícones reais dos aplicativos da barra de tarefas do PC** (Chrome, Edge, um app azul, Explorador de Arquivos, um item pequeno, um app com janela azul, Claude).
- **Ponto abaixo do ícone** = app com janela aberta (Chrome, um app azul e Claude têm ponto; os outros estão apenas fixados).
- Implicação técnica: o PC precisa enviar a lista de apps (fixados e abertos) **com os ícones**, e tocar num ícone ativa/abre o app.

### C08 — Painel Fn / teclado numérico
A barra de painéis rolou para a **segunda página**: `≡`, `◂` (voltar à página 1), teclado, **Fn (verde)**, Ctrl, energia (⏻), área de transferência (📋).

Grade de teclas (≈ 49×39 pt, espaçamento ≈ 6 pt), com disposição de teclado físico:
| | | | | | | |
|---|---|---|---|---|---|---|
| Esc | Tab | **FN/NUM** (alternador) | F1 / ← | F2 / ÷ | F3 / * | − |
| Insert | Home | PgUp | F4 / 7 | F5 / 8 | F6 / 9 | + |
| Delete | End | PgDn | F7 / 4 | F8 / 5 | F9 / 6 | = |
| | ↑ | | F10 / 1 | F11 / 2 | F12 / 3 | enter/return (2 linhas de altura) |
| ← | ↓ | → | 0 (largura dupla) | | . | |

- As teclas são **duplas**: rótulo da tecla F no canto superior esquerdo e do numérico no canto inferior direito. O alternador **FN/NUM** decide o que é enviado (o "NUM" verde indica o modo numérico ativo).
- Faltam em relação à especificação (vamos adicionar): **Print Screen, Pause/Break, Num Lock**.

### C09 — Painel Ctrl / modificadoras
Uma linha com: **Shift**, **Ctrl**, **Windows** (logo), **Alt** e 3 ícones de janela (ver D3).
- Faltam em relação à especificação: AltGr, atalhos prontos (Ctrl+C/V/X/Z/A, Alt+Tab, Alt+F4, Win+D, Win+E, Shift+Delete) e indicação visual de tecla presa.

### C10 — Painel Energia
Grade 2×2 com ícone grande + rótulo: **Desligar**, **Repouso**, **Reiniciar**, **Encerrar sessão**.
- Falta em relação à especificação (vamos adicionar): **Bloquear**. Também vamos adicionar a **confirmação** antes de executar.

### C11 — Configurações (1)
- Barra: "<" verde, título **Configurações**. **Barra inferior de abas** com engrenagem (configurações) e "?" (ajuda).
- **Conta**: "Criar conta ou entrar" e "Remote Mouse PRO / TESTE GRÁTIS". **Excluídos**: exigem servidor externo ou assinatura, o que vai contra a seção 4.5 da especificação.
- **Interface**:
  - *Personalizar painéis* › (ordenar e ocultar painéis);
  - *Botões do mouse* (interruptor: mostrar ou ocultar os 3 botões);
  - *Botão Gyro Mouse*: "Mova o cursor inclinando o celular";
  - *Controle com uma mão* (ver D7);
  - *Modo canhoto*: "Inverter layout e controles".
- **Touchpad**: *Velocidade do movimento* (controle deslizante Devagar ↔ Rápido, "Sensibilidade do movimento do dedo").
- Estilo: lista agrupada no modo escuro, interruptores e controles deslizantes **verdes** (#7AC943 aprox.).

### C12 — Configurações (2)
- *Velocidade de rolagem* (controle deslizante, "Resposta do conteúdo ao deslizar").
- *Direção de rolagem: Natural* (interruptor).
- *Travar botões do mouse*: "Segure 1 s para mantê-lo pressionado e arrastar".
- *Avançado* › (conteúdo desconhecido; ver D8).
- **Entrada**: *Mostrar feedback de entrada* (D9); *Buffer do teclado*, "Armazenar entrada e pressionar Enter para enviar"; *Modificador ao tocar*, "Toque para enviar; segure para ativar".
- **Geral**: *Usar botões de volume*, "Controlar volume do PC com botões do celular"; *Sons de toque*.

### C13 — Configurações (3)
- *Reconexão automática*: "Reconectar ao último computador ao iniciar".
- *Lembrar código de conexão*. **Substituído** no nosso projeto pelo token de dispositivo após o pareamento (ver o documento de protocolo), que é mais seguro e cumpre a seção 4.3 da especificação.
- *Desativar repouso de tela*; *Bloquear modo retrato*.
- **Aparência**: *Tema* (valor "Padrão do sistema" ›) e uma **grade de papéis de parede** 4×2 (degradê padrão com ✓, pinturas clássicas, padrões, vidro quebrado, água).
- Item cortado na base, provavelmente "Papel de parede de fotos" › (escolher uma foto da galeria; D10).

### P01 — Assistente, passo 1
Janela pequena (~455×390), título "Assistente de configuração". Ilustração de linhas verdes (notebook com o ícone do app), **"Bem-vindo ao …"**, texto explicativo, paginador de 3 pontos e o botão azul **Próximo**.

### P02 — Assistente, passo 2
Ilustração notebook ↔ celular (Wi-Fi e Bluetooth). **"Conecte seu telefone"**: "mesma rede", "abra o app". Link para baixar o app. Botões **Voltar** / **Próximo**.
- No nosso projeto, o link de download será substituído pelo **QR Code de pareamento** e por instruções de instalação.

### P03 — Assistente, passo 3
Ilustração da **bandeja do sistema** com o ícone do app destacado. **"… funciona em segundo plano"**: "Você pode encontrá-lo a qualquer momento na bandeja do sistema". Botões **Voltar** / **Concluído**.

### P04 — Janela Código de Conexão
Título com o ícone do app, "Código de Conexão". **"Digite este código no seu telefone"**, código grande e espaçado (**8 1 5 8 0 9**, 6 dígitos), nota explicativa, botão azul **Concluído** e o link **"Gerar Novo Código"**.
- Vamos adicionar: **QR Code**, **contagem regressiva** da validade e o estado das tentativas.

---

## Visão consolidada: telas e componentes

### iPhone
| Tela / painel | Origem | Componentes |
|---|---|---|
| **Conectar ao computador** (tela inicial) | C04, C05 | Lista Wi-Fi (descobertos + salvos, com estado), botão "+" (IP/porta manual), atualizar busca, **novo pareamento** (código ou QR), diálogo do código, estado vazio com orientações |
| **Controle principal** | C01 | Fundo/trackpad, pílula de status (PC + janela ativa), barra de rolagem, 3 botões do mouse, barra de painéis rolável |
| Painel **Multimídia** | C06 | Anel (vol+/vol−/◀◀/▶▶/▶❙❙), lista, parar, fechar + (adição) mudo, velocidade ±, tela cheia |
| Painel **Barra de tarefas** | C07 | Prateleira com ícones reais, indicador de app aberto + (adição) Iniciar, Área de trabalho, Alternar janelas, Gerenciador de tarefas, mostrar/ocultar barra |
| Painel **Web** | C03 | Grade 2×5 + favoritos editáveis + (adição) parar, alternar aba, barra de endereço |
| Painel **Teclado** | C02 | Teclado nativo do iOS (+ barra auxiliar: Esc, Tab, Enter, Backspace, Delete, Caps Lock) |
| Painel **Fn / Numérico** | C08 | Grade com teclas duplas e alternador FN/NUM + (adição) PrtSc, Pause, NumLock |
| Painel **Modificadoras** | C09 | Shift, Ctrl, Win, Alt, 3 ações de janela + (adição) AltGr, atalhos prontos |
| Painel **Energia** | C10 | Desligar, Repouso, Reiniciar, Encerrar sessão + (adição) Bloquear, com confirmação |
| Painel **Área de transferência** | C08 (ícone) | Conteúdo não mostrado nos prints (D2) |
| **Configurações** | C11–C13 | Categorias da seção 14 da especificação + as opções dos prints |
| **Ajuda** | C11 (aba "?") | Conteúdo não mostrado (D11) |

### PC (Windows)
| Tela | Origem | Componentes |
|---|---|---|
| Assistente de primeira execução (3 passos) | P01–P03 | Boas-vindas, conectar telefone (+QR), funcionamento na bandeja |
| Janela de código de conexão | P04 | Código de 6 dígitos, QR, validade, "Gerar novo código", Concluído |
| Ícone na bandeja + menu | P03 | Estado, código de pareamento, dispositivos, iniciar/parar/reiniciar serviço, configurações, sair |
| Configurações / diagnóstico | Especificação, seção 14 | Iniciar com o Windows, nome, porta, dispositivos autorizados (revogar), logs, versão |

### Linguagem visual observada (base para a nossa identidade)
- Modo escuro predominante. Painéis em cinza-grafite (~#26292C), teclas ~#3A3E42, texto branco/cinza-claro.
- Uma **cor de destaque** para o estado ativo (verde nos prints). Vamos definir uma cor própria.
- Ícones de traço simples e monocromáticos. Vermelho só para ações destrutivas (fechar).
- O trackpad usa o papel de parede como fundo; os controles ficam sobre ele com transparência.
- Painéis abrem **sob** os botões do mouse e **empurram** o trackpad para cima (o trackpad encolhe, não fica coberto).

---

## Exclusões justificadas
| Elemento | Motivo |
|---|---|
| Banner de anúncio (C02, C03, C06–C10) | Publicidade do app de referência, não é funcionalidade |
| Conta / login, assinatura PRO (C11) | Exigiria servidor externo ou pagamento; a especificação (4.5) pede somente rede local |
| "Lembrar código de conexão" (C13) | Substituído por credencial de dispositivo no Keychain (mais seguro e atende 4.3) |
| Link "Baixar o app" (P02) | Será substituído por instruções e QR de pareamento |
| Seção **Bluetooth** (C04) | **Limitação técnica**: o iOS não permite que um app funcione como teclado/mouse Bluetooth (HID) para o PC. Um canal BLE próprio seria possível, mas é lento para o mouse e exige um driver/serviço BLE no PC. Proposta: deixar para uma evolução futura; Wi-Fi local primeiro |

---

## Dúvidas registradas (não inventar comportamento)
| # | Dúvida | Proposta provisória |
|---|---|---|
| D1 | O que faz o ícone `≡` no início da barra de painéis? | Abrir menu/configurações. **Confirmar** |
| D2 | O que contém o painel **Área de transferência** (📋)? | Enviar texto do celular para o PC e ler o texto copiado no PC. **Confirmar** |
| D3 | Os 3 ícones de janela no painel Ctrl (C09) | Provavelmente Visão de tarefas (Win+Tab), Explorador (Win+E) e Mostrar área de trabalho (Win+D). **Confirmar** |
| D4 | Multimídia: ◀◀/▶▶ são faixa anterior/próxima ou retroceder/avançar no tempo? O que faz o ícone "lista"? O "x" fecha qual janela? | ◀◀/▶▶ = faixa anterior/próxima (teclas multimídia globais); toque longo = buscar no tempo. Lista = **dúvida**. X = fechar a janela ativa (Alt+F4) com confirmação. **Confirmar** |
| D5 | Web: o ícone de "quadrado com cantos" é tela cheia (F11)? | Sim, F11 provisoriamente |
| D6 | Fn/NUM: o que a tecla "F1 / ←" envia no modo numérico? E a tecla "="? | ← = Backspace; "=" envia o caractere "=" |
| D7 | "Controle com uma mão": o que muda exatamente? | Provavelmente aproxima os controles do polegar. **Confirmar** |
| D8 | Conteúdo de "Avançado" (C12) | Não visível. Proposta: aceleração do cursor e gestos |
| D9 | "Mostrar feedback de entrada": o que é exibido? | Eco visual do toque/tecla enviada. **Confirmar** |
| D10 | Item cortado no fim de Aparência | Provavelmente "Papel de parede de fotos" (foto da galeria) |
| D11 | Conteúdo da aba "?" (Ajuda) | Não visível. Proposta: guia rápido de gestos e solução de problemas |
| D12 | Barra de tarefas: tocar num app aberto **minimiza** se ele já estiver em primeiro plano (como no Windows)? Toque longo faz algo? | Imitar o Windows: ativar ou minimizar. **Confirmar** |
| D13 | Quais opções existem em "Tema"? | Sistema / Claro / Escuro |
