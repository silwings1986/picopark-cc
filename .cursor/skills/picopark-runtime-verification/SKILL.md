---
name: picopark-runtime-verification
description: "Automates runtime verification for the picopark-cc Unity multiplayer project using two UnitySkills editor instances. Use when validating lobby flow, host/client startup, ready state, scene transitions to Level01, player collision blocking, runtime logs, or project-specific screenshots with main editor port 8090 and clone port 8091."
---

# PicoPark Runtime Verification

Use this skill for play-mode verification in this repository. Apply it after loading `unity-skills`, and use `fishnet-development` or `corgi-engine-development` only when the issue touches networking or Corgi runtime behavior.

## Workflow

1. Confirm two editor instances are already open and UnitySkills is running on both.
2. Treat port `8090` as the original editor and port `8091` as the ParrelSync clone.
3. Read [verification-playbook.md](references/verification-playbook.md) before driving gameplay.
4. Prefer Python helpers or direct Python REST calls to control UnitySkills. Prefer running project automation scripts from WSL2 when the task does not require native Windows APIs. Use [wait_for_unityskills.py](scripts/wait_for_unityskills.py) for REST recovery checks, and use [Invoke-UnitySkill.ps1](scripts/Invoke-UnitySkill.ps1) only as a fallback.
5. During development, use host-side screenshots first for UI issues, then use scene state, component properties, or logs as supporting evidence.
6. Capture screenshots only from the main editor on `8090`.
7. After finishing a feature change, stop automated validation at the “compiles cleanly, auto-starts a real host/client match, confirms both sides reach Level01 without error logs” checkpoint, then play the project notice MP3 silently and wait for the user to perform the final manual verification.

## Project Rules

- Do not write assets or call `scene_screenshot` on the clone editor. ParrelSync blocks clone-side asset writes.
- Prefer Python for local automation, file inspection, and UnitySkills REST calls.
- Prefer WSL2 as the default shell environment for project-side script execution and diagnostics when Windows-specific APIs are not required.
- Do not default to PowerShell when Python or WSL2 can do the same job more reliably. Reserve PowerShell for Windows-only operations such as Unity process control, `wsl.exe` orchestration, and other native system tasks.
- When implementing or debugging FishNet-related behavior, explicitly consult the local `fishnet-development` skill before making networking changes.
- Treat this project as UTF-8 only. For Python automation, force UTF-8 for source, stdout/stderr, and file I/O, and never rely on the system default encoding or attempt GBK decoding.
- Prefer Input System style runtime driving through `InputManager` fields, not direct `Transform` edits or direct gameplay state writes.
- Treat direct property mutation on gameplay data as a fallback for diagnosis only, not the default validation path.
- Prefer screenshots as the primary proof for UI behavior and use logs or component reads only to explain what the screenshot cannot show.
- Always pair automated acceptance with Unity log collection. Clear logs before focused runs when useful, then read logs again before declaring pass or fail.
- Before handing a build to the user for manual verification, clear logs if needed, run the full lobby startup flow, then confirm `debug_get_errors` is empty on both `8090` and `8091`. Do not notify the user while either editor still has fresh error logs.
- After a feature implementation is complete, do not continue into full automated acceptance. Instead: confirm compilation is clean, automatically run the standard lobby flow through Host, Client, both Ready buttons, and Start, verify both editors enter the level scene and both sides have no error logs, then play `scripts/notice_success.mp3` silently through the Python helper so the user can take over validation.
- Treat the acceptance workflow in this skill as the canonical source of truth even after context compression. Do not re-discover REST routes, button-click methods, or play-mode sequencing from scratch if the conversation history is summarized; reopen this skill and follow the documented flow and helper scripts directly.
- Treat the bundled helpers as the stable implementation of the workflow. Reuse them before inventing ad hoc acceptance scripts, especially for shared recompile, REST recovery, silent notification, and the host/client lobby startup sequence.
- For feature handoff in this project, use `scripts/handoff_level01.py` as the default and canonical delivery script. Do not handcraft a new end-to-end handoff flow unless this script itself needs a fix.
- After exiting Play mode, wait a few extra seconds and re-check editor state before loading scenes or issuing the next editor command.
- Before any scene, prefab, or asset modification step, first confirm the relevant Unity editor has fully exited Play mode. Do not attempt persistent scene or asset changes while Play mode is still active.
- Never directly edit `.unity` scene files in this project. Scene-object changes must go through UnitySkills editor operations inside Unity. If the editor-side workflow cannot perform the required scene change, stop and report the blocker instead of modifying the scene file manually.
- When a scene-object operation returns a result that does not match the editor state, check the Unity editor logs first and look for a real editor-side error before assuming UnitySkills lacks the capability.
- After entering Play mode or triggering a domain reload, use the fast Python health checker first instead of long manual waits.
- After `asset_refresh` or any domain reload, do not immediately read Unity logs or call debug/log skills. Wait for UnitySkills to recover and confirm stable REST health first.
- If a Unity editor stays stuck in domain reload for more than 20 seconds, stop waiting and treat it as hung. The recovery action is to kill that editor process and restart it.
- If UnitySkills appears stalled, first bring both Unity editor windows to the foreground, wait a few seconds, and then re-check `/health` before escalating to heavier recovery steps.
- If UnitySkills looks down, first retry the full `editor_stop -> asset_refresh -> wait for REST` recovery flow before treating it as a blocker.
- When verification needs fresh scripts or asset changes, always stop Play mode first, wait for both editors to settle, run asset reload/refresh in edit mode, then enter Play mode again for the real acceptance run.
- You may switch scenes freely during development or verification, but after finishing a round of changes you must return both editors to `Lobby`.
- Prefer `component_get_properties` on `NetworkLevelPlayer`, `Transform`, and `BoxCollider2D` to prove collision behavior.
- Stop both editors before executing editor-time prefab repair or fix menu commands.
- Do not run skill validation after routine updates to project skill documents unless a change introduced a real formatting concern or the user explicitly asks for validation.

## Verification Targets

- Lobby flow: Host, Client, Ready, Start
- Scene load into `Level01`
- Clean host/client logs after full lobby startup and level entry
- Owner mapping for spawned `LevelPlayer(Clone)` objects
- Runtime collision blocking between players
- Visual confirmation from the main editor only
- UI state confirmation with screenshots first
- Unity log evidence captured for every acceptance run
- Manual handoff after compile success and Play mode entry for final validation

## Resources

- Detailed flow: [verification-playbook.md](references/verification-playbook.md)
- Fast REST recovery helper: [wait_for_unityskills.py](scripts/wait_for_unityskills.py)
- Silent MP3 notice helper: [play_notice.py](scripts/play_notice.py)
- REST helper: [Invoke-UnitySkill.ps1](scripts/Invoke-UnitySkill.ps1)
