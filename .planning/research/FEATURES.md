# Feature Landscape — tmod-mobile v2.0 (UI Polish & Modal Containment)

**Domain:** Touchscreen UI adaptation, modal containment, and visual polish for tModLoader (`1.4.4.9+2026.10.3.1`, Android ARM64 via RALauncher + desktop touch)
**Researched:** 2026-12-30
**Confidence:** HIGH (grounded directly in live `v0.5` codebase inspection and `SM-A736B` UAT report [`07-UAT.md`](../milestones/v0.5-phases/07-mod-ui-polish-window-centering-integrated-layout-editor/07-UAT.md))

---

## Verified Root Causes (v0.5 Modal Containment Debt)

Direct inspection of [`Core/ModUi/NativeUiAdaptationSystem.cs`](../../Core/ModUi/NativeUiAdaptationSystem.cs) and [`Domain/ModUi/NativeUiAdaptationDomain.cs`](../../Domain/ModUi/NativeUiAdaptationDomain.cs) explains both defects recorded in `07-UAT.md`:

### 1. `UIAchievementsMenu` — `Limpar Conquistas` overflowing right modal boundary

Five compounding bugs cause the button to keep escaping its parent panel even after `UiSiblingOverlapMath.ResolveHorizontalRow` runs:

1. **Incomplete `MinWidth` neutralization (`CaptureAndAdapt` / `CollectPercentTextPanels`, lines 1421–1423, 1609–1616):**
   - `CollectPercentTextPanels` only collects `UITextPanel<string>` / `UITextPanel<LocalizedText>` with `Width.Percent > 0.05f`.
   - Localized buttons like `Limpar Conquistas` (longer than English `"Clear Achievements"`) carry a text-driven `MinWidth` set by `UITextPanel<T>.SetText` even when `Width.Percent == 0f` or after dynamic `SetText` updates.
2. **Stale one-shot overlap pass (`EnsureStateAdaptedAndSized`, line 1019):**
   - `if (!layoutChanged && !dimsMismatch && !childCountChanged) return;`
   - Once adapted, `ResolveSiblingOverlaps` never re-runs when `UITextPanel` later recalculates `MinWidth`, updates text, or changes search bar state.
3. **Pass ordering bug (`EnsureStateAdaptedAndSized`, lines 1029–1071):**
   - `ResolveSiblingOverlaps` runs *before* `UiViewportFitMath.ComputeFitScale` (lines 1038–1071) and is never re-run after `ApplyUiScaleFields(fitScale)` + `RecalculateWithUiZoom(self)`.
4. **Un-zeroed horizontal margins & candidate blind spot (`ResolveSiblingOverlaps`, lines 1207, 1249–1261):**
   - Writing `el.Left.Set(res.Slots[k].Left, 0f)` and `el.Width.Set(res.Slots[k].Width, 0f)` never zeroes `el.MarginLeft` / `el.MarginRight`, so existing horizontal margins shift the outer box past `parentInner.Right`.
   - The filter `if (cd.Width >= parentInner.Width * 0.95f && cd.Height >= parentInner.Height * 0.95f) continue;` skips a wide overflowing button whenever its row wrapper has a tight height.
   - For a single-element row (`candidates.Count == 1`), `UiSiblingOverlapMath.ResolveHorizontalRow` resets `cursor = 0f`, left-aligning a previously centered button instead of preserving horizontal centering.
5. **Draw-time text scaling without wrapping or ellipsis (`FitOverflowingTextPanels`, lines 659–692):**
   - Text shrinking happens only via reflection on `UITextPanel<string>` / `UITextPanel<LocalizedText>` with a hard `0.45f` floor and no truncation/ellipsis fallback. Longer localized strings still collide visually or clip past button borders.

### 2. `UIAchievementsMenu` — `"Digite p/ pesquisar"` placeholder touching `X`

- **Root cause:** Zero `UISearchBar` / `UITextBox` adaptation exists anywhere in [`Core/ModUi/NativeUiAdaptationSystem.cs`](../../Core/ModUi/NativeUiAdaptationSystem.cs) (confirmed via codebase search — the only search handling lives inside `TouchControlsEditorSystem.cs` for the editor's own search inputs).
- `UISearchBar` renders its localized placeholder (`"Digite p/ pesquisar"` in `pt-BR`, noticeably wider than English `"Type to search"`) and clear `X` button inside the same horizontal strip. Adjusting sibling `UIElement` boxes never reserves right-side clearance for the `X` glyph or truncates/scales the placeholder text.

### 3. Hot-path & Caching Debt (intertwined with v2.0 performance goals)

- `ResolveSiblingOverlaps` allocates `List`, `bool[]`, `HorizontalSlot[]`, and `UiSiblingOverlapMath.ResolveHorizontalRow` allocates `int[]`, `float[]`, `HorizontalSlot[]` on every invocation.
- `FitOverflowingTextPanels` performs recursive `FieldInfo.GetValue`/`SetValue` across the entire active `UIState` every frame.
- `EnsureStateAdaptedAndSized` calls recursive `CountChildren` on every `UserInterface.Update`.
- `Core/` currently has 58 `DrawString` / `GetStringSize` / `MeasureString` call sites with no shared truncation/caching helper.

---

## Table Stakes

Features required for `tmod-mobile v2.0` to feel complete and defect-free on `SM-A736B` and desktop touch.

| Feature | Why Expected | Complexity | Notes |
|---------|--------------|------------|-------|
| **Modal Responsive Containment Overhaul** | Directly fixes `UIAchievementsMenu` `Limpar Conquistas` overflow and prevents the same class of bug across all native/modded modals (`UIModBrowser`, `UIModConfig`, `UIWorkshopHub`, `UIManageMods`, `UIWorldSelect`). | Med | Zero `MarginLeft`/`MarginRight` in `ResolveSiblingOverlaps`, fix `ResolveHorizontalRow` single-item alignment, re-run containment after `ComputeFitScale`, invalidate via layout signature/dirty flag instead of `childCount` alone, enforce `MaxWidth` + `MinWidth` containment on `UITextPanel` regardless of `Width.Percent`. |
| **Search Bar Placeholder & Clear-Button Clearance** | `"Digite p/ pesquisar"` touching `X` in `UIAchievementsMenu` (and equivalent search bars in `UIModBrowser`, `UIManageMods`, `UIResourcePacks`) looks broken in localized `pt-BR`. | Low | Add targeted `UISearchBar` / `UITextBox` inner padding/right-reserve adaptation + text fit/ellipsis so placeholder never collides with the clear `X` icon. |
| **Unified Text Fit & Ellipsis Helper** | 58 scattered text draw/measure sites cause inconsistent overflow across Portuguese/English UIs. | Low | Single pure-C# helper (with bounded measurement cache) providing scale-to-fit down to a readable floor, then ellipsis truncation (`…`). Reuse in `UITextPanel`, `DrawFittedConfigLabel`, main menu footer, and editor buttons. |
| **Mod Browser & Config Polish** | Long mod names, version tags, and localized config labels (`BooleanElement`, `RangeElement`, nested lists) routinely crowd narrow mobile viewports. | Med | Harden `DrawFittedConfigLabel` (lines 714–756 of `NativeUiAdaptationSystem.cs`) with cached measurement and consistent right-side reserve; verify touch target height (`>= 38px` UI units) on bottom action buttons and scrollbar width (`26px+`). |
| **Combat HUD Polish & Safe-Area Alignment** | Primary screen players stare at 90% of the time (`MobileHudRenderer.cs`, 1,481 lines). | Low–Med | Audit joystick deadzone/visual ring contrast, action arc spacing & cooldown readability, hotbar active-slot highlight, and `CameraSafeSide` edge clearance across `Vertical 2×5` and `Horizontal 1×10` orientations. |
| **Inventory, Chests, Shops & Crafting Polish** | High-density grid screen (`MobileInventorySystem.cs`, 2,080 lines) where spacing, slot labels, and tap targets directly govern playability. | Med | Tighten tab header spacing, item stack/favorite/reforge readability, chest/shop quick-action alignment, crafting list scroll inertia, and ensure zero clipped tooltips inside safe area. |
| **Touch Controls Editor & Profile UX Polish** | Power-user screen (`TouchControlsEditorSystem.cs`, 3,333 lines) for customizing buttons, icons, and per-modpack profiles. | Low–Med | Ensure consistent button heights, search/filter bar padding, clear active-profile indicator, and zero overlapping inspector controls at `2400x1080` and smaller aspect ratios. |
| **Global Typography, Contrast & Icon Consistency** | Eliminates "assembled piece by piece" feel across HUD, Inventory, Main Menu (`3,010` lines), and Editor. | Low–Med | Standardize text scale tiers, shadow/outline contrast over bright/dark biomes, button padding tokens, and keep all pixel-art rendering strictly `SamplerState.PointClamp` (already consistent across all 10 `Begin` calls in `Core/`). |
| **Zero-Alloc Containment & Cached Text Measurements** | Needed so UI polish does not degrade frame-time or trigger GC spikes on `.NET 10` Android ARM64. | Med | Replace per-frame recursive reflection in `FitOverflowingTextPanels` with dirty-tracked cache; swap `ResolveSiblingOverlaps` / `UiSiblingOverlapMath` temp arrays for reusable buffers / `Span<HorizontalSlot>`. |

---

## Differentiators

High-value improvements that elevate `tmod-mobile v2.0` beyond "bugs fixed".

| Feature | Value Proposition | Complexity | Notes |
|---------|-------------------|------------|-------|
| **Modal Containment Diagnostic Mode (opt-in)** | Lets developers and bug reporters highlight overflowing/overlapping sibling bounds directly on `SM-A736B` instead of guessing from screenshots. | Low | Piggybacks on existing `ShowDiagnosticOverlay` toggle in `MobileConfig.cs` — draw subtle red/yellow wireframes only when enabled (zero cost when off). |
| **Locale-Aware Overflow Stress Tests in xUnit** | Catches `pt-BR` / long-string overflows (`"Limpar Conquistas"`, `"Digite p/ pesquisar"`) in CI before deploying to device. | Low | Extend `tests/tModMobile.Domain.Tests/ModUiDomainTests.cs` with localized width/margin/single-item/search-clearance test cases for `UiSiblingOverlapMath` and the new text-fit helper. |
| **Post-Fit Verification Loop (Fixed-Point Cap = 2)** | Guarantees that shrinking `UIScale` via `UiViewportFitMath.ComputeFitScale` cannot leave a newly exposed sibling overflow or off-center modal. | Low | Run containment → fit → re-check containment (max 2 iterations) inside `EnsureStateAdaptedAndSized` only when marked dirty. |
| **Shared UI Visual Token Constants** | Makes future tweaks to button padding, corner radius, gap spacing, or text scale floors a 1-line edit instead of hunting across 11,373 lines of `Core/`. | Low | Small internal static struct/class (`UiVisualTokens`) with zero allocations and zero extra abstractions. |

---

## Anti-Features

Explicitly do **NOT** build in v2.0:

| Anti-Feature | Why Avoid | What to Do Instead |
|--------------|-----------|-------------------|
| **Hardcoded per-screen pixel hacks for `UIAchievementsMenu` only** | Leaves identical bugs in `UIModBrowser`, `UIWorkshopHub`, `UIManageMods`, and third-party modded modals; creates brittle code that breaks on locale or resolution changes. | Fix the general containment algorithm in `NativeUiAdaptationSystem` + `UiSiblingOverlapMath` and add a targeted `UISearchBar` clearance policy. |
| **Rewriting vanilla/modded `UIState` trees from scratch** | Violates compatibility-first constraint and breaks third-party mods (`Magic Storage`, `Recipe Browser`, `Boss Checklist`, `Calamity`). | Non-destructive backup/adapt/restore pattern (`LayoutBackup`), preserving all unknown `GameInterfaceLayer` entries and `UIElement` hooks. |
| **Bundling third-party layout/rendering NuGet libraries (e.g., Yoga/Skia)** | Inflates `.tmod`, risks `.NET 10` Android ARM64 conflicts, violates minimal-dependency policy. | Pure C# math in `Domain/ModUi/` + built-in tModLoader `UIPanel` / `SpriteBatch` (`PointClamp`). |
| **Disabling `UISearchBar` or stripping Portuguese localization text** | Degrades real player UX. | Reserve right-side clearance for `X` and use scale-to-fit + ellipsis truncation. |
| **Per-frame heavy layout recalculations to "guarantee freshness"** | Kills ARM64 frame times and spikes GC (directly fights v2.0's ARM64 optimization goal). | Use dirty flags / layout signature comparison (`origW`, `origH`, `uiScale`, `safeArea`, element width/text revision) so steady-state frames do zero layout work. |

---

## Feature Dependencies

```
Shared UiVisualTokens + Unified Text-Fit/Ellipsis Helper (cached)
  ├──► UISearchBar / UITextBox Placeholder Clearance
  ├──► UITextPanel Containment (MinWidth/MaxWidth/Margin reset)
  └──► Mod Browser & Config Label Polish (DrawFittedConfigLabel)

UiSiblingOverlapMath (zero-alloc Span/buffer, single-item centering, margin-aware)
  └──► NativeUiAdaptationSystem Containment Pass (post-fit fixed-point, dirty-tracked)
        └──► Optional Overflow Wireframe Overlay (DiagnosticOverlaySystem)

All Core/ UI polish passes (HUD, Inventory/Chests/Shops/Crafting, Editor/Profiles, Main Menu)
  └──► Reuse UiVisualTokens + Unified Text-Fit/Ellipsis Helper
```

---

## MVP Recommendation for v2.0 UI Polish

Prioritize in this order:

1. **Modal Responsive Containment Overhaul + `UISearchBar` Clearance** — Closes the exact `07-UAT.md` debt (`Limpar Conquistas` overflow + `"Digite p/ pesquisar"` touching `X`), adds locale-stress unit tests in `ModUiDomainTests.cs`, and removes per-frame reflection/allocation overhead in `NativeUiAdaptationSystem`.
2. **Mod Browser, Config & Shared Text-Fit Helper** — Establishes the cached text-fit/ellipsis helper and polishes `UIModBrowser`, `UIModConfig`, `UIWorkshopHub`, and `UIManageMods` using the hardened containment engine.
3. **Combat HUD & Inventory/Chests/Shops/Crafting Polish** — High-visibility gameplay polish pass (contrast, spacing, safe-area alignment, slot/tooltip clarity) reusing `UiVisualTokens`.
4. **Touch Controls Editor, Profiles & Global Visual Consistency** — Final sweep over `TouchControlsEditorSystem` and `MobileMainMenuSystem` for uniform typography, spacing, and contrast.

**Defer:** Any speculative redesign of `MobileInventorySystem` or `TouchControlsEditorSystem` layouts that isn't tied to readability, clipping, touch-target accuracy, or consistency — keep diffs focused and verifiable on `SM-A736B`.

---

## Sources

- [`07-UAT.md`](../milestones/v0.5-phases/07-mod-ui-polish-window-centering-integrated-layout-editor/07-UAT.md) — Verified `SM-A736B` UAT findings on build `6e919b0` (CI `52596548583`) — **HIGH confidence**
- [`Core/ModUi/NativeUiAdaptationSystem.cs`](../../Core/ModUi/NativeUiAdaptationSystem.cs) — Lines 62–71, 659–692, 714–756, 1000–1275, 1350–1675 — **HIGH confidence**
- [`Domain/ModUi/NativeUiAdaptationDomain.cs`](../../Domain/ModUi/NativeUiAdaptationDomain.cs) — Lines 260–400 (`UiViewportFitMath`, `UiSiblingOverlapMath`) — **HIGH confidence**
- [`Common/Config/MobileConfig.cs`](../../Common/Config/MobileConfig.cs) — Existing user toggles (`ShowDiagnosticOverlay`, `CameraSafeSide`, `ControlsScale`, `ControlsOpacity`) — **HIGH confidence**
- Codebase inventory (`wc -l`, `rg` across `Core/`) — Exact line counts and `SamplerState.PointClamp` / `DrawString` audit — **HIGH confidence**
