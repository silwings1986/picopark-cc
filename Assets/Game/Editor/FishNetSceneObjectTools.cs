#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Editor
{
    internal static class FishNetSceneObjectTools
    {
        private const string MenuPath = "Game/Fix FishNet Scene Objects In Open Scenes";

        [MenuItem(MenuPath)]
        private static void FixOpenScenes()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[FishNetSceneObjectTools] Cannot fix scene objects during play mode.");
                return;
            }

            Type networkObjectType = Type.GetType("FishNet.Object.NetworkObject, FishNet.Runtime");
            if (networkObjectType == null)
            {
                Debug.LogError("[FishNetSceneObjectTools] Could not find FishNet.Object.NetworkObject type.");
                return;
            }

            MethodInfo createSceneId = networkObjectType.GetMethod(
                "CreateSceneId",
                BindingFlags.Static | BindingFlags.NonPublic,
                binder: null,
                types: new[] { typeof(Scene), typeof(bool), typeof(int).MakeByRefType() },
                modifiers: null);

            if (createSceneId == null)
            {
                Debug.LogError("[FishNetSceneObjectTools] Could not find NetworkObject.CreateSceneId(scene, force, out changed).");
                return;
            }

            int totalChanged = 0;
            int sceneCount = SceneManager.sceneCount;
            for (int i = 0; i < sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
                    continue;

                object[] args = { scene, true, 0 };
                createSceneId.Invoke(null, args);
                int changed = (int)args[2];
                if (changed > 0)
                {
                    totalChanged += changed;
                    EditorSceneManager.MarkSceneDirty(scene);
                    Debug.Log($"[FishNetSceneObjectTools] Refreshed {changed} FishNet SceneIds in {scene.path}");
                }
            }

            if (totalChanged > 0)
            {
                EditorSceneManager.SaveOpenScenes();
                AssetDatabase.SaveAssets();
                Debug.Log($"[FishNetSceneObjectTools] Saved scenes after refreshing {totalChanged} FishNet SceneIds.");
            }
            else
            {
                Debug.Log("[FishNetSceneObjectTools] No FishNet SceneId changes were needed.");
            }
        }
    }
}
#endif
