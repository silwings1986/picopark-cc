#if UNITY_EDITOR
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>
    /// 为 Lobby 场景中所有 Legacy UI Text 指定中文字体（Noto Sans SC），
    /// 并修正按钮中文文案。
    /// </summary>
    public static class GameAssignChineseFont
    {
        private const string FontsFolder = "Assets/Game/Fonts";
        private const string LobbyScenePath = "Assets/Game/Scenes/Lobby.unity";

        private static readonly Dictionary<string, string> ButtonTextMap = new()
        {
            { "HostButton",   "作为 Host 启动" },
            { "ClientButton", "作为客户端连接" },
            { "ReadyButton",  "准备" },
            { "StartButton",  "开始游戏" },
        };

        [MenuItem("Game/Assign Chinese font to Lobby UI")]
        public static void AssignChineseFontToLobbyUI()
        {
            Font font = LoadChineseFont();
            if (font == null)
            {
                Debug.LogError("[AssignChineseFont] 未找到中文字体。请将 .ttf 放到 " + FontsFolder);
                return;
            }

            bool needLoad = EditorSceneManager.GetActiveScene().path != LobbyScenePath;
            if (needLoad && !EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single).IsValid())
            {
                Debug.LogError("[AssignChineseFont] 无法打开场景: " + LobbyScenePath);
                return;
            }

            int fontCount = 0;
            int textCount = 0;
            Text[] texts = Object.FindObjectsByType<Text>(FindObjectsSortMode.None);
            Debug.Log($"[AssignChineseFont] 场景中共 {texts.Length} 个 Legacy UI Text");

            foreach (Text t in texts)
            {
                string hierarchy = GetHierarchyPath(t.transform);
                string parentName = t.transform.parent != null ? t.transform.parent.name : "";

                if (ButtonTextMap.TryGetValue(parentName, out string expectedText))
                {
                    if (t.text != expectedText)
                    {
                        Undo.RecordObject(t, "Fix button text");
                        t.text = expectedText;
                        textCount++;
                        Debug.Log($"[AssignChineseFont] 文案修正: {hierarchy} -> \"{expectedText}\"");
                    }
                }

                if (t.font != font)
                {
                    Undo.RecordObject(t, "Assign Chinese font");
                    t.font = font;
                    fontCount++;
                }
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            if (EditorSceneManager.SaveOpenScenes())
                Debug.Log($"[AssignChineseFont] 完成。修正 {textCount} 处文案，{fontCount} 个 Text 指定字体 {font.name}，场景已保存。");
            else
                Debug.LogWarning("[AssignChineseFont] 已应用修改，但保存场景失败，请手动 Ctrl+S。");
        }

        private static Font LoadChineseFont()
        {
            string fullDir = Path.Combine(Application.dataPath, "Game", "Fonts");
            if (!Directory.Exists(fullDir))
                return null;
            string[] files = Directory.GetFiles(fullDir, "*.ttf", SearchOption.TopDirectoryOnly);
            if (files.Length == 0)
                return null;
            return AssetDatabase.LoadAssetAtPath<Font>(FontsFolder + "/" + Path.GetFileName(files[0]));
        }

        private static string GetHierarchyPath(Transform t)
        {
            var names = new List<string>();
            while (t != null)
            {
                names.Add(t.name);
                t = t.parent;
            }
            names.Reverse();
            return string.Join("/", names);
        }
    }
}
#endif
