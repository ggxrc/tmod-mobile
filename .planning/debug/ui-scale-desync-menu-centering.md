---
status: awaiting_human_verify
trigger: "mesmo comportamento e agora tá pior, o toque não segue no mesmo canto que tá a UI bugada. Investigue o funcionamento da UI e aplique uma correção"
created: 2026-12-27T11:20:00Z
updated: 2026-12-27T11:30:00Z
---

# Debug Session: ui-scale-desync-menu-centering

## Symptoms

- Expected: Native/modded menu `UIState` screens (`UICharacterSelect`, `UIWorldSelect`, `UIModConfig`, `UIModConfigList`, Overhaul `ConfigurationState`) render centered at balanced width with touch hitboxes aligned to the rendered UI, and do not jump when the app loses focus.
- Actual: In foreground, `UICharacterSelect` rendered shrunken/shifted toward the top-left corner while touch hitboxes remained at the centered full-screen coordinates (making touches miss rendered buttons). Losing focus made the UI jump to exact center.
- Errors: None in `client.log` after `d5dc5ec` fixed `HeaderAttribute`.
- Timeline: Reproducible on commit `864fa0c` on `SM-A736B` (`2400x1080`, `config.json` `UIScale: 1.52`, `TModLoaderFrameRatePatch` 120 FPS render / 60 Hz sim).
- Reproduction: Launch tModLoader via RALauncher (`2400x1080`, `UIScale = 1.52` in `config.json`), open Singleplayer -> `UICharacterSelect`, tap buttons, then background the game.

## Evidence

- `tModLoader.dll` CIL disassembly (`1.4.4.9+2026.10.3.1`, MVID `8805824b-0d0b-4ae4-a8c3-1512ad3fe91c`):
  - `Main.PreDrawMenu` overrides `_uiScaleUsed` and `_uiScaleMatrix` to `SettingDontScaleMainMenuUp ? 1f : Math.Max(1f, Main.screenHeight / 900f)` (`1.20f` on `2400x1080`), calls `PlayerInput.SetZoom_UI()`, and restores `_uiScaleWanted` (`1.52f`) without recalculating `MenuUI` unless `_needsMenuUIRecalculation` is true.
  - `Main.DoUpdate` runs `PlayerInput.SetZoom_UI()` + `UpdateUIStates()` (`IL_0526`) before the `hasFocus` check (`IL_07eb`) and early return (`IL_0858`), and before `DoUpdate_HandleInput()` -> `SystemLoader.PostUpdateInput()` (`IL_08d7`).
  - `Main.PostDrawMenu` does not call `PlayerInput.SetZoom_Unscaled()`, leaving `Main.screenHeight = 900` across a second `DoDraw` call under RAL's 120 FPS `TModLoaderFrameRatePatch`.
  - `UserInterface.GetDimensions()` divides `PlayerInput.OriginalScreenSize` by `Main.UIScale`, and `UIElement.Recalculate()` reads `UserInterface.ActiveInstance.GetDimensions()`.
- Device logs (`ralaunch_2026-12-27_logcat.log`, `touch-android.log`):
  - `Present surface=2400x1080 ... screen=2000x900` confirmed `Main.screenHeight` stayed scaled (`900 = 1080 / 1.20`) at present time.
  - `TouchTrace` confirmed Android/SDL2 normalized touches arrived accurately over `SDLSurface:2400x1080`; taps missed rendered buttons because layout was recalculated at `1.52f` (`1579x711`) and then drawn at `1.20f` (`1895x853`, top-left `78.95%`), while `MenuUI.Update` hit-tested at `1.20f` (`2000x900` mapped to `2400x1080`).

## Root Cause

1. `NativeUiAdaptationSystem` fought `Main.PreDrawMenu` every focused tick: `PostUpdateInput` forced `_uiScaleUsed`/`_uiScaleMatrix` to `_uiScaleWanted` (`1.52f`) and recalculated `MenuUI` to `1579x711`, then `PreDrawMenu` drew it with `Scale(1.20f)` (`78.95%` top-left), while `UpdateUIStates` ran at `1.20f` (centered hitboxes). When unfocused, `DoUpdate` exited early before `PostUpdateInput`, so `MenuUI` stayed at `1.20f` and jumped to center.
2. `Main.PostDrawMenu` never restored `PlayerInput.SetZoom_Unscaled()`, causing a second `DoDraw` between 60 Hz ticks (under `TModLoaderFrameRatePatch`) to read `Main.screenHeight = 900` and compute `1.00f` instead of `1.20f`.
3. Frame-0 `MenuUI.Draw` (right after `SetState`) was not hooked, `RecalculateWithUiZoom` did not bind `UserInterface.ActiveInstance`, and `ApplyBackupSpec` did not guard an empty `CurrentSafeArea` or re-apply on `(origW, origH, uiScale, safe)` changes.

## Fix Applied

- `Domain/ModUi/NativeUiAdaptationDomain.cs`: added `MainMenuReferenceHeight = 900f`, `ComputeMainMenuUiScale`, and `ResolveTargetUiScale` matching `Main.PreDrawMenu` when `Main.gameMenu` is true while preserving `ComputeAllowedUiScale` in-game.
- `Core/ModUi/NativeUiAdaptationSystem.cs`:
  - `PostUpdateInput` and `OnSetUiScale` now apply `ResolveTargetUiScale` to `_uiScaleUsed`/`_uiScaleMatrix` without overwriting `_uiScaleWanted` (so the user's `1.52` in-game scale stays intact).
  - Subscribed `Main.OnPostDraw` to call `PlayerInput.SetZoom_Unscaled()` when `Main.gameMenu` and `RealScreenWidth/Height > 0`.
  - Hooked `On_UserInterface.Draw` and extracted `EnsureStateAdaptedAndSized` shared with `On_UserInterface.Update`.
  - Bound/restored `UserInterface.ActiveInstance` and guarded `RealScreenWidth/Height > 0` in `RecalculateWithUiZoom`.
  - Added `OrigMaxHeight` backup/restore, `GetEffectiveSafeArea` fallback, and `(LastOrigW, LastOrigH, LastUiScale, LastSafeArea)` re-apply tracking in `LayoutBackup`.
- `Core/Touch/TouchEngineSystem.cs`: preferred `PlayerInput.RealScreenWidth/Height` over `Main.screenWidth/Height` in `CaptureContextKey` and `PostUpdateInput`.
- `tests/tModMobile.Domain.Tests/ModUiDomainTests.cs`: added `NativeUiScaleMath_ResolveTargetUiScale_MatchesPreDrawMenuInMainMenuAndHonorsWantedInGame`.

## Verification

- Pending GitHub Actions CI build/tests and on-device UAT on `SM-A736B` (RALauncher).
