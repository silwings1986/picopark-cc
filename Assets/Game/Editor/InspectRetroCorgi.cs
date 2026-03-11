using UnityEditor;
using UnityEngine;

public static class InspectRetroCorgi
{
    [MenuItem("Tools/Inspect RetroCorgi Prefab")]
    public static void Inspect()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/CorgiEngine/Demos/Retro/Prefabs/PlayableCharacters/RetroCorgi.prefab");
        if (prefab == null) { Debug.LogError("RetroCorgi not found"); return; }

        Debug.Log($"[Inspect] Root components on RetroCorgi:");
        foreach (var c in prefab.GetComponents<Component>())
        {
            if (c == null) continue;
            Debug.Log($"  - {c.GetType().FullName} (enabled={((c is Behaviour b) ? b.enabled.ToString() : "n/a")})");

            if (c is Rigidbody2D rb)
                Debug.Log($"    bodyType={rb.bodyType} isKinematic={rb.isKinematic} gravityScale={rb.gravityScale}");
            if (c is BoxCollider2D box)
                Debug.Log($"    size={box.size} offset={box.offset} isTrigger={box.isTrigger}");
        }

        // Also check our LevelPlayer
        var lp = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/LevelPlayer.prefab");
        if (lp != null)
        {
            Debug.Log($"[Inspect] Root components on LevelPlayer:");
            foreach (var c in lp.GetComponents<Component>())
            {
                if (c == null) continue;
                Debug.Log($"  - {c.GetType().FullName} (enabled={((c is Behaviour b2) ? b2.enabled.ToString() : "n/a")})");

                if (c is Rigidbody2D rb2)
                    Debug.Log($"    bodyType={rb2.bodyType} isKinematic={rb2.isKinematic} gravityScale={rb2.gravityScale}");
                if (c is BoxCollider2D box2)
                    Debug.Log($"    size={box2.size} offset={box2.offset} isTrigger={box2.isTrigger}");
            }
            Debug.Log($"[Inspect] Has Rigidbody2D: {lp.GetComponent<Rigidbody2D>() != null}");
        }
    }
}
