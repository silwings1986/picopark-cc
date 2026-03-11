using System.Collections;
using System.Collections.Generic;
using FishNet;
using FishNet.Managing.Scened;
using FishNet.Object;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Level singleton managing alive players, death/respawn, and level completion.
    /// Plain MonoBehaviour (not NetworkBehaviour) so FishNet scene management won't destroy it.
    /// Server checks use InstanceFinder instead of IsServerInitialized.
    /// Runs before CorgiController (-100) so Physics2D transforms are synced before raycasts.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameLevelManager : MonoBehaviour
    {
        public static GameLevelManager Instance { get; private set; }
        public bool IsLevelCompleted => _levelCompleted;
        public bool IsRestarting => _restarting;

        [SerializeField] private float _respawnDelay = 2f;
        [SerializeField] private float _respawnHeightAbove = 5f;
        [SerializeField] private float _levelCompleteDelay = 2f;

        [Header("Acceptance Debug")]
        [SerializeField] private bool _debugApplyPlayerSetup;
        [SerializeField] private Vector3 _debugPlayer1Position = new Vector3(-6f, -3f, 0f);
        [SerializeField] private Vector3 _debugPlayer2Position = new Vector3(-2f, -3f, 0f);
        [SerializeField] private bool _debugForceStack;
        [SerializeField] private int _debugCarrierOwnerId = 1;
        [SerializeField] private int _debugRiderOwnerId = 2;
        [SerializeField] private float _debugRiderYOffset = 1f;

        private bool _levelCompleted;
        private readonly List<NetworkLevelPlayer> _allPlayersCache = new List<NetworkLevelPlayer>();
        private readonly List<NetworkLevelPlayer> _alivePlayersCache = new List<NetworkLevelPlayer>();
        private string _currentSceneName;
        private bool _restarting;

        private bool IsServer => InstanceFinder.IsServerStarted;

        private void Awake()
        {
            Instance = this;
            _currentSceneName = gameObject.scene.name;
            EnsureLevelHud();
            Debug.Log($"[GameLevelManager] Awake: Instance set. scene={_currentSceneName}, go={gameObject.name}, id={GetInstanceID()}");
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>
        /// CorgiController sets queriesStartInColliders = false only when the player's
        /// layer is in PlatformMask. Our player is on layer 9 (Player) which is NOT in
        /// PlatformMask, so the setting stays true, causing bottom horizontal rays to
        /// detect the ground platform from inside at dist=0, blocking movement.
        /// We force it to false here every FixedUpdate (before CorgiController runs).
        /// </summary>
        private void FixedUpdate()
        {
            Physics2D.queriesStartInColliders = false;
        }

        private void Update()
        {
            if (!IsServer || !_debugApplyPlayerSetup)
                return;

            _debugApplyPlayerSetup = false;
            ApplyDebugPlayerSetup();
        }

        public IReadOnlyList<NetworkLevelPlayer> GetAlivePlayers()
        {
            _alivePlayersCache.Clear();
            var spawned = GetSpawnedObjects();
            if (spawned == null) return _alivePlayersCache;

            foreach (var nob in spawned.Values)
            {
                if (nob != null && nob.TryGetComponent(out NetworkLevelPlayer lp) && !lp.IsDead.Value)
                    _alivePlayersCache.Add(lp);
            }
            return _alivePlayersCache;
        }

        public IReadOnlyList<NetworkLevelPlayer> GetAllPlayers()
        {
            _allPlayersCache.Clear();
            var spawned = GetSpawnedObjects();
            if (spawned == null) return _allPlayersCache;

            foreach (var nob in spawned.Values)
            {
                if (nob != null && nob.TryGetComponent(out NetworkLevelPlayer lp))
                    _allPlayersCache.Add(lp);
            }
            return _allPlayersCache;
        }

        private IReadOnlyDictionary<int, NetworkObject> GetSpawnedObjects()
        {
            if (IsServer)
            {
                var sm = InstanceFinder.ServerManager;
                if (sm != null && sm.Objects != null)
                    return sm.Objects.Spawned;
            }
            else
            {
                var cm = InstanceFinder.ClientManager;
                if (cm != null && cm.Objects != null)
                    return cm.Objects.Spawned;
            }
            return null;
        }

        public void OnLevelComplete()
        {
            if (!IsServer) return;
            if (_levelCompleted || _restarting) return;
            _levelCompleted = true;
            Debug.Log("[GameLevelManager] Level complete!");
            StartCoroutine(ReturnToLobbyCoroutine());
        }

        public void OnPlayerDied(NetworkLevelPlayer deadPlayer)
        {
            if (!IsServer) return;

            Debug.Log($"[GameLevelManager] OnPlayerDied: client={deadPlayer.OwnerClientId}");

            if (_levelCompleted || _restarting) return;

            if (deadPlayer.HasKey)
            {
                var key = FindObjectOfType<LevelKey>();
                if (key != null)
                    key.ServerReturnToSpawn();
            }

            var alive = GetAlivePlayers();
            Debug.Log($"[GameLevelManager] Alive players count: {alive.Count}");

            if (alive.Count == 0)
            {
                Debug.Log("[GameLevelManager] All players dead - restarting level.");
                _restarting = true;
                StartCoroutine(RestartLevelCoroutine());
            }
            else
            {
                Debug.Log($"[GameLevelManager] Starting respawn coroutine for client {deadPlayer.OwnerClientId}");
                StartCoroutine(RespawnPlayerCoroutine(deadPlayer));
            }
        }

        private void ApplyDebugPlayerSetup()
        {
            var player1 = FindPlayerByClientId(1);
            var player2 = FindPlayerByClientId(2);

            ClearAllCarryState();

            if (player1 != null)
                player1.ServerDebugSetPose(_debugPlayer1Position);
            if (player2 != null)
                player2.ServerDebugSetPose(_debugPlayer2Position);

            if (!_debugForceStack)
                return;

            var carrier = FindPlayerByClientId(_debugCarrierOwnerId);
            var rider = FindPlayerByClientId(_debugRiderOwnerId);
            if (carrier == null || rider == null || carrier == rider)
                return;

            carrier.Carrying.Value = rider.OwnerClientId;
            rider.CarriedBy.Value = carrier.OwnerClientId;
            rider.ServerDebugSetPose(carrier.transform.position + Vector3.up * _debugRiderYOffset);
        }

        private void ClearAllCarryState()
        {
            var players = GetAllPlayers();
            for (int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (player == null)
                    continue;

                player.Carrying.Value = -1;
                player.CarriedBy.Value = -1;
            }
        }

        private void EnsureLevelHud()
        {
            if (FindObjectOfType<LevelHUD>() != null)
                return;

            var hud = new GameObject("LevelHUD");
            hud.AddComponent<LevelHUD>();
        }

        private NetworkLevelPlayer FindPlayerByClientId(int ownerClientId)
        {
            var players = GetAllPlayers();
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i] != null && players[i].OwnerClientId == ownerClientId)
                    return players[i];
            }
            return null;
        }

        private IEnumerator RespawnPlayerCoroutine(NetworkLevelPlayer player)
        {
            yield return new WaitForSeconds(_respawnDelay);
            if (player == null) yield break;

            var alive = GetAlivePlayers();
            Vector3 respawnPos;
            if (alive.Count > 0)
            {
                var target = alive[Random.Range(0, alive.Count)];
                respawnPos = target.transform.position + Vector3.up * _respawnHeightAbove;
            }
            else
            {
                respawnPos = Vector3.up * _respawnHeightAbove;
            }

            player.ServerRespawn(respawnPos);
        }

        private IEnumerator RestartLevelCoroutine()
        {
            yield return new WaitForSeconds(_respawnDelay);

            var serverManager = InstanceFinder.ServerManager;
            if (serverManager == null) yield break;

            var all = GetAllPlayers();
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var p = all[i];
                if (p != null && p.NetworkObject != null)
                    serverManager.Despawn(p.NetworkObject);
            }

            var sceneManager = InstanceFinder.SceneManager;
            if (sceneManager == null) yield break;

            var sld = new SceneLoadData(_currentSceneName)
            {
                ReplaceScenes = ReplaceOption.All,
                PreferredActiveScene = new PreferredScene(new SceneLookupData(_currentSceneName))
            };
            sceneManager.LoadGlobalScenes(sld);
        }

        private IEnumerator ReturnToLobbyCoroutine()
        {
            yield return new WaitForSeconds(_levelCompleteDelay);

            var serverManager = InstanceFinder.ServerManager;
            if (serverManager == null) yield break;

            var all = GetAllPlayers();
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var p = all[i];
                if (p != null && p.NetworkObject != null)
                    serverManager.Despawn(p.NetworkObject);
            }

            var sceneManager = InstanceFinder.SceneManager;
            if (sceneManager == null) yield break;

            var sld = new SceneLoadData("Lobby")
            {
                ReplaceScenes = ReplaceOption.All,
                PreferredActiveScene = new PreferredScene(new SceneLookupData("Lobby"))
            };
            sceneManager.LoadGlobalScenes(sld);
        }
    }
}
