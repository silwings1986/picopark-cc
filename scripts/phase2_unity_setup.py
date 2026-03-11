#!/usr/bin/env python3
# Phase 2 Unity setup via Unity Skills (127.0.0.1:8091 on Windows)
import sys
import os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', '.cursor', 'skills', 'unity-skills', 'scripts'))
from unity_skills import UnitySkills, call_skill

# Use 127.0.0.1 on Windows to avoid localhost resolution issues
client = UnitySkills(url="http://127.0.0.1:8091")

def run():
    # 1) Add PersistNetworkManager to Lobby scene
    r = client.call("scene_load", scenePath="Assets/Game/Scenes/Lobby.unity", additive=False)
    if not r.get("success"):
        print("Lobby load:", r.get("error", r)); return
    r = client.call("gameobject_find", name="NetworkManager", limit=1)
    if not r.get("success") or not r.get("list"):
        print("NetworkManager not found in Lobby:", r); return
    nm_name = r["list"][0].get("name") or "NetworkManager"
    r = client.call("component_add", name=nm_name, componentType="Game.PersistNetworkManager")
    if not r.get("success"):
        print("Add PersistNetworkManager Lobby:", r.get("error", r)); return
    r = client.call("scene_save", scenePath="Assets/Game/Scenes/Lobby.unity")
    print("Lobby: PersistNetworkManager added, scene saved.")

    # 2) Add PersistNetworkManager to Lobby_Server scene
    r = client.call("scene_load", scenePath="Assets/Game/Scenes/Lobby_Server.unity", additive=False)
    if not r.get("success"):
        print("Lobby_Server load:", r.get("error", r)); return
    r = client.call("gameobject_find", name="NetworkManager", limit=1)
    if not r.get("success") or not r.get("list"):
        print("NetworkManager not found in Lobby_Server:", r); return
    nm_name = r["list"][0].get("name") or "NetworkManager"
    r = client.call("component_add", name=nm_name, componentType="Game.PersistNetworkManager")
    if not r.get("success"):
        print("Add PersistNetworkManager Lobby_Server:", r.get("error", r)); return
    r = client.call("scene_save", scenePath="Assets/Game/Scenes/Lobby_Server.unity")
    print("Lobby_Server: PersistNetworkManager added, scene saved.")

    # 3) Create Level01 scene (new scene with default objects, then add our objects)
    r = client.call("scene_create", scenePath="Assets/Game/Scenes/Level01.unity")
    if not r.get("success"):
        print("Level01 create:", r.get("error", r)); return
    # Set main camera orthographic
    r = client.call("gameobject_find", name="Main Camera", limit=1)
    if r.get("success") and r.get("list"):
        cam_name = r["list"][0].get("name") or "Main Camera"
        client.call("component_set_property", name=cam_name, componentType="Camera", propertyName="orthographic", value=True)
        client.call("component_set_property", name=cam_name, componentType="Camera", propertyName="orthographicSize", value=5.0)
        client.call("gameobject_set_transform", name=cam_name, posZ=-10)
    # Ground
    r = client.call("gameobject_create", name="Ground", primitiveType="Quad", x=0, y=-4, z=0)
    if r.get("success"):
        client.call("gameobject_set_transform", name="Ground", scaleX=25, scaleY=0.5, scaleZ=1)
        client.call("component_add", name="Ground", componentType="BoxCollider2D")
        client.call("component_set_property", name="Ground", componentType="BoxCollider2D", propertyName="size", value="50,1")
    # SpawnPoints
    client.call("gameobject_create", name="SpawnPoints", primitiveType=None, x=0, y=0, z=0)
    for i in range(4):
        r = client.call("gameobject_create", name="SpawnPoint" + str(i+1), primitiveType=None, x=-6+i*4, y=-3, z=0)
        if r.get("success"):
            client.call("gameobject_set_parent", childName="SpawnPoint" + str(i+1), parentName="SpawnPoints")
    # LevelPlayerSpawner
    r = client.call("gameobject_create", name="LevelPlayerSpawner", primitiveType=None, x=0, y=0, z=0)
    if r.get("success"):
        client.call("component_add", name="LevelPlayerSpawner", componentType="Game.LevelPlayerSpawner")
    r = client.call("scene_save", scenePath="Assets/Game/Scenes/Level01.unity")
    print("Level01 scene created and saved.")

    # 4) Create LevelPlayer prefab (in current scene = Level01, then save as prefab)
    r = client.call("gameobject_create", name="LevelPlayer", primitiveType=None, x=0, y=0, z=0)
    if not r.get("success"):
        print("LevelPlayer GO create:", r.get("error", r)); return
    for comp in ["NetworkObject", "FishNet.Component.Transforming.NetworkTransform", "Game.LevelPlayer", "Rigidbody2D", "BoxCollider2D"]:
        client.call("component_add", name="LevelPlayer", componentType=comp)
    client.call("component_set_property", name="LevelPlayer", componentType="Rigidbody2D", propertyName="gravityScale", value=1.0)
    client.call("component_set_property", name="LevelPlayer", componentType="Rigidbody2D", propertyName="constraints", value=4)  # FreezeRotation
    client.call("component_set_property", name="LevelPlayer", componentType="BoxCollider2D", propertyName="size", value="0.5,1")
    # Visual child
    client.call("gameobject_create", name="Visual", primitiveType="Quad", x=0, y=0, z=0)
    client.call("gameobject_set_parent", childName="Visual", parentName="LevelPlayer")
    client.call("gameobject_set_transform", name="Visual", scaleX=1, scaleY=1.5, scaleZ=1)
    client.call("component_add", name="Visual", componentType="SpriteRenderer")
    client.call("component_set_property", name="Visual", componentType="SpriteRenderer", propertyName="color", value="0.9,0.4,0.2,1")
    # Save as prefab
    r = client.call("prefab_create", gameObjectName="LevelPlayer", savePath="Assets/Game/Prefabs/LevelPlayer.prefab")
    if not r.get("success"):
        print("LevelPlayer prefab save:", r.get("error", r)); return
    r = client.call("gameobject_delete", name="LevelPlayer")
    print("LevelPlayer prefab created.")

    # 5) Add Level01 to Build Settings (if API exists)
    r = client.call("project_get_build_settings")
    if r.get("success") and "scenes" in str(r):
        # Try to add scene - some Unity Skills may have project_add_build_settings_scene
        pass  # Skip if no add API
    # 6) Assign LevelPlayer prefab to LevelPlayerSpawner (reference by path)
    r = client.call("component_set_property", name="LevelPlayerSpawner", componentType="Game.LevelPlayerSpawner",
        propertyName="_levelPlayerPrefab", referencePath="Assets/Game/Prefabs/LevelPlayer.prefab")
    if not r.get("success"):
        print("Assign LevelPlayer to spawner:", r.get("error", r))
    else:
        print("LevelPlayer assigned to LevelPlayerSpawner.")
    r = client.call("scene_save", scenePath="Assets/Game/Scenes/Level01.unity")
    # 7) Add LevelPlayer to DefaultPrefabObjects (FishNet spawnable) - may need scriptableobject_set or manual
    print("Phase 2 Unity setup done. If FishNet spawn fails, add LevelPlayer to DefaultPrefabObjects (Fish-Networking -> Refresh Default Prefabs or drag prefab's NetworkObject into Spawnable Prefabs).")

if __name__ == "__main__":
    run()
