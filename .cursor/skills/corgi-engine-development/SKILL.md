---
name: corgi-engine-development
description: Guides development of Unity projects using the Corgi Engine (MoreMountains). Covers custom CharacterAbility and CorgiController behavior, and level design with checkpoints, spawn, and environment objects. Use when working on Corgi Engine characters, abilities, checkpoints, moving platforms, respawn, or level setup.
---

# Corgi Engine Development

Skill for developing Unity 2D/2.5D platformer projects with the Corgi Engine. Focus: custom character abilities and CorgiController behavior, and level design (checkpoints, spawn, environment objects).

## Quick reference

- **Engine**: 2D/2.5D platformer kit, non-physics-based controller, namespace `MoreMountains.CorgiEngine`, base class `CorgiMonoBehaviour`.
- **Code locations** (under `Assets/CorgiEngine/`):
  - Characters and abilities: `Common/Scripts/Agents/` (Core, CorgiController, CharacterAbilities, AI, Weapons, Health).
  - Level/spawn: `Common/Scripts/Spawn/`, `Common/Scripts/Environment/`.
  - Managers: `Common/Scripts/Managers/`.
- **Docs**: [Functional docs](https://corgi-engine-docs.moremountains.com/), [API](http://corgi-engine-docs.moremountains.com/API/).

## Character and CorgiController

**Required component stack** (top-level or with model as child):

- Transform scale (1,1,1); **Rigidbody2D** (Kinematic, gravityScale=1); BoxCollider2D (isTrigger=true, size matches character); CorgiController (collision masks set); Character; optional Health; Character Abilities. Separate visual (sprite/model) in a child node; bind via Character's CharacterModel.
- CorgiController handles collision and basic movement/gravity via raycasts (NOT Unity physics). **Rigidbody2D (Kinematic) is required** — without it the BoxCollider2D is static, causing severe movement bugs.

**Ways to create a character**:

1. Add Character component, then use **Autobuild Player Character** or **Autobuild AI Character** in the inspector.
2. Duplicate a demo prefab (e.g. from Demos), rename, then adjust.
3. Manual: empty GameObject → BoxCollider2D → CorgiController (set layers) → Character → add abilities via Add Component (Corgi Engine menu).

Set as level player: add prefab to LevelManager's PlayerPrefabs[0].

## Custom CharacterAbility

**Base class**: Inherit from `CharacterAbility` (`Common/Scripts/Agents/CharacterAbilities/CharacterAbility.cs`). Always call `base` first when overriding.

**Lifecycle**:

- **Initialization**: Base class binds `_character`, `_controller`, `_inputManager`, `_movement`, `_condition`, `_health`, etc. Override to cache extra components or init state.
- **HandleInput**: Override to read input and decide whether to trigger the ability (e.g. call a `DoSomething()`).
- **EarlyProcessAbility** / **ProcessAbility** / **LateProcessAbility**: Called every frame by the Character. Use `AbilityAuthorized` or check `_movement.CurrentState` and `_condition.CurrentState` to avoid running in invalid states.

**Permissions and restrictions**:

- `AbilityPermitted`: master switch; set at runtime via `PermitAbility(bool)`.
- Inspector: **Blocking Movement States**, **Blocking Condition States**, **Blocking Weapon States** (states in which this ability cannot run).
- Use `PickableAbility` on pickable items to permit/forbid abilities on pickup.

**New states**: Add entries to `CharacterStates.MovementStates` or `CharacterStates.CharacterConditions` in `Common/Scripts/Agents/Core/CharacterStates.cs`.

**Organizing abilities**: Character's **Additional Ability Nodes** can point to child GameObjects that hold abilities; use for grouping or swapping sets (e.g. with CharacterAbilityNodeSwap).

### Custom ability template

```csharp
using UnityEngine;
using MoreMountains.Tools;

namespace MoreMountains.CorgiEngine
{
    [AddComponentMenu("Corgi Engine/Character/Abilities/YourAbilityName")]
    public class YourAbilityName : CharacterAbility
    {
        public override string HelpBoxText() { return "Short description for inspector."; }

        [Header("Settings")]
        public float someParameter = 4f;

        protected const string _animParamName = "YourParam";
        protected int _animParam;

        protected override void Initialization()
        {
            base.Initialization();
            // TODO: init your state
        }

        public override void ProcessAbility()
        {
            base.ProcessAbility();
            // TODO: per-frame logic if needed
        }

        protected override void HandleInput()
        {
            if (_inputManager.PrimaryMovement.y < -_inputManager.Threshold.y)
                TryDoAction();
        }

        protected virtual void TryDoAction()
        {
            if (!AbilityAuthorized
                || _condition.CurrentState != CharacterStates.CharacterConditions.Normal
                || !_controller.State.IsGrounded)
                return;
            // TODO: perform action, e.g. set movement state, call _controller.SetMovement(), play feedbacks
        }

        protected override void InitializeAnimatorParameters()
        {
            RegisterAnimatorParameter(_animParamName, AnimatorControllerParameterType.Bool, out _animParam);
        }

        public override void UpdateAnimator()
        {
            MMAnimatorExtensions.UpdateAnimatorBool(_animator, _animParam, someCondition, _character._animatorParameters);
        }
    }
}
```

## Level design: CheckPoint and Respawn

**Flow**: Health handles damage; on death Health calls Kill and notifies LevelManager → LevelManager resets level, respawns player at current CheckPoint and respawns all objects registered to that checkpoint.

**CheckPoint**:

- Empty GameObject + **CheckPoint** component (adds BoxCollider2D). Set collider to **Trigger**, adjust size for trigger zone. Options: **Facing Direction** (spawn facing), **Force Assignation** (becomes current on touch), **Check Point Order** (when not using axis). LevelManager: **Checkpoint Attribution Axis** (X or Y) or use each checkpoint's Order; at runtime checkpoints are linked with a green line in order.
- Place one checkpoint and assign it as LevelManager's starting point for initial spawn.

**Respawnable objects**:

- Add **AutoRespawn** (or implement **Respawnable**) on enemies/objects. They register to a checkpoint by position (axis) or order. When the player dies, objects registered to the last reached checkpoint respawn.

## Level design: Environment objects

**Moving platforms**:

- GameObject with Rigidbody2D (Kinematic), non-trigger BoxCollider2D, layer **MovingPlatforms**, and **MovingPlatform** component. Define **Path Elements** (positions), **Cycle Option** (BackAndForth, Loop, OnlyOnce), speed, and activation (e.g. on player contact). One-way: layer **MovingOneWayPlatforms**. Freely moved objects (script/physics): use **MovingPlatformFree** + same layer.
- [Moving Platforms doc](https://corgi-engine-docs.moremountains.com/moving-platforms.html).

**Other environment** (all under `Common/Scripts/Environment/`):

- **Jumper**: one-way jump pad (set JumpPlatformBoost).
- **Ladder**: climbable; character needs CharacterLadder ability.
- **Ledge** / **Grip**: hang/climb; character needs CharacterLedgeHang / CharacterGrip.
- **Water**: swimming zone; character needs CharacterSwim.
- **GravityZone**, **ForceZone**, **StunZone**: modify gravity, apply force, or stun.
- **ButtonActivator**: button that triggers target; character uses CharacterButtonActivation.
- **KeyOperatedZone**: requires key to activate.
- **Pushable**: pushable block; character can use CharacterPush or CharacterPushCorgiController.

See [reference.md](reference.md) for a full path and component list.

## Networking integration (FishNet / multiplayer)

When integrating Corgi Engine characters with a networking framework (e.g. FishNet), the standard Corgi initialization flow conflicts with network spawn timing. Follow these patterns:

### Prefab preparation

1. **Rigidbody2D is mandatory** — CorgiController requires a **Kinematic Rigidbody2D** (`bodyType=Kinematic`, `gravityScale=1`). Without it the BoxCollider2D is treated as a static collider by Unity; moving the character then corrupts the physics broadphase, causing the character to **fly off screen or clip through platforms**.
2. **BoxCollider2D must be a Trigger** — Set `isTrigger=true`. The CorgiController handles ALL collision detection via raycasts, not Unity's collision system. This is normal Corgi Engine behavior.
3. **Disable all Corgi components on the prefab asset** — Set `enabled=false` on CorgiController, Character, and every CharacterAbility. They will be enabled at runtime after the network layer is ready.

### Spawn sequence

```
Server: Instantiate prefab → set position → Spawn(nob, conn)
Client Awake(): Corgi components already disabled on prefab → no physics runs
Client OnStartClient():
  if IsOwner → start delayed-enable coroutine
  else       → keep disabled; NetworkTransform + NetworkAnimator sync visuals
```

**Delayed enable coroutine** (owner only):

```csharp
IEnumerator DelayedEnableCorgi()
{
    // Lock position for several frames to let network sync settle
    for (int i = 0; i < 5; i++)
    {
        transform.position = _spawnPosition;
        yield return null;
    }
    yield return new WaitForFixedUpdate();
    transform.position = _spawnPosition;

    // Enable CorgiController, then immediately zero velocity
    _controller.enabled = true;
    _controller.SetTransformPosition(_spawnPosition);
    _controller.SetForce(Vector2.zero);
    _controller.SetHorizontalForce(0f);
    _controller.SetVerticalForce(0f);

    // Enable Character and rebind input
    _character.enabled = true;
    _character.SetInputManager();

    // Enable abilities
    foreach (var ab in GetComponents<CharacterAbility>())
        ab.enabled = true;

    // Continue zeroing velocity for a few frames to absorb initialization burst
    for (int i = 0; i < 3; i++)
    {
        _controller.SetForce(Vector2.zero);
        _controller.SetHorizontalForce(0f);
        _controller.SetVerticalForce(0f);
        yield return null;
    }
}
```

### Non-owner clients

Keep CorgiController, Character, and all abilities **disabled**. The visual position comes from NetworkTransform; animation comes from NetworkAnimator. This prevents duplicate physics simulation and input conflicts.

### Key methods for programmatic control

| Method | Purpose |
|--------|---------|
| `CorgiController.SetForce(Vector2)` | Override internal speed vector |
| `CorgiController.SetHorizontalForce(float)` | Set horizontal speed only |
| `CorgiController.SetVerticalForce(float)` | Set vertical speed only |
| `CorgiController.SetTransformPosition(Vector3)` | Teleport (updates internal position cache) |
| `CorgiController.GravityActive(bool)` | Toggle gravity |
| `CorgiController.CollisionsOn()` / `CollisionsOff()` | Toggle collision detection |
| `Character.SetInputManager()` | Re-bind to scene InputManager (call after ownership established) |

## Common pitfalls and solutions

| Problem | Cause | Fix |
|---------|-------|-----|
| Character flies off screen on spawn | Missing Kinematic Rigidbody2D on prefab | Add `Rigidbody2D` with `bodyType=Kinematic` |
| Character clips through / overlaps platforms | Missing Rigidbody2D or CorgiController enabled before position is set | Add Rigidbody2D; disable Corgi on prefab and delay-enable after spawn |
| Duplicate / stacked character sprites | SquashAndStretch child's MMSquashAndStretch creates a model copy | Remove SquashAndStretch parent, keep ModelContainer child as "Model" |
| Character invisible after prefab restructure | Deleted SquashAndStretch which contained the visual model hierarchy | Preserve ModelContainer → re-parent as direct child; set `Character.CharacterModel` to it |
| Player 2 cannot be controlled (multiplayer) | Corgi Engine `InputManager` binding happens in `Awake` before FishNet ownership is assigned | Call `_character.SetInputManager()` in `OnStartClient()` when `IsOwner` |
| NullReferenceException in Character.HandleCharacterStatus | `Character._animator` is null because animator is on a child that was restructured | Ensure `Character.CharacterModel` points to the object containing the Animator, or set `_animator` via SerializedObject |
| PlatformMask doesn't detect custom layer | CorgiController's PlatformMask doesn't include your "Platforms" layer | Verify PlatformMask includes all platform layers (check via `LayerMask.NameToLayer`) |
| Component removal fails with dependency error | Some abilities depend on others (e.g. CharacterCrushDetection → Health) | Remove components in multiple passes; remove dependents first |
| Feedbacks spam NullReferenceException | Feedbacks child references MMFeedbacks which may not be configured | Remove the "Feedbacks" child entirely if not needed |
| CorgiController.FrameInitialization throws NullReference | `_boxCollider` is null or `_contactList` not initialized | Ensure CorgiController.Awake() → Initialization() has run before enabling; don't call controller methods before Awake |

## Prefab structure reference

Standard Corgi Engine character prefab hierarchy (e.g. RetroCorgi):

```
Root (Character, CorgiController, BoxCollider2D[trigger], Rigidbody2D[kinematic], Abilities...)
├── SquashAndStretch (MMSquashAndStretch)
│   └── ModelContainer
│       └── Model (SpriteRenderer, Animator)
├── Feedbacks
│   └── [Various feedback child objects]
└── CameraTarget (Transform only)
```

**When stripping down for a networked character:**

```
Root (Character, CorgiController, BoxCollider2D[trigger], Rigidbody2D[kinematic],
     CharacterHorizontalMovement, CharacterJump,
     NetworkObject, NetworkTransform, NetworkAnimator, YourNetworkScript)
├── Model (re-parented from SquashAndStretch/ModelContainer)
│   └── Model (SpriteRenderer, Animator)
└── CameraTarget
```

Key steps:
1. Re-parent `ModelContainer` out of `SquashAndStretch` → rename to `Model`
2. Delete `SquashAndStretch` and `Feedbacks`
3. Remove unneeded abilities (multiple passes for dependencies)
4. Keep: CorgiController, Character, BoxCollider2D, Rigidbody2D(Kinematic), CharacterHorizontalMovement, CharacterJump
5. Set `Character.CharacterModel` to the Model child
6. Add network components (NetworkObject, NetworkTransform, NetworkAnimator)
7. Set all Corgi components `enabled=false` on the prefab

## Useful documentation links

- [Character Abilities](https://corgi-engine-docs.moremountains.com/character-abilities.html)
- [Respawn](https://corgi-engine-docs.moremountains.com/respawn.html)
- [Moving Platforms](https://corgi-engine-docs.moremountains.com/moving-platforms.html)
- [How to create your character](https://corgi-engine-docs.moremountains.com/how-to-create-character.html)
- [Character Classes](https://corgi-engine-docs.moremountains.com/character-classes.html)
- [Scenes](https://corgi-engine-docs.moremountains.com/scenes.html), [Managers](https://corgi-engine-docs.moremountains.com/managers.html), [Collisions](https://corgi-engine-docs.moremountains.com/collisions.html)

For directory layout, core classes, CharacterStates enums, and environment/Spawn component tables, see [reference.md](reference.md).
