#!/usr/bin/env python3
"""Add missing script components after Unity compiles the new scripts."""

import sys, os, time
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', '.cursor', 'skills', 'unity-skills', 'scripts'))
from unity_skills import call_skill, wait_for_unity

print('Refreshing assets...')
call_skill('asset_refresh')

print('Waiting for Unity to recompile...')
time.sleep(8)
wait_for_unity(timeout=30)

r = call_skill('debug_check_compilation')
print('Compilation status:', r)

components = [
    ('KeyItem', 'Game.LevelKey'),
    ('Door', 'Game.LevelDoor'),
    ('PressureButton1', 'Game.PressureButton'),
    ('RetractableBridge1', 'Game.RetractableBridge'),
    ('DeathZone', 'Game.DeathZone'),
]

for go_name, comp_type in components:
    r = call_skill('component_add', name=go_name, componentType=comp_type)
    status = 'OK' if r.get('success', False) else r.get('error', str(r))
    print('  %s + %s: %s' % (go_name, comp_type, status))

# Wire bridge to button
r = call_skill('component_set_property', name='RetractableBridge1',
    componentType='Game.RetractableBridge',
    propertyName='_button', referenceName='PressureButton1')
status = 'OK' if r.get('success') else r.get('error', str(r))
print('  Bridge->Button ref: %s' % status)

# Set collider triggers
for go_name in ['KeyItem', 'Door', 'PressureButton1', 'DeathZone']:
    call_skill('component_set_property', name=go_name,
        componentType='BoxCollider2D', propertyName='isTrigger', value=True)

# Save
r = call_skill('scene_save', scenePath='Assets/Game/Scenes/Level01.unity')
print('Save:', r.get('success'))
print('Done!')
