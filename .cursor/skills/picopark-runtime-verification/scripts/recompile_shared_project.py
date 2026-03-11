#!/usr/bin/env python3
# -*- coding: utf-8 -*-

import argparse
import json
import sys
import time
import urllib.error
import urllib.request


DEFAULT_PORTS = (8090, 8091)


def call_health(port: int, timeout: float = 2.0) -> dict:
    with urllib.request.urlopen(f"http://127.0.0.1:{port}/health", timeout=timeout) as resp:
        return json.loads(resp.read().decode("utf-8"))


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
        return json.loads(resp.read().decode("utf-8"))


def health_ok(port: int, timeout: float = 2.0) -> bool:
    try:
        data = call_health(port, timeout=timeout)
        return data.get("status") == "ok"
    except Exception:
        return False


def wait_for_sequential_recovery(ports: list[int], max_wait: float, interval: float, timeout: float) -> list[dict]:
    history: list[dict] = []
    deadline = time.time() + max_wait
    current_index = 0
    stable_successes = 0

    while time.time() < deadline:
        snapshot = {"elapsed": round(max_wait - max(0.0, deadline - time.time()), 2), "ports": {}}
        for port in ports:
            try:
                health = call_health(port, timeout=timeout)
                snapshot["ports"][str(port)] = {"ok": True, "health": health}
            except Exception as exc:  # noqa: BLE001
                snapshot["ports"][str(port)] = {"ok": False, "error": f"{type(exc).__name__}: {exc}"}
        history.append(snapshot)

        target_port = str(ports[current_index])
        target_ok = snapshot["ports"].get(target_port, {}).get("ok", False)
        if target_ok:
            stable_successes += 1
            if stable_successes >= 1:
                current_index += 1
                stable_successes = 0
                if current_index >= len(ports):
                    return history
        else:
            stable_successes = 0

        time.sleep(interval)

    raise TimeoutError(json.dumps(history, ensure_ascii=False, indent=2))


def wait_for_not_playing(port: int, max_wait: float, interval: float) -> dict:
    deadline = time.time() + max_wait
    last_state = {}
    while time.time() < deadline:
        last_state = call_skill(port, "editor_get_state")
        result = last_state.get("result", last_state)
        if result.get("success") is False:
            time.sleep(interval)
            continue
        if not result.get("isPlaying") and not result.get("isPaused"):
            return result
        time.sleep(interval)
    raise TimeoutError(f"Port {port} did not stop play mode in time: {last_state}")


def normalize_result(response: dict) -> dict:
    return response.get("result", response)


def wait_for_editor_ready(port: int, max_wait: float, interval: float) -> dict:
    deadline = time.time() + max_wait
    stable_successes = 0
    last_state = {}
    while time.time() < deadline:
        try:
            last_state = normalize_result(call_skill(port, "editor_get_state"))
        except Exception as exc:  # noqa: BLE001
            last_state = {"transientError": f"{type(exc).__name__}: {exc}"}
            stable_successes = 0
            time.sleep(interval)
            continue
        if not last_state.get("isCompiling", False):
            stable_successes += 1
            if stable_successes >= 2:
                return last_state
        else:
            stable_successes = 0
        time.sleep(interval)
    raise TimeoutError(f"Port {port} did not become editor-ready in time: {last_state}")


def main() -> int:
    parser = argparse.ArgumentParser(description="Trigger one shared-project recompile and wait for both editors to recover.")
    parser.add_argument("--trigger-port", type=int, default=8090)
    parser.add_argument("--ports", nargs="*", type=int, default=list(DEFAULT_PORTS))
    parser.add_argument("--wait-seconds", type=float, default=20.0)
    parser.add_argument("--interval", type=float, default=0.25)
    parser.add_argument("--http-timeout", type=float, default=2.0)
    parser.add_argument("--stop-play-first", action="store_true")
    parser.add_argument("--use-asset-refresh", action="store_true")
    args = parser.parse_args()

    report: dict = {
        "triggerPort": args.trigger_port,
        "ports": args.ports,
        "stopPlayFirst": args.stop_play_first,
        "triggerSkill": "asset_refresh" if args.use_asset_refresh else "debug_force_recompile",
        "actions": [],
    }

    if args.stop_play_first:
        for port in args.ports:
            state = normalize_result(call_skill(port, "editor_get_state"))
            report["actions"].append({"port": port, "skill": "editor_get_state", "result": state})
            if state.get("isPlaying"):
                stop = normalize_result(call_skill(port, "editor_stop"))
                report["actions"].append({"port": port, "skill": "editor_stop", "result": stop})
        time.sleep(0.6)
        for port in args.ports:
            stopped = wait_for_not_playing(port, max_wait=6.0, interval=0.25)
            report["actions"].append({"port": port, "skill": "wait_for_not_playing", "result": stopped})

    trigger_skill = "asset_refresh" if args.use_asset_refresh else "debug_force_recompile"
    trigger_result = normalize_result(call_skill(args.trigger_port, trigger_skill))
    report["actions"].append({"port": args.trigger_port, "skill": trigger_skill, "result": trigger_result})

    time.sleep(0.35)
    try:
        report["healthHistory"] = wait_for_sequential_recovery(
            args.ports,
            max_wait=args.wait_seconds,
            interval=args.interval,
            timeout=args.http_timeout,
        )
        ready0 = wait_for_editor_ready(args.trigger_port, max_wait=args.wait_seconds, interval=args.interval)
        report["actions"].append({"port": args.trigger_port, "skill": "wait_for_editor_ready", "result": ready0})

        for port in args.ports:
            if port == args.trigger_port:
                continue
            refresh = normalize_result(call_skill(port, "asset_refresh"))
            report["actions"].append({"port": port, "skill": "asset_refresh", "result": refresh})
            time.sleep(0.35)
            ready_other = wait_for_editor_ready(port, max_wait=args.wait_seconds, interval=args.interval)
            report["actions"].append({"port": port, "skill": "wait_for_editor_ready", "result": ready_other})

        report["status"] = "ok"
        print(json.dumps(report, ensure_ascii=False, indent=2))
        return 0
    except TimeoutError as exc:
        report["status"] = "failed"
        report["error"] = str(exc)
        print(json.dumps(report, ensure_ascii=False, indent=2))
        return 1


if __name__ == "__main__":
    sys.exit(main())
