---
quick: 20261225-hud-overlap-size-autouse-fix
status: complete
completed: "2026-12-25"
commit: 3b4728f
ci_run: "51789030763"
---

# Summary: Fix HUD Overlap, Control Size, and Accidental World Auto-Use

- **Root cause #1 (Auto-use when moving):** Open `TouchLayer.World` touches fell through to `InputInjector` as continuous `Main.mouseLeft = true` during gameplay. Fixed in [TouchEngineSystem.cs](file:///root/repo/tmod-mobile/Core/Touch/TouchEngineSystem.cs) by disabling `TouchLayer.World` clicks while `HudBridge.IsGameplayHudVisible` is `true` (reserving open world space for pinch-to-zoom; only `AimStick` / `Interact` drive combat and interaction).
- **Root cause #2 (Overlapping vanilla HUD):** `"Vanilla: Hotbar"` and `"Vanilla: Builder Accessories Bar"` remained active underneath the Touch Hotbar. Fixed in [MobileHudSystem.cs](file:///root/repo/tmod-mobile/Core/HUD/MobileHudSystem.cs) by setting `layer.Active = false` non-destructively while `IsGameplayHudVisible` is `true` (preserving layer anchors and restoring automatically outside Touch gameplay).
- **Root cause #3 (Controls too small):** Base `1080p` scale (`1.0f`) produced tiny thumb targets on `2400x1080`. Added `ControlsScale` (`[DefaultValue(1.30f)]`, `[Range(0.75f, 1.75f)]`) in [MobileConfig.cs](file:///root/repo/tmod-mobile/Common/Config/MobileConfig.cs) and applied `hudScale = CurrentResponsiveScale * config.ControlsScale` to HUD layout in [TouchEngineSystem.cs](file:///root/repo/tmod-mobile/Core/Touch/TouchEngineSystem.cs).
- **CI & Deploy:** GitHub Actions run `51789030763` (`success` in `25s`, commit `3b4728f`). Deployed latest `tModMobile.tmod` (`119K`) to `/sdcard/RALauncher/Terraria/tModLoader/Mods/tModMobile.tmod` (old build & temp directory removed).
