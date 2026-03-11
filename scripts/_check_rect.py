#!/usr/bin/env python3
import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', '.cursor', 'skills', 'unity-skills', 'scripts'))
from unity_skills import UnitySkills

c = UnitySkills(url='http://127.0.0.1:8091')
for name in ['Panel', 'PlayerCountText', 'PlayerListText', 'StartButton', 'ReadyButton']:
    path = f'Canvas/Panel/{name}' if name != 'Panel' else 'Canvas/Panel'
    r = c.call('component_get_properties', path=path, componentType='UnityEngine.RectTransform')
    if r.get('success'):
        props = {p['name']: p['value'] for p in r.get('properties', [])}
        print(f"{name}: anchoredPosition={props.get('anchoredPosition')} sizeDelta={props.get('sizeDelta')} "
              f"anchorMin={props.get('anchorMin')} anchorMax={props.get('anchorMax')} "
              f"active={props.get('gameObject','?')}")
    else:
        print(f"{name}: ERROR {r.get('error', r)}")
