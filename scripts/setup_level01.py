#!/usr/bin/env python3
"""Set up Level01 scene with all Phase 3+4 objects via Unity Skills."""

import sys, os, time
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', '.cursor', 'skills', 'unity-skills', 'scripts'))
from unity_skills import call_skill, is_unity_running, wait_for_unity

def ensure_unity():
    if not is_unity_running():
        print("Waiting for Unity...")
        wait_for_unity(timeout=30)
    print("Unity is running.")

def call(skill, **kw):
    r = call_skill(skill, **kw)
    ok = r.get('success', False)
    if not ok:
        print(f"  WARN {skill}: {r.get('error', r)}")
    return r

def main():
    ensure_unity()

    # Load Level01 scene
    call('scene_load', scenePath='Assets/Game/Scenes/Level01.unity')
    time.sleep(1)

    # --- Check existing objects ---
    existing = call('scene_get_hierarchy', maxDepth=2)
    print("Current hierarchy:", existing)

    # =========================================================
    # 1. LevelManager (scene singleton, NetworkBehaviour)
    # =========================================================
    print("\n=== Creating LevelManager ===")
    call('gameobject_create', name='LevelManager', primitiveType='Empty', x=0, y=0, z=0)
    call('component_add', name='LevelManager', componentType='NetworkObject')
    call('component_add', name='LevelManager', componentType='Game.LevelManager')

    # =========================================================
    # 2. KeyItem (the one key for this level)
    # =========================================================
    print("\n=== Creating KeyItem ===")
    call('gameobject_create', name='KeyItem', primitiveType='Empty', x=8, y=1, z=0)
    call('component_add', name='KeyItem', componentType='SpriteRenderer')
    call('component_add', name='KeyItem', componentType='BoxCollider2D')
    call('component_add', name='KeyItem', componentType='NetworkObject')
    call('component_add', name='KeyItem', componentType='Game.LevelKey')

    # Set collider as trigger
    call('component_set_property', name='KeyItem', componentType='BoxCollider2D',
         propertyName='isTrigger', value=True)
    call('component_set_property', name='KeyItem', componentType='BoxCollider2D',
         propertyName='size', value='1,1')

    # Set sprite color (gold/yellow)
    call('material_set_color', name='KeyItem', r=1, g=0.85, b=0, a=1)

    # Scale it to a visible key-like size
    call('gameobject_set_transform', name='KeyItem', scaleX=0.5, scaleY=0.5, scaleZ=1)

    # =========================================================
    # 3. Door (level exit)
    # =========================================================
    print("\n=== Creating Door ===")
    call('gameobject_create', name='Door', primitiveType='Empty', x=20, y=1.5, z=0)
    call('component_add', name='Door', componentType='SpriteRenderer')
    call('component_add', name='Door', componentType='BoxCollider2D')
    call('component_add', name='Door', componentType='NetworkObject')
    call('component_add', name='Door', componentType='Game.LevelDoor')

    call('component_set_property', name='Door', componentType='BoxCollider2D',
         propertyName='isTrigger', value=True)
    call('component_set_property', name='Door', componentType='BoxCollider2D',
         propertyName='size', value='1.5,3')

    call('gameobject_set_transform', name='Door', scaleX=1.5, scaleY=3, scaleZ=1)

    # =========================================================
    # 4. PressureButton
    # =========================================================
    print("\n=== Creating PressureButton1 ===")
    call('gameobject_create', name='PressureButton1', primitiveType='Empty', x=12, y=0.15, z=0)
    call('component_add', name='PressureButton1', componentType='SpriteRenderer')
    call('component_add', name='PressureButton1', componentType='BoxCollider2D')
    call('component_add', name='PressureButton1', componentType='NetworkObject')
    call('component_add', name='PressureButton1', componentType='Game.PressureButton')

    call('component_set_property', name='PressureButton1', componentType='BoxCollider2D',
         propertyName='isTrigger', value=True)
    call('component_set_property', name='PressureButton1', componentType='BoxCollider2D',
         propertyName='size', value='2,0.5')

    call('gameobject_set_transform', name='PressureButton1', scaleX=2, scaleY=0.3, scaleZ=1)

    # =========================================================
    # 5. RetractableBridge
    # =========================================================
    print("\n=== Creating RetractableBridge1 ===")
    call('gameobject_create', name='RetractableBridge1', primitiveType='Empty', x=15, y=2, z=0)
    call('component_add', name='RetractableBridge1', componentType='SpriteRenderer')
    call('component_add', name='RetractableBridge1', componentType='BoxCollider2D')
    call('component_add', name='RetractableBridge1', componentType='NetworkObject')
    call('component_add', name='RetractableBridge1', componentType='Game.RetractableBridge')

    call('component_set_property', name='RetractableBridge1', componentType='BoxCollider2D',
         propertyName='size', value='4,0.5')

    call('gameobject_set_transform', name='RetractableBridge1', scaleX=4, scaleY=0.5, scaleZ=1)

    # Wire bridge to button
    call('component_set_property', name='RetractableBridge1',
         componentType='Game.RetractableBridge',
         propertyName='_button', referenceName='PressureButton1')

    # =========================================================
    # 6. DeathZone (bottom of level)
    # =========================================================
    print("\n=== Creating DeathZone ===")
    call('gameobject_create', name='DeathZone', primitiveType='Empty', x=10, y=-5, z=0)
    call('component_add', name='DeathZone', componentType='BoxCollider2D')
    call('component_add', name='DeathZone', componentType='Game.DeathZone')

    call('component_set_property', name='DeathZone', componentType='BoxCollider2D',
         propertyName='isTrigger', value=True)
    call('component_set_property', name='DeathZone', componentType='BoxCollider2D',
         propertyName='size', value='100,2')

    # =========================================================
    # 7. Additional platforms for gameplay
    # =========================================================
    print("\n=== Creating platforms ===")

    # Main ground (extend if needed)
    r = call('gameobject_find', name='Ground', limit=1)
    objs = r.get('objects') or r.get('list') or []
    if not objs:
        call('gameobject_create', name='Ground', primitiveType='Cube', x=10, y=-0.5, z=0)
        call('gameobject_set_transform', name='Ground', scaleX=30, scaleY=1, scaleZ=1)

    # Elevated platform near bridge
    call('gameobject_create', name='Platform_High', primitiveType='Cube', x=5, y=3, z=0)
    call('gameobject_set_transform', name='Platform_High', scaleX=4, scaleY=0.5, scaleZ=1)
    call('component_add', name='Platform_High', componentType='BoxCollider2D')

    # Platform after bridge leading to door
    call('gameobject_create', name='Platform_Door', primitiveType='Cube', x=19, y=2, z=0)
    call('gameobject_set_transform', name='Platform_Door', scaleX=5, scaleY=0.5, scaleZ=1)
    call('component_add', name='Platform_Door', componentType='BoxCollider2D')

    # Gap platform (need stacking or bridge to cross)
    call('gameobject_create', name='Platform_Gap', primitiveType='Cube', x=12, y=0, z=0)
    call('gameobject_set_transform', name='Platform_Gap', scaleX=3, scaleY=0.5, scaleZ=1)

    # =========================================================
    # 8. Save scene
    # =========================================================
    print("\n=== Saving scene ===")
    call('scene_save', scenePath='Assets/Game/Scenes/Level01.unity')

    print("\nDone! Level01 scene configured with:")
    print("  - LevelManager (scene singleton)")
    print("  - KeyItem at (8, 1)")
    print("  - Door at (20, 1.5)")
    print("  - PressureButton at (12, 0.15)")
    print("  - RetractableBridge at (15, 2) linked to button")
    print("  - DeathZone at y=-5 (100 units wide)")
    print("  - Platforms for gameplay")

if __name__ == '__main__':
    main()
