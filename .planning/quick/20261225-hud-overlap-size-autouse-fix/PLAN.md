---
quick: 20261225-hud-overlap-size-autouse-fix
status: in-progress
created: "2026-12-25"
---

# Quick Task: Fix HUD Overlap, Control Size, and Accidental World Auto-Use

## Problem (from live SM-A736B test)
1. Vanilla `"Vanilla: Hotbar"` (and `"Vanilla: Builder Accessories Bar"`) draw underneath the Touch Hotbar, making the mod look like an overlay.
2. Default control scale (`1.0f` on `1080p`) makes buttons/slots too small for thumbs on `2400x1080`.
3. Touching open `TouchLayer.World` space during gameplay (e.g., missing/leaving the movement stick) feeds `InputInjector` as `Main.mouseLeft = true`, accidentally using/swinging the held item.
4. *(Out of scope for quick fix — scheduled in Phase 3 `EDIT-01..03`: dedicated Terraria Mobile drag/resize Touch Controls Editor.)*

## Changes
- `Common/Config/MobileConfig.cs`: Add `ControlsScale` (`[DefaultValue(1.30f)]`, `[Range(0.75f, 1.75f)]`, `[Increment(0.05f)]`).
- `Core/HUD/MobileHudSystem.cs`: Set `layer.Active = false` (non-destructively, preserving layer anchors and restoring automatically outside Touch gameplay) for `"Vanilla: Hotbar"` and `"Vanilla: Builder Accessories Bar"` when `TouchEngineSystem.HudBridge.IsGameplayHudVisible` is `true`.
- `Core/Touch/TouchEngineSystem.cs`:
  - Apply `hudScale = CurrentResponsiveScale * config.ControlsScale` to `HudBridge.UpdateLayoutAndVisibility(...)` (keeping `CurrentResponsiveScale` for gesture math and diagnostic overlay).
  - When `HudBridge.IsGameplayHudVisible` is `true`, do NOT treat `TouchLayer.World` touches as `DownThisTick` / `hasPrimaryUnclaimed` clicks in `InputInjector` — open world space during gameplay is reserved for pinch-to-zoom while `AimStick` / `Interact` handle combat and interaction.
