using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Level exit door. Key holder enters -> unlocks. All alive players inside -> level complete.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class LevelDoor : NetworkBehaviour
    {
        public readonly SyncVar<bool> IsUnlocked = new SyncVar<bool>(new SyncTypeSettings(0.1f));

        [SerializeField] private Color _lockedColor = new Color(0.5f, 0.3f, 0.1f);
        [SerializeField] private Color _unlockedColor = new Color(0.2f, 0.9f, 0.3f);

        private SpriteRenderer _sr;
        private readonly HashSet<int> _playersInside = new HashSet<int>();

        public override void OnStartNetwork()
        {
            _sr = GetComponent<SpriteRenderer>();
            IsUnlocked.OnChange += OnUnlockedChanged;
            UpdateVisual();
        }

        public override void OnStopNetwork()
        {
            IsUnlocked.OnChange -= OnUnlockedChanged;
        }

        private void OnUnlockedChanged(bool prev, bool next, bool asServer)
        {
            UpdateVisual();
        }

        private void UpdateVisual()
        {
            if (_sr != null)
                _sr.color = IsUnlocked.Value ? _unlockedColor : _lockedColor;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!IsServerInitialized) return;
            var player = other.GetComponentInParent<NetworkLevelPlayer>();
            if (player == null || player.IsDead.Value) return;

            int clientId = player.OwnerClientId;

            if (!IsUnlocked.Value)
            {
                var key = FindObjectOfType<LevelKey>();
                if (key != null && key.HolderClientId.Value == clientId)
                {
                    IsUnlocked.Value = true;
                    key.ServerReturnToSpawn();
                    Debug.Log("[LevelDoor] Unlocked!");
                }
            }

            if (IsUnlocked.Value)
            {
                _playersInside.Add(clientId);
                CheckAllPlayersInside();
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (!IsServerInitialized) return;
            var player = other.GetComponentInParent<NetworkLevelPlayer>();
            if (player == null) return;
            _playersInside.Remove(player.OwnerClientId);
        }

        [Server]
        private void CheckAllPlayersInside()
        {
            if (GameLevelManager.Instance == null) return;
            var alive = GameLevelManager.Instance.GetAlivePlayers();
            if (alive.Count == 0) return;

            foreach (var p in alive)
            {
                if (!_playersInside.Contains(p.OwnerClientId))
                    return;
            }

            GameLevelManager.Instance.OnLevelComplete();
        }
    }
}
