# Quick Task: Leva 4 — Escala Unificada, Resoluções, Scroll/Toque, Gestos e Mira Estável

- **Slug:** `20261226-leva4-native-ui-scale-touch-res`
- **Branch:** `master`
- **Escopo:** Corrigir `BUG-14`, `BUG-15`, `BUG-16`, `BUG-17`, `BUG-18` e `BUG-19` (`BUG-13` chat adiado por pedido do usuário) + melhorias ergonômicas de UI mobile.

## Tarefas
1. Criar `Domain/ModUi/NativeUiAdaptationDomain.cs` com `UiGestureAction`, `NativeUiScaleMath`, `DisplayResolutionCatalog`, `NativeUiPanelLayoutPolicy` e `InventoryScrollAccumulator`.
2. Adicionar gestos configuráveis (`UiLongPressGesture`, `UiTwoFingerTapGesture`, `UiDoubleTapGesture`) em `Common/Config/MobileConfig.cs`.
3. Criar `Core/ModUi/NativeUiAdaptationSystem.cs` para destravar `UIScale` (`0.5..2.0`), sintetizar resoluções válidas quando o driver reporta só 1 modo, entregar scroll direto em `UserInterface`/`UIScrollbar` e ampliar painéis nativos (`UICharacterSelect`, `UIWorldSelect`, `UIModConfig`, `UIModConfigList`, criação e fallback genérico).
4. Rework de toque/scroll/gestos e barra de atalhos em `Core/ModUi/UniversalModUiSystem.cs`, liberar `Player.controlUseItem` fora da HUD em `Core/Input/MobileControlPlayer.cs` e unificar escala em `Core/Touch/TouchEngineSystem.cs`.
5. Eliminar flicker do `+` e da picareta em `Core/HUD/HudRuntimeBridge.cs` e `Core/HUD/MobileHudRenderer.cs`.
6. Adicionar testes unitários em `tests/tModMobile.Domain.Tests/ModUiDomainTests.cs`, validar no CI e implantar `.tmod` no RAL.
