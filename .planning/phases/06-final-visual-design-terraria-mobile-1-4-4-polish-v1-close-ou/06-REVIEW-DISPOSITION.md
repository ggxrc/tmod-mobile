---
phase: "06"
source: "06-REVIEW.md"
status: "triaged"
counts:
  critical: 0
  high: 2
  medium: 3
  low: 2
---

# Phase 06 Code Review Disposition

| ID | Severity | Location | Summary | Disposition |
|---|---|---|---|---|
| CR-06-01 | high | `Common/Config/MobileConfig.cs:125-130` | `OnChanged()` re-applies `ConfigHadExplicitOrientationAtLoad`, potentially overriding in-game `HotbarOrientation` edits | open |
| CR-06-02 | high | `Core/Touch/TouchEngineSystem.cs:54-67`, `Core/Editor/TouchControlsEditorSystem.cs:464-475` | `CancelContext()` does not reset editor drag/panel finger state or inventory active finger state | open |
| CR-06-03 | medium | `MobileInventorySystem.cs`, `MobileMainMenuSystem.cs`, `UniversalModUiSystem.cs` | Second `TouchPhase.Down` can overwrite active `_downFingerId`/`_dragFingerId` | open |
| CR-06-04 | medium | `Core/Screens/MobileInventorySystem.cs:25-48` | Missing `Unload()` reset for static state on mod reload | open |
| CR-06-05 | medium | `Core/Screens/MobileInventorySystem.cs:759-760` | `inv:housing:world` world coordinate conversion ignores `CameraZoom` and `gravDir` | open |
| CR-06-06 | low | `Core/ModUi/UniversalModUiSystem.cs:190-191,217-218` | Consecutive duplicate `if` checks in `HitTest` | open |
| CR-06-07 | low | `.github/workflows/build.yml:15` | `build` job lacks explicit `timeout-minutes` | open |
