---
status: resolved
trigger: "/gsd-debug erro de SDL: uknown finger type, dê uma olhada"
created: 2026-12-25T23:52:12Z
updated: 2026-12-25T23:55:00Z
---

## Symptom
Ao iniciar o tModLoader no RALauncher com `tModMobile` v0.1.0 ativo, o jogo fecha no carregamento exibindo na tela de crash do tML:
`SDL Error: Unknown touch finger`

## Evidence
- `/sdcard/Android/data/com.app.ralaunch/files/games/tModLoader_f6577e33/tModLoader/tModLoader-Logs/client.log`:
  - `[20:50:25.318] [Main Thread/ERROR] [Terraria]`: `System.TypeInitializationException: The type initializer for 'tModMobile.Core.Touch.TouchEngineSystem' threw an exception. ---> System.ArgumentException: '104' cannot be greater than -104.` at `tModMobile.Domain.Hud.HudLayoutBuilder.Build(...)` (`HudLayoutBuilder.cs:181` / `416-417`).
  - `[20:50:25.352] [.NET TP Worker/ERROR] [tML]`: `Ocorreu um erro ao carregar tModMobile v0.1.0. Esse erro foi causado pela classe "tModMobile.Core.Touch.TouchEngineSystem".`
  - `[20:50:25.532] [Main Thread/FATAL] [tML]: Main engine crash` seguido de `SDL Error: Unknown touch finger` e a mesma `TypeInitializationException`.
- A mensagem `SDL Error: Unknown touch finger` não veio de `SdlTouchBridge` (que não lê `SDL_GetTouchFinger` nem chama `SDL_GetError`), mas sim do diálogo de crash do tModLoader que lê `SDL.SDL_GetError()` ao reportar qualquer exceção fatal no loop principal, exibindo um erro SDL residual anterior.

## Root Cause
`TouchEngineSystem` possui o campo estático `public static readonly HudRuntimeBridge HudBridge = new();`.
Ao construir `HudRuntimeBridge`, o inicializador de campo `CurrentLayout` executava:
`HudLayoutBuilder.Build(default, default, 1f, MovementStickMode.Dynamic, HotbarOrientation.Horizontal, true, 0, false, default)`
Com `safeArea = default` (`0x0`), o cálculo de `moveCenter` na ramificação legada chamava `Math.Clamp(128f, 104f, -104f)` (`min = 104f > max = -104f`), lançando `ArgumentException: '104' cannot be greater than -104` no `.cctor` de `TouchEngineSystem` durante o carregamento do mod.

## Fix
1. Adicionado `SafeClamp(float value, float min, float max)` em `Domain/Hud/HudLayoutBuilder.cs` e `Domain/Editor/ProfileLayoutApplier.cs` para retornar `(min + max) * 0.5f` quando `min > max` em cálculos dependentes de `safeArea`/viewport.
2. Blindados `Math.Clamp` de runtime em `Core/HUD/MobileHudRenderer.cs` (`pillH` quando `rect.Height < 12`) e `Core/Screens/MobileInventorySystem.cs` (`GetSplitModalRects` quando `safeArea` é estreita).
3. Blindado `ModContent.GetInstance<MobileConfig>()` contra nulidade durante carregamento antecipado em `Core/Debug/DiagnosticOverlaySystem.cs` e `Core/Screens/MobileMainMenuSystem.cs`.
4. Adicionado teste de regressão `Build_AndProfileApply_DoNotThrow_OnDefaultOrTinySafeArea` em `tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs`.

## Files Changed
- `Domain/Hud/HudLayoutBuilder.cs`
- `Domain/Editor/ProfileLayoutApplier.cs`
- `Core/HUD/MobileHudRenderer.cs`
- `Core/Screens/MobileInventorySystem.cs`
- `Core/Debug/DiagnosticOverlaySystem.cs`
- `Core/Screens/MobileMainMenuSystem.cs`
- `tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs`
