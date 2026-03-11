# Corgi Engine Development — Reference

Detailed paths, classes, and enums for extending the Corgi Engine. All paths are relative to `Assets/CorgiEngine/`.

## Directory structure (Common/Scripts)

| Folder | Purpose |
|--------|--------|
| Agents/Core | Character, CharacterStates, CharacterLevelBounds |
| Agents/CorgiController | CorgiController, CorgiControllerParameters, CorgiControllerState |
| Agents/CharacterAbilities | CharacterAbility and all built-in abilities (40+ scripts) |
| Agents/AI | AI actions/decisions (Advanced, Legacy, Automation) |
| Agents/Weapons | Weapon, ProjectileWeapon, WeaponAmmo, etc. |
| Agents/Health | Health, HealthAutoRefill |
| Agents/Animations | CharacterAnimationParametersInitializer |
| Environment | Ladders, ledges, grips, platforms, zones, buttons (see table below) |
| Environment/CharacterOverrides | Water, CharacterJumpOverride, CharacterHorizontalMovementOverride, CorgiControllerPhysicsVolume2D |
| Spawn | CheckPoint, Respawnable, AutoRespawn, FinishLevel, etc. |
| Managers | GameManager, LevelManager, InputManager, SoundManager, LayerManager, CorgiMonoBehaviour |
| Camera/Regular | CameraController, MultiplayerCameraController, ParallaxCamera |
| GUI | GUIManager, AmmoDisplay, ButtonActivated, etc. |

## Core classes and namespaces

- **MoreMountains.CorgiEngine**: All Corgi Engine scripts under Common/Scripts (and Common/ScriptsCinemachine).
- **MoreMountains.Tools**: MMTools (AIBrain, AIAction, AIDecision, MMSingleton, MMEventManager, etc.).

**Key types**:

| Class | Role |
|-------|------|
| CorgiMonoBehaviour | Base for all Corgi scripts |
| Character | Top-level agent; owns CorgiController, abilities, model, camera target |
| CorgiController | Collision, movement, gravity; CorgiControllerState, CorgiControllerParameters |
| CharacterAbility | Base for all abilities; Initialization, HandleInput, ProcessAbility, etc. |
| CharacterStates | Enums: CharacterConditions, MovementStates |
| Health | Damage, death, respawn notification |
| GameManager | CorgiEngineEvent, persistent singleton, level/player lifecycle |
| LevelManager | Level start/end, current checkpoint, respawn |
| InputManager | PlayerID, sends input to characters |

## CharacterStates enums

**CharacterConditions** (Common/Scripts/Agents/Core/CharacterStates.cs):

- Normal, ControlledMovement, Frozen, Paused, Dead, Stunned

**MovementStates**:

- Null, Idle, Walking, Falling, Running, Crouching, Crawling, Dashing, LookingUp, WallClinging, Jetpacking, Diving, Gripping, Dangling, Jumping, Pushing, DoubleJumping, WallJumping, LadderClimbing, SwimmingIdle, Gliding, Flying, FollowingPath, LedgeHanging, LedgeClimbing, Rolling

When adding a new ability that has its own “state”, add a corresponding value to one of these enums if other systems need to block or query it.

## Environment components

All under `Common/Scripts/Environment/` unless noted. Subfolder `CharacterOverrides/` for override scripts.

| Component | Script path | Purpose |
|-----------|-------------|---------|
| MovingPlatform | Environment/MovingPlatform.cs | Path-based moving platform; layer MovingPlatforms |
| MovingPlatformFree | Environment/MovingPlatformFree.cs | Freely moved platform (script/physics) |
| Jumper | Environment/Jumper.cs | Jump pad (one-way) |
| Ladder | Environment/Ladder.cs | Climbable ladder |
| Ledge | Environment/Ledge.cs | Ledge hang/climb points |
| Grip | Environment/Grip.cs | Grip/climb surfaces |
| Water | Environment/CharacterOverrides/Water.cs | Swimming zone |
| GravityZone | Environment/GravityZone.cs | Custom gravity volume |
| GravityPoint | Environment/GravityPoint.cs | Point gravity |
| ForceZone | Environment/ForceZone.cs | Apply force to character |
| StunZone | Environment/StunZone.cs | Stun on contact |
| ButtonActivator | Environment/ButtonActivator.cs | Button that activates target |
| KeyOperatedZone | Environment/KeyOperatedZone.cs | Requires key to activate |
| Pushable | Environment/Pushable.cs | Pushable block |
| FallingPlatform | Environment/FallingPlatform.cs | Platform that falls after trigger |
| AnyHeightOneWayPlatform | Environment/AnyHeightOneWayPlatform.cs | One-way platform (any height) |
| TimeZone | Environment/TimeZone.cs | Time control zone (ButtonActivated) |
| GrabCarryAndThrowObject | Environment/GrabCarryAndThrowObject.cs | Grabbable object |
| WeaponHandler | Environment/WeaponHandler.cs | Environment weapon trigger |
| Hittable | Environment/Hittable.cs | Can be hit by weapon |
| Zipline | Environment/Zipline.cs | Zipline travel |
| ProximityMine | Environment/ProximityMine.cs | Proximity-triggered mine |
| CorgiControllerPhysicsVolume2D | Environment/CharacterOverrides/CorgiControllerPhysicsVolume2D.cs | Base for physics volumes (e.g. GravityZone) |

## Spawn and level flow

All under `Common/Scripts/Spawn/` unless noted.

| Class / interface | Purpose |
|-------------------|--------|
| Respawnable | Interface: `OnPlayerRespawn(CheckPoint, Character)`. Register to checkpoint for respawn. |
| CheckPoint | Trigger zone; LevelManager sets current checkpoint; spawns player and notifies Respawnable listeners. |
| AutoRespawn | Implements Respawnable; auto-registers to checkpoint by axis/order; configurable respawn count and conditions. |
| FinishLevel | ButtonActivated; finishes level (e.g. load next scene). |
| GoToLevelEntryPoint | FinishLevel variant; goes to level entry point. |
| LevelRestarter | Restarts level (e.g. on button or death). |
| CharacterSelector | Scene/character selection (e.g. character select screen). |

**Typical usage**:

- Place CheckPoints; set LevelManager’s Checkpoint Attribution Axis (X or Y) or use CheckPointOrder.
- On enemies/collectibles that should respawn when player dies, add AutoRespawn (or implement Respawnable and register with checkpoint).
- Use FinishLevel or GoToLevelEntryPoint on level-end triggers.

## CorgiController physics internals

The CorgiController does NOT use Unity's built-in physics system. It implements its own raycast-based collision detection.

**Required components on character root:**
- `BoxCollider2D` — defines character shape for raycast origins; must be `isTrigger=true`
- `Rigidbody2D` — must be `Kinematic`; without it Unity treats the BoxCollider2D as a static collider, causing severe issues when moving the character
- `CorgiController` — manages gravity, raycasts, platform detection

**Physics cycle (EveryFrame method, called in Update or FixedUpdate):**
1. `ApplyGravity()` — applies `Parameters.Gravity` (default -30f) to `_speed.y`
2. `FrameInitialization()` — resets collision state for this frame
3. `SetRaysParameters()` — computes raycast origins from BoxCollider2D bounds
4. `HandleMovingPlatforms()` — moving platform logic
5. `CastRaysToTheLeft/Right()` — horizontal collision detection
6. `CastRaysBelow()` — ground detection
7. `CastRaysAbove()` — ceiling detection
8. `MoveTransform()` — applies computed `_newPosition` to transform
9. `ComputeNewSpeed()` — calculates final speed

**Gravity parameters** (in `CorgiControllerParameters`):
- `Gravity` (float, default -30f) — constant vertical force
- `FallMultiplier` (float, default 1f) — multiplier when falling (speed.y < 0)
- `AscentMultiplier` (float, default 1f) — divider when rising (speed.y > 0)

**Layer masks on CorgiController:**
- `PlatformMask` — solid platforms the character stands on
- `OneWayPlatformMask` — platforms you can jump through from below
- `MovingPlatformMask` — moving platforms
- `MovingOneWayPlatformMask` — moving one-way platforms
- `MidHeightOneWayPlatformMask` — one-way platforms at mid height
- `StairsMask` — stairs

All must include the correct Unity layers for your level geometry.

**UpdateMode:** The CorgiController has an `UpdateMode` field (`Update` or `FixedUpdate`). The `_update` flag determines which Unity callback drives physics. Default is `Update`.

## Files often edited when extending

- **New ability**: New script inheriting `CharacterAbility`; optionally add to `CharacterStates.MovementStates` or `CharacterConditions`.
- **New movement/condition state**: `Common/Scripts/Agents/Core/CharacterStates.cs`.
- **New environment behavior**: New script in `Common/Scripts/Environment/` or use existing component + layer/collider setup.
