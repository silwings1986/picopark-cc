#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Editor
{
    internal static class FishNetObserverConditionTools
    {
        private const string MenuPath = "Game/Fix FishNet Observer Conditions In Open Scenes";
        private const string SceneConditionAssetPath = "Assets/FishNet/Runtime/Observing/Conditions/ScriptableObjects/SceneCondition.asset";

        [MenuItem(MenuPath)]
        private static void FixOpenScenes()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[FishNetObserverConditionTools] Cannot fix observer conditions during play mode.");
                return;
            }

            Type networkObjectType = Type.GetType("FishNet.Object.NetworkObject, FishNet.Runtime");
            Type networkObserverType = Type.GetType("FishNet.Observing.NetworkObserver, FishNet.Runtime");
            Type observerConditionType = Type.GetType("FishNet.Observing.ObserverCondition, FishNet.Runtime");
            if (networkObjectType == null || networkObserverType == null || observerConditionType == null)
            {
                Debug.LogError("[FishNetObserverConditionTools] Could not resolve FishNet runtime types.");
                return;
            }

            UnityEngine.Object sceneConditionAsset = AssetDatabase.LoadAssetAtPath(SceneConditionAssetPath, observerConditionType);
            if (sceneConditionAsset == null)
            {
                Debug.LogError($"[FishNetObserverConditionTools] Could not load SceneCondition asset at {SceneConditionAssetPath}.");
                return;
            }

            FieldInfo overrideTypeField = networkObserverType.GetField("_overrideType", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo observerConditionsField = networkObserverType.GetField("_observerConditions", BindingFlags.Instance | BindingFlags.NonPublic);
            PropertyInfo isSceneObjectProperty = networkObjectType.GetProperty("IsSceneObject", BindingFlags.Instance | BindingFlags.Public);
            if (overrideTypeField == null || observerConditionsField == null || isSceneObjectProperty == null)
            {
                Debug.LogError("[FishNetObserverConditionTools] Could not resolve required FishNet observer fields.");
                return;
            }

            int fixedObservers = 0;
            int sceneCount = SceneManager.sceneCount;
            for (int i = 0; i < sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
                    continue;

                bool sceneDirty = false;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    Component[] observers = root.GetComponentsInChildren(networkObserverType, true);
                    foreach (Component observer in observers)
                    {
                        if (observer == null)
                            continue;

                        Component networkObject = observer.GetComponent(networkObjectType);
                        if (networkObject == null)
                            continue;

                        bool isSceneObject = Convert.ToBoolean(isSceneObjectProperty.GetValue(networkObject));
                        if (!isSceneObject)
                            continue;

                        int overrideType = Convert.ToInt32(overrideTypeField.GetValue(observer));
                        IList observerConditions = observerConditionsField.GetValue(observer) as IList;
                        if (observerConditions == null)
                            continue;

                        bool hasAnyCondition = false;
                        bool hasSceneCondition = false;
                        foreach (object item in observerConditions)
                        {
                            if (item == null)
                                continue;

                            hasAnyCondition = true;
                            UnityEngine.Object itemObject = item as UnityEngine.Object;
                            if (itemObject != null && AssetDatabase.GetAssetPath(itemObject) == SceneConditionAssetPath)
                            {
                                hasSceneCondition = true;
                                break;
                            }
                        }

                        // Only repair the problematic case: object ignores manager conditions and has no explicit scene condition.
                        if (overrideType != 3 || hasSceneCondition || hasAnyCondition)
                            continue;

                        observerConditions.Add(sceneConditionAsset);
                        EditorUtility.SetDirty(observer);
                        sceneDirty = true;
                        fixedObservers++;
                        Debug.Log($"[FishNetObserverConditionTools] Added SceneCondition to {observer.gameObject.name} in {scene.path}.");
                    }
                }

                if (sceneDirty)
                    EditorSceneManager.MarkSceneDirty(scene);
            }

            if (fixedObservers > 0)
            {
                EditorSceneManager.SaveOpenScenes();
                AssetDatabase.SaveAssets();
                Debug.Log($"[FishNetObserverConditionTools] Saved scenes after repairing {fixedObservers} observer components.");
            }
            else
            {
                Debug.Log("[FishNetObserverConditionTools] No observer condition repairs were needed.");
            }
        }
    }
}
#endif
