---
phase: "07"
slug: "mod-ui-polish-window-centering-integrated-layout-editor"
status: passed_with_known_tech_debt
date: "2026-12-29"
device: "SM-A736B (2400x1080, RALauncher)"
build_sha: "6e919b0"
ci_run: "52596548583"
---

# Phase 07 — Veredito Final de UAT & Dívida Técnica (`SM-A736B`)

> Veredito do usuário em 2026-12-29 sobre a build `6e919b0` (CI `52596548583`, `244/244` testes xUnit verdes).

## Aprovado pelo Usuário
- "De resto nada anormal, podemos fechar o que foi feito e então só aprimorar."
- HUD invariante ao trocar estilo/canto da hotbar.
- Hotbar `Vertical 2×5` (`1,2,3,4,5 | 6,7,8,9,0` de cima para baixo) e `Horizontal 1×10`, com troca de canto em bloco único.
- Margem segura aplicada apenas ao lado da câmera (`CameraSafeSide`: Auto/Esq/Dir).
- Modal **Config** integrado dentro do Editor de Controles.
- Toque direto em mobílias e NPCs (com regras de ferramentas na mira `+` e martelo/parede bloqueados).
- Centralização do **Hub da Oficina** (`UIWorkshopHub`) e separação vertical/horizontal geral.

## Dívida Técnica Registrada — Sessão Dedicada de Debug
- **Tela de Conquistas (`UIAchievementsMenu`) — botão `Limpar Conquistas` invadindo o limite externo à direita do modal:**
  - Confirmado visualmente em captura enviada pelo usuário na build `6e919b0`.
  - Mesmo após a tentativa de conter `MinWidth`/`MaxWidth` e overflow em `ResolveSiblingOverlaps` / `UiSiblingOverlapMath.ResolveHorizontalRow`, o botão `Limpar Conquistas` continua extrapolando o limite externo direito do painel principal.
  - Também observado anteriormente: placeholder `"Digite p/ pesquisar"` encostando no botão `X` da barra de busca de Conquistas.
  - **Ação futura:** dedicar uma sessão específica de `/gsd-debug` para inspecionar a árvore real de `UIElement` em runtime (hierarquia, `parentInner.Width`, recálculo posterior de `UITextPanel.MinWidth`/padding e ordem de execução de `Recalculate`) e redesenhar o sistema de contenção/redimensionamento responsivo de modais.
