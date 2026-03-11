using UnityEditor;
using UnityEngine;
using MoreMountains.CorgiEngine;

public static class FixLevelPlayerPrefab
{
    [MenuItem("Tools/Fix LevelPlayer Add Rigidbody And Disable Corgi")]
    public static void Fix()
    {
        var prefabPath = "Assets/Game/Prefabs/LevelPlayer.prefab";
        var root = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (root == null) { Debug.LogError("Prefab not found"); return; }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(root);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

        // 1. Add Rigidbody2D (Kinematic) 鈥?required for CorgiController
        var rb = go.GetComponent<Rigidbody2D>();
        if (rb == null)
        {
            rb = go.AddComponent<Rigidbody2D>();
            Debug.Log("[Fix] Added Rigidbody2D");
        }
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 1f;
        rb.interpolation = RigidbodyInterpolation2D.None;
        Debug.Log($"[Fix] Rigidbody2D: bodyType=Kinematic gravityScale=1");

        var box = go.GetComponent<BoxCollider2D>();
        if (box != null)
        {
            box.size = new Vector2(0.7f, 1f);
            box.offset = new Vector2(0f, -0.25f);
            Debug.Log("[Fix] Updated BoxCollider2D size to (0.7, 1.0)");
        }

        // 2. Ensure CorgiController, Character, and abilities are DISABLED on prefab
        var ctrl = go.GetComponent<CorgiController>();
        if (ctrl != null) { ctrl.enabled = false; Debug.Log("[Fix] Disabled CorgiController"); }

        var character = go.GetComponent<Character>();
        if (character != null) { character.enabled = false; Debug.Log("[Fix] Disabled Character"); }

        var abilities = go.GetComponents<CharacterAbility>();
        foreach (var ab in abilities)
        {
            ab.enabled = false;
            Debug.Log($"[Fix] Disabled {ab.GetType().Name}");
        }

        // 3. Log final component list
        Debug.Log("[Fix] Final components:");
        foreach (var c in go.GetComponents<Component>())
        {
            if (c == null) continue;
            string enabled = (c is Behaviour b) ? $" enabled={b.enabled}" : "";
            Debug.Log($"  - {c.GetType().Name}{enabled}");
        }

        // 4. Save
        PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        Object.DestroyImmediate(go);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Fix] Prefab saved successfully.");
    }
}

