---
name: fishnet-development
description: "Official-docs-based guidance for developing Unity multiplayer features with FishNet. Use when working on FishNet networking, NetworkObject/NetworkBehaviour, SyncVar/SyncList/SyncDictionary, ServerRpc/ObserversRpc/TargetRpc, host mode, scene transitions, observer conditions, scene objects, prediction, NetworkTransform, ownership, spawning, despawning, or FishNet-specific runtime errors."
---

# FishNet Development

Use this skill when the task touches FishNet gameplay code, scene networking, ownership, synchronization, scene loading, observer visibility, or common FishNet runtime errors.

Base decisions on FishNet's official docs first:
- Docs: [FishNet GitBook](https://fish-networking.gitbook.io/docs)
- API: [FishNet API](https://fish-networking.com/FishNet/api/)

Read [reference.md](reference.md) before changing networking behavior. It condenses the official docs into the parts most likely to matter during implementation and debugging.

## Workflow

1. Identify whether the problem is mainly about:
   - state sync
   - scene loading / scene objects
   - ownership / RPC routing
   - observer visibility
   - prediction / NetworkTransform
2. Read the matching section in [reference.md](reference.md).
3. Prefer server-authoritative fixes unless the docs clearly call for client-authoritative or prediction-specific handling.
4. When changing runtime behavior, verify both host and client, and treat clone-only errors as real networking failures rather than UI noise.
5. When a FishNet error mentions scene objects, observer conditions, or initialization timing, check those first before rewriting gameplay logic.

## Core Rules

- `NetworkBehaviour` code belongs on objects with a `NetworkObject` on the same object or a parent.
- Default assumption: the server is authoritative.
- Clients should usually send intent with `ServerRpc`; the server mutates state; FishNet syncs it outward.
- Do not initialize networked values in `Awake` if they must replicate. Use `OnStartServer` or `OnStartNetwork`.
- Do not spawn player-owned objects for a connection before that connection has loaded its start scenes.
- For scene transitions, despawn dynamic networked objects before loading the next scene unless the design explicitly requires persistence.
- For scene objects, keep server and client scene contents identical and make sure observer conditions are valid.

## High-Risk FishNet Areas

### SyncTypes

Use `SyncVar`, `SyncList`, `SyncDictionary`, etc. for server-to-client state replication.

- Prefer `readonly` SyncType fields.
- Initialize values in `OnStartServer` / `OnStartNetwork`, not in the constructor default value.
- Use `.Value` for `SyncVar`.
- If a client appears to "set a SyncVar directly", that is usually the wrong design. Route through `ServerRpc` unless the docs explicitly justify another permission model.

### RPCs

- `ServerRpc`: client to server.
- `ObserversRpc`: server to all observers.
- `TargetRpc`: server to one connection.

Check:
- ownership requirements
- whether `RunLocally = true` is needed
- whether the owner should be excluded from observer broadcasts
- whether a reliable or unreliable channel is appropriate

### Host Mode

Host mode is convenient but easy to misread.

- The host local client is not a remote connection.
- Event timing may differ from what you expect if you reason as if host and remote clients are identical.
- If something "works on host but not clone", assume a real networking issue until proven otherwise.

### Scene Transitions

Always scrutinize:
- `SceneLoadData`
- `PreferredActiveScene`
- dynamic object cleanup before scene load
- `OnClientLoadedStartScenes`
- scene object visibility and conditions

### Observer System

When you see errors like:
- `SceneId of X not found in SceneObjects`
- object visible on host but missing on client
- scene object exists on one side but not the other

check these before anything else:
- `ObserverManager` exists on `NetworkManager`
- manager default conditions are sane
- scene objects or their `NetworkObserver` are not accidentally ignoring required scene visibility conditions
- the object is really a scene object on both sides and in the same scene

### Prediction / NetworkTransform

Prediction-related changes are easy to destabilize. Before modifying:
- confirm whether the object actually uses prediction
- check whether a `NetworkTransform` is part of the intended design
- separate "authoritative replicated transform" problems from "predicted local feel" problems

Do not casually mix prediction fixes with ordinary scene-object sync fixes.

## FishNet Debugging Priorities

When debugging, check in this order:

1. Initialization timing
2. Ownership assumptions
3. Observer visibility / scene conditions
4. Scene transition order
5. Spawn / despawn timing
6. SyncType directionality
7. Prediction / transform authority

This order is intentional. Many FishNet bugs look like gameplay bugs but are really initialization or visibility bugs.

## Project-Specific Reminder

In this repository, clone-side failures during `Lobby -> Level01` are often the highest-signal indicator of a real FishNet setup bug. Treat them as networking evidence, not as secondary symptoms.

## Resources

- Main reference: [reference.md](reference.md)
