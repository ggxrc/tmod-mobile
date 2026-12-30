---
phase: "02"
slug: "terraria-mobile-1-4-4-gameplay-hud-authorial-pixel-art-atlas"
status: draft
nyquist_compliant: false
wave_0_complete: false
created: "2026-12-25"
---

# Phase 02 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit 2.9.3 (`Microsoft.NET.Test.Sdk 18.13.0`, `xunit.runner.visualstudio 4.0.2`) — CI-only (`ubuntu-latest`) |
| **Config file** | `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` (source-links `..\..\Domain\**\*.cs`) |
| **Quick run command** | `python3 -c "import struct; d=open('Assets/Textures/MobileHudAtlas.png','rb').read(); assert d[:8]==b'\x89PNG\r\n\x1a\n'; w,h,bd,ct=struct.unpack('>IIBB',d[16:26]); assert (w,h,bd,ct)==(256,256,8,6), (w,h,bd,ct); print('atlas_ok',w,h)" && ! grep -rn "MagicPixel" Core/HUD/ 2>/dev/null && ! grep -rn "ModPacket" Core/ Domain/ 2>/dev/null` |
| **Full suite command** | GitHub Actions CI (`ubuntu-latest`, `ggxrc/tmod-mobile`): `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` + headless `tModLoader.dll -build` (`gh run list --repo ggxrc/tmod-mobile --branch master --limit 1 --json conclusion --jq '.[0].conclusion'`) |
| **Estimated runtime** | ~1 second (local static/PNG check) / ~35–45 seconds (GitHub Actions CI) |

> **Environment Rule (`ENVIRONMENT.md`):** ZERO local `.NET SDK`, Gradle, Android SDK/NDK, or Pillow installed on the Android dev device (`SM-A736B`). All C# compilation, xUnit tests, and `.tmod` packaging execute strictly in GitHub Actions (`ubuntu-latest`).

---

## Sampling Rate

- **After every task commit:** Run local static & asset checks (Python 3 PNG header check when atlas touched, `grep` zero `Terraria`/`Microsoft.Xna` refs in `Domain/`, zero `MagicPixel` in `Core/HUD/`, zero `ModPacket`, `scripts/*` in `build.txt` `buildIgnore`).
- **After every plan wave:** Push to `origin/master` and wait for GitHub Actions CI (`dotnet test` + `.tmod` build) to report `success`.
- **Before `/gsd-verify-work`:** Full CI suite green + single latest `.tmod` deployed to `/sdcard/RALauncher/Terraria/tModLoader/Mods/` + live verification checklist on `SM-A736B` (`2400x1080`, clean `client.log`).
- **Max feedback latency:** 60 seconds (CI build/test loop).

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---------|------|------|-------------|------------|-----------------|-----------|-------------------|-------------|--------|
| 02-01-01 | 02-01 | 1 | VISL-01 | T-02-01 | Pure Python 3 stdlib atlas generator (`struct`+`zlib`) commits original 256×256 RGBA PNG with dark-fill bases, 5 white border masks, and gutter `alpha == 0` asserts; `scripts/*` excluded from `.tmod` | static + python | `python3 scripts/generate_hud_atlas.py && python3 -c "import struct; d=open('Assets/Textures/MobileHudAtlas.png','rb').read(); assert d[:8]==b'\x89PNG\r\n\x1a\n'; print(struct.unpack('>IIBB', d[16:26]))" && grep -q "scripts/\*" build.txt` | ❌ W0 | ⬜ pending |
| 02-01-02 | 02-01 | 1 | HUD-03, HUD-05, HUD-07 | T-02-02 | `HudEnums`, 43-sprite `HudAtlasMap` (38 base/glyph/radial/pill + 5 white border masks), `HudVisibilityPolicy` (all 7 `D-16` triggers), and `HudLayoutBuilder` arc/hotbar/quick/zoom/map rects inside `CurrentSafeArea` | unit (CI xUnit) | CI `dotnet test` (`HudVisibilityPolicyTests`, `HudLayoutBuilderTests`) | ❌ W0 | ⬜ pending |
| 02-02-01 | 02-02 | 1 | HUD-01 | T-02-04 | `MovementStickLogic` deadzone, dynamic/fixed anchor, swipe-up/hold-up, swipe-down, double-tap lateral dash (zero Terraria refs) | unit (CI xUnit) | CI `dotnet test` (`MovementStickLogicTests`) | ❌ W0 | ⬜ pending |
| 02-02-02 | 02-02 | 1 | HUD-02 | T-02-03 | `ItemUseClassifier` `By Item Type` safe defaults (`MountType: -1` sentinel, `AimOnly` for potions/consumables/torches/empty), HUD mode toggle override | unit (CI xUnit) | CI `dotnet test` (`ItemUseClassifierTests`) | ❌ W0 | ⬜ pending |
| 02-02-03 | 02-02 | 1 | HUD-04 | T-02-04 | `CooldownMath` explicit `(float)` fraction/seconds clamping (`remaining <= 0`, `remaining > baseline`, `baseline == 0`) | unit (CI xUnit) | CI `dotnet test` (`CooldownMathTests`) | ❌ W0 | ⬜ pending |
| 02-02-04 | 02-02 | 1 | HUD-05, HUD-06 | T-02-03 | `InputIntent.Empty` (`SelectedHotbarSlot: -1`) and `GestureRecognizer.ComputePinchDelta` isolated by `TouchLayer` (`World` vs `Map`) | unit (CI xUnit) | CI `dotnet test` (`GestureRecognizerTests` extended) | ✅ (estender) | ⬜ pending |
| 02-03-01 | 02-03 | 2 | VISL-01, HUD-01..HUD-07 | T-02-05, T-02-06, T-02-07 | `MobileConfig`, `HudAtlas`, `HudRuntimeBridge` (`HasUiBlockingClaim`, `mouseRightRelease`, `_sessionAimOverride` reset, `GrappleFired` priority), `InputInjector` (`suppressWorldClick` vs `aimStickOwnsCursor`), `MobileControlPlayer` (`controlUseItem` + `releaseUseItem`), `TouchEngineSystem` (Map-excluded `NotifyQuickTap`, gamepad-idle reset) | static | Static grep verification across `Common/`, `Core/Assets/`, `Core/HUD/`, `Core/Input/`, `Core/Touch/` | ❌ W0 | ⬜ pending |
| 02-04-01 | 02-04 | 3 | VISL-01, HUD-01..HUD-07 | T-02-08, T-02-09, T-02-10 | Zero `MagicPixel` in `Core/HUD/`, `PointClamp` batch + 5 white border masks restored in `finally`, `PostDrawFullscreenMap`, cursor hidden in Touch Mode (`D-17`) and restored on Mouse/KB + `Unload()`, CI green | static + CI build | `! grep -rn "MagicPixel" Core/HUD/ && grep -q "PointClamp" Core/HUD/MobileHudRenderer.cs && gh run list --repo ggxrc/tmod-mobile --branch master --limit 1 --json conclusion --jq '.[0].conclusion'` | ❌ W0 | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [ ] `scripts/generate_hud_atlas.py` + `Assets/Textures/MobileHudAtlas.png` (pure Python 3 stdlib `struct` + `zlib`, 256×256 RGBA)
- [ ] `tests/tModMobile.Domain.Tests/HudVisibilityPolicyTests.cs`
- [ ] `tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs`
- [ ] `tests/tModMobile.Domain.Tests/ItemUseClassifierTests.cs`
- [ ] `tests/tModMobile.Domain.Tests/MovementStickLogicTests.cs`
- [ ] `tests/tModMobile.Domain.Tests/CooldownMathTests.cs`
- [ ] Update `.github/workflows/build.yml` checks for `scripts/*` in `buildIgnore` and zero `MagicPixel` in `Core/HUD/`
- [ ] Existing infrastructure (`tModMobile.Domain.Tests.csproj` auto-links `..\..\Domain\**\*.cs`) covers all new `Domain/Hud/*.cs` files automatically.

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Cursor hidden in Touch Mode and restored in Mouse/KB Mode / `Unload()` | D-17 | Depends on native FNA `IsMouseVisible`, `SDL_ShowCursor`, and RALauncher `androidfix` | On `SM-A736B`, touch screen across Title Screen and gameplay confirming zero cursor; connect mouse/KB (or reload/disable mod) confirming cursor returns immediately |
| Crisp `PointClamp` pixel art, 65% idle / 90% pressed opacity, golden active highlights, zero `MagicPixel` | VISL-01 | Visual rendering quality on `2400x1080` High DPI | Inspect joysticks, action arc, hotbar, quick actions, grapple preview line, and cooldown overlay live in RALauncher |
| Simultaneous multi-touch gameplay (Move + Aim/Use + Jump + Grapple + Hotbar + Dash + Platform Drop + `Confused`/`Frozen`) | HUD-01, HUD-02, HUD-03, HUD-05 | Requires live hardware multi-touch and Terraria physics tick loop | Play on `SM-A736B` with RALauncher external overlay OFF; test walk/swim/fly, swipe-up, swipe-down drop, double-tap dash, `By Item Type` toggle, auto-swing toggle, grapple aim-and-release, hotbar H/V & collapse with zero world click leakage |
| Quick Heal/Mana/Buff/Mount + Potion Sickness countdown | HUD-04 | Requires active player inventory/buffs | Use Quick Heal in-game and confirm Potion Sickness overlay/seconds countdown; toggle Mount and confirm golden active ring |
| World Pinch-to-Zoom (zero attack leak), optional `+`/`-`, Minimap → Fullscreen Map (1-finger pan, 2-finger pinch, `X` close, modded map icons preserved) | HUD-06 | Multi-touch camera matrix and map rendering | Pinch open world space verifying no item swing; enable `+`/`-` in `MobileConfig` and test; tap minimap, pan, pinch, verify icons, close via `X` |
| Auto-hide on all 7 `D-16` triggers and clean `client.log` | HUD-07 | Requires opening vanilla/mod UI states on device | Open inventory, chest, NPC dialogue, chat, fullscreen map, and Mod Configs verifying HUD hides and returns cleanly; check `client.log` via `phone` |

---

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] Feedback latency < 60s
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending (draft seeded during `/gsd-plan-phase 02`)
