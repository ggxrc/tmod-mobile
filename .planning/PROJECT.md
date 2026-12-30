# tmod-mobile

## What This Is

`tmod-mobile` is a 100% client-side **tModLoader (1.4.4.9+ / 2026.10+)** mod that faithfully clones the **Terraria Mobile 1.4.4** interface and touchscreen gameplay experience, extends it with mod-friendly controls (custom touch buttons for any mod keybind and an in-game Touch Controls Editor), and universally adapts every vanilla, native tModLoader, and third-party modded UI for touchscreen devices. It is built for players running tModLoader on Android phones (via RALauncher) as well as touch-enabled PCs, tablets, and handhelds.

## Current Milestone: v2.0 ARM64, Mobile×PC & UI Polish

**Goal:** Resolve the responsive modal containment debt (`UIAchievementsMenu` and sibling overlap math), polish every major UI surface, and ship heavy ARM64 (`.NET 10`) performance optimizations with a clean Mobile × PC separation.

**Target features:**
- Responsive modal containment fix (`UIAchievementsMenu` `Limpar Conquistas` overflow, search placeholder collision, hardened `NativeUiAdaptationSystem` / `UiSiblingOverlapMath`, Mod Browser & Config menus)
- Full UI polish pass across combat HUD, inventory/containers/shops/crafting, Touch Controls Editor/profiles, and global typography/contrast/spacing
- Zero-alloc hot paths & GC pressure reduction (pooling, `struct`/`Span`, eliminating per-frame closures/LINQ)
- UI layout, text measurement, and render caching (avoid recomputing trees, overlaps, and font measures every frame)
- ARM64-specific optimizations for `.NET 10` Android ARM64 (SIMD/`Vector`, branch-light hot paths, thermal/battery throttling)
- Clean Mobile × PC runtime separation (zero touch/HUD overhead on PC, instant mode switching, DPI/`renderscale` consistency)
- Optional lightweight frame-time & GC telemetry overlay for live `SM-A736B` vs PC verification

## Core Value

A player on a phone or touchscreen device can play tModLoader end-to-end — from title screens and Mod Browser through combat, bosses, inventory, crafting, and complex modded UIs — with authentic Terraria Mobile responsiveness and zero blocked or unusable interfaces.

## Requirements

### Validated

- [x] **Native Multi-Touch & Input Engine** (`v0.5`) — Real SDL2 multi-touch (`SDL_FINGER*`), pointer fallback, synthetic mouse suppression, per-`fingerId` arbitration, auto/manual Touch ↔ Mouse/KB switching, and camera-side-only safe area (`CameraSafeSide`).
- [x] **Faithful Terraria Mobile 1.4.4 Gameplay HUD & Controls** (`v0.5`) — Dual virtual sticks, action arc, quick potions/mount, invariant HUD across hotbar styles, `Vertical 2×5` (`1..5 | 6..0`) / `Horizontal 1×10` hotbar with whole-block corner switching, pinch-to-zoom, map gestures, and direct tap interaction on NPCs/furniture.
- [x] **In-Game Touch Controls Editor & Mod Keybind Buttons** (`v0.5`) — Fullscreen editor with grid snap, resize/opacity/AoE, catalog/rebind for vanilla + mod keybinds, runtime icon picker with initials/color fallback, per-modpack profiles, and 2-page quick `Config` modal.
- [x] **Faithful Terraria Mobile 1.4.4 Inventory, Menus & Game Screens** (`v0.5`) — Tabbed `10×5` inventory, crafting, equipment/loadouts, housing, bestiary, chests, NPC shops, and touch-adapted main menus.
- [x] **Universal Adaptation of Vanilla, tML Native & Modded UIs** (`v0.5`) — Non-destructive `GameInterfaceLayer` preservation, gesture translation, SDL virtual keyboard with mirror bar, Virtual Cursor fallback, and auto-fit/centering *(known tech debt: `UIAchievementsMenu` `Limpar Conquistas` overflow)*.
- [x] **Authentic Pixel-Art Visuals & Pure Client-Side Multiplayer** (`v0.5`) — Authorial `256×256` pixel-art atlas (`PointClamp`) + vanilla runtime `TextureAssets` icons, strictly `side = Client`.
- [x] **Automated CI Build & RAL Device Verification Loop** (`v0.5`) — GitHub Actions (`ubuntu-latest`, `tModLoader v2026.10.3.1`), 244 xUnit tests, and `scripts/phone_test.py` automation.

### Active

- [ ] **Modal Responsive Containment Overhaul** (`v2.0`) — Fix `UIAchievementsMenu` `Limpar Conquistas` right-edge overflow and `"Digite p/ pesquisar"` placeholder collision, and harden universal modal/sibling layout containment across vanilla, tML native, and modded UIs.
- [ ] **Comprehensive UI Polish Pass** (`v2.0`) — Refine HUD de combate, inventário/baús/lojas/crafting, Mod Browser/Config, editor de controles touch/perfis e polimento visual geral (tipografia, contraste, ícones, espaçamento).
- [ ] **Zero-Alloc Hot Paths & UI Caching** (`v2.0`) — Eliminate per-frame allocations/GC pressure in UI and input hot paths, and cache layout trees, overlap resolution, and text measurements across frames.
- [ ] **ARM64 Optimizations (`.NET 10`)** (`v2.0`) — Apply ARM64-targeted optimizations (`Vector`/SIMD, low-branch hot paths, thermal/battery throttling awareness) aligned with tModLoader's official `.NET 10` runtime.
- [ ] **Clean Mobile × PC Separation** (`v2.0`) — Ensure zero touch/HUD overhead on PC, instant mode switching, and consistent DPI/`renderscale` behavior across both form factors.
- [ ] **Optional Frame-Time & GC Telemetry Overlay** (`v2.0`) — Lightweight toggleable diagnostics overlay to measure real frame-time and GC gains on `SM-A736B` vs PC.

### Out of Scope

- **Redistributing copyrighted Terraria Mobile APK assets** — Legally unacceptable for an open/distributable mod; use authorial Terraria-matching pixel art + Terraria's own built-in runtime icons instead.
- **Server-side mechanics or gameplay balance changes** — The mod must stay strictly `side = Client` so users can join any unmodified vanilla or modded multiplayer server.
- **Local `.NET SDK` / x86_64 emulation setup on the Android dev device** — Device storage is tight (~3.7 GB free); compilation, unit testing, and `.tmod` packaging run on GitHub Actions (`0 MB` local toolchain).
- **Forking or modifying RALauncher itself** — `tmod-mobile` must work as a standard `.tmod` file across any tModLoader 1.4.4+ installation (Android via RALauncher, Windows/Linux touch devices).

## Context

- **Primary Test Environment (Verified on Device)**: Samsung SM-A736B (Android 16, `2400x1080`, ~367 DPI, High DPI active) running **RALauncher (`com.app.ralaunch`)**, which executes **tModLoader `1.4.4.9+2026.10.3.1` (Stable, GoG mode)** natively on Android ARM64 over `.NET 10.0.4`, `SDL v2.32.10`, `FNA3D v25.11.0`, and `FAudio v25.12.0`.
- **Verified Native Touch Path in RALauncher**: RAL's `touch-android.log` confirms it forwards genuine multi-touch events directly to SDL2 (`sdl2->native-touch`, finger IDs + normalized `0..1` coordinates on the `2400x1080` surface) whenever its overlay does not consume the touch.
- **Current Codebase (`v0.5`)**: Shipped v1 milestone across 7 phases / 26 plans (~30,395 LOC in `Common/`, `Core/`, `Domain/`, `tests/`, `scripts/`), 244/244 passing xUnit domain tests, verified on `SM-A736B` with RALauncher and `scripts/phone_test.py`.
- **Target Validation Scenarios**: Full vanilla gameplay loop (menus, character/world creation, bosses, inventory/chests/NPCs/crafting/map/zoom), native tML screens (Mod Browser, Manage Mods, Mod Configs + virtual keyboard), heavy-UI mods (Magic Storage, Recipe Browser, Boss Checklist), and large content mods with extra HUD elements and keybinds (Calamity, Thorium, Fargo's).
- **Development Workflow**: Commit on `master` → push to `origin` (authorized without asking) → build `.tmod` via GitHub Actions → download artifact via `gh` → deploy to `/sdcard/RALauncher/Terraria/tModLoader/Mods/` → test live in RALauncher and inspect `client.log` / `touch-android.log`.

## Constraints

- **Platform & Runtime**: Must target `tModLoader 1.4.4.9+2026.10.3.1` (now officially on **.NET 10**, FNA/SDL2) and run cleanly on both desktop and Android ARM64 (RALauncher).
- **Client-Side Only**: `build.txt` must remain `side = Client`; zero `ModPacket` requirements or server-side hooks that block joining vanilla/modded servers.
- **Compatibility First**: Never delete, swallow, or break unknown `GameInterfaceLayer` entries or third-party mod `UIState`/`ModSystem` hooks.
- **Storage & Build**: Local builds/tests with the pre-installed `.NET 10` SDK (`/usr/local/bin/dotnet`) are allowed in addition to GitHub Actions (`ubuntu-latest`); do not install extra SDKs or workloads and keep no old build artifacts.
- **Git**: Commits always on `master`. Never commit `ENVIRONMENT.md`.
- **Visual Assets**: 100% original pixel art + vanilla Terraria runtime assets only.

## Key Decisions

| Decision | Rationale | Outcome |
|----------|-----------|---------|
| Faithful Terraria Mobile 1.4.4 clone + mod keybind extras | Gives players the proven Terraria Mobile ergonomics while solving modded Terraria's extra keybind needs | ✓ Good — v0.5 |
| Universal mod UI adaptation + optional cursor/hover fallback mode | Generic gestures/scaling cover most mod UIs, while a toggleable cursor/hover fallback guarantees even tiny or hover-dependent mod UIs stay 100% usable | ✓ Good — v0.5 (modal overflow tech debt queued) |
| Real SDL2 multi-touch + in-game Controls Editor + Touch/Mouse switching | Multi-touch is essential for simultaneous move + aim + jump + mod keybinds; editor + auto/manual switching serves both RAL phones and touch PCs/tablets | ✓ Good — v0.5 |
| Authorial Terraria-style pixel art + vanilla internal icons | Achieves authentic Terraria Mobile look without redistributing copyrighted APK assets | ✓ Good — v0.5 |
| Option 2 build via GitHub Actions (`ubuntu-latest`) | Dev phone has ~3.7 GB free; CI compiles, tests, and produces official `.tmod` with 0 MB local toolchain | ✓ Good — v0.5 |

## Evolution

This document evolves at phase transitions and milestone boundaries.

**After each phase transition** (via `/gsd-transition`):
1. Requirements invalidated? → Move to Out of Scope with reason
2. Requirements validated? → Move to Validated with phase reference
3. New requirements emerged? → Add to Active
4. Decisions to log? → Add to Key Decisions
5. "What This Is" still accurate? → Update if drifted

**After each milestone** (via `/gsd-complete-milestone`):
1. Full review of all sections
2. Core Value check — still the right priority?
3. Audit Out of Scope — reasons still valid?
4. Update Context with current state

---
*Last updated: 2026-12-30 after starting milestone v2.0 (ARM64, Mobile×PC & UI Polish)*
