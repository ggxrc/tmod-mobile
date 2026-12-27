---
slug: modal-logo-stick-text-polish
date: 2026-12-27
status: in-progress
---

# Quick Task: Modal Centering/Size, Smaller Logo, Custom Stick AoE & Lock, Text Overlap Prevention

1. **Modals centered & 15% smaller**: Reduce modal widths/heights by 15% in `NativeUiPanelLayoutPolicy` and visually center adapted root containers via `ComputeVisualCenterTopOffset`.
2. **Main menu logo 25% smaller**: Scale logo by `0.75f` via `IL_Main.DrawMenu` (`ScaleMainMenuLogo`).
3. **Customizable analog stick activation area (AoE)**: Add `MoveStickActivationScale` (`[1.0, 3.0]`, default `1.60`) to `LayoutProfile`, circular hit test in `HudLayoutBuilder.HitTestGameplay`, translucent ring preview in `MobileHudRenderer.DrawPreview`, and Inspector slider/step buttons in `TouchControlsEditorSystem`.
4. **Lock analog stick while in use**: Guard `MovementStickLogic.OnDown` and `HudRuntimeBridge` (`HitTest`, `ProcessTouchEvent`, `HandleHudDown`) so active sticks cannot jump to another touch until released.
5. **Prevent text overlap**: Add `MainMenuFooterLayoutMath` + IL edits on `MenuLoader.UpdateAndDrawModMenuInner`, `Main.DrawVersionNumber`, and `Main.HandleNews`; fit `UITextPanel<string>`/`UITextPanel<LocalizedText>`, `ConfigElement` labels, `CycleProfile` pill, `DrawStatusLabel`, editor labels/sliders, and `UniversalModUiSystem` shortcut/pad buttons.
