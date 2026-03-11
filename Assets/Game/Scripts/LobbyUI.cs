using FishNet;
using FishNet.Managing;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// Lobby scene UI: player count, player list with leader and ready state;
    /// Leader: level select + Start button (enabled only when all ready);
    /// Non-leader: Ready button.
    /// </summary>
    public class LobbyUI : MonoBehaviour
    {
        [SerializeField] private Text _playerCountText;
        [SerializeField] private Text _playerListText;
        [SerializeField] private Button _startButton;
        [SerializeField] private Button _readyButton;
        [Tooltip("Dropdown for leader to select level. Options should match scene names in Build Settings.")]
        [SerializeField] private Dropdown _levelSelectDropdown;
        [Tooltip("Scene names for level select (order matches dropdown options). Default: Level01.")]
        [SerializeField] private string[] _levelSceneNames = new[] { "Level01" };

        private LobbyManager _lobbyManager;
        private GamePlayer _localPlayer;
        private bool _textCreated;

        private void Start()
        {
            _lobbyManager = LobbyManager.Instance;
            BindMissingReferences();
            EnsureTextElements();
            if (_startButton != null)
                _startButton.onClick.AddListener(OnStartClicked);
            if (_readyButton != null)
            {
                _readyButton.onClick.AddListener(OnReadyClicked);
                Debug.Log("[LobbyUI] ReadyButton listener attached.");
            }
            else
            {
                Debug.LogWarning("[LobbyUI] _readyButton is null in Start! Click will not work.");
            }
            if (_levelSelectDropdown != null && _levelSceneNames != null && _levelSceneNames.Length > 0)
            {
                _levelSelectDropdown.ClearOptions();
                var options = new System.Collections.Generic.List<string>();
                foreach (var name in _levelSceneNames)
                    options.Add(name);
                _levelSelectDropdown.AddOptions(options);
            }
        }

        private void BindMissingReferences()
        {
            if (_readyButton == null)
            {
                var go = GameObject.Find("ReadyButton");
                if (go != null)
                {
                    _readyButton = go.GetComponent<Button>();
                    Debug.Log("[LobbyUI] ReadyButton auto-bound at runtime.");
                }
            }
            if (_startButton == null)
            {
                var go = GameObject.Find("StartButton");
                if (go != null)
                    _startButton = go.GetComponent<Button>();
            }
        }

        private void EnsureTextElements()
        {
            if (_textCreated) return;
            _textCreated = true;

            var panel = transform.Find("Panel");
            if (panel == null)
            {
                var panelGo = GameObject.Find("Panel");
                if (panelGo != null) panel = panelGo.transform;
            }
            if (panel == null) return;

            if (_playerCountText != null)
            {
                Destroy(_playerCountText.gameObject);
                _playerCountText = null;
            }
            if (_playerListText != null)
            {
                Destroy(_playerListText.gameObject);
                _playerListText = null;
            }

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            _playerCountText = CreateText("LobbyCountText", panel, font,
                "", 26, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 80f), new Vector2(500f, 50f));

            _playerListText = CreateText("LobbyListText", panel, font,
                "", 20, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 140f), new Vector2(500f, 200f));
        }

        private static Text CreateText(string goName, Transform parent, Font font,
            string text, int fontSize, Color color, TextAnchor alignment,
            Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(parent, false);

            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPos;

            var t = go.AddComponent<Text>();
            t.text = text;
            t.font = font;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = alignment;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;

            return t;
        }

        private void Update()
        {
            if (_lobbyManager == null)
                _lobbyManager = LobbyManager.Instance ?? FindObjectOfType<LobbyManager>();

            if (_lobbyManager == null)
            {
                if (_readyButton != null) _readyButton.interactable = false;
                if (_startButton != null) _startButton.interactable = false;
                return;
            }

            if (_readyButton != null) _readyButton.interactable = true;

            EnsureTextElements();

            int count = _lobbyManager.PlayerCount.Value;
            int localId = InstanceFinder.ClientManager?.Connection?.ClientId ?? -1;
            bool isLeader = _lobbyManager.IsLeader(localId);
            bool allReady = _lobbyManager.AllPlayersReady();

            if (_playerCountText != null)
                _playerCountText.text = $"玩家数: {count}";

            if (_playerListText != null)
            {
                var sb = new System.Text.StringBuilder();
                int leaderId = _lobbyManager.LeaderClientId.Value;
                foreach (var p in _lobbyManager.Players)
                {
                    int id = p.OwnerClientId;
                    if (id < 0) continue;
                    sb.Append($"玩家 {id}");
                    if (id == leaderId)
                        sb.Append(" [队长]");
                    sb.Append(p.IsReady.Value ? " [已准备]" : " [未准备]");
                    sb.AppendLine();
                }
                _playerListText.text = sb.Length > 0 ? sb.ToString() : "(无)";
            }

            if (_startButton != null)
            {
                _startButton.gameObject.SetActive(isLeader);
                _startButton.interactable = isLeader && count >= 2 && allReady;
            }

            if (_readyButton != null)
                _readyButton.gameObject.SetActive(true);

            if (_readyButton != null && _localPlayer == null)
            {
                foreach (var p in _lobbyManager.Players)
                {
                    if (p != null && p.IsLocalPlayer)
                    {
                        _localPlayer = p;
                        break;
                    }
                }
            }
            if (_readyButton != null && _localPlayer != null)
            {
                var t = _readyButton.GetComponentInChildren<Text>(true);
                if (t != null)
                    t.text = _localPlayer.IsReady.Value ? "取消准备" : "准备";
            }

            if (_levelSelectDropdown != null)
                _levelSelectDropdown.gameObject.SetActive(isLeader);
        }

        private void OnStartClicked()
        {
            if (_lobbyManager == null)
                _lobbyManager = LobbyManager.Instance ?? FindObjectOfType<LobbyManager>();
            if (_lobbyManager == null)
                return;
            string sceneName = GetSelectedSceneName();
            if (string.IsNullOrEmpty(sceneName))
                return;
            _lobbyManager.ServerLoadScene(sceneName);
        }

        private void OnReadyClicked()
        {
            Debug.Log("[LobbyUI] OnReadyClicked called.");

            if (_lobbyManager == null)
                _lobbyManager = LobbyManager.Instance ?? FindObjectOfType<LobbyManager>();

            if (_lobbyManager == null)
            {
                Debug.LogWarning("[LobbyUI] OnReadyClicked: _lobbyManager is null! Waiting for network init.");
                return;
            }

            if (_localPlayer == null)
            {
                var players = _lobbyManager.Players;
                Debug.Log($"[LobbyUI] Searching for local player among {players.Count} players...");
                foreach (var p in players)
                {
                    if (p == null) continue;
                    Debug.Log($"[LobbyUI]   Player OwnerId={p.OwnerClientId}, IsOwner={p.IsOwner}, IsLocalPlayer={p.IsLocalPlayer}");
                    if (p.IsLocalPlayer)
                    {
                        _localPlayer = p;
                        break;
                    }
                }
            }

            if (_localPlayer != null)
            {
                bool newReady = !_localPlayer.IsReady.Value;
                Debug.Log($"[LobbyUI] Calling ServerSetReady({newReady}) on player {_localPlayer.OwnerClientId}");
                _localPlayer.ServerSetReady(newReady);
            }
            else
            {
                Debug.LogWarning("[LobbyUI] OnReadyClicked: _localPlayer is still null after search!");
            }
        }

        private string GetSelectedSceneName()
        {
            if (_levelSelectDropdown != null && _levelSceneNames != null && _levelSceneNames.Length > 0)
            {
                int index = _levelSelectDropdown.value;
                if (index >= 0 && index < _levelSceneNames.Length)
                    return _levelSceneNames[index];
            }
            return _levelSceneNames != null && _levelSceneNames.Length > 0 ? _levelSceneNames[0] : "Level01";
        }
    }
}
