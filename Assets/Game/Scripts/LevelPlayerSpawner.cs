using System.Collections.Generic;
using FishNet;
using FishNet.Managing.Scened;
using FishNet.Object;
using MoreMountains.CorgiEngine;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Place in Level01 (or any level scene). When the level scene finishes loading globally,
    /// spawns one LevelPlayer per connection at spawn points. Assign LevelPlayer prefab in inspector.
    /// </summary>
    public class LevelPlayerSpawner : MonoBehaviour
    {
        [Tooltip("Level player prefab (with NetworkObject). Must be in Spawnable Prefabs.")]
        [SerializeField] private NetworkObject _levelPlayerPrefab;
        [Tooltip("Spawn point transforms. If empty, uses SpawnPoints/* children or origin.")]
        [SerializeField] private Transform[] _spawnPoints = new Transform[0];

        private bool _subscribed;
        private bool _hasSpawned;

        private void OnEnable()
        {
            _hasSpawned = false;

            if (!_subscribed)
            {
                var sm = InstanceFinder.SceneManager;
                if (sm != null)
                {
                    sm.OnLoadEnd += OnSceneLoadEnd;
                    _subscribed = true;
                }
            }

            if (InstanceFinder.ServerManager != null && InstanceFinder.ServerManager.Started)
                SpawnLevelPlayers();
        }

        private void OnDisable()
        {
            if (!_subscribed) return;
            var sm = InstanceFinder.SceneManager;
            if (sm != null)
            {
                sm.OnLoadEnd -= OnSceneLoadEnd;
                _subscribed = false;
            }
        }

        private void OnSceneLoadEnd(SceneLoadEndEventArgs args)
        {
            if (InstanceFinder.ServerManager == null || !InstanceFinder.ServerManager.Started)
                return;
            if (args.LoadedScenes == null || args.LoadedScenes.Length == 0)
                return;

            bool isLevelScene = false;
            foreach (var scene in args.LoadedScenes)
            {
                if (scene.name == gameObject.scene.name)
                {
                    isLevelScene = true;
                    break;
                }
            }
            if (!isLevelScene) return;

            SpawnLevelPlayers();
        }

        private void SpawnLevelPlayers()
        {
            if (_hasSpawned) return;

            if (_levelPlayerPrefab == null)
            {
                Debug.LogError("[LevelPlayerSpawner] _levelPlayerPrefab is null!");
                return;
            }
            var serverManager = InstanceFinder.ServerManager;
            if (serverManager == null || !serverManager.Started)
                return;

            _hasSpawned = true;

            var spawnTransforms = GetSpawnTransforms();
            Debug.Log($"[LevelPlayerSpawner] Spawning. Clients={serverManager.Clients.Count}, SpawnPoints={spawnTransforms.Count}");

            int index = 0;
            foreach (var kv in serverManager.Clients)
            {
                var conn = kv.Value;
                if (conn == null || !conn.IsActive) continue;

                var nob = serverManager.NetworkManager.GetPooledInstantiated(_levelPlayerPrefab, asServer: true);
                if (nob == null)
                {
                    Debug.LogError("[LevelPlayerSpawner] GetPooledInstantiated returned null!");
                    continue;
                }

                Vector3 spawnPos = Vector3.zero;
                if (spawnTransforms.Count > 0)
                {
                    var t = spawnTransforms[index % spawnTransforms.Count];
                    spawnPos = t.position;
                    nob.transform.SetPositionAndRotation(spawnPos, t.rotation);
                    index++;
                }

                // Reset CorgiController velocity before spawn to prevent launch
                var controller = nob.GetComponent<CorgiController>();
                if (controller != null)
                {
                    controller.SetForce(Vector2.zero);
                    controller.SetHorizontalForce(0f);
                    controller.SetVerticalForce(0f);
                }

                serverManager.Spawn(nob, conn);
                Debug.Log($"[LevelPlayerSpawner] Spawned client {conn.ClientId} at {spawnPos}");
            }
        }

        private List<Transform> GetSpawnTransforms()
        {
            var list = new List<Transform>();
            if (_spawnPoints != null && _spawnPoints.Length > 0)
            {
                foreach (var t in _spawnPoints)
                    if (t != null) list.Add(t);
            }
            if (list.Count > 0) return list;

            var root = GameObject.Find("SpawnPoints");
            if (root != null)
            {
                for (int i = 0; i < root.transform.childCount; i++)
                    list.Add(root.transform.GetChild(i));
            }
            return list;
        }
    }
}
