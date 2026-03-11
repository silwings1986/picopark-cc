# FishNet Development Reference

This reference is distilled from the official FishNet docs at:
- [FishNet GitBook](https://fish-networking.gitbook.io/docs)
- [FishNet API](https://fish-networking.com/FishNet/api/)

Use it as a compact implementation guide, not as a replacement for the docs.

## Coverage

This summary pulls together the official guidance around:
- NetworkObject / NetworkBehaviour basics
- SyncTypes
- RPCs
- ownership
- host mode
- scene loading
- scene objects
- observers and conditions
- prediction
- NetworkTransform
- spawning / despawning
- dedicated server notes
- common runtime failures

## 1. Mental Model

FishNet is built around a server-authoritative default model.

In normal gameplay code:
- clients send input or intent
- the server validates and applies game state
- SyncTypes and RPCs distribute the result

Key runtime types:
- `NetworkObject`: the network identity for a prefab or scene object
- `NetworkBehaviour`: the networked script base class
- `NetworkConnection`: the client connection handle
- `InstanceFinder`: access to `ServerManager`, `ClientManager`, `SceneManager`, `NetworkManager`

Practical rule:
- if a value must replicate, assume the server should own the write path unless the official docs clearly describe an exception

## 2. NetworkBehaviour Lifecycle

Important callbacks from the docs:
- `OnStartNetwork`
- `OnStartServer`
- `OnStartClient`
- `OnSpawnServer(NetworkConnection)`
- `OnStopServer`
- `OnStopClient`

Use them like this:
- `Awake` / `Start`: local setup only
- `OnStartNetwork`: cache shared references or initialize logic that must run on both sides
- `OnStartServer`: initialize authoritative state
- `OnStartClient`: read replicated state, subscribe client-side visuals, do client presentation setup

Do not rely on `Awake` to initialize replicated state.

## 3. SyncTypes

Official docs emphasize:
- `SyncVar`
- `SyncList`
- `SyncDictionary`
- `SyncHashSet`
- `SyncTimer`, `SyncStopwatch`, and related sync helpers where appropriate

### SyncVar

Use for a single replicated value.

Pattern:
```csharp
private readonly SyncVar<int> _score = new SyncVar<int>();

public override void OnStartServer()
{
    _score.Value = 0;
}
```

Key rules:
- declare as `readonly`
- initialize networked value in `OnStartServer` / `OnStartNetwork`
- subscribe to `OnChange` when client-side reactions matter
- avoid assuming `previous` is meaningful on host unless the `asServer` nuance is accounted for

### SyncList / SyncDictionary

Use when the collection itself is replicated.

Rules from the docs:
- mutate on the server
- listen for collection change callbacks on clients
- if you mutate fields inside a reference-type element, mark it dirty if that sync container requires it

### SyncTypeSettings

Relevant knobs:
- write permission
- read permission
- send rate
- channel

Use non-default settings only when there is a real reason. Most gameplay state should stay on the default server-authoritative path.

## 4. RPCs

### ServerRpc

Use for client-to-server requests.

Common uses:
- movement/input intent
- interaction requests
- ready state / lobby actions
- item use requests

Check:
- `RequireOwnership = false` only when needed
- optional `NetworkConnection sender = null` parameter when caller identity matters

### ObserversRpc

Use for server-to-many-client events.

Good for:
- one-shot VFX/SFX
- event notifications that are not better expressed as stable replicated state

Useful options:
- `ExcludeOwner = true`
- `BufferLast = true`

### TargetRpc

Use for server-to-one-client responses.

Good for:
- owner-only UI data
- private response payloads
- connection-specific instructions

## 5. Ownership

Keep ownership reasoning explicit.

Useful checks:
- `IsOwner`
- `Owner`
- `IsServerInitialized`
- `IsClientInitialized`

Host mode caveat from the docs:
- host-specific behavior can differ from remote-client behavior
- do not assume host success proves remote correctness

## 6. Host Mode

The official guidance highlights a few patterns that matter in practice:

- host local client is not the same as a remote connection
- `OnRemoteConnectionState` does not tell the full story for the host client
- spawning for connections is safer from `OnClientLoadedStartScenes`
- event subscriptions should be attached in the network lifecycle, not generic `Start()`

Practical rule:
- if logic is tied to a connection truly entering the playable scene, use scene-loading callbacks, not early connection-state callbacks

## 7. Scene Loading

FishNet scene transitions are sensitive to ordering.

Use:
- `SceneLoadData`
- `ReplaceOption`
- `PreferredActiveScene`

Important doc rule:
- `PreferredActiveScene` should use `new PreferredScene(new SceneLookupData(sceneName))`

### Safe pattern before scene load

Before loading a new gameplay scene:
- despawn dynamic runtime-spawned `NetworkObject`s that should not survive
- avoid leaving stale spawned objects around for observer rebuild

Typical high-signal failure if this is wrong:
- observer rebuild null refs
- ghost objects
- client/server scene mismatch behavior

## 8. Scene Objects

Scene objects are not ordinary spawned prefabs.

They rely on:
- matching scene content on both server and client
- valid `SceneId`
- valid observer visibility logic
- correct scene loading on both ends

When a scene object exists on host but clone cannot resolve it, think first about:
- same scene content?
- same scene loaded?
- same `SceneId`?
- observer conditions?

## 9. Observer System

This is one of the most important sections for this project.

### ObserverManager

The docs call out `ObserverManager` as required infrastructure on the `NetworkManager`.

It governs:
- default observer conditions
- scene visibility logic
- who should receive scene objects and other networked objects

### SceneCondition

`SceneCondition` is the standard condition for scene-based visibility.

Meaning:
- a client should observe scene objects only when it is in the same scene

For multi-scene or scene-transition setups, this is often the first thing to verify.

### Practical diagnosis

If you see:
- `SceneId of X not found in SceneObjects`
- host sees a scene object but client does not
- scene object resolution fails only after level transition

check:
1. `ObserverManager` exists
2. default conditions include a scene condition or the object has an equivalent explicit condition
3. object-level observer override is not accidentally preventing manager conditions

## 10. Spawning and Despawning

### Spawning timing

FishNet docs explicitly warn against spawning for a client before it has loaded start scenes.

Prefer:
- `SceneManager.OnClientLoadedStartScenes`

Avoid:
- spawning directly inside early connection callbacks

### Spawned collection

The spawned-object registry is exposed as an `IReadOnlyDictionary<int, NetworkObject>`.

Do not code against a mutable `Dictionary<int, NetworkObject>` assumption.

## 11. NetworkTransform and Prediction

Do not conflate these two topics.

### NetworkTransform

Use it when you really want transform synchronization.

Questions to answer before changing it:
- who is authoritative?
- should position sync be enabled?
- should scale sync be enabled?
- should spectators observe smooth updates or exact server state?

If transform bugs happen only in carried / stacked / moving-platform scenarios, confirm whether the object should be using transform sync at all for that state.

### Prediction

Prediction adds a second layer of complexity.

Before modifying predicted objects:
- confirm the object is intentionally predicted
- identify whether the issue is prediction state, smoothing, or plain replication
- avoid mixing prediction fixes into generic networking fixes unless the docs point there

## 12. Dedicated Server

FishNet officially supports headless dedicated server workflows.

Important notes:
- `UNITY_SERVER` define exists in server builds
- you can split server-only and client-only behavior with compile guards
- headless startup can be automatic or manual depending on `NetworkManager` setup

This is not directly relevant to every local multiplayer iteration, but it matters for production-safe architecture.

## 13. Common FishNet Errors And First Checks

### `SceneId of X not found in SceneObjects`

Check, in this order:
1. client really loaded the target scene
2. server and client scenes are identical
3. scene object has valid scene visibility conditions
4. `ObserverManager` and scene conditions are configured correctly

### Spawn warnings about clients not having loaded start scenes

Move spawn timing later:
- usually `OnClientLoadedStartScenes`

### Host-only success but client failure

Assume a real networking or observer bug until proven otherwise.

### SyncVar looks wrong only on client

Check:
- server is actually writing it
- write timing is not in `Awake`
- client is not assuming local direct writes should replicate

### Scene transition null references

Check:
- stale dynamic network objects were despawned
- observer rebuild is not walking destroyed / invalid references

## 14. Recommended Implementation Checklist

When implementing a FishNet feature:

1. Identify the authority model.
2. Decide whether state should be a SyncType, an RPC, or both.
3. Put authoritative writes on the server path.
4. Place initialization in `OnStartServer` / `OnStartNetwork`, not generic Unity lifecycle methods.
5. For scene features, decide whether the object is:
   - a scene object
   - a spawned prefab
   - a predicted object
6. For scene objects, verify observer conditions.
7. For transitions, verify despawn/load order.
8. Test host and clone separately.

## 15. Official Docs Worth Opening First

- Main docs: [https://fish-networking.gitbook.io/docs](https://fish-networking.gitbook.io/docs)
- SyncTypes overview: [https://fish-networking.gitbook.io/docs/guides/features/network-communication/synchronizing](https://fish-networking.gitbook.io/docs/guides/features/network-communication/synchronizing)
- SyncVar: [https://fish-networking.gitbook.io/docs/guides/features/network-communication/synchronizing/syncvar](https://fish-networking.gitbook.io/docs/guides/features/network-communication/synchronizing/syncvar)
- SyncList: [https://fish-networking.gitbook.io/docs/guides/features/network-communication/synchronizing/synclist](https://fish-networking.gitbook.io/docs/guides/features/network-communication/synchronizing/synclist)
- RPCs: [https://fish-networking.gitbook.io/docs/guides/features/network-communication/remote-procedure-calls](https://fish-networking.gitbook.io/docs/guides/features/network-communication/remote-procedure-calls)
- NetworkBehaviour guides: [https://fish-networking.gitbook.io/docs/guides/features/networked-gameobjects-and-scripts/network-behaviour-guides](https://fish-networking.gitbook.io/docs/guides/features/networked-gameobjects-and-scripts/network-behaviour-guides)
- Observers: [https://fish-networking.gitbook.io/docs/guides/features/observers](https://fish-networking.gitbook.io/docs/guides/features/observers)
- NetworkObject: [https://fish-networking.gitbook.io/docs/guides/features/networked-gameobjects-and-scripts/networkobject](https://fish-networking.gitbook.io/docs/guides/features/networked-gameobjects-and-scripts/networkobject)
- Scene management: [https://fish-networking.gitbook.io/docs/guides/features/scene-management](https://fish-networking.gitbook.io/docs/guides/features/scene-management)
- Prediction: [https://fish-networking.gitbook.io/docs/guides/features/prediction](https://fish-networking.gitbook.io/docs/guides/features/prediction)

## 16. Project-Specific Note

For this project, clone-side failures during `Lobby -> Level01` are especially valuable evidence.

If host enters the level and clone does not:
- inspect FishNet errors first
- inspect scene-object observer conditions next
- only then revisit gameplay scripts
