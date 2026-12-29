#!/usr/bin/env python3
"""Automated phone smoke & UI test helper for tModMobile via /usr/local/bin/phone."""

from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys
import time
import xml.etree.ElementTree as ET
from pathlib import Path

PHONE_BIN = "/usr/local/bin/phone"
RAL_ACTIVITY = "com.app.ralaunch/.feature.init.ui.InitializationActivity"
CLIENT_LOG_GLOB = "/sdcard/Android/data/com.app.ralaunch/files/games/tModLoader_*/tModLoader/tModLoader-Logs/client.log"
REMOTE_UI_XML = "/data/local/tmp/tmod_ui.xml"
REMOTE_SCREEN = "/sdcard/.phone/tmod_screen.png"
BOUNDS_RE = re.compile(r"\[(\d+),(\d+)\]\[(\d+),(\d+)\]")


def run_phone(cmd: str, timeout: int = 30) -> str:
    proc = subprocess.run(
        [PHONE_BIN, cmd],
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        text=True,
        timeout=timeout,
    )
    return proc.stdout or ""


def get_screen_size() -> tuple[int, int]:
    out = run_phone("dumpsys window displays | grep -m1 'cur=' || wm size")
    m = re.search(r"cur=(\d+)x(\d+)", out)
    if m:
        return int(m.group(1)), int(m.group(2))
    m = re.search(r"Physical size:\s*(\d+)x(\d+)", out)
    if m:
        return int(m.group(1)), int(m.group(2))
    return 1080, 2400


def is_screen_ready() -> tuple[bool, str]:
    power = run_phone("dumpsys power | grep -E 'mWakefulness=|Display Power:' | head -n 5")
    if "Asleep" in power or "state=OFF" in power:
        return False, "Tela apagada (Asleep/OFF). Ligue e desbloqueie o aparelho."
    keyguard = run_phone("dumpsys window | grep -E 'isStatusBarKeyguard=|mDreamingLockscreen=|showing=' | head -n 5")
    if "isStatusBarKeyguard=true" in keyguard or "mDreamingLockscreen=true" in keyguard:
        return False, "Aparelho na tela de bloqueio."
    return True, "OK"


def dump_ui_nodes() -> list[dict]:
    run_phone(f"uiautomator dump {REMOTE_UI_XML}", timeout=20)
    xml_text = run_phone(f"cat {REMOTE_UI_XML}", timeout=15)
    start = xml_text.find("<?xml")
    if start < 0:
        start = xml_text.find("<hierarchy")
    if start < 0:
        return []
    xml_text = xml_text[start:]
    try:
        root = ET.fromstring(xml_text)
    except ET.ParseError:
        return []

    nodes: list[dict] = []
    for elem in root.iter("node"):
        m = BOUNDS_RE.search(elem.attrib.get("bounds", ""))
        if not m:
            continue
        x1, y1, x2, y2 = map(int, m.groups())
        cx, cy = (x1 + x2) // 2, (y1 + y2) // 2
        nodes.append(
            {
                "text": (elem.attrib.get("text") or "").strip(),
                "desc": (elem.attrib.get("content-desc") or "").strip(),
                "cls": elem.attrib.get("class") or "",
                "clickable": elem.attrib.get("clickable") == "true",
                "x1": x1,
                "y1": y1,
                "x2": x2,
                "y2": y2,
                "cx": cx,
                "cy": cy,
            }
        )
    return nodes


def find_node(nodes: list[dict], keywords: list[str], region: tuple[float, float, float, float], w: int, h: int) -> dict | None:
    rx1, ry1, rx2, ry2 = region
    kws = [k.lower() for k in keywords]
    matches: list[dict] = []
    for n in nodes:
        label = f"{n['text']} {n['desc']}".strip().lower()
        if not label:
            continue
        if not any(k in label for k in kws):
            continue
        nx = n["cx"] / max(1, w)
        ny = n["cy"] / max(1, h)
        if rx1 <= nx <= rx2 and ry1 <= ny <= ry2:
            matches.append(n)
    if not matches:
        return None
    matches.sort(key=lambda n: (0 if n["clickable"] else 1, (n["x2"] - n["x1"]) * (n["y2"] - n["y1"])))
    return matches[0]


def tap_px(x: int, y: int, wait_s: float = 1.0, hold_ms: int = 0) -> None:
    if hold_ms > 0:
        run_phone(f"input swipe {int(x)} {int(y)} {int(x)} {int(y)} {int(hold_ms)}")
    else:
        run_phone(f"input tap {int(x)} {int(y)}")
    if wait_s > 0:
        time.sleep(wait_s)


def capture_screen(out_path: Path) -> bool:
    out_path.parent.mkdir(parents=True, exist_ok=True)
    run_phone(f"screencap -p {REMOTE_SCREEN}", timeout=20)
    if os.path.exists(REMOTE_SCREEN) and os.path.getsize(REMOTE_SCREEN) > 0:
        out_path.write_bytes(Path(REMOTE_SCREEN).read_bytes())
        return True
    res = subprocess.run([PHONE_BIN, f"cat {REMOTE_SCREEN}"], stdout=subprocess.PIPE, timeout=20)
    if res.returncode == 0 and res.stdout.startswith(b"\x89PNG"):
        out_path.write_bytes(res.stdout)
        return True
    return False


def read_log_tail(lines: int = 80) -> str:
    return run_phone(f"LOG=$(ls -t {CLIENT_LOG_GLOB} 2>/dev/null | head -n 1); test -n \"$LOG\" && tail -n {int(lines)} \"$LOG\" || echo 'client.log not found'", timeout=15)


def cmd_launch(wait_s: int, out_dir: Path) -> dict:
    ready, reason = is_screen_ready()
    if not ready:
        return {"ok": False, "reason": reason}

    print(f"[phone_test] Abrindo RALauncher ({RAL_ACTIVITY})...")
    run_phone(f"am start -n {RAL_ACTIVITY}")
    time.sleep(3.0)

    w, h = get_screen_size()
    steps = []

    # Step 1: Select Terraria (top-left)
    nodes = dump_ui_nodes()
    n1 = find_node(nodes, ["terraria", "tmodloader"], (0.0, 0.0, 0.55, 0.55), w, h)
    if n1:
        tap_px(n1["cx"], n1["cy"], 1.5)
        steps.append({"step": "select_terraria", "mode": "ui", "label": n1["text"] or n1["desc"], "xy": [n1["cx"], n1["cy"]]})
    else:
        fx, fy = int(w * 0.22), int(h * 0.22)
        tap_px(fx, fy, 1.5)
        steps.append({"step": "select_terraria", "mode": "fallback", "xy": [fx, fy]})

    # Step 2: Click Launch / Abrir o jogo (bottom)
    nodes = dump_ui_nodes()
    w, h = get_screen_size()
    n2 = find_node(nodes, ["abrir", "iniciar", "jogar", "play", "launch", "open"], (0.0, 0.65, 1.0, 1.0), w, h)
    if n2:
        tap_px(n2["cx"], n2["cy"], 2.0)
        steps.append({"step": "open_game", "mode": "ui", "label": n2["text"] or n2["desc"], "xy": [n2["cx"], n2["cy"]]})
    else:
        fx, fy = int(w * 0.50), int(h * 0.88)
        tap_px(fx, fy, 2.0)
        steps.append({"step": "open_game", "mode": "fallback", "xy": [fx, fy]})

    # Step 3: Click Play again (top-right)
    nodes = dump_ui_nodes()
    w, h = get_screen_size()
    n3 = find_node(nodes, ["jogar", "play", "iniciar", "launch", "start"], (0.50, 0.0, 1.0, 0.45), w, h)
    if n3:
        tap_px(n3["cx"], n3["cy"], 1.0)
        steps.append({"step": "play_again", "mode": "ui", "label": n3["text"] or n3["desc"], "xy": [n3["cx"], n3["cy"]]})
    else:
        fx, fy = int(w * 0.85), int(h * 0.12)
        tap_px(fx, fy, 1.0)
        steps.append({"step": "play_again", "mode": "fallback", "xy": [fx, fy]})

    print(f"[phone_test] Aguardando {wait_s}s para carregar o jogo...")
    time.sleep(max(1, wait_s))

    shot_path = out_dir / "main_menu.png"
    captured = capture_screen(shot_path)
    tail = read_log_tail(120)
    mod_loaded = "tModMobile" in tail
    has_error = bool(re.search(r"Exception|FATAL|Crash", tail))
    return {
        "ok": captured and not has_error,
        "steps": steps,
        "screenshot": str(shot_path) if captured else None,
        "mod_seen_in_log": mod_loaded,
        "error_seen_in_log": has_error,
        "log_tail": tail[-1200:],
    }


def cmd_smoke(wait_s: int, out_dir: Path, dismiss_workshop: bool = True) -> dict:
    res = cmd_launch(wait_s, out_dir)
    if not res.get("ok") and not res.get("screenshot"):
        return res

    w, h = get_screen_size()
    if dismiss_workshop and "steam workshop" in (res.get("log_tail") or "").lower():
        print("[phone_test] Fechando aviso do Steam Workshop (Continuar)...")
        tap_px(int(w * 0.30), int(h * 0.89), 2.5, hold_ms=120)
        capture_screen(out_dir / "main_menu.png")

    extra = {}
    print("[phone_test] Abrindo Conquistas...")
    tap_px(int(w * 0.50), int(h * 0.51), 2.0, hold_ms=120)
    ach_path = out_dir / "achievements.png"
    extra["achievements"] = str(ach_path) if capture_screen(ach_path) else None

    print("[phone_test] Voltando ao menu inicial...")
    run_phone("input keyevent 111")  # KEYCODE_ESCAPE
    time.sleep(1.5)

    print("[phone_test] Abrindo Hub da Oficina...")
    tap_px(int(w * 0.50), int(h * 0.60), 2.0, hold_ms=120)
    ws_path = out_dir / "workshop.png"
    extra["workshop"] = str(ws_path) if capture_screen(ws_path) else None

    tail = read_log_tail(120)
    res["smoke_shots"] = extra
    res["error_seen_in_log"] = bool(re.search(r"Exception|FATAL|Crash", tail))
    res["ok"] = bool(res.get("screenshot")) and not res["error_seen_in_log"]
    res["log_tail"] = tail[-1200:]
    return res


def main() -> int:
    parser = argparse.ArgumentParser(description="tModMobile phone automation helper")
    sub = parser.add_subparsers(dest="cmd", required=True)

    p_launch = sub.add_parser("launch")
    p_launch.add_argument("--wait", type=int, default=35)
    p_launch.add_argument("--out-dir", type=Path, default=Path("/tmp/tmod_phone"))

    p_smoke = sub.add_parser("smoke")
    p_smoke.add_argument("--wait", type=int, default=35)
    p_smoke.add_argument("--out-dir", type=Path, default=Path("/tmp/tmod_phone"))
    p_smoke.add_argument("--no-dismiss-workshop", action="store_true")

    p_tap = sub.add_parser("tap")
    p_tap.add_argument("x", type=float)
    p_tap.add_argument("y", type=float)
    p_tap.add_argument("--wait", type=float, default=1.2)
    p_tap.add_argument("--hold-ms", type=int, default=120)
    p_tap.add_argument("--shot", type=Path, default=None)

    p_shot = sub.add_parser("shot")
    p_shot.add_argument("file", type=Path)

    p_logs = sub.add_parser("logs")
    p_logs.add_argument("--tail", type=int, default=80)

    args = parser.parse_args()
    if args.cmd == "launch":
        print(json.dumps(cmd_launch(args.wait, args.out_dir), ensure_ascii=False, indent=2))
    elif args.cmd == "smoke":
        print(json.dumps(cmd_smoke(args.wait, args.out_dir, dismiss_workshop=not args.no_dismiss_workshop), ensure_ascii=False, indent=2))
    elif args.cmd == "tap":
        w, h = get_screen_size()
        px = int(args.x * w) if 0.0 <= args.x <= 1.0 else int(args.x)
        py = int(args.y * h) if 0.0 <= args.y <= 1.0 else int(args.y)
        tap_px(px, py, args.wait, hold_ms=args.hold_ms)
        if args.shot:
            capture_screen(args.shot)
        print(json.dumps({"tapped": [px, py], "hold_ms": args.hold_ms, "screen": [w, h], "shot": str(args.shot) if args.shot else None}))
    elif args.cmd == "shot":
        ok = capture_screen(args.file)
        print(json.dumps({"ok": ok, "file": str(args.file), "log_tail": read_log_tail(30)[-600:]}))
    elif args.cmd == "logs":
        print(read_log_tail(args.tail))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
