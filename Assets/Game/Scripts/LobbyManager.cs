using System.Collections.Generic;
using FishNet;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Managing.Scened;
using FishNet.Managing.Server;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Tracks the room leader (first connected player). Only the leader can select level and start game.
    /// Attach to a GameObject in Lobby/LevelSelect scene (e.g. on NetworkManager or a persistent object).
    /// </summary>
    public class LobbyManager : NetworkBehaviour
    {
        public static LobbyManager Instance { get; private set; }

        [Tooltip("Player prefab to spawn when a client connects.")]
        [SerializeField] private NetworkObject _playerPrefab;

        /// <summary>ClientId of the current leader. -1 or invalid means no leader.</summary>
        public readonly SyncVar<int> LeaderClientId = new SyncVar<int>(new SyncTypeSettings(0.2f));

        /// <summary>Number of connected players (for UI).</summary>
        public readonly SyncVar<int> PlayerCount = new SyncVar<int>(new SyncTypeSettings(0.2f));

        private bool _hasSetFirstLeader;

        /// <summary>Cached list for GetPlayers(); built from Objects.Spawned so all clients see the same list.</summary>
        private readonly List<GamePlayer> _playersCache = new List<GamePlayer>();

        /// <summary>All currently spawned GamePlayers. Built from FishNet Objects.Spawned so every client gets the same list.</summary>
        public IReadOnlyList<GamePlayer> Players => GetPlayers();

        /// <summary>Collects all spawned GamePlayers from server/client Spawned so the player list is in sync on all clients.</summary>
        private IReadOnlyList<GamePlayer> GetPlayers()
        {
            _playersCache.Clear();
            IReadOnlyDictionary<int, NetworkObject> spawned = null;
            if (IsServerInitialized)
            {
                var sm = InstanceFinder.ServerManager;
                if (sm != null && sm.Objects != null)
                    spawned = sm.Objects.Spawned;
            }
            else
            {
                var cm = InstanceFinder.ClientManager;
                if (cm != null && cm.Objects != null)
                    spawned = cm.Objects.Spawned;
            }
            if (spawned == null)
                return _playersCache;
            foreach (var nob in spawned.Values)
            {
                if (nob != null && nob.TryGetComponent(out GamePlayer gp))
                    _playersCache.Add(gp);
            }
            return _playersCache;
        }

        public override void OnStartNetwork()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            if (Instance == null)
                Instance = this;
        }

        private void OnDisable()
        {
            if (Instance == this)
                Instance = null;
        }

        public override void OnStopNetwork()
        {
            if (Instance == this)
                Instance = null;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            Debug.Log("[LobbyManager] OnStartServer called.");

            var serverManager = InstanceFinder.ServerManager;
            if (serverManager != null)
                serverManager.OnRemoteConnectionState += OnRemoteConnectionState;
            else
                Debug.LogWarning("[LobbyManager] OnStartServer: ServerManager is null!");

            var sceneManager = InstanceFinder.SceneManager;
            if (sceneManager != null)
                sceneManager.OnClientLoadedStartScenes += OnClientLoadedStartScenes;
            else
                Debug.LogWarning("[LobbyManager] OnStartServer: SceneManager is null!");
        }

        public override void OnStopServer()
        {
            base.OnStopServer();

            var serverManager = InstanceFinder.ServerManager;
            if (serverManager != null)
                serverManager.OnRemoteConnectionState -= OnRemoteConnectionState;

            var sceneManager = InstanceFinder.SceneManager;
            if (sceneManager != null)
                sceneManager.OnClientLoadedStartScenes -= OnClientLoadedStartScenes;
        }

        private void OnRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            Debug.Log($"[LobbyManager] OnRemoteConnectionState: client={conn.ClientId} state={args.ConnectionState}");
            if (args.ConnectionState != RemoteConnectionState.Started)
            {
                if (LeaderClientId.Value == conn.ClientId)
                    TryAssignNextLeader(conn);
                PlayerCount.Value = InstanceFinder.ServerManager.Clients.Count;
                return;
            }

            PlayerCount.Value = InstanceFinder.ServerManager.Clients.Count;

            if (!_hasSetFirstLeader)
            {
                _hasSetFirstLeader = true;
                LeaderClientId.Value = conn.ClientId;
                Debug.Log($"[LobbyManager] Leader assigned: {conn.ClientId}");
            }
        }

        /// <summary>FishNet 回调：客户端加载完初始场景后，为其生成 GamePlayer 并更新大厅状态。</summary>
        private void OnClientLoadedStartScenes(NetworkConnection conn, bool asServer)
        {
            if (!asServer)
                return;

            Debug.Log($"[LobbyManager] OnClientLoadedStartScenes: client={conn.ClientId}");

            PlayerCount.Value = InstanceFinder.ServerManager.Clients.Count;

            if (!_hasSetFirstLeader)
            {
                _hasSetFirstLeader = true;
                LeaderClientId.Value = conn.ClientId;
                Debug.Log($"[LobbyManager] Leader assigned (from scene load): {conn.ClientId}");
            }

            SpawnPlayerForConnection(conn);
        }

        private void TryAssignNextLeader(NetworkConnection leavingConn)
        {
            var serverManager = InstanceFinder.ServerManager;
            if (serverManager == null)
                return;

            int nextLeader = -1;
            foreach (var c in serverManager.Clients.Values)
            {
                if (c != leavingConn && c.IsActive)
                {
                    nextLeader = c.ClientId;
                    break;
                }
            }

            LeaderClientId.Value = nextLeader;
            // 当无人剩余时重置，以便下一名加入的玩家被选为队长
            if (nextLeader < 0)
                _hasSetFirstLeader = false;
        }

        private void SpawnPlayerForConnection(NetworkConnection conn)
        {
            if (_playerPrefab == null)
                return;

            var serverManager = InstanceFinder.ServerManager;
            if (serverManager == null)
                return;

            NetworkObject nob = serverManager.NetworkManager.GetPooledInstantiated(_playerPrefab, asServer: true);
            if (nob != null)
            {
                serverManager.Spawn(nob, conn);
            }
        }

        /// <summary>True if the given ClientId is the current leader.</summary>
        public bool IsLeader(int clientId)
        {
            return LeaderClientId.Value == clientId;
        }

        /// <summary>True when all spawned players have IsReady == true (and at least one player).</summary>
        public bool AllPlayersReady()
        {
            var players = GetPlayers();
            if (players.Count == 0)
                return false;
            foreach (var p in players)
            {
                if (p == null || !p.IsReady.Value)
                    return false;
            }
            return true;
        }

        /// <summary>Server-only: load a level scene. Call from Start button (leader only). Requires all players ready.</summary>
        [ServerRpc(RequireOwnership = false)]
        public void ServerLoadScene(string sceneName, NetworkConnection conn = null)
        {
            if (conn == null || !IsServerStarted)
                return;
            if (LeaderClientId.Value != conn.ClientId)
                return;
            if (!AllPlayersReady())
                return;

            var serverManager = InstanceFinder.ServerManager;
            var sceneManager = InstanceFinder.SceneManager;
            if (sceneManager == null || string.IsNullOrEmpty(sceneName))
                return;

            // Despawn lobby GamePlayer objects before scene transition to avoid
            // NullReferenceException in FishNet's observer rebuild.
            var players = GetPlayers();
            for (int i = players.Count - 1; i >= 0; i--)
            {
                var p = players[i];
                if (p != null && p.NetworkObject != null)
                    serverManager.Despawn(p.NetworkObject);
            }

            var sld = new SceneLoadData(sceneName)
            {
                ReplaceScenes = ReplaceOption.All,
                PreferredActiveScene = new PreferredScene(new SceneLookupData(sceneName))
            };
            sceneManager.LoadGlobalScenes(sld);
        }
    }
}
