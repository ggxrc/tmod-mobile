---
phase: "06"
source: "06-REVIEW.md"
status: "fixed"
counts:
  critical: 0
  high: 2
  medium: 3
  low: 2
---

# Phase 06 Code Review Disposition

| ID | Severity | Location | Summary | Disposition |
|---|---|---|---|---|
| CR-06-01 | high | `Common/Config/MobileConfig.cs` | `OnChanged()` re-applies `ConfigHadExplicitOrientationAtLoad`, potentially overriding in-game `HotbarOrientation` edits | fixed |
| CR-06-02 | high | `Core/Touch/TouchEngineSystem.cs`, `Core/Editor/TouchControlsEditorSystem.cs`, `Core/Screens/MobileInventorySystem.cs` | `CancelContext()` does not reset editor drag/panel finger state or inventory active finger state | fixed |
| CR-06-03 | medium | `MobileInventorySystem.cs`, `MobileMainMenuSystem.cs`, `UniversalModUiSystem.cs` | Second `TouchPhase.Down` can overwrite active `_downFingerId`/`_dragFingerId` | fixed |
| CR-06-04 | medium | `Core/Screens/MobileInventorySystem.cs` | Missing `Unload()` reset for static state on mod reload | fixed |
| CR-06-05 | medium | `Core/Screens/MobileInventorySystem.cs` | `inv:housing:world` world coordinate conversion ignores `CameraZoom` and `gravDir` | fixed |
| CR-06-06 | low | `Core/ModUi/UniversalModUiSystem.cs` | Consecutive duplicate `if` checks in `HitTest` | fixed |
| CR-06-07 | low | `.github/workflows/build.yml` | `build` job lacks explicit `timeout-minutes` | fixed |
