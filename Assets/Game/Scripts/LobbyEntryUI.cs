using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// Entry choice before joining the lobby: "作为 Host 启动" or "作为客户端连接".
    /// When client is connected, hides the entry panel and shows the lobby panel.
    /// Add to a GameObject in Lobby (e.g. Canvas); assign Entry Panel (with Host/Client buttons) and Lobby Panel (main lobby UI).
    /// </summary>
    public class LobbyEntryUI : MonoBehaviour
    {
        [Tooltip("Panel with Host and Client buttons. Hidden when connected.")]
        [SerializeField] private GameObject _entryPanel;
        [Tooltip("Main lobby panel (player list, ready, start). Shown when connected. Can be null to only hide entry.")]
        [SerializeField] private GameObject _lobbyPanel;
        [Tooltip("Host button: start server then client (this machine becomes host).")]
        [SerializeField] private Button _hostButton;
        [Tooltip("Client button: connect to server only.")]
        [SerializeField] private Button _clientButton;

        private NetworkManager _networkManager;

        private void Awake()
        {
            _networkManager = FindFirstObjectByType<NetworkManager>();
            if (_networkManager == null)
            {
                UnityEngine.Debug.LogWarning("[LobbyEntryUI] NetworkManager not found.");
                return;
            }
            _networkManager.ClientManager.OnClientConnectionState += OnClientConnectionState;
        }

        private void Start()
        {
            BindMissingReferences();
            if (_entryPanel != null)
                _entryPanel.SetActive(true);
            if (_lobbyPanel != null)
                _lobbyPanel.SetActive(false);

            if (_hostButton != null)
            {
                _hostButton.onClick.AddListener(OnHostClicked);
                UnityEngine.Debug.Log("[LobbyEntryUI] Host 按钮已绑定。");
            }
            else
                UnityEngine.Debug.LogWarning("[LobbyEntryUI] 未找到 HostButton，点击无反应。请在场景中保留名为 HostButton 的按钮，或在 Inspector 中指定 _hostButton。");
            if (_clientButton != null)
            {
                _clientButton.onClick.AddListener(OnClientClicked);
                UnityEngine.Debug.Log("[LobbyEntryUI] Client 按钮已绑定。");
            }
            else
                UnityEngine.Debug.LogWarning("[LobbyEntryUI] 未找到 ClientButton。");

            UpdateVisibility();
        }

        /// <summary>若 Inspector 未绑定，按名称查找 EntryPanel、Panel、HostButton、ClientButton。</summary>
        private void BindMissingReferences()
        {
            if (_entryPanel == null)
            {
                var t = GameObject.Find("EntryPanel");
                if (t != null) _entryPanel = t;
            }
            if (_lobbyPanel == null)
            {
                var t = GameObject.Find("Panel");
                if (t != null) _lobbyPanel = t;
            }
            if (_hostButton == null)
            {
                var t = GameObject.Find("HostButton");
                if (t != null) _hostButton = t.GetComponent<Button>();
            }
            if (_clientButton == null)
            {
                var t = GameObject.Find("ClientButton");
                if (t != null) _clientButton = t.GetComponent<Button>();
            }
        }

        private void OnDestroy()
        {
            if (_networkManager != null && _networkManager.ClientManager != null)
                _networkManager.ClientManager.OnClientConnectionState -= OnClientConnectionState;
        }

        private void OnClientConnectionState(ClientConnectionStateArgs args)
        {
            UpdateVisibility();
        }

        private void UpdateVisibility()
        {
            if (_networkManager == null)
                return;
            bool connected = _networkManager.ClientManager.Started;
            if (_entryPanel != null)
                _entryPanel.SetActive(!connected);
            if (_lobbyPanel != null)
                _lobbyPanel.SetActive(connected);
        }

        private void OnHostClicked()
        {
            UnityEngine.Debug.Log("[LobbyEntryUI] 收到 Host 按钮点击。");
            if (_networkManager == null)
                _networkManager = FindFirstObjectByType<NetworkManager>();
            if (_networkManager == null)
            {
                UnityEngine.Debug.LogWarning("[LobbyEntryUI] 点击 Host 但 NetworkManager 为空，请确认场景中有 NetworkManager。");
                return;
            }
            if (_networkManager.ServerManager.Started && _networkManager.ClientManager.Started)
            {
                UnityEngine.Debug.Log("[LobbyEntryUI] 已是 Host，无需重复启动。");
                return;
            }
            if (!_networkManager.ServerManager.Started)
            {
                bool ok = _networkManager.ServerManager.StartConnection();
                UnityEngine.Debug.Log("[LobbyEntryUI] 启动服务器: " + (ok ? "已调用" : "调用失败"));
            }
            // Host 模式：等一帧再连客户端，确保服务端已在监听
            if (!_networkManager.ClientManager.Started)
                StartCoroutine(StartClientAfterServer());
        }

        private System.Collections.IEnumerator StartClientAfterServer()
        {
            yield return null;
            if (_networkManager == null || _networkManager.ClientManager.Started)
                yield break;
            bool ok = _networkManager.ClientManager.StartConnection();
            UnityEngine.Debug.Log("[LobbyEntryUI] 启动客户端(连本机): " + (ok ? "已调用" : "调用失败"));
        }

        private void OnClientClicked()
        {
            if (_networkManager == null)
                return;
            if (_networkManager.ClientManager.Started)
                return;
            _networkManager.ClientManager.StartConnection();
        }
    }
}
