# Phase 02: Terraria Mobile 1.4.4 Gameplay HUD & Authorial Pixel-Art Atlas - Discussion Log

> **Audit trail only.** Do not use as input to planning, research, or execution agents.
> Decisions are captured in CONTEXT.md — this log preserves the alternatives considered.

**Date:** 2026-12-25
**Phase:** 02-Terraria Mobile 1.4.4 Gameplay HUD & Authorial Pixel-Art Atlas
**Areas discussed:** Joysticks (Movimento & Aim/Use), Estilo Visual & Atlas Pixel-Art, Layout Padrão da HUD & Hotbar, Grapple, Zoom & Mapa

---

## Joysticks (Movimento & Aim/Use)

| Option | Description | Selected |
|--------|-------------|----------|
| Dinâmico por padrão | Aparece onde o dedo toca no quadrante inferior esquerdo; alternável para Fixo no `MobileConfig` | ✓ |
| Fixo por padrão | Posição ancorada na safe-area inferior esquerda | |
| Você decide | Delegar ao agente | |

| Option | Description | Selected |
|--------|-------------|----------|
| Swipe-up/hold-up + swipe-down + double-tap lateral | Pular/voar, cair de plataformas e dash todos ativos por padrão | ✓ |
| Apenas movimento lateral no stick | Pulo só no botão Jump dedicado, swipe-down ativo | |
| Você decide | Delegar ao agente | |

| Option | Description | Selected |
|--------|-------------|----------|
| By Item Type | Armas/ferramentas/blocos em `Aim & Use`; itens especiais/tochas/cura em `Aim Only` | ✓ |
| Always Aim & Use | Todo item dispara ao mover o stick | |
| Always Aim Only | Sempre exige botão de uso ou soltar | |

| Option | Description | Selected |
|--------|-------------|----------|
| Auto-swing/auto-use ligado em Aim & Use | Segurar o stick ataca/minera continuamente, com toggle rápido no HUD | ✓ |
| Respeitar apenas `Item.autoReuse` vanilla | Mais fiel ao desktop | |
| Você decide | Delegar ao agente | |

**User's choice:** Todas as opções recomendadas selecionadas.
**Notes:** Nenhuma observação adicional.

---

## Estilo Visual & Atlas Pixel-Art

| Option | Description | Selected |
|--------|-------------|----------|
| Translúcido escuro pixel-art | Estilo Terraria Mobile 1.4.4 (borda clara fina, fundo escuro semi-transparente) | ✓ |
| Moldura Terraria clássica azul-escuro/dourada | Mais próxima dos painéis desktop | |
| Minimalista contornado | Apenas anel/ícone com fundo quase invisível | |

| Option | Description | Selected |
|--------|-------------|----------|
| Script + PNG real em `Assets/Textures/` | Fácil de inspecionar, editar e empacotar no `.tmod` com `PointClamp` | ✓ |
| Procedural em C# via `Texture2D.SetData` | Zero arquivos PNG | |
| Você decide | Delegar ao agente | |

| Option | Description | Selected |
|--------|-------------|----------|
| 65% repouso / 90% pressionado | Slider no `MobileConfig` | ✓ |
| 50% repouso | Bem discreto | |
| 80% repouso | Mais nítido | |

| Option | Description | Selected |
|--------|-------------|----------|
| Ícones vanilla `TextureAssets` + overlay pixel-art de cooldown + destaque dourado | Reutiliza sprites vanilla sobre a base do atlas | ✓ |
| Apenas ícones autorais do atlas | Visual uniforme, menos dependente de sprites vanilla | |
| Você decide | Delegar ao agente | |

**User's choice:** Todas as opções recomendadas selecionadas.
**Notes:** Nenhuma observação adicional.

---

## Layout Padrão da HUD & Hotbar

| Option | Description | Selected |
|--------|-------------|----------|
| Horizontal no topo-esquerdo | Deixa a lateral esquerda livre para o joystick dinâmico; opção Vertical no `MobileConfig` | ✓ |
| Vertical na lateral esquerda | Mais fácil de alcançar com o polegar esquerdo | |
| Você decide | Delegar ao agente | |

| Option | Description | Selected |
|--------|-------------|----------|
| Sempre expandida (10 slots) com botão recolher/expandir | Acesso imediato com opção de ganhar visão | ✓ |
| Começar recolhida | Mostra só o slot ativo + botão expandir | |
| Você decide | Delegar ao agente | |

| Option | Description | Selected |
|--------|-------------|----------|
| Barra compacta na lateral direita, abaixo do minimapa | Quick Heal, Mana, Buff e Mount juntos perto do polegar direito | ✓ |
| Divididos entre esquerda e direita | Heal/Mana à esquerda, Buff/Mount à direita | |
| Você decide | Delegar ao agente | |

| Option | Description | Selected |
|--------|-------------|----------|
| Arco ao redor do Aim/Use stick | Jump embaixo-direita, Grapple acima-esquerda, Interact ao lado, Smart Cursor e Lock-On acima | ✓ |
| Grade/fileira reta à direita do stick | Mais simples, menos ergonômica | |
| Você decide | Delegar ao agente | |

**User's choice:** Todas as opções recomendadas selecionadas.
**Notes:** Nenhuma observação adicional.

---

## Grapple, Zoom & Mapa

| Option | Description | Selected |
|--------|-------------|----------|
| Stick direcional aim-and-release com linha guia pixel-art | Toque rápido sem arrastar dispara na direção atual; alternável para one-tap no `MobileConfig` | ✓ |
| One-tap puro | Dispara direto sem linha guia | |
| Você decide | Delegar ao agente | |

| Option | Description | Selected |
|--------|-------------|----------|
| Pinch-to-zoom ativo + botões `+/-` desligados por padrão | Botões ativáveis no `MobileConfig` | ✓ |
| Pinch-to-zoom + botões `+/-` visíveis por padrão | Ambos ativos | |
| Apenas pinch-to-zoom | Sem botões `+/-` | |

| Option | Description | Selected |
|--------|-------------|----------|
| Tap no minimapa abre mapa tela cheia | 1 dedo pan, 2 dedos pinch-to-zoom, botão `X` fecha | ✓ |
| Tap alterna estilos do minimapa | Botão separado abre mapa tela cheia | |
| Você decide | Delegar ao agente | |

| Option | Description | Selected |
|--------|-------------|----------|
| Auto-hide completo preservando HUDs passivas de mods | Esconde em `gameMenu`, `playerInventory`, `mapFullscreen`, chat, NPC/baú e `InGameUI` | ✓ |
| Apenas `gameMenu` e `playerInventory` | Não esconde em UIs de mods ou mapa | |
| Você decide | Delegar ao agente | |

**User's choice:** Todas as opções recomendadas selecionadas.
**Notes:** Nenhuma observação adicional.

---

## the agent's Discretion

- Dimensões/grade do atlas PNG e script gerador (excluído do `.tmod` via `buildIgnore`).
- Limiares numéricos de swipe, double-tap lateral e pinch-to-zoom (testados em `Domain/`).
- Ordem exata dos `GameInterfaceLayer` inseridos preservando camadas desconhecidas de mods.
- Heurística exata de classificação `By Item Type` (`Aim Only` vs `Aim & Use`).

## Adendo Pós-Discussão

- **Ocultação do cursor em modo Touch (`D-17`):** o usuário solicitou ocultar o cursor durante testes de toque, pois ele sempre aparece na tela. Adicionado a `02-CONTEXT.md` (reaparece automaticamente em Mouse/Keyboard Mode ou no futuro Virtual Cursor da Fase 4).

## Deferred Ideas

Nenhum — a discussão permaneceu dentro do escopo da Fase 2.
