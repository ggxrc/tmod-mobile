---
slug: modal-logo-stick-text-polish
date: 2026-12-27
status: complete
commit: eda44ee
ci_run: 52143576110
---

# Summary: Modal Centering/Size, Smaller Logo, Custom Stick AoE & Lock, Text Overlap Prevention

- **Commit:** `5b44452` (implementation) → `eda44ee` (test assertion fix)
- **CI Run:** `52143576110` (`success`, all domain unit tests + headless `.tmod` build + sanity checks)
- **Deployed:** `/sdcard/RALauncher/Terraria/tModLoader/Mods/tModMobile.tmod`

## Changes Applied
1. **Modals centered & 15% smaller:** Reduced `WidthPercent`, `MaxWidthPx`, and added `HeightScale = 0.85f` in `NativeUiPanelLayoutPolicy.ResolveForState`; added `ComputeVisualCenterTopOffset` visual centering across direct children + `PercentTextPanels` `MinWidth` reset in `NativeUiAdaptationSystem`.
2. **Terraria/Overhaul logo 25% smaller:** Added `NativeUiScaleMath.ScaleMainMenuLogo` (`0.75f`) applied via `IL_Main.DrawMenu` before `MenuLoader.UpdateAndDrawModMenu` and subsequent logo `SpriteBatch.Draw` calls.
3. **Customizable movement stick activation area (AoE):** Added `MoveStickActivationScale` (`[1.00, 3.00]`, default `1.60`) to `LayoutProfile`, circular AoE hit-testing in `HudLayoutBuilder.HitTestGameplay` (buttons always win), ring preview in `MobileHudRenderer.DrawPreview`, and Inspector slider/step buttons in `TouchControlsEditorSystem` with adaptive row fitting.
4. **Lock analog stick while held:** Guarded `MovementStickLogic.OnDown` and `HudRuntimeBridge` (`HitTest`, `ProcessTouchEvent`, `HandleHudDown`) so active sticks stay locked to their owning finger/anchor until released.
5. **Prevent text overlap:** Added `MainMenuFooterLayoutMath` + IL edits on `MenuLoader.UpdateAndDrawModMenuInner`, `Main.DrawVersionNumber`, and `Main.HandleNews`; added text fitting in `UITextPanel<string>`/`UITextPanel<LocalizedText>`, `ConfigElement.DrawSelf`, `CycleProfile` pill, `DrawStatusLabel`, editor sliders/labels, and `UniversalModUiSystem` shortcut/pad buttons.
