#!/usr/bin/env python3
# -*- coding: utf-8 -*-

import argparse
import ctypes
import sys
import time
from pathlib import Path


def _mci(command: str) -> int:
    return ctypes.windll.winmm.mciSendStringW(command, None, 0, None)


def play_mp3_hidden(path: Path, wait_seconds: float = 0.0) -> None:
    if not path.exists():
        raise FileNotFoundError(path)

    alias = "codex_notice"
    _mci(f"close {alias}")
    err = _mci(f'open "{path}" type mpegvideo alias {alias}')
    if err != 0:
        raise RuntimeError(f"mci open failed: {err}")

    err = _mci(f"play {alias}")
    if err != 0:
        _mci(f"close {alias}")
        raise RuntimeError(f"mci play failed: {err}")

    if wait_seconds > 0:
        time.sleep(wait_seconds)


def main() -> int:
    parser = argparse.ArgumentParser(description="Play an MP3 notice sound silently without opening Media Player UI.")
    parser.add_argument("path", help="Absolute path to the MP3 file")
    parser.add_argument("--wait", type=float, default=0.0, help="Optional small wait after play starts")
    args = parser.parse_args()

    play_mp3_hidden(Path(args.path), wait_seconds=args.wait)
    print(args.path)
    return 0


if __name__ == "__main__":
    sys.exit(main())
