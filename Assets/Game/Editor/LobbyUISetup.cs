#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Editor
{
    public static class LobbyUISetup
    {
        private const string FontsFolder = "Assets/Game/Fonts";
        private const string LobbyScenePath = "Assets/Game/Scenes/Lobby.unity";

        [MenuItem("Game/Rebuild Lobby Text Elements")]
        public static void RebuildLobbyTextElements()
        {
            if (EditorSceneManager.GetActiveScene().path != LobbyScenePath)
                EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);

            Font font = LoadFont();

            var panel = GameObject.Find("Panel");
            if (panel == null)
            {
                Debug.LogError("[LobbyUISetup] Panel not found!");
                return;
            }

            // Delete old text elements if they exist
            DestroyChild(panel.transform, "PlayerCountText");
            DestroyChild(panel.transform, "PlayerListText");

            // Create PlayerCountText
            var countGo = CreateLegacyText("PlayerCountText", panel.transform, font,
                "玩家数: 0", 24, Color.white, TextAnchor.MiddleCenter);
            var countRect = countGo.GetComponent<RectTransform>();
            countRect.anchorMin = new Vector2(0.5f, 1f);
            countRect.anchorMax = new Vector2(0.5f, 1f);
            countRect.pivot = new Vector2(0.5f, 1f);
            countRect.anchoredPosition = new Vector2(0f, -20f);
            countRect.sizeDelta = new Vector2(400f, 40f);

            // Create PlayerListText
            var listGo = CreateLegacyText("PlayerListText", panel.transform, font,
                "(无)", 18, Color.white, TextAnchor.UpperCenter);
            var listRect = listGo.GetComponent<RectTransform>();
            listRect.anchorMin = new Vector2(0.5f, 1f);
            listRect.anchorMax = new Vector2(0.5f, 1f);
            listRect.pivot = new Vector2(0.5f, 1f);
            listRect.anchoredPosition = new Vector2(0f, -70f);
            listRect.sizeDelta = new Vector2(400f, 200f);

            // Move text elements to be first children (render behind buttons)
            countGo.transform.SetAsFirstSibling();
            listGo.transform.SetSiblingIndex(1);

            // Bind references on LobbyUI (on Canvas)
            var canvas = GameObject.Find("Canvas");
            if (canvas != null)
            {
                var lobbyUI = canvas.GetComponent<LobbyUI>();
                if (lobbyUI != null)
                {
                    var so = new SerializedObject(lobbyUI);
                    so.FindProperty("_playerCountText").objectReferenceValue = countGo.GetComponent<Text>();
                    so.FindProperty("_playerListText").objectReferenceValue = listGo.GetComponent<Text>();
                    so.ApplyModifiedProperties();
                    Debug.Log("[LobbyUISetup] LobbyUI references bound.");
                }
                else
                {
                    Debug.LogWarning("[LobbyUISetup] LobbyUI not found on Canvas!");
                }
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[LobbyUISetup] Done. PlayerCountText and PlayerListText rebuilt and saved.");
        }

        private static GameObject CreateLegacyText(string name, Transform parent, Font font,
            string text, int fontSize, Color color, TextAnchor alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);

            var t = go.GetComponent<Text>();
            t.text = text;
            t.font = font;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = alignment;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;

            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            return go;
        }

        private static void DestroyChild(Transform parent, string childName)
        {
            // Search in entire scene since the object might have been reparented
            var existing = GameObject.Find(childName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
                Debug.Log($"[LobbyUISetup] Deleted existing {childName}");
            }
        }

        private static Font LoadFont()
        {
            string fullDir = Path.Combine(Application.dataPath, "Game", "Fonts");
            if (!Directory.Exists(fullDir)) return null;
            string[] files = Directory.GetFiles(fullDir, "*.ttf", SearchOption.TopDirectoryOnly);
            if (files.Length == 0) return null;
            return AssetDatabase.LoadAssetAtPath<Font>(FontsFolder + "/" + Path.GetFileName(files[0]));
        }
    }
}
#endif
