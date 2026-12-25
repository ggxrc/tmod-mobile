---
phase: "06"
slug: "final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou"
status: approved
shadcn_initialized: false
preset: none
created: "2026-12-25"
---

# Fase 06 — Contrato visual e de interação da v1

O alvo é o mod cliente de tModLoader 1.4.4.9+2026.10.3.1. O usuário aprovou a composição Mobile 1.4.6.2 como referência. F1–F6 e V1–V9 remetem às medições e amostras de `06-RESEARCH.md`. As medidas de execução abaixo são padrões de projeto, sujeitos à área segura e aos perfis salvos.

**Decisões do usuário nesta fase**

1. Aplicar o layout do vídeo a quem ainda não configurou os controles. A barra começa expandida em duas colunas de cinco, poções à esquerda e ações ao redor dos dois analógicos. Preservar perfis e configurações anteriores. Essa decisão atualiza o posicionamento de 02 D-09, D-11 e D-12.
2. No inventário comum, manter movimento e ações contextuais como no vídeo, sem ataques acidentais. Essa exceção a HUD-07 e 02 D-16 vale apenas para o inventário comum. Baú, loja, diálogos, modais, chat, mapa, menu e editor continuam sem controles de combate.

As demais decisões vêm de `REQUIREMENTS.md`, dos contextos 02–05 e de `02-UI-SPEC.md`. Não há CONTEXT separado desta fase. As telas sem amostra direta seguem os requisitos e exigem teste no cliente.

## Design System

| Property | Value |
|---|---|
| Tool | none |
| Preset | not applicable |
| Component library | Sistema manual do mod em FNA, `SpriteBatch`, `HudAtlas`, `HudAtlasMap` e `MobileHudRenderer` |
| Icon library | Glifos autorais de `Assets/Textures/MobileHudAtlas.png` e ícones de `TextureAssets` disponíveis em execução |
| Font | `FontAssets.MouseText.Value` com sombra ou contorno. Conservar fonte, idioma, tema e conteúdo das telas nativas preservadas. |

**VISL-01.** Ampliar o atlas único pelo gerador existente. Usar painéis em nove partes com cantos em degraus, contorno escuro, bisel claro superior e interior azul. Conservar bordas de espessura constante ao esticar o centro. Incluir glifos de abas e comandos ausentes, ponteiro e anel radial. Manter dois pixels transparentes entre recortes, `SamplerState.PointClamp`, coordenadas finais inteiras e restauração do lote em caso de erro. Zero `MagicPixel`, inclusive no diagnóstico. Nenhum recorte de APK, anexo, áudio, logotipo ou cenário reproduzido no projeto.

**Hierarquia.** No jogo, deixar o personagem e o centro livres. O destaque principal da interface é a ação em curso, seguida pela seleção, depois pelos atalhos em repouso. Nos painéis, destacar primeiro o título, depois o item ou valor ativo e por último as ações fixas. Mostrar erros junto ao alvo e manter o caminho de volta visível. Um ícone isolado sempre tem nome localizado mostrado no foco, no toque ou na seleção do editor, sem exigir um clique adicional.

## Spacing Scale

| Token | Value | Usage |
|---|---|---|
| xs | 4px | Separação de células e detalhes de bisel |
| sm | 8px | Ícone e texto, ações vizinhas |
| md | 16px | Recuo de linha, grade inicial do editor |
| lg | 24px | Margem interna de painel |
| xl | 32px | Intervalo entre grupos |
| 2xl | 48px | Comando compacto |
| 3xl | 64px | Altura de ação principal |

Escala herdada de 02. Unidades lógicas em 1080p. Usar `s = CoordinateMapper.ComputeResponsiveScale(altura)` para painéis e `h = s × ControlsScale` para controles da HUD, com fator configurado de 0,75 a 1,75 e padrão 1,30. Multiplicar uma só vez. Medidas abaixo com sufixo s ou h indicam esse produto. Em 2400×1080 com margens de 4% e 3%, `CurrentSafeArea` tem origem (96, 32,4) e tamanho 2208×1015,2.

- Exceção ergonômica de 02. Alvo mínimo de 44s por eixo, inclusive setas, ícones, fechar, trilha de ajuste e abas. Para círculos usar o diâmetro. A arte pode ser menor. Espessura de um texel, medições da referência e dimensões de controles não são novos intervalos de espaçamento.
- Calcular uma vez por quadro a geometria de desenho e toque, incluindo perfil, escala, recorte e visibilidade. Usar pixels de tela na camada própria, converter para UI nativa somente na fronteira. Testar o retângulo inteiro ou o círculo real, inclusive a margem tátil. Encostar bordas sem dividir o mesmo ponto entre dois alvos.
- Priorizar área segura, alvos distintos e acesso às ações. Transladar grupos inteiros para dentro da área, compactar até o mínimo e redistribuir quando necessário. Reservar recursos nativos, recortes, minimapa e barras fixas antes de alocar espaço. Em listas e paletas, rolar apenas o miolo recortado. Em colisão de edição, marcar os dois alvos e impedir a aplicação até separar. Em perfil antigo incompatível, ajustar apenas a apresentação em memória e preservar o original.

## Typography

| Role | Size | Weight | Line Height |
|---|---|---|---|
| Contador de pilha e indicador curto | 14px | 400 | 1,2 |
| Corpo, dica e descrição | 16px | 400 | 1,5 |
| Cabeçalho, botão e valor | 20px | 600 | 1,2 |
| Título e opção principal | 28px | 600 | 1,2 |

Fonte bitmap única. O peso 400 usa sombra escura e 600 usa contorno em quatro direções. Aplicar h aos indicadores da HUD e s aos demais textos. Para reproduzir a leitura dos menus F1–F5 medidos em 576p, usar a escala de referência `altura / 576` no texto desses painéis em vez de s. Medir cada linha com a fonte real, inclusive acentos. Quebrar descrições por palavra, expandir a linha e permitir rolagem. Elipse só em nome com texto completo disponível ao selecionar. Campos rolam até o cursor. Preservar preço, quantidade, confirmação e ação por inteiro. Testar pilha 9999 e duração 999s.

## Color

Proporções da interface desenhada pelo mod, excluindo cenário e ícones originais. O azul de painéis é o padrão escolhido a partir de F2–F4. A HUD mantém a base translúcida de 02.

| Role | Value | Usage |
|---|---|---|
| Dominant (60%) | `#1D2544` | Painel a 94%, fundo de chat a 80%. Variante de HUD `#12161E`. Escurecer o cenário de seleção e ajustes com `#0A0D12` a 64%. |
| Secondary (30%) | `#32427A` | Linhas, abas, slots e centros de analógicos. Face pressionada `#4C61A2`, borda `#D7E1F0`, texto `#F2F6FC`, contorno `#0A0D12`. |
| Accent (10%) | `#F5C542` | Contorno dourado com brilho `#FFE07D` nos estados enumerados abaixo. |
| Destructive | `#B53342` | Confirmação de excluir, descartar ou redefinir, com ícone de alerta e texto branco. |
| Estado | `#28753E` e `#913243` | Respectivamente ligado e desligado com texto e posição da chave, conforme V6. |
| Recarga | `#D94A4A` e `#4A90E2` | Radial bloqueante de cura a 68% e faixa informativa de mana a 45%. |

**Accent reserved for** — slot selecionado, linha tocada, aba ou controle em edição, anel de pressão longa, ação em uso, modo de mira e uso, repetição automática, montaria, cursor inteligente, trava de alvo, guia do gancho e arraste travado. Combinar destaque com moldura, posição, símbolo ou texto. Manter os controles ociosos neutros. Garantir contraste do texto de pelo menos 4,5 para 1 sobre a base ou contorno opaco e dos limites ativos de 3 para 1 contra a adjacência escura. Validar com céu claro e caverna.

**Retorno visual.** Base a 65% em repouso e 90% ao pressionar, borda 20 pontos acima até 100%. Respeitar opacidade global e do controle no fundo e ícone. Base dinâmica em espera e ícone indisponível a 54% da opacidade ociosa. Ao pressionar, realçar imediatamente e reduzir o ícone para 94% sem mover o alvo. Ao soltar ou cancelar, restaurar. Exibir estado persistente apenas após confirmação do jogo. Ação indisponível fica esmaecida, sem disparo nem repasse ao mundo.

## Copywriting Contract

Textos próprios em português brasileiro. Usar a localização vigente do jogo para ações nativas. As legendas completas abaixo também identificam os comandos compactos.

| Element | Copy |
|---|---|
| Primary CTA | “Jogar com este personagem”, “Entrar no mundo”, “Aplicar controles” |
| Empty state heading | “Nenhum personagem criado” ou “Nenhum mundo criado” |
| Empty state body | “Toque em Criar personagem para começar.” ou “Toque em Criar mundo para começar.” |
| Lista de atalhos vazia | “Nenhum atalho de mod disponível. Ative um mod com atalhos e volte ao editor.” |
| Seleção e filtros | “Toque em um item para ver as ações.” / “Nenhuma receita nesta categoria. Escolha Todas.” |
| Carregamento | “Carregando personagens…” / “Carregando mundos…” / “Carregando controles…” |
| Error state | “Não foi possível carregar os controles. Verifique a instalação do mod e recarregue os mods.” |
| Perfil e editor | “Controles aplicados.” / “Perfil ativo — {nome}” / “Separe os controles destacados para aplicar.” / “Não foi possível salvar o perfil. Verifique o espaço livre e tente novamente.” |
| Arquivo ilegível | “Não foi possível ler os perfis. O arquivo foi preservado. Verifique o arquivo e recarregue os mods.” |
| HUD | “Abrir inventário”, “Pausar jogo”, “Abrir chat”, “Alternar perfil”, “Recolher barra”, “Expandir barra”, “Abrir mapa”, “Fechar mapa”, “Ampliar mapa”, “Reduzir mapa”, “Ampliar mundo”, “Reduzir mundo” |
| Ações | “Pular”, “Lançar gancho”, “Interagir”, “Alternar cursor inteligente”, “Travar alvo”, “Soltar alvo”, “Somente mirar”, “Mirar e usar”, “Alternar uso automático”, “Usar cura”, “Usar mana”, “Usar melhorias”, “Alternar montaria” |
| Estado de jogo | “Alvo travado.” / “Nenhum alvo ao alcance.” / “Aguarde {n}s para usar a cura.” / “Remova a estrela para descartar este item.” |
| Destructive confirmation | “Restaurar os controles deste perfil?” → “Restaurar controles” ou “Manter controles”. “Descartar {quantidade} × {item}?” → “Descartar item” ou “Manter item”. Excluir personagem ou mundo, restaurar configurações e sair seguem a confirmação e o salvamento nativos. |
| Negociação cara | “Comprar {quantidade} × {item} por {preço}? Toque em Comprar item novamente.” / “Vender {quantidade} × {item} por {preço}? Toque em Vender item novamente.” |
| Ação interrompida | “O item ou o preço mudou. Confira a seleção e tente novamente.” / “Sem espaço no destino. Libere um espaço e tente novamente.” |
| Campo e teclado | “Abrir teclado”, “Fechar teclado”, “Confirmar texto”, “Cancelar edição”, “Enviar mensagem”. “Teclado indisponível. Toque em Abrir teclado para tentar novamente.” |

## Composição e interação

### Entrada e visibilidade · INPT-01–05

- Sincronizar modo, contexto e alvos antes do primeiro toque. `FingerRouter` reserva um dono por dedo até soltar ou cancelar na prioridade Editor → UI → HUD → Mapa → Mundo. Resolver controles próprios antes do adaptador genérico. Um toque comum confirma ao soltar dentro do alvo. Arraste, repetição e analógicos mantêm captura. Cancelamento nunca confirma.
- Ao trocar de tela, perfil ou modo, perder foco ou descarregar, soltar comandos mantidos, limpar arraste, confirmação, inércia e mouse sintético. Exigir novo toque antes de retomar uma ação. Ocultar e desativar os mesmos controles no mesmo quadro. Preservar barras passivas de mods. Ao voltar ao mouse físico, restaurar telas e cursor originais sem reiniciar.
- Com atlas pendente ou falho, preservar a tela nativa operável e retirar capturas próprias invisíveis. Informar falha uma vez. Para ícone pendente, manter moldura e rótulo de reserva. Para ação sem identificação segura, aguardar o recurso. Diagnóstico opcional desligado por padrão, acima da interface, sem capturar nem registrar texto digitado.

### Título, seleção e carregamento · F1, F4, F5 · SCRN-04

- F1. Centralizar uma coluna de letras claras contornadas sob o tema atual. Passo vertical de 108s, equivalente aos cerca de 57 pixels observados. Preservar opções reais, versão, Mods e demais entradas do tML. Se exceder a altura disponível, rolar a coluna sem ocultar a opção focada. As seis linhas observadas não limitam o conteúdo.
- F4. Painel central de até 952s × 888s, limitado à área segura com espaço para a placa de título sobre a borda. Ficha selecionada em azul claro com retrato à esquerda, nome e dados reais no meio, ação de jogar à direita e manutenção separada. Fixar “Voltar” à esquerda e “Criar personagem” ou “Criar mundo” à direita no rodapé. Uma ficha começa no alto. Muitas rolam com inércia limitada ao recorte. Interromper ao tocar ou mudar de tela. Dados parciais omitem somente campos opcionais. Impedir entrada duplicada enquanto carrega. Na criação, manter validação, opções e nomes nativos com teclado acessível.
- F5. Na geração, etapa real no centro, barras de progresso geral e da etapa abaixo ocupando cerca de 55% da largura, dica na faixa inferior. Só desenhar progresso disponível. Em entrada de mundo existente conservar o carregamento correspondente. Preservar erro, retorno e cancelamento oferecidos pelo cliente.
- Reutilizar o caminho de desenho de menu após o original uma vez, mesmo com diagnóstico desligado. Vincular cada alvo à ação real. Evitar duas telas simultaneamente clicáveis. Em estado desconhecido, manter o menu nativo e a adaptação de toque.

### Pausa e ajustes · F2, V4, V6 · SCRN-04

- Abrir pelo comando de pausa do jogo. Painel central com ícone à esquerda e seis linhas na ordem “Continuar”, “Controles”, “Configurações”, “Conquistas”, “Bestiário”, “Salvar e sair”. Preservar opções adicionais do cliente, disponibilidade e semântica de pausa em multijogador. “Controles” leva à configuração de controles do mod. Só `ModConfig` aciona `OpenTouchControlsEditor` e `VirtualCursorFallback`. Sem atalhos flutuantes permanentes para esses dois recursos.
- No título e no mundo usar o painel F4 para ajustes. Título destacado, categorias em faixa única com ícone e nome no foco, linhas de 80s com rótulo à esquerda e valor, chave ou seta à direita. Nove categorias são uma amostra. Permitir rolagem horizontal da faixa quando necessário. Exibir “Ligado” e “Desligado”. Manter “Voltar” e a restauração nativa disponível no rodapé. Retornar ao contexto, categoria e posição anteriores sem reabrir editor ou teclado.

### Jogo e mapa · F6, V1, V7, V8 · HUD-01–07

- No layout novo, centros de repouso espelhados a 208h das laterais seguras e 120h acima da base. Diâmetros de 168h e 80h para anel e núcleo, próximos dos 118 e 56 pixels observados em 576p. Centro livre. Movimento com setas brancas e mira com ícone do item e marcas cardeais. Zona morta de 15%. Na base dinâmica, iniciar no dedo na região inferior esquerda livre, limitar o círculo à área segura e excluir controles vizinhos. Manter opção fixa.
- Usar duas colunas de ações em torno de cada anel. Centros a ±144h no eixo horizontal e −96h, 8h, 84h no vertical em relação ao analógico. Diâmetro superior 80h e demais 60h. Preencher de cima para baixo. À esquerda do movimento, modos de mira, uso automático e cursor inteligente. À direita dele, cura, mana e melhorias. À esquerda da mira, gancho, uso do item e trava de alvo. À direita dela, salto, montaria e interação. Usar os comandos de jogo existentes. Ações sem item ficam esmaecidas. Contagem de cura sobre radial e duração de mana em faixa inferior.
- Superior esquerdo com mochila e pausa em faixa lateral, barra 2×5 de células de 64h com intervalo 4h e seta para recolher. Convenção a verificar no RAL, sugerida pelos itens iniciais de F6. Ler por linhas da esquerda para a direita, de baixo para cima. Par inferior 0 e 1, acima 2 e 3, até 8 e 9 no topo. Manter o índice ao trocar orientação. Slot vazio só com moldura, pilha acima de um no canto inferior direito, seleção com fundo amarelo e contorno escuro. Recolhida, mostrar o selecionado e a seta. Consumir o toque inclusive nos intervalos internos.
- Preservar Horizontal e Vertical com seus valores e bases de posicionamento anteriores, inclusive atalhos à direita abaixo do minimapa e arco original. Não reordenar enum existente. Respeitar perfis antigos, inclusive deslocamentos relativos e opções omitidas por padrão anterior. Evitar regravação na leitura. Vida, mana, chat e mapa permanecem no alto à direita. Manter troca de perfil quando habilitada. Zoom opcional com − e + junto à base, voltados para o centro em lados opostos.
- Preservar salto e voo ao segurar, queda por gesto para baixo, impulso lateral duplo e efeitos nativos. Mira por tipo de item, modos globais, alternância e repetição conforme 02. Gancho com guia pontilhada até soltar ou disparo por toque configurado. Movimento isolado jamais usa o item. Pinça exclusiva de dois dedos livres altera só a câmera. Ao soltar um, suprimir o clique residual.
- Tocar no minimapa pronto abre o mapa. Sem minimapa ativo, liberar sua antiga área. Em tela cheia só mostrar mapa, marcadores, ações superiores, zoom e “Fechar mapa” no topo direito. Arrastar com um dedo e ampliar com dois sem mudar a câmera de jogo. Preservar `ModMapLayer`. Fechar restaura a HUD sem acionar o mundo.

### Inventário e transações · V2, V3 · SCRN-01–03

- Preservar a âncora `Vanilla: Inventory` e as camadas vizinhas. Grade de dez colunas por cinco linhas no topo esquerdo, moedas e munição ao lado. Abas e conteúdo à direita, ações abaixo do grupo correspondente. Manter o mundo visível na parte inferior. Em largura reduzida, compactar a grade até o piso tátil e paginar o painel secundário. Nunca cobrir slots ainda operáveis.
- No layout padrão, as duas primeiras colunas coincidem com a barra expandida em origem, passo de 68h e índices, inclusive ao compactar. Com coluna c a partir da esquerda e linha r a partir da base, ambas começando em zero, usar `2r + c` para c < 2. Para as outras oito colunas, usar `10 + 8(4 − r) + (c − 2)`. Aplicar a mesma projeção no desenho, toque, resumo e transferência. Abrir a mochila jamais reordena os dados. Testar que os 50 índices aparecem uma vez e verificar os dez primeiros no RAL.
- **Inventário comum.** Substituir a HUD de combate por comandos pertencentes ao inventário. Manter o analógico esquerdo funcional para movimento e salto, o direito visível em repouso e os botões contextuais disponíveis conforme seleção. Esmaecer o que estiver indisponível. Bloquear disparo, ataque automático, gancho, atalhos de mods e clique no mundo pelos analógicos ou espaços vazios. “Usar item” exige toque deliberado no comando habilitado e validação do item selecionado. Não converter o arraste em ataque. Na abertura e no fechamento, cancelar os dedos já ativos. Baú, loja e modal retiram também essa faixa de movimento.
- Toque seleciona o slot de origem e ancora o resumo ao lado sem cobrir o dedo. A moldura acompanha a troca. Estrela alterna favorito. Conservar a seleção ao voltar de aba se o conteúdo for o mesmo. Duplo toque ou arraste válido move, equipa ou transfere usando a operação nativa. Cancelar fora de destino válido. “Dividir pilha” usa ajuste de 1 até quantidade menos 1 e confirmação explícita. Para uma unidade, desabilitar. Bloquear descarte de favorito. “Ordenar itens” deve atualizar a seleção ou limpá-la.
- Abas “Mochila”, “Criação” com filtros, “Equipamento” com conjuntos 1–3, “Alojamento” com “Verificar moradia” e atribuição de NPC, “Bestiário” e “Duplicação” na Jornada. “Jogadores” somente se o cliente oferecer a ação. Na criação, toque produz uma unidade, segurar repete após 350 ms em intervalos de 120 ms enquanto a receita for válida. Parar ao sair, soltar ou cancelar, sem unidade extra.
- Baú com “Empilhar rapidamente”, “Depositar tudo”, “Pegar tudo” e “Reabastecer”. Loja com preço efetivo e saldo visíveis. Só compra e venda a partir de 10.000 cobres exigem segundo toque no mesmo comando. Conferir de novo vendedor, contexto, operação, slot, item, quantidade e preço. Qualquer mudança, saída ou cancelamento desarma a confirmação. Nenhum débito, cópia ou remoção antecipada. Confirmar resultado pelos dados do jogo.

### Editor e perfis · F3, V5 · EDIT-01–03

- Painel de até 952s × 352s centralizado no alto. Primeira linha com “Simples”, “Avançado” e “Personaliz.”. A segunda muda junto com a prévia. Simples mostra os controles básicos, Avançado inclui os gestos e alternâncias, Personaliz. oferece perfil e “Editar controles”. “Voltar” e “Mover” permanecem na terceira linha. No foco ou toque, identificar “Mover painel”. Instrução curta abaixo, “Arraste um controle para reposicioná-lo.” Permitir mover o painel para liberar a área encoberta. Prévia inferior com a mesma geometria do jogo, inclusive no menu sem jogador. Nunca injetar ações durante a edição.
- Selecionar realça o controle e exibe tamanho, opacidade, grade, gestos verticais e remoção. Calcular arraste acumulado desde a origem antes de encaixar. Paleta por categoria e atalhos agrupados por mod. Cada botão personalizado tem rótulo, cor, ícone vanilla e disparo “Ao tocar” ou “Ao segurar”. Validar ícone e cor com alternativa de texto e borda neutra. Preservar vínculo ausente desabilitado. Soltar toda tecla mantida ao mudar de contexto.
- Quatro perfis iniciais “Combate”, “Construção”, “Exploração” e “Custom”. Permitir criar, renomear e alternar. Em combate, “Alternar perfil” é móvel e removível. No editor, trabalhar sobre cópia da coleção e índice ativo. “Restaurar controles” afeta só o rascunho do perfil atual. “Cancelar edição” ou voltar sem aplicar restaura toda a sessão. “Aplicar controles” valida e persiste a coleção antes de fechar. Em falha, manter edição aberta e última cópia válida. Arquivo corrompido não pode ser sobrescrito silenciosamente.

### Mods, chat e teclado · V9 · MODU-01–05

- Preservar camadas desconhecidas e `Main.UIScaleWanted`. Em navegador, gerenciamento, configuração de mods e janelas externas, manter “Aplicar alterações”, “Recarregar mods” e “Voltar” acessíveis. Um toque gera clique esquerdo, dois geram duplo clique, pressão longa exibe anel radial até o clique direito aos 450 ms configuráveis. Arrastar cancela o anel e rola a lista ou move o painel uma vez. Evitar inércia em botões.
- Cursor virtual opcional em pixel art. Arrastar em área livre move o ponteiro e mostra a dica nativa. Reservar na lateral livre “Clique esquerdo”, “Clique direito”, “Travar arraste”, “Soltar arraste”, “Rolar para cima” e “Rolar para baixo” sem cobrir o rodapé. Sem cursor duplicado. Ao desligar, liberar o arraste e voltar ao toque direto.
- Chat translúcido à direita com entrada inferior. Ao focar, iniciar o teclado nativo uma vez e atualizar o retângulo do campo. Se encoberto, fixar espelho no topo com texto, confirmação e cancelamento ligados ao próprio campo. Em entrada sensível ou desconhecida, manter o editor nativo sem espelhar conteúdo. Nunca reutilizar o texto do chat para outro campo. Disponibilizar teclado manual na UI. Confirmar uma vez, cancelar sem envio e encerrar captura ao perder foco. Após envio, recolher o chat para uma linha breve e restaurar a HUD. Não registrar nomes, conteúdo, anexos ou capturas pessoais.

## Aceite visual e funcional

Seguir `06-VALIDATION.md`. Os itens abaixo são provas exigidas para a implementação. As referências não comprovam a execução do mod.

| Onde | Evidência esperada |
|---|---|
| Domínio e CI | Cinco resoluções de 1600×720 a 2400×1080, margens 0%, padrão e 15%, escala 0,75, 1,30 e 1,75. Verificar extremos e centros de cada alvo, três orientações, recolhimento, perfis antigos, restauração, cancelamento e recortes do PNG. |
| RAL sem overlay | Título → criação descartável → geração → jogo, entrada existente, pausa e ajustes nas duas origens. Conferir centralização, contraste, PT-BR longo, ausência de duplicações, falha de recurso e diagnóstico ligado e desligado. |
| Jogo e inventário | Comparar F6 e V1–V3, V7–V8. Andar sozinho, mirar e mover simultaneamente, soltar em ambas as ordens, trocar de tela segurando ataque, andar no inventário e usar só o comando contextual deliberado. Falha se houver um ataque indevido ou se o mapa perder marcadores. |
| Lacunas do vídeo | Verificar baú, loja, divisão, favorito, criação repetida, cancelamento e saldo com itens de teste. Testar edição e reinício, mod com atalho real, janela de terceiro, teclado com “ã é ç”, cancelamento, envio único em chat local e retorno ao mouse. Sem transações públicas ou alterações em dados pessoais. |

## UI Considerations

A verificação encontrou 84 combinações de superfície e estado em 13 grupos. Cada linha consolida os estados aplicáveis com um critério de aceite explícito. Mensagens de erro e ausência de dados seguem a tabela de textos acima. Estes critérios orientam a execução e não atestam que o mod já passou nos testes.

| ID | Estados | Status | Verification | Critério observável |
|---|---|---|---|---|
| U1 | carga, erro, excesso, texto | resolved | explicit | Título em carga ou falha mantém navegação nativa. Opções longas e extras continuam acessíveis por rolagem. |
| U2 | lista, formulário, imagem | resolved | explicit | Zero fichas oferece criação. Uma ou várias mostram dados disponíveis e rolam sem perder rodapé. Retrato ausente preserva nome acessível. Erro ou carga impede duplo ingresso. |
| U3 | progresso, texto | resolved | explicit | Sem valor, manter mensagem nativa. Com dados reais, barras e dica cabem sem esconder cancelamento ou falha. |
| U4 | menu, ícones | resolved | explicit | Pausa sem ícone usa texto. Falha de recurso mantém ações nativas. Seis ações e extras cabem ou rolam sem cortar rótulos. |
| U5 | navegação, lista | resolved | explicit | Em ajustes, categorias ausentes ou parciais conservam Voltar. Uma ou várias linhas permitem rolar e ler valores. Ação pendente ou falha não exibe sucesso. |
| U6 | barra, imagem, botões | resolved | explicit | Zero, um e dez itens mantêm os dez alvos expandidos. Pilhas e dicas cabem. Sem textura de item, manter moldura. Sem atlas, retirar capturas invisíveis. |
| U7 | mapa, zoom | resolved | explicit | Minimap ausente não captura. Mapa pronto permite zoom e fechamento com legendas legíveis. Se o desenho falhar, preservar navegação e marcadores nativos. |
| U8 | abas, grade, texto | resolved | explicit | Grade vazia, parcial ou cheia conserva 50 índices únicos. Resumo longo quebra linhas. Perder seleção ou recurso cancela arraste sem perder item. |
| U9 | listas, confirmação | resolved | explicit | Lista vazia, unitária ou cheia mantém retorno, saldo e preço legíveis. Atualização parcial, carga ou erro desarma compra e interrompe repetição. |
| U10 | prévia, lista, campos | resolved | explicit | Editor com zero, um ou vários atalhos suporta nomes longos. Vínculo ausente permanece inativo. Falha de leitura ou gravação preserva perfis. |
| U11 | cursor, comandos | resolved | explicit | Sem cursor pronto ou após falha, liberar arraste e manter toque direto. Ao ativar, mostrar um ponteiro e ações identificáveis sem cobrir o rodapé. |
| U12 | chat, texto, IME | resolved | explicit | Histórico vazio, curto ou extenso preserva campo e cursor. Composição parcial ou longa não envia sozinha. Falha do teclado oferece reabertura sem expor dados. |
| U13 | diagnóstico | resolved | explicit | Diagnóstico com muitos dedos ou texto extenso cabe por quebra ou recorte na área segura sem capturar toque. |

## Registry Safety

| Registry | Blocks Used | Safety Gate |
|---|---|---|
| shadcn official | none | Não aplicável ao sistema manual FNA |
| Terceiros | none | Sem registro externo ou nova dependência |

## Checker Sign-Off

- [x] Dimension 1 Copywriting: PASS
- [x] Dimension 2 Visuals: PASS
- [x] Dimension 3 Color: PASS
- [x] Dimension 4 Typography: PASS
- [x] Dimension 5 Spacing: PASS
- [x] Dimension 6 Registry Safety: PASS
- [x] Dimension 7 Inventory Provenance: PASS

**Aprovado em 25/12/2026.** A revisão recomendou esclarecer “Mover” e manter a ativação do cursor no ModConfig. Ambos foram incorporados.
