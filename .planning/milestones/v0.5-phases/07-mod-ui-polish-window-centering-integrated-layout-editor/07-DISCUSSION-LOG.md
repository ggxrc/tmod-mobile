# Phase 07: Mod UI Polish, Window Centering & Integrated Layout Editor - Discussion Log

> **Audit trail only.** Do not use as input to planning, research, or execution agents.
> Decisions are captured in CONTEXT.md — this log preserves the alternatives considered.

**Date:** 2026-12-27
**Phase:** 07-Mod UI Polish, Window Centering & Integrated Layout Editor
**Areas discussed:** Visual da interface do mod & centralização (BUG-20), Editor de Layout dedicado & controles/keybinds integrados, Perfis de layout por mod / modpack, Picker de ícones em runtime (jogo/mod + sigla e cor)

---

## Visual da interface do mod & centralização (BUG-20)

### Abrangência da melhoria visual

| Option | Description | Selected |
|--------|-------------|----------|
| Editor, barra de atalhos PC, ModConfig e ajustes finos na HUD | Trocar painéis simples/retangulares do editor e da barra auxiliar por painéis estilo Terraria (9-slice, ícones e contraste), organizar o ModConfig em seções claras e fazer ajustes pontuais de acabamento na HUD sem quebrar o que já funciona. | ✓ |
| Foco apenas no Editor de Layout e na barra de atalhos PC | Manter a HUD de gameplay e o ModConfig como estão hoje. | |
| Remodelagem visual completa (incluindo HUD de gameplay) | Redesenhar também analógicos, botões de ação e hotbar. | |
| Você decide | Escolher a abrangência com maior impacto visual mantendo baixo risco. | |

**User's choice:** Editor, barra de atalhos PC, ModConfig e ajustes finos na HUD.

### Identidade visual

| Option | Description | Selected |
|--------|-------------|----------|
| Estilo Terraria coeso (azul-marinho 9-slice + destaques dourados + atlas pixel-art) | Unifica painéis do editor, modais e barra auxiliar com o visual nativo do Terraria/tML e a paleta já usada na HUD. | ✓ |
| Tema escuro translúcido minimalista | Painéis escuro-neutros semitransparentes com borda limpa. | |
| Você decide | Escolher o tema com melhor legibilidade e coesão em 2400x1080. | |

**User's choice:** Estilo Terraria coeso (azul-marinho 9-slice + destaques dourados + atlas pixel-art).

### Estratégia de centralização (`BUG-20`)

| Option | Description | Selected |
|--------|-------------|----------|
| Centralizar na tela com clamping na área segura, só em janelas centrais/modais | Centraliza exatamente no meio da tela telas nativas e janelas centrais de mods (como `ConfigurationState`), preservando painéis nos cantos. | ✓ |
| Centralizar dentro da `CurrentSafeArea` | Centraliza no retângulo da área segura configurada. | |
| Centralizar apenas telas nativas conhecidas + `ConfigurationState` | Sem heurística genérica para outros mods. | |
| Você decide | Aplicar a estratégia mais fiel sem quebrar HUDs laterais. | |

**User's choice:** Centralizar na tela com clamping na área segura, só em janelas centrais/modais.

### Barra auxiliar de atalhos PC

| Option | Description | Selected |
|--------|-------------|----------|
| Barra compacta recolhível em estilo Terraria (9-slice + destaque dourado) | Mantém ESC/KB e modificadores do inventário com visual refinado e botão compacto para recolher/expandir. | ✓ |
| Reposicionável no Editor de Layout | Permitir arrastar e ocultar a barra auxiliar dentro do próprio Editor. | |
| Sempre visível, apenas polida visualmente | Mantém posição fixa no topo direito. | |
| Você decide | Escolher o formato mais limpo para 2400x1080. | |

**User's choice:** Barra compacta recolhível em estilo Terraria (9-slice + destaque dourado).
**Notes:** Ao confirmar transição para a próxima área, o usuário adicionou: *"adicionar também grade ao editor pra melhor edição"*.

---

## Editor de Layout dedicado & controles/keybinds integrados

### Pontos de abertura

| Option | Description | Selected |
|--------|-------------|----------|
| Botão no ModConfig + atalho rápido na barra auxiliar recolhível (em jogo) | Abre no menu principal (ModConfig) e direto no mundo sem poluir a HUD de combate. | ✓ |
| Apenas pelo ModConfig | Mantém a decisão D-01 da Fase 3. | |
| No ModConfig + botão extra no menu de pausa (ESC) | Sem entrar na barra auxiliar. | |
| Você decide | Escolher o ponto de entrada mais prático. | |

**User's choice:** Botão no ModConfig + atalho rápido na barra auxiliar recolhível (em jogo).

### Layout da tela dedicada

| Option | Description | Selected |
|--------|-------------|----------|
| Canvas em tela cheia com grade visual + barra superior compacta + gaveta lateral retrátil | Tela toda vira canvas com grade; barra superior com Perfil/Grade/Snap/Restaurar/Cancelar/Aplicar; gaveta lateral recolhível com Catálogo e Inspetor. | ✓ |
| Dois modos alternáveis (Catálogo/Perfis ↔ Canvas) | Alterna entre tela de gerenciamento e canvas. | |
| Evolução do painel flutuante atual + grade visual + lista rolável | Mantém painel arrastável sobre a prévia. | |
| Você decide | Escolher o layout que melhor aproveita 2400x1080. | |

**User's choice:** Canvas em tela cheia com grade visual + barra superior compacta + gaveta lateral retrátil.

### Catálogo unificado de controles e keybinds

| Option | Description | Selected |
|--------|-------------|----------|
| Catálogo unificado com abas por origem (`HUD Mobile` / `Vanilla` / `Mods` agrupados por mod) + busca + rebind | Permite ligar/desligar HUD mobile, criar botões vanilla/mods, buscar e fazer rebind sem apagar. | ✓ |
| Duas abas simples sem busca/rebind | Para trocar keybind, remove e adiciona outro. | |
| Você decide | Montar o catálogo mais prático para modpacks grandes. | |

**User's choice:** Catálogo unificado com abas por origem (`HUD Mobile` / `Vanilla` / `Mods` agrupados por mod) + busca + rebind.

### Inspetor e grade visual

| Option | Description | Selected |
|--------|-------------|----------|
| Sliders táteis + propriedades completas + grade visual com passo ajustável (8/16/32px) e guias de centro | Escala/opacidade via slider, ajuste fino, Tap/Hold, rótulo, ícone/cor, ocultar/remover, swipes dos sticks, grade 8/16/32px e guias. | ✓ |
| Propriedades essenciais + grade visual fixa de 16px | Botões +/- e grade fixa ligada com snap. | |
| Você decide | Equilibrar precisão e simplicidade. | |

**User's choice:** Sliders táteis + propriedades completas + grade visual com passo ajustável (8/16/32px) e guias de centro.

---

## Perfis de layout por mod / modpack

### Modelo de vínculo e ativação

| Option | Description | Selected |
|--------|-------------|----------|
| Híbrido (Perfis Globais + Perfis vinculados a Mod ou Modpack com auto-seleção) | Mantém perfis globais e permite vincular a mod/modpack atual com auto-seleção e troca manual. | ✓ |
| Automático estrito por assinatura exata de modpack | Cada conjunto diferente usa perfil separado. | |
| Manual apenas | Etiquetados por mod/modpack, sem troca automática. | |
| Você decide | Escolher o modelo mais seguro e prático. | |

**User's choice:** Híbrido (Perfis Globais + Perfis vinculados a Mod ou Modpack com auto-seleção).

### Regra de correspondência

| Option | Description | Selected |
|--------|-------------|----------|
| Match flexível por mods vinculados (exato primeiro, depois maior conjunto compatível ativo) | Ativa se todos os mods vinculados estiverem ativos, priorizando o mais específico. | ✓ |
| Match apenas por lista exata de mods ativos | Só ativa se exatamente os mesmos mods estiverem carregados. | |
| Vínculo sempre a 1 mod principal ou Global | Cada perfil pertence a um único mod-âncora. | |
| Você decide | Escolher a regra mais resiliente. | |

**User's choice:** Match flexível por mods vinculados (exato primeiro, depois maior conjunto compatível ativo).

### Botões de mods desativados

| Option | Description | Selected |
|--------|-------------|----------|
| Ocultar em gameplay e preservar no JSON (com aviso "Mod inativo" no editor) | Não aparecem nem causam erro na HUD, mas ficam salvos para quando o mod voltar. | ✓ |
| Mostrar translúcidos/desabilitados na HUD | Mantém visíveis na tela mesmo sem o mod. | |
| Remover automaticamente do perfil | Limpa ao carregar o perfil. | |
| Você decide | Evitar perda acidental de configuração. | |

**User's choice:** Ocultar em gameplay e preservar no JSON (com aviso "Mod inativo" no editor).

### Escopo salvo por perfil

| Option | Description | Selected |
|--------|-------------|----------|
| Manter escopo atual + vínculo mod/modpack + operações completas (Criar, Duplicar, Renomear, Excluir, Vincular) | Preserva perfis antigos em `tModMobile_layouts.json`; configs globais do aparelho seguem no `ModConfig`. | ✓ |
| Salvar também configs globais de HUD por perfil | Cada perfil sobrescreve modo de mira, stick, auto-swing, escala global. | |
| Você decide | Manter compatibilidade sem conflito com `ModConfig`. | |

**User's choice:** Manter escopo atual + vínculo mod/modpack + operações completas.

---

## Picker de ícones em runtime (jogo/mod + sigla e cor)

### Fontes de texturas em runtime

| Option | Description | Selected |
|--------|-------------|----------|
| Itens + Buffs do respectivo mod + Vanilla + Glifos + Sigla/Cor | Cobre habilidades/armas sem carregar texturas gigantes. | |
| Todas as texturas pequenas do mod + Vanilla + Glifos + Sigla/Cor | Inclui sprites de UI próprios filtrando texturas grandes. | |
| Apenas Itens + Glifos + Sigla/Cor | Catálogo mais enxuto. | |
| Você decide | Equilibrar variedade e memória. | |

**User's choice:** Texto livre: *"sprites no geral: itens, buffs. Se o botão for de um mod, priorizar mostrar os sprites desse mod"*.

### Navegação no picker

| Option | Description | Selected |
|--------|-------------|----------|
| Grade visual rolável com abas (`Do Mod` / `Glifos HUD` / `Jogo Vanilla` / `Sigla+Cor`) + busca por nome + sugestão automática | Prioriza sprites do mod, oferece busca com teclado virtual e sugestão inicial. | ✓ |
| Grade visual rolável por abas sem campo de busca | Sem abrir teclado virtual. | |
| Você decide | Navegação mais rápida com o polegar. | |

**User's choice:** Grade visual rolável com abas + busca por nome + sugestão automática.

### Sigla + Cor (fallback)

| Option | Description | Selected |
|--------|-------------|----------|
| Sigla automática de 1–3 letras (editável até 4 chars) + paleta de 12 cores com contraste automático | Opção 1 escolhida com condição explícita do usuário. | ✓ |
| Sigla fixa do rótulo + paleta compacta de 6 cores | Mantém paleta atual. | |
| Você decide | Formato mais legível. | |

**User's choice:** Texto livre: *"sigla opcional, somente se não tiver icone. opcão 1"*.

### Alcance do picker

| Option | Description | Selected |
|--------|-------------|----------|
| Botões customizados (keybinds vanilla + mods) | Mantém ícones padrão nos controles fixos da HUD. | ✓ |
| Todos os botões da HUD | Inclui controles fixos. | |
| Você decide | Focar onde agrega valor real. | |

**User's choice:** Botões customizados (keybinds vanilla + mods).

---

## the agent's Discretion

- Heurística de filtragem de tamanho/segurança de sprites em runtime para memória no `SM-A736B`.
- Ordenação exata da sugestão automática de ícones.
- Layout detalhado de colunas/tamanhos da gaveta retrátil e da grade de ícones em `2400x1080`.
- Detalhes técnicos da correção de `BUG-20` em `NativeUiAdaptationSystem`.

## Deferred Ideas

- `BUG-13` (chat) — adiado por pedido do usuário.
- `BUG-15` (flicker nos sprites destacados na mira) — documentado separadamente.
- Demais itens v2 em `REQUIREMENTS.md` (`MODP-01`, `MODP-02`, `MODP-04`, `MODP-05`, `MODP-06`).
