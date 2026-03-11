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


def probe_ports(ports: list[int], timeout: float) -> dict[int, dict]:
    result: dict[int, dict] = {}
    for port in ports:
        try:
            result[port] = {"ok": True, "health": call_health(port, timeout=timeout)}
        except Exception as exc:  # noqa: BLE001
            result[port] = {"ok": False, "error": str(exc)}
    return result


def wait_for_health(
    ports: list[int],
    max_wait: float,
    interval: float,
    timeout: float,
    consecutive_successes: int = 2,
) -> tuple[bool, list[dict]]:
    history: list[dict] = []
    success_count = 0
    deadline = time.time() + max_wait

    while time.time() < deadline:
        snapshot = {
            "elapsed": round(max_wait - max(0.0, deadline - time.time()), 2),
            "ports": probe_ports(ports, timeout=timeout),
        }
        history.append(snapshot)
        all_ok = all(snapshot["ports"][port]["ok"] for port in ports)
        if all_ok:
            success_count += 1
            if success_count >= consecutive_successes:
                return True, history
        else:
            success_count = 0
        time.sleep(interval)

    return False, history


def refresh_flow(ports: list[int]) -> list[dict]:
    actions: list[dict] = []
    reachable = []
    for port, status in probe_ports(ports, timeout=1.5).items():
        if status["ok"]:
            reachable.append(port)

    for port in reachable:
        state = call_skill(port, "editor_get_state").get("result", {})
        actions.append({"port": port, "skill": "editor_get_state", "result": state})
        if state.get("isPlaying"):
            actions.append({"port": port, "skill": "editor_stop", "result": call_skill(port, "editor_stop")})

    if reachable:
        time.sleep(4.0)

    for port in reachable:
        state = call_skill(port, "editor_get_state").get("result", {})
        actions.append({"port": port, "skill": "editor_get_state_after_stop", "result": state})
        actions.append({"port": port, "skill": "asset_refresh", "result": call_skill(port, "asset_refresh")})

    return actions


def main() -> int:
    parser = argparse.ArgumentParser(description="Wait for UnitySkills REST, with fast polling and one refresh retry.")
    parser.add_argument("--ports", nargs="*", type=int, default=list(DEFAULT_PORTS))
    parser.add_argument("--initial-wait", type=float, default=12.0)
    parser.add_argument("--recovery-wait", type=float, default=25.0)
    parser.add_argument("--interval", type=float, default=0.75)
    parser.add_argument("--http-timeout", type=float, default=2.0)
    parser.add_argument("--skip-refresh-retry", action="store_true")
    args = parser.parse_args()

    report: dict = {
        "ports": args.ports,
        "initial_wait_seconds": args.initial_wait,
        "recovery_wait_seconds": args.recovery_wait,
        "interval_seconds": args.interval,
    }

    ok, initial_history = wait_for_health(
        args.ports,
        max_wait=args.initial_wait,
        interval=args.interval,
        timeout=args.http_timeout,
    )
    report["initial_probe"] = initial_history
    if ok:
        report["status"] = "ok"
        print(json.dumps(report, ensure_ascii=False, indent=2))
        return 0

    if args.skip_refresh_retry:
        report["status"] = "failed"
        report["reason"] = "health check timed out and refresh retry was skipped"
        print(json.dumps(report, ensure_ascii=False, indent=2))
        return 1

    report["refresh_retry"] = refresh_flow(args.ports)
    ok, recovery_history = wait_for_health(
        args.ports,
        max_wait=args.recovery_wait,
        interval=args.interval,
        timeout=args.http_timeout,
    )
    report["recovery_probe"] = recovery_history
    report["status"] = "ok" if ok else "failed"
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
