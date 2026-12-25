#!/usr/bin/env python3
"""Generate Assets/Textures/MobileHudAtlas.png (256x256 RGBA8) using stdlib only.

Fill/border rendering contract (02-UI-SPEC.md, Option A):
- Base sprites (JoystickBase, CircleBtnBase, HotbarSlot, SmallBtnBase, BadgePill)
  store ONLY dark fill #12161E (alpha 255) and a 1px inner bevel #0A0D12 (alpha 255).
  Their 1px outer perimeter stays transparent so the border mask composites purely.
- Dedicated border-mask sprites in row y=184..247 (JoystickBorder, CircleBtnBorder,
  HotbarSlotBorder, SmallBtnBorder, BadgePillBorder) store ONLY pure #FFFFFF (alpha 255)
  1px outer perimeter pixels matching their base sprite silhouette pixel-for-pixel.
- Runtime MobileHudRenderer draws base tinted Color.White * fillAlpha
  (0.65f idle / 0.90f pressed), then draws the matching border mask immediately on top
  tinted #D7E1F0 * min(1.0f, fillAlpha + 0.20f) (0.85f idle / 1.00f pressed), or
  swaps in the corresponding GoldRing sprite (#F5C542 / #FFE07D, alpha 255) when active.
- CooldownRadial_0..7, CooldownFill, WhitePixel, and GrapplePreviewDot use #FFFFFF
  so runtime tinting controls exact semantic colors (#D94A4A @ 0.68f, #4A90E2 @ 0.45f).
- Every pixel outside the 43 declared SPRITES rects (including >=2px gutters and the
  reserved margin y=182..183, y=248..255, and x=240..255 in y=184..247) has alpha == 0.
"""

from pathlib import Path
import math
import struct
import zlib

ATLAS_SIZE = 256

# Palette (all RGB full; runtime applies ControlsOpacity tinting)
TRANSPARENT = (0, 0, 0, 0)
FILL_DARK = (0x12, 0x16, 0x1E, 255)    # #12161E
BEVEL_DARK = (0x0A, 0x0D, 0x12, 255)   # #0A0D12
BORDER_LIGHT = (0xD7, 0xE1, 0xF0, 255) # #D7E1F0
GLYPH_LIGHT = (0xF2, 0xF6, 0xFC, 255)  # #F2F6FC
GOLD_RING = (0xF5, 0xC5, 0x42, 255)    # #F5C542
GOLD_BRIGHT = (0xFF, 0xE0, 0x7D, 255)  # #FFE07D
WHITE = (255, 255, 255, 255)           # #FFFFFF

# Single source of truth mirrored by Domain/Hud/HudAtlasMap.cs (43 sprites: 38 + 5 masks).
SPRITES = (
    # Row y=0 (6)
    ("JoystickBase", 0, 0, 64, 64),
    ("JoystickThumb", 66, 0, 32, 32),
    ("JoystickThumbGold", 100, 0, 32, 32),
    ("CircleBtnBase", 134, 0, 48, 48),
    ("CircleBtnGoldRing", 184, 0, 48, 48),
    ("WhitePixel", 248, 0, 4, 4),
    # Row y=66 (7)
    ("HotbarSlot", 0, 66, 40, 40),
    ("HotbarSlotGold", 42, 66, 40, 40),
    ("SmallBtnBase", 84, 66, 32, 32),
    ("SmallBtnGoldRing", 118, 66, 32, 32),
    ("CooldownTrack", 152, 66, 32, 8),
    ("CooldownFill", 152, 76, 32, 8),
    ("StickCenterCross", 186, 66, 16, 16),
    # Row y=108 (8)
    ("CooldownRadial_0", 0, 108, 16, 16),
    ("CooldownRadial_1", 18, 108, 16, 16),
    ("CooldownRadial_2", 36, 108, 16, 16),
    ("CooldownRadial_3", 54, 108, 16, 16),
    ("CooldownRadial_4", 72, 108, 16, 16),
    ("CooldownRadial_5", 90, 108, 16, 16),
    ("CooldownRadial_6", 108, 108, 16, 16),
    ("CooldownRadial_7", 126, 108, 16, 16),
    # Row y=128 (14)
    ("GlyphJump", 0, 128, 16, 16),
    ("GlyphGrapple", 18, 128, 16, 16),
    ("GlyphInteract", 36, 128, 16, 16),
    ("GlyphSmartCursor", 54, 128, 16, 16),
    ("GlyphLockOn", 72, 128, 16, 16),
    ("GlyphAimOnly", 90, 128, 16, 16),
    ("GlyphAimAndUse", 108, 128, 16, 16),
    ("GlyphAutoSwing", 126, 128, 16, 16),
    ("GlyphChevron", 144, 128, 16, 16),
    ("GlyphZoomIn", 162, 128, 16, 16),
    ("GlyphZoomOut", 180, 128, 16, 16),
    ("GlyphMapClose", 198, 128, 16, 16),
    ("GrappleReticle", 216, 128, 16, 16),
    ("GrapplePreviewDot", 234, 128, 6, 6),
    # Row y=148 (3)
    ("LockOnReticle", 0, 148, 32, 32),
    ("BadgePill", 34, 148, 48, 20),
    ("BadgePillGold", 84, 148, 48, 20),
    # Row y=184: pure white (#FFFFFF, alpha 255) 1px outer border masks (5)
    ("JoystickBorder", 0, 184, 64, 64),
    ("CircleBtnBorder", 66, 184, 48, 48),
    ("HotbarSlotBorder", 116, 184, 40, 40),
    ("SmallBtnBorder", 158, 184, 32, 32),
    ("BadgePillBorder", 192, 184, 48, 20),
)

BORDER_MASK_NAMES = (
    "JoystickBorder",
    "CircleBtnBorder",
    "HotbarSlotBorder",
    "SmallBtnBorder",
    "BadgePillBorder",
)

RECT_BY_NAME = {name: (x, y, w, h) for name, x, y, w, h in SPRITES}


def _set_px(buf: bytearray, x: int, y: int, rgba: tuple[int, int, int, int]) -> None:
    idx = (y * ATLAS_SIZE + x) * 4
    buf[idx] = rgba[0]
    buf[idx + 1] = rgba[1]
    buf[idx + 2] = rgba[2]
    buf[idx + 3] = rgba[3]


def _inside_shape(lx: int, ly: int, w: int, h: int, kind: str) -> bool:
    if lx < 0 or ly < 0 or lx >= w or ly >= h:
        return False
    if kind == "circle":
        cx = (w - 1) * 0.5
        cy = (h - 1) * 0.5
        r = min(w, h) * 0.5 - 0.35
        dx = lx - cx
        dy = ly - cy
        return (dx * dx + dy * dy) <= (r * r)
    if kind == "rounded_rect":
        # Crisp 2px pixel-art chamfered corner (1px at outer corner + adjacent 1px step).
        corner = 3 if min(w, h) >= 36 else 2
        dx = min(lx, w - 1 - lx)
        dy = min(ly, h - 1 - ly)
        return (dx + dy) >= corner
    if kind == "pill":
        r = (h - 1) * 0.5
        if lx < r:
            dx = lx - r
        elif lx > (w - 1) - r:
            dx = lx - ((w - 1) - r)
        else:
            return True
        dy = ly - r
        return (dx * dx + dy * dy) <= ((r + 0.35) * (r + 0.35))
    raise ValueError(f"Unknown shape kind: {kind}")


def _classify_shape(w: int, h: int, kind: str) -> tuple[set[tuple[int, int]], set[tuple[int, int]], set[tuple[int, int]]]:
    inside = {
        (lx, ly)
        for ly in range(h)
        for lx in range(w)
        if _inside_shape(lx, ly, w, h, kind)
    }
    border = {
        (lx, ly)
        for (lx, ly) in inside
        if any((lx + ox, ly + oy) not in inside for ox, oy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
    }
    interior = inside - border
    bevel = {
        (lx, ly)
        for (lx, ly) in interior
        if any((lx + ox, ly + oy) in border for ox, oy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
    }
    fill = interior - bevel
    return border, bevel, fill


def _draw_base_and_border(buf: bytearray, base_name: str, border_name: str, kind: str) -> None:
    bx, by, bw, bh = RECT_BY_NAME[base_name]
    mx, my, mw, mh = RECT_BY_NAME[border_name]
    assert (bw, bh) == (mw, mh), f"Size mismatch {base_name} vs {border_name}"
    border, bevel, fill = _classify_shape(bw, bh, kind)
    # Leave outer border pixels transparent on base sprite so border mask tints cleanly.
    for lx, ly in bevel:
        _set_px(buf, bx + lx, by + ly, BEVEL_DARK)
    for lx, ly in fill:
        _set_px(buf, bx + lx, by + ly, FILL_DARK)
    for lx, ly in border:
        _set_px(buf, mx + lx, my + ly, WHITE)


def _draw_gold_ring(buf: bytearray, name: str, kind: str) -> None:
    x, y, w, h = RECT_BY_NAME[name]
    border, bevel, _ = _classify_shape(w, h, kind)
    for lx, ly in border:
        _set_px(buf, x + lx, y + ly, GOLD_RING)
    for lx, ly in bevel:
        # Top-left bright bevel glint + lower-right solid gold frame.
        rgba = GOLD_BRIGHT if (lx + ly) < (w + h) // 2 else GOLD_RING
        _set_px(buf, x + lx, y + ly, rgba)


def _draw_rect_solid(buf: bytearray, name: str, rgba: tuple[int, int, int, int]) -> None:
    x, y, w, h = RECT_BY_NAME[name]
    for ly in range(h):
        for lx in range(w):
            _set_px(buf, x + lx, y + ly, rgba)


def _draw_thumb(buf: bytearray, name: str, gold: bool) -> None:
    x, y, w, h = RECT_BY_NAME[name]
    border, bevel, fill = _classify_shape(w, h, "circle")
    if gold:
        for lx, ly in border:
            _set_px(buf, x + lx, y + ly, GOLD_RING)
        for lx, ly in bevel:
            _set_px(buf, x + lx, y + ly, GOLD_BRIGHT)
        cx, cy = (w - 1) * 0.5, (h - 1) * 0.5
        for lx, ly in fill:
            dx, dy = lx - cx, ly - cy
            # Subtle upper-left specular dot inside the golden thumb knob.
            if (dx + 3.5) ** 2 + (dy + 3.5) ** 2 <= 9.0:
                _set_px(buf, x + lx, y + ly, GOLD_BRIGHT)
            else:
                _set_px(buf, x + lx, y + ly, GOLD_RING)
    else:
        for lx, ly in border:
            _set_px(buf, x + lx, y + ly, BORDER_LIGHT)
        for lx, ly in bevel:
            _set_px(buf, x + lx, y + ly, BEVEL_DARK)
        for lx, ly in fill:
            _set_px(buf, x + lx, y + ly, FILL_DARK)


def _draw_bitmap(buf: bytearray, name: str, rows: tuple[str, ...], palette: dict[str, tuple[int, int, int, int]]) -> None:
    x, y, w, h = RECT_BY_NAME[name]
    assert len(rows) == h, f"{name}: expected {h} rows, got {len(rows)}"
    for ly, row in enumerate(rows):
        assert len(row) == w, f"{name} row {ly}: expected width {w}, got {len(row)}"
        for lx, ch in enumerate(row):
            rgba = palette.get(ch)
            if rgba is not None:
                _set_px(buf, x + lx, y + ly, rgba)


def _draw_cooldown_radials(buf: bytearray) -> None:
    for i in range(8):
        x, y, w, h = RECT_BY_NAME[f"CooldownRadial_{i}"]
        cx = (w - 1) * 0.5
        cy = (h - 1) * 0.5
        r_sq = 7.35 * 7.35
        target_angle = (i + 1) * (2.0 * math.pi / 8.0)
        for ly in range(h):
            for lx in range(w):
                dx = lx - cx
                dy = ly - cy
                if dx * dx + dy * dy <= r_sq:
                    # Clockwise from 12 o'clock (0, -1).
                    ang = math.atan2(dx, -dy)
                    if ang < 0.0:
                        ang += 2.0 * math.pi
                    if i == 7 or ang <= target_angle + 1e-6:
                        _set_px(buf, x + lx, y + ly, WHITE)


def _build_atlas_pixels() -> bytearray:
    buf = bytearray(ATLAS_SIZE * ATLAS_SIZE * 4)

    # Separated dark-fill bases + pure white 1px border masks (Option A)
    _draw_base_and_border(buf, "JoystickBase", "JoystickBorder", "circle")
    _draw_base_and_border(buf, "CircleBtnBase", "CircleBtnBorder", "circle")
    _draw_base_and_border(buf, "HotbarSlot", "HotbarSlotBorder", "rounded_rect")
    _draw_base_and_border(buf, "SmallBtnBase", "SmallBtnBorder", "rounded_rect")
    _draw_base_and_border(buf, "BadgePill", "BadgePillBorder", "pill")

    # Golden active rings and thumb knobs
    _draw_gold_ring(buf, "CircleBtnGoldRing", "circle")
    _draw_gold_ring(buf, "HotbarSlotGold", "rounded_rect")
    _draw_gold_ring(buf, "SmallBtnGoldRing", "rounded_rect")
    _draw_gold_ring(buf, "BadgePillGold", "pill")
    _draw_thumb(buf, "JoystickThumb", gold=False)
    _draw_thumb(buf, "JoystickThumbGold", gold=True)

    # Utility solid sprites
    _draw_rect_solid(buf, "WhitePixel", WHITE)
    _draw_rect_solid(buf, "CooldownTrack", BEVEL_DARK)
    _draw_rect_solid(buf, "CooldownFill", WHITE)

    _draw_cooldown_radials(buf)

    gp = {"#": GLYPH_LIGHT}
    cp = {"#": BORDER_LIGHT}
    rg = {"#": GOLD_RING, "*": GOLD_BRIGHT}
    dp = {"#": WHITE, "s": BEVEL_DARK}

    _draw_bitmap(buf, "StickCenterCross", (
        "................",
        "................",
        ".......##.......",
        ".......##.......",
        ".......##.......",
        ".......##.......",
        "................",
        "..####....####..",
        "..####....####..",
        "................",
        ".......##.......",
        ".......##.......",
        ".......##.......",
        ".......##.......",
        "................",
        "................",
    ), cp)

    _draw_bitmap(buf, "GlyphJump", (
        "................",
        ".......##.......",
        "......####......",
        ".....######.....",
        "....###..###....",
        "...###....###...",
        "..###..##..###..",
        "......####......",
        ".....######.....",
        "....###..###....",
        "...###....###...",
        "..###......###..",
        "..##........##..",
        "................",
        "................",
        "................",
    ), gp)

    _draw_bitmap(buf, "GlyphGrapple", (
        "................",
        ".........######.",
        "........###.###.",
        ".......##...###.",
        "......##...####.",
        "..........##.##.",
        ".........##..##.",
        "........##..##..",
        ".......##..##...",
        "......##...#....",
        ".....##.........",
        "....##..........",
        "...##...........",
        "..##............",
        "..#.............",
        "................",
    ), gp)

    _draw_bitmap(buf, "GlyphInteract", (
        "................",
        "......##.##.....",
        "......##.##.##..",
        "...##.##.##.##..",
        "...##.##.##.##..",
        "...##.########..",
        ".###..########..",
        ".###..########..",
        "..###.########..",
        "..############..",
        "...###########..",
        "....#########...",
        ".....#######....",
        "......#####.....",
        "................",
        "................",
    ), gp)

    _draw_bitmap(buf, "GlyphSmartCursor", (
        "................",
        ".#####....#####.",
        ".##..........##.",
        ".##..........##.",
        ".##..........##.",
        ".##...####...##.",
        ".....######.....",
        ".....######.....",
        ".....######.....",
        ".....######.....",
        ".##...####...##.",
        ".##..........##.",
        ".##..........##.",
        ".##..........##.",
        ".#####....#####.",
        "................",
    ), gp)

    _draw_bitmap(buf, "GlyphLockOn", (
        "................",
        ".......##.......",
        ".......##.......",
        ".....######.....",
        "....##.##.##....",
        "...##..##..##...",
        "...##......##...",
        ".######..######.",
        ".######..######.",
        "...##......##...",
        "...##..##..##...",
        "....##.##.##....",
        ".....######.....",
        ".......##.......",
        ".......##.......",
        "................",
    ), gp)

    _draw_bitmap(buf, "GlyphAimOnly", (
        "................",
        ".......##.......",
        ".......##.......",
        "....########....",
        "...###.##.###...",
        "...##......##...",
        "...##......##...",
        ".####..##..####.",
        ".####..##..####.",
        "...##......##...",
        "...##......##...",
        "...###.##.###...",
        "....########....",
        ".......##.......",
        ".......##.......",
        "................",
    ), gp)

    _draw_bitmap(buf, "GlyphAimAndUse", (
        "................",
        "............###.",
        "...........####.",
        "..........####..",
        ".........####...",
        "..##....####....",
        ".#..#..####.....",
        ".#..######......",
        ".#...####.......",
        "..#.#####.......",
        "...###.###......",
        "..###...##......",
        ".###............",
        ".##.............",
        "................",
        "................",
    ), gp)

    _draw_bitmap(buf, "GlyphAutoSwing", (
        "................",
        ".....####.......",
        "...###..###.....",
        "..##......##....",
        ".##...###..##...",
        ".#...##.##..#...",
        "....##...##.....",
        "....##...##..##.",
        ".#..##...##..##.",
        ".#...##.##...#..",
        ".##...###...##..",
        "..##.......##...",
        "...###...###....",
        ".....#####......",
        "................",
        "................",
    ), gp)

    _draw_bitmap(buf, "GlyphChevron", (
        "................",
        ".........##.....",
        "........###.....",
        ".......###......",
        "......###.......",
        ".....###........",
        "....###.........",
        "...###..........",
        "...###..........",
        "....###.........",
        ".....###........",
        "......###.......",
        ".......###......",
        "........###.....",
        ".........##.....",
        "................",
    ), gp)

    _draw_bitmap(buf, "GlyphZoomIn", (
        "................",
        "................",
        ".......##.......",
        ".......##.......",
        ".......##.......",
        ".......##.......",
        ".......##.......",
        "..############..",
        "..############..",
        ".......##.......",
        ".......##.......",
        ".......##.......",
        ".......##.......",
        ".......##.......",
        "................",
        "................",
    ), gp)

    _draw_bitmap(buf, "GlyphZoomOut", (
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "..############..",
        "..############..",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
    ), gp)

    _draw_bitmap(buf, "GlyphMapClose", (
        "................",
        "................",
        "..###......###..",
        "..####....####..",
        "...####..####...",
        "....########....",
        ".....######.....",
        "......####......",
        "......####......",
        ".....######.....",
        "....########....",
        "...####..####...",
        "..####....####..",
        "..###......###..",
        "................",
        "................",
    ), gp)

    _draw_bitmap(buf, "GrappleReticle", (
        "................",
        ".......**.......",
        ".......##.......",
        "....###..###....",
        "...##..**..##...",
        "...#...##...#...",
        "..##........##..",
        ".*#..#.**.#..#*.",
        ".*#..#.##.#..#*.",
        "..##........##..",
        "...#...##...#...",
        "...##..**..##...",
        "....###..###....",
        ".......##.......",
        ".......**.......",
        "................",
    ), rg)

    _draw_bitmap(buf, "GrapplePreviewDot", (
        ".##...",
        "####..",
        "####s.",
        ".##ss.",
        "..ss..",
        "......",
    ), dp)

    # 32x32 golden corner brackets for world NPC Lock-On target
    lx, ly, lw, lh = RECT_BY_NAME["LockOnReticle"]
    for i in range(9):
        color = GOLD_BRIGHT if i < 3 else GOLD_RING
        for thick in range(2):
            # Top-left
            _set_px(buf, lx + i, ly + thick, color)
            _set_px(buf, lx + thick, ly + i, color)
            # Top-right
            _set_px(buf, lx + lw - 1 - i, ly + thick, color)
            _set_px(buf, lx + lw - 1 - thick, ly + i, color)
            # Bottom-left
            _set_px(buf, lx + i, ly + lh - 1 - thick, color)
            _set_px(buf, lx + thick, ly + lh - 1 - i, color)
            # Bottom-right
            _set_px(buf, lx + lw - 1 - i, ly + lh - 1 - thick, color)
            _set_px(buf, lx + lw - 1 - thick, ly + lh - 1 - i, color)

    return buf


def _assert_atlas_invariants(buf: bytearray) -> None:
    assert len(SPRITES) == 43, f"Expected 43 sprites, got {len(SPRITES)}"
    assert len(buf) == ATLAS_SIZE * ATLAS_SIZE * 4

    # 1. Bounds + pairwise >=2px transparent gutter spacing between rects.
    for i, (n1, x1, y1, w1, h1) in enumerate(SPRITES):
        assert 0 <= x1 and 0 <= y1 and x1 + w1 <= ATLAS_SIZE and y1 + h1 <= ATLAS_SIZE, (
            f"Sprite out of bounds: {n1}"
        )
        for n2, x2, y2, w2, h2 in SPRITES[i + 1 :]:
            separated_x = (x1 + w1 + 2 <= x2) or (x2 + w2 + 2 <= x1)
            separated_y = (y1 + h1 + 2 <= y2) or (y2 + h2 + 2 <= y1)
            assert separated_x or separated_y, (
                f"Sprites overlap or lack >=2px gutter: {n1} vs {n2}"
            )

    # 2. Every pixel outside all declared rects (all gutters + unused reserved area) has alpha == 0.
    covered = bytearray(ATLAS_SIZE * ATLAS_SIZE)
    for _, x, y, w, h in SPRITES:
        for py in range(y, y + h):
            row_off = py * ATLAS_SIZE
            for px in range(x, x + w):
                covered[row_off + px] = 1

    for py in range(ATLAS_SIZE):
        row_off = py * ATLAS_SIZE
        for px in range(ATLAS_SIZE):
            if covered[row_off + px] == 0:
                idx = (row_off + px) * 4
                assert buf[idx + 3] == 0, f"Non-transparent gutter/reserved pixel at ({px}, {py})"

    # 3. All 5 border masks contain ONLY (0,0,0,0) or (255,255,255,255).
    for name in BORDER_MASK_NAMES:
        x, y, w, h = RECT_BY_NAME[name]
        white_count = 0
        for py in range(y, y + h):
            for px in range(x, x + w):
                idx = (py * ATLAS_SIZE + px) * 4
                rgba = (buf[idx], buf[idx + 1], buf[idx + 2], buf[idx + 3])
                assert rgba in (TRANSPARENT, WHITE), f"{name} invalid mask pixel {rgba} at ({px}, {py})"
                if rgba == WHITE:
                    white_count += 1
        assert white_count > 0, f"{name} border mask is empty"

    # 4. Base sprites must not bake #D7E1F0 border pixels.
    for base_name in ("JoystickBase", "CircleBtnBase", "HotbarSlot", "SmallBtnBase", "BadgePill"):
        x, y, w, h = RECT_BY_NAME[base_name]
        for py in range(y, y + h):
            for px in range(x, x + w):
                idx = (py * ATLAS_SIZE + px) * 4
                rgba = (buf[idx], buf[idx + 1], buf[idx + 2], buf[idx + 3])
                assert rgba in (TRANSPARENT, FILL_DARK, BEVEL_DARK), (
                    f"{base_name} unexpected pixel {rgba} at ({px}, {py})"
                )


def _png_chunk(chunk_type: bytes, data: bytes) -> bytes:
    crc = zlib.crc32(chunk_type + data) & 0xFFFFFFFF
    return struct.pack(">I", len(data)) + chunk_type + data + struct.pack(">I", crc)


def write_png_rgba(path: Path, width: int, height: int, pixels: bytes | bytearray) -> None:
    assert len(pixels) == width * height * 4
    path.parent.mkdir(parents=True, exist_ok=True)
    stride = width * 4
    raw = bytearray((stride + 1) * height)
    for row in range(height):
        dst = row * (stride + 1)
        src = row * stride
        raw[dst] = 0  # filter type None
        raw[dst + 1 : dst + 1 + stride] = pixels[src : src + stride]

    ihdr = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    idat = zlib.compress(bytes(raw), level=9)
    png = (
        b"\x89PNG\r\n\x1a\n"
        + _png_chunk(b"IHDR", ihdr)
        + _png_chunk(b"IDAT", idat)
        + _png_chunk(b"IEND", b"")
    )
    path.write_bytes(png)


def main() -> None:
    repo_root = Path(__file__).resolve().parent.parent
    out_path = repo_root / "Assets" / "Textures" / "MobileHudAtlas.png"
    pixels = _build_atlas_pixels()
    _assert_atlas_invariants(pixels)
    write_png_rgba(out_path, ATLAS_SIZE, ATLAS_SIZE, pixels)
    print(f"Generated {out_path} ({ATLAS_SIZE}x{ATLAS_SIZE} RGBA8, {len(SPRITES)} sprites, {out_path.stat().st_size} bytes)")


if __name__ == "__main__":
    main()
