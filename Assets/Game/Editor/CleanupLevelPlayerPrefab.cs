using UnityEditor;
using UnityEngine;
using FishNet.Object;
using FishNet.Component.Transforming;
using FishNet.Component.Animating;
using MoreMountains.CorgiEngine;

public static class CleanupLevelPlayerPrefab
{
    [MenuItem("Tools/Fix LevelPlayer Missing Scripts")]
    public static void FixMissingScripts()
    {
        var prefabPath = "Assets/Game/Prefabs/LevelPlayer.prefab";
        var root = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (root == null) { Debug.LogError("Prefab not found"); return; }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(root);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

        int removed = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
        for (int i = 0; i < go.transform.childCount; i++)
            removed += RemoveMissingRecursive(go.transform.GetChild(i).gameObject);

        Debug.Log($"[FixMissing] Removed {removed} missing scripts total");

        // Log final structure
        Debug.Log($"[FixMissing] Root components:");
        foreach (var c in go.GetComponents<Component>())
        {
            if (c != null) Debug.Log($"  - {c.GetType().Name}");
        }
        Debug.Log($"[FixMissing] Children: {go.transform.childCount}");
        for (int i = 0; i < go.transform.childCount; i++)
        {
            var child = go.transform.GetChild(i);
            Debug.Log($"  Child[{i}]: {child.name}");
            foreach (var c in child.GetComponents<Component>())
            {
                if (c != null) Debug.Log($"    - {c.GetType().Name}");
            }
            for (int j = 0; j < child.childCount; j++)
            {
                var gc = child.GetChild(j);
                Debug.Log($"    Grandchild[{j}]: {gc.name}");
                foreach (var c in gc.GetComponents<Component>())
                    if (c != null) Debug.Log($"      - {c.GetType().Name}");
            }
        }

        PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        Object.DestroyImmediate(go);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[FixMissing] Done.");
    }

    static int RemoveMissingRecursive(GameObject go)
    {
        int count = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
        for (int i = 0; i < go.transform.childCount; i++)
            count += RemoveMissingRecursive(go.transform.GetChild(i).gameObject);
        return count;
    }

    [MenuItem("Tools/Register LevelPlayer In DefaultPrefabs")]
    public static void RegisterPrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/LevelPlayer.prefab");
        if (prefab == null) { Debug.LogError("Prefab not found"); return; }

        var nob = prefab.GetComponent<NetworkObject>();
        if (nob == null) { Debug.LogError("No NetworkObject on prefab"); return; }

        var guids = AssetDatabase.FindAssets("t:DefaultPrefabObjects");
        if (guids.Length == 0) { Debug.LogError("No DefaultPrefabObjects found"); return; }

        var dpo = AssetDatabase.LoadAssetAtPath<FishNet.Managing.Object.DefaultPrefabObjects>(
            AssetDatabase.GUIDToAssetPath(guids[0]));
        if (dpo == null) { Debug.LogError("Could not load DefaultPrefabObjects"); return; }

        var so = new SerializedObject(dpo);
        var prefabs = so.FindProperty("_prefabs");

        // Remove nulls and check if already registered
        bool found = false;
        for (int i = prefabs.arraySize - 1; i >= 0; i--)
        {
            var elem = prefabs.GetArrayElementAtIndex(i);
            if (elem.objectReferenceValue == null)
            {
                prefabs.DeleteArrayElementAtIndex(i);
                Debug.Log($"[Register] Removed null entry at index {i}");
            }
            else if (elem.objectReferenceValue == nob)
            {
                found = true;
            }
        }

        if (!found)
        {
            prefabs.InsertArrayElementAtIndex(prefabs.arraySize);
            prefabs.GetArrayElementAtIndex(prefabs.arraySize - 1).objectReferenceValue = nob;
            Debug.Log("[Register] Added LevelPlayer to DefaultPrefabObjects");
        }
        else
        {
            Debug.Log("[Register] LevelPlayer already in DefaultPrefabObjects");
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(dpo);
        AssetDatabase.SaveAssets();
        Debug.Log("[Register] Done.");
    }

    [MenuItem("Tools/Assign Prefab To Spawner")]
    public static void AssignToSpawner()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/LevelPlayer.prefab");
        if (prefab == null) { Debug.LogError("Prefab not found"); return; }
        var nob = prefab.GetComponent<NetworkObject>();
        if (nob == null) { Debug.LogError("No NetworkObject on prefab"); return; }

        var spawnerGO = GameObject.Find("LevelPlayerSpawner");
        if (spawnerGO == null) { Debug.LogError("LevelPlayerSpawner not found in scene"); return; }

        var spawner = spawnerGO.GetComponent<Game.LevelPlayerSpawner>();
        if (spawner == null) { Debug.LogError("LevelPlayerSpawner component not found"); return; }

        var so = new SerializedObject(spawner);
        var prop = so.FindProperty("_levelPlayerPrefab");
        if (prop == null) { Debug.LogError("_levelPlayerPrefab property not found"); return; }

        prop.objectReferenceValue = nob;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(spawnerGO);

        // Save scene
        UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
        Debug.Log($"[AssignPrefab] Set _levelPlayerPrefab on LevelPlayerSpawner to {nob.name} (NetworkObject)");
    }

    [MenuItem("Tools/Rebuild LevelPlayer Prefab")]
    public static void Rebuild()
    {
        var retroCorgiPath = "Assets/CorgiEngine/Demos/Retro/Prefabs/PlayableCharacters/RetroCorgi.prefab";
        var retroCorgiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(retroCorgiPath);
        if (retroCorgiPrefab == null)
        {
            Debug.LogError("RetroCorgi prefab not found!");
            return;
        }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(retroCorgiPrefab);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.name = "LevelPlayer";
        go.layer = LayerMask.NameToLayer("Player");

        // Flatten SquashAndStretch: keep ModelContainer as direct "Model" child, remove MMSquashAndStretch
        var squashAndStretch = go.transform.Find("SquashAndStretch");
        if (squashAndStretch != null)
        {
            var modelContainer = squashAndStretch.Find("ModelContainer");
            if (modelContainer != null)
            {
                modelContainer.SetParent(go.transform);
                modelContainer.name = "Model";
                modelContainer.localPosition = Vector3.zero;
                modelContainer.localRotation = Quaternion.identity;
                modelContainer.localScale = Vector3.one;
                Debug.Log("[Rebuild] Moved ModelContainer to root as 'Model'");
            }
            Object.DestroyImmediate(squashAndStretch.gameObject);
            Debug.Log("[Rebuild] Removed SquashAndStretch");
        }

        // Remove Feedbacks child (not needed, causes visual noise)
        var feedbacks = go.transform.Find("Feedbacks");
        if (feedbacks != null)
        {
            Object.DestroyImmediate(feedbacks.gameObject);
            Debug.Log("[Rebuild] Removed Feedbacks");
        }

        // Remove unnecessary abilities (multiple passes for dependencies)
        string[] removeTypes = {
            "CharacterHandleWeapon", "CharacterCrouch", "CharacterDash", "CharacterRun",
            "CharacterDive", "CharacterJetpack", "CharacterGlide", "CharacterSwim",
            "CharacterWallClinging", "CharacterWalljump", "CharacterLadder",
            "CharacterLookUp", "CharacterPushCorgiController", "CharacterGravity",
            "CharacterInventory", "CharacterButtonActivation", "CharacterPause",
            "CharacterLevelBounds", "CharacterCrushDetection", "DamageOnTouch",
            "Health",
            "CharacterStun", "CharacterRoll", "CharacterGrabCarryAndThrow",
            "CharacterStairs", "CharacterGrip", "CharacterLedgeHang"
        };
        for (int pass = 0; pass < 3; pass++)
        {
            foreach (var typeName in removeTypes)
            {
                var comps = go.GetComponents<Component>();
                foreach (var c in comps)
                {
                    if (c != null && c.GetType().Name == typeName)
                    {
                        try { Object.DestroyImmediate(c); Debug.Log($"[Rebuild] Removed {typeName}"); }
                        catch { }
                        break;
                    }
                }
            }
        }

        // Remove Rigidbody2D if present
        var rb = go.GetComponent<Rigidbody2D>();
        if (rb != null) Object.DestroyImmediate(rb);

        // Ensure key Corgi components remain
        var controller = go.GetComponent<CorgiController>();
        var character = go.GetComponent<Character>();

        if (controller != null)
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            if (playerLayer >= 0)
                controller.PlatformMask |= 1 << playerLayer;
        }

        var box = go.GetComponent<BoxCollider2D>();
        if (box != null)
        {
            box.size = new Vector2(0.7f, 1f);
            box.offset = new Vector2(0f, -0.25f);
        }

        // Point Character.CharacterModel to the new Model child
        var model = go.transform.Find("Model");
        if (character != null && model != null)
        {
            character.CharacterModel = model.gameObject;
            Debug.Log("[Rebuild] Set CharacterModel to Model child");
        }

        // Ensure CharacterHorizontalMovement and CharacterJump exist
        if (go.GetComponent<CharacterHorizontalMovement>() == null)
            go.AddComponent<CharacterHorizontalMovement>();
        if (go.GetComponent<CharacterJump>() == null)
            go.AddComponent<CharacterJump>();

        // Add FishNet components
        if (go.GetComponent<NetworkObject>() == null)
            go.AddComponent<NetworkObject>();
        if (go.GetComponent<NetworkTransform>() == null)
            go.AddComponent<NetworkTransform>();

        // Find Animator on Model child
        Animator animator = null;
        if (model != null)
            animator = model.GetComponentInChildren<Animator>();
        if (animator == null)
            animator = go.GetComponentInChildren<Animator>();

        if (animator != null)
        {
            var na = go.GetComponent<NetworkAnimator>();
            if (na == null) na = go.AddComponent<NetworkAnimator>();
            var so = new SerializedObject(na);
            var animProp = so.FindProperty("_animator");
            if (animProp != null)
            {
                animProp.objectReferenceValue = animator;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // Add NetworkLevelPlayer
        if (go.GetComponent<Game.NetworkLevelPlayer>() == null)
            go.AddComponent<Game.NetworkLevelPlayer>();

        // Save
        var prefabPath = "Assets/Game/Prefabs/LevelPlayer.prefab";
        if (!AssetDatabase.IsValidFolder("Assets/Game/Prefabs"))
            AssetDatabase.CreateFolder("Assets/Game", "Prefabs");

        PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        Object.DestroyImmediate(go);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[Rebuild] LevelPlayer prefab rebuilt with clean Model child. Done.");
    }
}



