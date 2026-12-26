---
status: complete
date: 2026-12-26
commit: 4b71025
ci_run: 51957493193
---

# Summary — Leva 4 (`20261226-leva4-native-ui-scale-touch-res`)

## O que foi feito
- **Escala unificada (`BUG-14`):** `NativeUiScaleMath` + hook em `Main.UIScale` (`NativeUiAdaptationSystem`) destravam `50%..200%` (100% vs 200% agora diferem de verdade em `2400x1080`) e aplicam o mesmo fator `CurrentUiScaleFactor` ao Terraria, à barra de atalhos/overlays do mod e à HUD (com `Recalculate()` automático).
- **Resoluções (`BUG-17`):** `DisplayResolutionCatalog` sintetiza opções na proporção nativa e padrões 16:9 (`1280x720`, `1600x900`, `1920x1080`, etc.) quando o Android/RAL reporta apenas 1 `DisplayMode`. `OnSetDisplayMode` faz fallback seguro para janela borderless se fullscreen rejeitar o tamanho.
- **Toque consistente, gestos configuráveis e uso fora do inventário (`BUG-16`):** `UniversalModUiSystem` só dispara `mouseLeft` após distinguir clique/long-press/scroll/slider/uso fora do inventário; `MobileControlPlayer` não trava `Player.controlUseItem` com inventário aberto; `MobileConfig` expõe `UiLongPressGesture`, `UiTwoFingerTapGesture` e `UiDoubleTapGesture`.
- **Scroll por arraste + inércia (`BUG-18`):** arraste vertical sobre listas/menus injeta scroll via `UserInterface.Update` com fallback direto em `UIScrollbar.ViewPosition`, além de scroll de receitas no inventário via `InventoryScrollAccumulator` e arraste direto nas scrollbars ampliadas (`26px`).
- **Interfaces maiores (`BUG-19`):** `NativeUiPanelLayoutPolicy` amplia painéis nativos (`UICharacterSelect`/`UIWorldSelect` até `96%`, `UIModConfig`/`UIModConfigList` com botões inferiores maiores, criação e fallback genérico) e a barra de atalhos PC (`54px` base, borda e centralização de texto).
- **Mira `+` e picareta sem flicker (`BUG-15`):** `HudRuntimeBridge` sincroniza `SmartCursorWanted_Mouse`/`GamePad` diretamente em vez de alternar pulso a cada tick; `MobileHudRenderer.DrawAimCursor` reprojeta a posição com a câmera/zoom ao vivo e arredonda para pixel inteiro.
- **Adiado:** `BUG-13` (chat) mantido explicitamente para trabalhar com calma depois.

## Verificação
- **Commits:** `ef3f6b2`, `4b71025` (branch `master`).
- **CI:** Run `51957493193` — `success` (43s): `dotnet test` + build headless `tModLoader v2026.10.3.1` + sanity checks + artefato `.tmod`.
- **Deploy:** implantado em `/sdcard/RALauncher/Terraria/tModLoader/Mods/tModMobile.tmod`. RALauncher não foi iniciado automaticamente.
