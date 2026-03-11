#!/usr/bin/env python3
# -*- coding: utf-8 -*-

import argparse
import json
import subprocess
import sys
import time
import urllib.request
from pathlib import Path


DEFAULT_PORTS = (8090, 8091)
DEFAULT_LOBBY_SCENE = "Assets/Game/Scenes/Lobby.unity"
DEFAULT_LEVEL_NAME = "Level01"
FAIL_FAST_SECONDS = 10.0
BUTTON_WAIT_SHORT = 1.5
BUTTON_WAIT_CONNECT = 3.0
LEVEL_WAIT = 20.0
POLL_FAST = 0.2


def call_skill(port: int, skill: str, payload: dict | None = None, timeout: float = 30.0) -> dict:
    req = urllib.request.Request(
        f"http://127.0.0.1:{port}/skill/{skill}",
        data=json.dumps(payload or {}, ensure_ascii=False).encode("utf-8"),
        headers={
            "Content-Type": "application/json; charset=utf-8",
            "X-Agent-Id": "Codex",
        },
        method="POST",
    )
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        raw = resp.read().decode("utf-8")
    data = json.loads(raw) if raw else {}
    if data.get("status") == "error":
        raise RuntimeError(data.get("error", f"{skill} failed"))
    return data.get("result", data)


def call_health(port: int, timeout: float = 4.0) -> dict:
    with urllib.request.urlopen(f"http://127.0.0.1:{port}/health", timeout=timeout) as resp:
        return json.loads(resp.read().decode("utf-8"))


def wait_for_health(port: int, max_wait: float = FAIL_FAST_SECONDS, interval: float = POLL_FAST) -> dict:
    deadline = time.time() + max_wait
    stable = 0
    last = None
    while time.time() < deadline:
        try:
            last = call_health(port)
            if last.get("status") == "ok":
                stable += 1
                if stable >= 2:
                    return last
            else:
                stable = 0
        except Exception as exc:  # noqa: BLE001
            last = repr(exc)
            stable = 0
        time.sleep(interval)
    raise TimeoutError(f"Port {port} health timeout: {last}")


def wait_for_editor_state(
    port: int,
    *,
    is_playing: bool | None = None,
    max_wait: float = FAIL_FAST_SECONDS,
    interval: float = POLL_FAST,
) -> dict:
    deadline = time.time() + max_wait
    last = None
    while time.time() < deadline:
        last = call_skill(port, "editor_get_state")
        if is_playing is not None and last.get("isPlaying") != is_playing:
            time.sleep(interval)
            continue
        if last.get("isCompiling"):
            time.sleep(interval)
            continue
        return last
    raise TimeoutError(f"Port {port} editor state timeout: {last}")


def wait_for_scene(port: int, scene_name: str, max_wait: float = LEVEL_WAIT, interval: float = POLL_FAST) -> dict:
    deadline = time.time() + max_wait
    last = None
    while time.time() < deadline:
        last = call_skill(port, "scene_get_info")
        current = last.get("sceneName") or last.get("name")
        if current == scene_name:
            return last
        time.sleep(interval)
    raise TimeoutError(f"Port {port} scene timeout for {scene_name}: {last}")


def stop_play_if_needed(port: int) -> None:
    state = call_skill(port, "editor_get_state")
    if state.get("isPaused"):
        call_skill(port, "editor_pause")
    if state.get("isPlaying"):
        call_skill(port, "editor_stop")


def extract_objects(result: dict) -> list[dict]:
    return result.get("results") or result.get("objects") or []


def wait_for_button(port: int, button_name: str, max_wait: float = BUTTON_WAIT_SHORT, interval: float = POLL_FAST) -> dict:
    deadline = time.time() + max_wait
    last = None
    while time.time() < deadline:
        last = call_skill(port, "gameobject_find", {"searchMethod": "by_name", "searchTerm": button_name})
        for item in extract_objects(last):
            if item.get("name") == button_name:
                return item
        time.sleep(interval)
    raise TimeoutError(f"Port {port} button {button_name} not found: {last}")


def click_button(port: int, button_name: str, max_wait: float = BUTTON_WAIT_SHORT) -> dict:
    wait_for_button(port, button_name, max_wait=max_wait)
    return call_skill(
        port,
        "event_invoke",
        {
            "objectName": button_name,
            "componentName": "Button",
            "eventName": "onClick",
        },
    )


def run_recompile(script_path: Path) -> dict:
    cp = subprocess.run(
        [sys.executable, "-X", "utf8", str(script_path)],
        capture_output=True,
        text=True,
        encoding="utf-8",
        check=False,
    )
    if cp.returncode != 0:
        raise RuntimeError(cp.stdout or cp.stderr or f"recompile script failed: {cp.returncode}")
    return json.loads(cp.stdout)


def play_notice(script_path: Path, mp3_path: Path) -> None:
    subprocess.run(
        [sys.executable, "-X", "utf8", str(script_path), str(mp3_path), "--wait", "0.2"],
        capture_output=True,
        text=True,
        encoding="utf-8",
        check=False,
    )


def mark_step(report: dict, name: str, started_at: float) -> None:
    report["steps"].append(
        {
            "name": name,
            "status": "ok",
            "elapsedSeconds": round(time.time() - started_at, 2),
        }
    )


def main() -> int:
    parser = argparse.ArgumentParser(description="Run the standard Level01 manual-handoff flow.")
    parser.add_argument("--host-port", type=int, default=DEFAULT_PORTS[0])
    parser.add_argument("--clone-port", type=int, default=DEFAULT_PORTS[1])
    parser.add_argument("--lobby-scene", default=DEFAULT_LOBBY_SCENE)
    parser.add_argument("--level-name", default=DEFAULT_LEVEL_NAME)
    parser.add_argument("--recompile-script", default="recompile_shared_project.py")
    parser.add_argument("--play-notice-script", default="play_notice.py")
    parser.add_argument("--notice-mp3", default=str(Path.cwd() / "scripts" / "notice_success.mp3"))
    args = parser.parse_args()

    host_port = args.host_port
    clone_port = args.clone_port
    script_dir = Path(__file__).resolve().parent
    recompile_script = (script_dir / args.recompile_script).resolve()
    play_notice_script = (script_dir / args.play_notice_script).resolve()
    notice_mp3 = Path(args.notice_mp3).resolve()

    report: dict = {
        "hostPort": host_port,
        "clonePort": clone_port,
        "lobbyScene": args.lobby_scene,
        "levelName": args.level_name,
        "steps": [],
    }

    try:
        started = time.time()
        for port in (host_port, clone_port):
            stop_play_if_needed(port)
        for port in (host_port, clone_port):
            wait_for_health(port, FAIL_FAST_SECONDS)
            wait_for_editor_state(port, is_playing=False, max_wait=FAIL_FAST_SECONDS)
        mark_step(report, "stop_play", started)

        started = time.time()
        for port in (host_port, clone_port):
            call_skill(port, "scene_load", {"scenePath": args.lobby_scene})
        for port in (host_port, clone_port):
            wait_for_scene(port, "Lobby", FAIL_FAST_SECONDS)
        mark_step(report, "load_lobby", started)

        started = time.time()
        report["recompile"] = run_recompile(recompile_script)
        mark_step(report, "shared_recompile", started)

        started = time.time()
        for port in (host_port, clone_port):
            call_skill(port, "console_clear")
        mark_step(report, "clear_logs", started)

        started = time.time()
        for port in (host_port, clone_port):
            call_skill(port, "editor_play")
        for port in (host_port, clone_port):
            wait_for_health(port, FAIL_FAST_SECONDS)
            wait_for_editor_state(port, is_playing=True, max_wait=FAIL_FAST_SECONDS)
        mark_step(report, "enter_play", started)

        started = time.time()
        click_button(host_port, "HostButton", max_wait=BUTTON_WAIT_SHORT)
        click_button(clone_port, "ClientButton", max_wait=BUTTON_WAIT_SHORT)
        wait_for_button(clone_port, "ReadyButton", max_wait=BUTTON_WAIT_CONNECT)
        time.sleep(0.35)
        click_button(clone_port, "ReadyButton", max_wait=BUTTON_WAIT_CONNECT)
        wait_for_button(host_port, "ReadyButton", max_wait=BUTTON_WAIT_CONNECT)
        time.sleep(0.2)
        click_button(host_port, "ReadyButton", max_wait=BUTTON_WAIT_CONNECT)
        wait_for_button(host_port, "StartButton", max_wait=BUTTON_WAIT_CONNECT)
        time.sleep(0.2)
        click_button(host_port, "StartButton", max_wait=BUTTON_WAIT_CONNECT)
        mark_step(report, "lobby_buttons", started)

        started = time.time()
        for port in (host_port, clone_port):
            wait_for_scene(port, args.level_name, LEVEL_WAIT)
        mark_step(report, "wait_level", started)

        started = time.time()
        errors = {
            str(host_port): call_skill(host_port, "debug_get_errors"),
            str(clone_port): call_skill(clone_port, "debug_get_errors"),
        }
        report["errors"] = errors
        if errors[str(host_port)].get("count", 0) or errors[str(clone_port)].get("count", 0):
            raise RuntimeError("debug_get_errors returned non-zero counts")
        mark_step(report, "check_errors", started)

        started = time.time()
        play_notice(play_notice_script, notice_mp3)
        mark_step(report, "play_notice", started)
        report["status"] = "ok"
        print(json.dumps(report, ensure_ascii=False, indent=2))
        return 0
    except Exception as exc:  # noqa: BLE001
        report["status"] = "failed"
        report["failure"] = {
            "type": type(exc).__name__,
            "message": str(exc),
        }
        print(json.dumps(report, ensure_ascii=False, indent=2))
        return 1


if __name__ == "__main__":
    sys.exit(main())
