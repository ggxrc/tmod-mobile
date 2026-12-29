---
phase: "07"
slug: "mod-ui-polish-window-centering-integrated-layout-editor"
status: issues_found
date: "2026-12-29"
device: "SM-A736B (2400x1080, RALauncher)"
build_sha: "28b57db"
---

# Phase 07 — UAT Feedback (`SM-A736B`)

> Feedback coletado em 2026-12-29 sobre o build `28b57db` (CI `52145563987`). Nenhuma alteração em `.cs` aplicada ainda — alinhamento antes de depurar e implementar.
> Evidências visuais recebidas na conversa (3 capturas locais, não versionadas no Git).

## 1. Interface Responsiva Universal — Vanilla + Mods (PRIORIDADE MÁXIMA / BLOQUEADOR)

**Diretriz do usuário:** todos os elementos vanilla e de mod devem ser responsivos, mantendo seu exato lugar na tela mesmo que precisem aumentar ou diminuir proporcionalmente. Nenhum elemento pode invadir outro ou desalinhar irmãos — o redimensionamento automático deve respeitar as dimensões reais de cada elemento/tela.

### Problemas observados nas capturas
- **Conquistas (`UIAchievementsMenu`):**
  - Título `Conquistas` invade/sobrepõe o logo `tModLoader`.
  - No rodapé, o botão `Limpar Conquistas` sobrepõe o botão `Voltar`.
  - No campo de busca, o botão `X` sobrepõe o texto `"Digite p/ pesquisar"`.
- **Hub da Oficina (`UIWorkshopHub`):**
  - O modal não é redimensionado nem centralizado automaticamente (`IsCenteredModalCandidate` em `NativeUiPanelLayoutPolicy` rejeita modais com `VAlign <= 0.15` e `Height.Percent < 0.5`).
  - A janela extrapola a altura útil (`1080 / UIScale`), empurrando os botões inferiores (`Voltar`, etc.) para fora da tela e impossibilitando sair.
- **Tela Inicial (`Main.menuMode == 0` + overlay Terraria Overhaul):**
  - Visual geral aprovado, porém sem alinhamento/redimensionamento automático consistente entre logo, lista de opções, coluna do Overhaul e rodapés.

## 2. Gameplay HUD e Hotbar (Aprovado + melhoria)

- **Status:** Tudo certo nos testes realizados (movimento sem ataque residual, travamento do analógico, multi-touch, barra auxiliar PC).
- **Melhoria solicitada:**
  - Permitir escolher entre hotbar **horizontal (`1×10`)** ou **vertical quebrada em duas colunas com a mesma quantidade de itens (`2×5`)**.
  - Permitir trocar a hotbar de canto/posição como **bloco único** (toda a hotbar junta, não slots individuais).

## 3. Editor de Controles (Aprovado + melhoria)

- **Status:** Funcionando nos conformes segundo o teste.
- **Melhoria solicitada:**
  - Expor configurações selecionadas do `ModConfig` diretamente dentro do Editor (ex.: fixar analógico).

## 4. Inventário, Crafting e Interações (Parcial + melhoria)

- **Status:** Crafting e interações não foram testados nesta rodada.
- **Melhoria solicitada:**
  - Tornar a interação mais intuitiva permitindo interagir com **mobílias** (baús, portas, estações, alavancas etc.) e **NPCs** apenas tocando diretamente neles no mundo.

## 5. Chat, IME, Cursor Virtual e Multiplayer (Pendente)

- **Status:** Chat e multiplayer ainda não testados pelo usuário.

## Próximos Passos (após alinhamento)

1. Confirmar as 4 decisões em aberto com o usuário (logo em modais, formatos/cantos da hotbar, lista de opções do `ModConfig` no Editor, prioridade de toque em NPC/mobília).
2. Debugar e implementar correções cirúrgicas em `NativeUiAdaptationSystem`, `HudLayoutBuilder` / `LayoutProfile`, `TouchControlsEditorSystem` e `HudRuntimeBridge` / `WorldClickGate`.
3. Validar com `dotnet test` local + build CI `.tmod` + novo UAT no `SM-A736B` (incluindo crafting, interações, chat e multiplayer).
