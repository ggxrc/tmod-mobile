---
quick_id: 20261226-native-ui-adaptation
slug: native-ui-adaptation
date: 2026-12-26
status: complete
commit: f070eca
ci_run: 51944483563
---

# Quick Summary: Adaptação da UI Nativa + Toque Universal + Atalhos PC

## Resultado
- **Commit:** `f070eca` na branch `master`
- **CI:** `51944483563` (`success` — testes de domínio + build headless `.tmod` + sanity checks)
- **Deploy:** `/sdcard/RALauncher/Terraria/tModLoader/Mods/tModMobile.tmod` (temporários `/tmp/tmod-deploy` removidos)

## Principais Alterações
- **UI nativa preservada:** `MobileMainMenuSystem` (`IsActive => false`, `IsInWorldMenuActive => false`) e `MobileInventorySystem` (`IsActive => false`, `IsGridReplaced => false`) mantêm 100% das telas nativas do Terraria/tModLoader ativas (incluindo escala da UI e cor do cursor nativos).
- **Toque universal confiável:** `HudRuntimeBridge` libera todos os toques fora do analógico esquerdo durante o inventário e respeita `player.mouseInterface` em UIs flutuantes; `ModUiGestureTranslator` usa limiar de arraste escalado (~24dp); `UniversalModUiSystem` separa rolagem vertical de arraste horizontal (sliders), suporta clique direito contínuo e mantém `CacheMousePositionForZoom()` sincronizado sem conflito com `InputInjector`.
- **Atalhos PC no toque:** barra compacta no topo direito (`KB`, `ESC`, e no inventário: `Dir`, `Shift`, `Alt`, `Ctrl`) com envio real de `Keys.Escape` e modificadores nativos.
- **Testes:** adicionado `ModUiGestureTranslator_RespectsScaledDragThreshold_SoSmallWobbleStillClicks` em `tests/tModMobile.Domain.Tests/ModUiDomainTests.cs`.
