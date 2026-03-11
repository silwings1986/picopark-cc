using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    [DefaultExecutionOrder(50)]
    public class LevelHUD : MonoBehaviour
    {
        private Canvas _canvas;
        private Text _statusText;
        private Text _hintText;
        private Text _overlayText;
        private GameLevelManager _cachedManager;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            CreateUi();
        }

        private void OnDestroy()
        {
            if (_canvas != null)
                Destroy(_canvas.gameObject);
        }

        private void Update()
        {
            var manager = GetManager();
            if (manager == null)
            {
                SetVisible(false);
                return;
            }

            SetVisible(true);
            UpdateStatus(manager);
            UpdateOverlay(manager);
        }

        private void CreateUi()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            var canvasGo = new GameObject("LevelHUDCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasGo.AddComponent<GraphicRaycaster>();

            _statusText = CreateText("StatusText", canvasGo.transform, font, 24, TextAnchor.UpperLeft);
            StretchTopLeft(_statusText.rectTransform, new Vector2(24f, -24f), new Vector2(520f, 120f));

            _hintText = CreateText("HintText", canvasGo.transform, font, 20, TextAnchor.UpperRight);
            StretchTopRight(_hintText.rectTransform, new Vector2(-24f, -24f), new Vector2(420f, 120f));

            _overlayText = CreateText("OverlayText", canvasGo.transform, font, 34, TextAnchor.MiddleCenter);
            StretchCenter(_overlayText.rectTransform, new Vector2(900f, 160f));
            _overlayText.color = new Color(1f, 0.96f, 0.82f, 1f);
        }

        private void UpdateStatus(GameLevelManager manager)
        {
            var allPlayers = manager.GetAllPlayers();
            var alivePlayers = manager.GetAlivePlayers();
            var key = FindObjectOfType<LevelKey>();

            var sb = new StringBuilder();
            sb.Append("存活: ").Append(alivePlayers.Count).Append('/').Append(allPlayers.Count);

            if (key == null || key.HolderClientId.Value < 0)
            {
                sb.AppendLine();
                sb.Append("钥匙: 未拾取");
            }
            else
            {
                sb.AppendLine();
                sb.Append("钥匙: 玩家 ").Append(key.HolderClientId.Value).Append(" 持有");
            }

            _statusText.text = sb.ToString();

            NetworkLevelPlayer localPlayer = FindLocalPlayer(allPlayers);
            _hintText.text = BuildHint(localPlayer, key);
        }

        private void UpdateOverlay(GameLevelManager manager)
        {
            var allPlayers = manager.GetAllPlayers();
            var alivePlayers = manager.GetAlivePlayers();
            NetworkLevelPlayer localPlayer = FindLocalPlayer(allPlayers);

            if (manager.IsLevelCompleted)
            {
                _overlayText.text = "过关！正在返回大厅...";
                return;
            }

            if (manager.IsRestarting || alivePlayers.Count == 0)
            {
                _overlayText.text = "全员倒下，正在重新开始...";
                return;
            }

            if (localPlayer != null && localPlayer.IsDead.Value)
            {
                _overlayText.text = "你已倒下，等待复活...";
                return;
            }

            _overlayText.text = string.Empty;
        }

        private static NetworkLevelPlayer FindLocalPlayer(System.Collections.Generic.IReadOnlyList<NetworkLevelPlayer> players)
        {
            for (int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (player != null && player.IsOwner)
                    return player;
            }

            return null;
        }

        private static string BuildHint(NetworkLevelPlayer localPlayer, LevelKey key)
        {
            if (localPlayer == null)
                return string.Empty;

            if (key != null && key.HolderClientId.Value == localPlayer.OwnerClientId)
                return "提示: 把钥匙带到门口";

            if (localPlayer.CarryingClientId >= 0)
                return "提示: 头上有人，当前不能跳跃";

            if (localPlayer.CarriedByClientId >= 0)
                return "提示: 方向键或跳跃可主动脱离";

            return "提示: 合作拿钥匙并一起进门";
        }

        private static Text CreateText(string name, Transform parent, Font font, int fontSize, TextAnchor anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = Color.white;
            return text;
        }

        private static void StretchTopLeft(RectTransform rt, Vector2 anchoredPosition, Vector2 size)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = size;
        }

        private static void StretchTopRight(RectTransform rt, Vector2 anchoredPosition, Vector2 size)
        {
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = size;
        }

        private static void StretchCenter(RectTransform rt, Vector2 size)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;
        }

        private void SetVisible(bool visible)
        {
            if (_canvas != null && _canvas.gameObject.activeSelf != visible)
                _canvas.gameObject.SetActive(visible);
        }

        private GameLevelManager GetManager()
        {
            if (_cachedManager != null)
                return _cachedManager;

            _cachedManager = GameLevelManager.Instance;
            if (_cachedManager == null)
                _cachedManager = FindObjectOfType<GameLevelManager>();

            return _cachedManager;
        }
    }
}
