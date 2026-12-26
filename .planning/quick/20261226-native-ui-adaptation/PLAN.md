---
quick_id: 20261226-native-ui-adaptation
slug: native-ui-adaptation
date: 2026-12-26
status: complete
commit: f070eca
ci_run: 51944483563
---

# Quick Plan: Adaptação da UI Nativa + Toque Universal + Atalhos PC

## Objetivo
Deixar de substituir menus e inventário nativos do Terraria/tModLoader com telas paralelas, retrabalhar o toque universal para funcionar em qualquer UI (nativa ou de mods) e adicionar barra compacta de atalhos PC (`ESC`, `KB`, e no inventário `Dir`, `Shift`, `Alt`, `Ctrl`).

## Mudanças Planejadas
1. Desativar substituição de menus em `Core/Screens/MobileMainMenuSystem.cs` (`IsActive => false`, `IsInWorldMenuActive => false`), complementando a desativação do inventário paralelo (`MobileInventorySystem`).
2. Liberar passthrough de toque no inventário em `Core/HUD/HudRuntimeBridge.cs` (apenas `MoveStick` é reivindicado) e remover controles fantasma da direita em `Core/HUD/MobileHudRenderer.cs`.
3. Adicionar `dragThresholdPx` escalado (~24dp) em `Domain/ModUi/ModUiDomain.cs` com teste unitário em `tests/tModMobile.Domain.Tests/ModUiDomainTests.cs`.
4. Retrabalhar `Core/ModUi/UniversalModUiSystem.cs` (separação rolagem vertical vs arraste horizontal/slider, clique direito contínuo, `CacheMousePositionForZoom()`, barra de atalhos `KB`/`ESC`/`Dir`/`Shift`/`Alt`/`Ctrl`) e evitar conflito com `InputInjector` em `Core/Touch/TouchEngineSystem.cs`.
5. Validar via GitHub Actions CI, implantar `.tmod` no RAL e limpar temporários.
