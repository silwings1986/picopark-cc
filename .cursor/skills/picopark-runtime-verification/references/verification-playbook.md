# Runtime Verification Playbook

## Preconditions

- Open the original editor on port `8090`.
- Open the ParrelSync clone editor on port `8091`.
- Keep both editors on the `Lobby` scene unless the test flow moves them.
- Start UnitySkills in both editors.
- Use `127.0.0.1`, not `localhost`.
- For feature-complete handoff, stop after “compiles cleanly + completes the real lobby startup flow into Level01 + confirms both editors have no fresh error logs”, silently play `scripts/notice_success.mp3`, and leave the project at that point for manual validation instead of continuing with automated acceptance.

## Compression-Proof Rule

- This file is the canonical acceptance workflow for the project. If conversation context is compressed or summarized, do not rebuild the process from memory.
- Reopen this playbook first, then execute the documented steps and helpers exactly.
- Do not re-guess REST endpoints, payload shapes, scene query fields, or UI button invocation methods after compression. Use the methods already recorded here.
- Prefer updating this playbook when a workflow is corrected instead of relying on short-term conversational memory.

## Port Roles

- `8090`: main/original editor, allowed to save screenshots under `Assets/Screenshots/`
- `8091`: clone editor, runtime control and log inspection only

## REST Helper

Prefer Python for UnitySkills REST calls. Prefer WSL2 as the default environment for project automation and diagnostics when the task does not require Windows-only APIs. Use the bundled PowerShell script only when Python is unavailable or the step must run on native Windows.

Treat the project as UTF-8 only:

- force UTF-8 for Python source, stdout/stderr, and file I/O
- use `encoding="utf-8"` for file reads and writes
- prefer `python -X utf8 -` for inline scripts when running from the shell
- never rely on the Windows default code page and never attempt GBK decoding

Shell preference:

- use Python first for automation helpers and ad hoc diagnostics
- when a script can run equally well on Linux, prefer WSL2 over native PowerShell
- keep PowerShell for Windows-native needs such as `wsl.exe`, Unity process control, or other OS-specific operations
- for FishNet networking issues, read the local `fishnet-development` skill before changing networked gameplay code or scene networking setup

Skill maintenance:

- routine edits to project skill documents do not require running the skill validator afterward
- only validate a skill update when a formatting issue is actually in doubt or the user explicitly asks for validation

Preferred Python pattern:

```python
import json
import urllib.request

def call_unity_skill(port: int, skill: str, payload: dict | None = None) -> dict:
    data = json.dumps(payload or {}).encode("utf-8")
    req = urllib.request.Request(
        f"http://127.0.0.1:{port}/skill/{skill}",
        data=data,
        headers={
            "Content-Type": "application/json; charset=utf-8",
            "X-Agent-Id": "Codex",
        },
        method="POST",
    )
    with urllib.request.urlopen(req, timeout=60) as resp:
        return json.loads(resp.read().decode("utf-8"))
```

Prefer the bundled fast recovery helper instead of hand-written long polling:

```powershell
python -X utf8 .cursor/skills/picopark-runtime-verification/scripts/wait_for_unityskills.py
```

This helper intentionally:

- polls `/health` quickly with short intervals instead of waiting for a long fixed timeout
- requires a small number of consecutive healthy responses to avoid false positives
- if UnitySkills looks hung, first bring both Unity editor windows to the foreground and wait a few seconds before the next `/health` check
- if REST still looks down, first retries the standard recovery flow: `editor_stop` when needed, then `asset_refresh`, then a second short health wait
- only treats UnitySkills as blocked after that retry path fails

PowerShell fallback:

```powershell
powershell -ExecutionPolicy Bypass -File .cursor/skills/picopark-runtime-verification/scripts/Invoke-UnitySkill.ps1 -Port 8090 -Skill editor_get_state
```

If Python is blocked and you need an inline fallback, use this PowerShell pattern:

```powershell
function Call-UnitySkill($port, $skill, $payload = @{}) {
  $headers = @{ 'X-Agent-Id' = 'Codex' }
  $json = $payload | ConvertTo-Json -Depth 12 -Compress
  Invoke-RestMethod -Uri ("http://127.0.0.1:{0}/skill/{1}" -f $port, $skill) -Method Post -Headers $headers -ContentType 'application/json; charset=utf-8' -Body $json
}
```

## Standard Lobby Flow

1. Call `editor_play` on `8090` and `8091`.
2. On `8090`, invoke `HostButton` through `event_invoke` on `Button.onClick`.
3. On `8091`, invoke `ClientButton` through `event_invoke` on `Button.onClick`.
4. On `8091`, invoke `ReadyButton` through `event_invoke` on `Button.onClick`.
5. On `8090`, invoke `ReadyButton` through `event_invoke` on `Button.onClick`.
6. On `8090`, invoke `StartButton` through `event_invoke` on `Button.onClick`.
7. Wait until both editors load `Level01`.

Host must also click Ready. If only the client is ready, the match does not start.

Before notifying the user for manual verification, treat this entire lobby flow as mandatory and confirm both editors have no fresh error logs after entering `Level01`.

Button lookup details:

- `gameobject_find` may return `objects` instead of `results`; support both.
- The stable runtime invocation path for lobby buttons is `event_invoke` on component `Button`, event `onClick`.
- Do not assume `component_invoke` exists in the current UnitySkills build.

## Final Verification Handoff

When the task is feature development rather than focused debugging:

1. Finish the code change.
2. Stop Play mode if needed.
3. Run `asset_refresh` in edit mode.
4. Confirm compilation is clean with logs or editor state.
5. Clear focused logs when useful.
6. Enter Play mode again on both editors.
7. Run the full lobby startup flow: Host on `8090`, Client on `8091`, Client Ready, Host Ready, then Start on `8090`.
8. Wait until both editors load `Level01`.
9. Read `debug_get_errors` on both `8090` and `8091`, and only continue if both are empty.
10. Silently play `scripts/notice_success.mp3` through the Python helper and wait there for the user to perform the final runtime verification.

Do not continue with full automated gameplay acceptance after this handoff unless the user explicitly asks for it.

Default implementation rule:

- Use `scripts/handoff_level01.py` as the default implementation of this handoff flow.
- Do not rewrite the end-to-end handoff inline unless `handoff_level01.py` is the thing being repaired.
- If the flow needs tuning, patch `handoff_level01.py` and keep this playbook aligned with that script.

Shared recompile rules:

- Do not trigger recompilation on both editors.
- Trigger `debug_force_recompile` only on `8090`.
- After `8090` is healthy again, explicitly wait for its editor state to settle (`isCompiling = false`).
- `8091` does not need its own compile trigger. It only needs to complete its own domain reload and restart REST successfully.
- After the host-side recompile recovers, drive clone-side reload completion through the shared helper flow rather than inventing a second compile trigger.

Canonical helper entry points:

- shared recompile: `scripts/recompile_shared_project.py`
- full Level01 handoff: `scripts/handoff_level01.py`
- UnitySkills recovery: `scripts/wait_for_unityskills.py`
- silent notification: `scripts/play_notice.py`

When context is compressed, restart from these helpers first instead of writing a fresh inline acceptance flow unless a helper truly needs a patch.

Silent notice helper:

```powershell
python -X utf8 .cursor/skills/picopark-runtime-verification/scripts/play_notice.py D:\Learn\picopark-cc\scripts\notice_success.mp3 --wait 0.2
```

## Runtime Object Discovery

Use `scene_find_objects` with `namePattern = "LevelPlayer"`, then inspect the returned `LevelPlayer(Clone)` objects.

Use `component_get_properties` on `NetworkLevelPlayer` to identify:

- `OwnerClientId`
- `IsOwner`
- any additional ownership flags needed for the check

Then inspect `Transform` and `BoxCollider2D` on the same object to verify position and collider size.

## Movement Control

Do not move players by setting `Transform.position`. Runtime systems overwrite it.

Do not rely on `SendKeys` or window activation for normal verification. It was unreliable in this project.

Prefer Input System compatible driving through `InputManager`:

1. Set `InputDetectionActive = false`
2. Set `_primaryMovement = "(1,0)"` or `"(-1,0)"`
3. Wait for movement
4. Reset `_primaryMovement = "(0,0)"`
5. Set `InputDetectionActive = true`

This is the preferred way to drive a local player for deterministic checks.

Project implementation note:

- The existing runtime driver is `Assets/Game/Scripts/RuntimeInputAutomation.cs`.
- Reuse it for movement and jump simulation instead of ad hoc transform writes.

Avoid direct mutation of gameplay data during normal validation. If a direct property write is used for diagnosis, record that it was diagnostic-only and re-run the real acceptance flow with simulated input before marking the item as passed.

## Collision Verification Pattern

1. Spawn both players into `Level01`.
2. Identify which runtime object belongs to the host owner and which belongs to the clone owner.
3. Move one player toward the other through `InputManager`.
4. Read both `Transform.position` values.
5. Confirm the moving player stops before crossing the other player's x-position.
6. Reverse the direction and confirm the second player also cannot cross through.
7. Read `BoxCollider2D` size if the visual gap needs explanation.

Project-specific evidence from prior validation:

- collision blocking worked when the host moved from about `x = -6` toward a clone player near `x = -2`
- widening `BoxCollider2D` from `0.5` to `0.7` made the stop point earlier and reduced the visual overlap feeling

Treat these as reference observations, not hardcoded assertions.

## Screenshot Rule

Use `scene_screenshot` only on `8090`.

If you call it on `8091`, ParrelSync may show an `Asset modifications saving detected and blocked` dialog because the clone instance cannot write asset files.

For UI verification, treat screenshots as the primary evidence:

1. Capture a host-side screenshot for the UI state under test.
2. Use logs, object reads, or text property reads only as supporting evidence.
3. Do not mark a UI requirement as passed from data inspection alone when a screenshot can reasonably prove it.

## Logs And Debugging

- Prefer Python scripts for ad hoc diagnostics and REST orchestration.
- Treat Unity logs as required acceptance evidence, not optional debugging output.
- Use `console_clear` before a focused run when you need cleaner evidence.
- Use `console_get_logs` or `debug_get_errors` after every acceptance run before marking it pass or fail.
- After `asset_refresh` or any domain reload, do not call `console_get_logs`, `debug_get_errors`, or similar log/debug skills immediately. First wait for UnitySkills recovery and confirm stable `/health`.
- If you accidentally run prefab repair or menu fix steps during Play mode, expect misleading runtime errors.

## Unsafe Timing

Do not execute prefab fix or rebuild menu actions during Play mode. Stop both editors first, then run editor-time repair, then re-enter play mode.

Before any scene save, scene object edit, prefab edit, or asset mutation step, first confirm the target editor is no longer in Play mode. Scene and asset changes made while Play mode is still active are not reliable and must not be treated as persistent.

Never directly edit `.unity` scene files in this project. When a task requires changing scene objects, those changes must go through UnitySkills editor actions inside Unity. If the editor-side path cannot perform the required scene change reliably, stop and report the blocker instead of modifying the scene file manually.

If a scene-object edit reports success but the editor state does not match the expected result, do not immediately assume UnitySkills is missing capability. First read the Unity editor logs and confirm whether Unity itself rejected the operation or reported a component conflict.

If a validation depends on new scripts or asset changes, do not validate in the current Play session. Stop both editors, wait for `isPlaying = false` and `isPaused = false`, run `asset_refresh` in edit mode, wait for UnitySkills to recover, and only then start a fresh Play session for the acceptance run.

Scene switching is allowed during development and verification, but once a change round is complete, return both editors to the `Lobby` scene before stopping.

After calling `editor_stop`, wait a few extra seconds before the next step. Then confirm `editor_get_state` reports `isPlaying = false` and `isPaused = false` before loading scenes or issuing editor-only commands. Do not assume the stop command has fully settled immediately.

After calling `editor_play` or after any operation likely to trigger a domain reload, do not default to a long manual sleep. Run the fast recovery helper or equivalent short-interval polling first. If REST does not come back quickly, retry the full `editor_stop -> asset_refresh -> wait for REST` flow before escalating.

If a domain reload still has not completed after 20 seconds, treat that Unity editor as hung. Stop waiting, kill the stuck editor process, restart it, and only then continue the recovery flow.

## Recommended Outputs

For a completed verification, keep:

- active scene names from both editors
- object ownership evidence
- final positions of both players
- collider size if spacing matters
- one host-side screenshot when visuals matter
- a host-side screenshot as the default proof for UI checks
- Unity log output from the focused run

For a feature-complete handoff, keep:

- confirmation that `asset_refresh` completed
- confirmation that the full lobby flow completed and both editors entered `Level01`
- confirmation that `debug_get_errors` was empty on both `8090` and `8091`
- confirmation that the project was left in Play mode for manual validation
- a silent MP3 notification to hand validation back to the user
