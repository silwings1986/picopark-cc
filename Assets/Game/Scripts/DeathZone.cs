using UnityEngine;

namespace Game
{
    /// <summary>
    /// Trigger zone that kills players on contact. Place at pits, hazards, etc.
    /// Server-only: only the server processes the kill.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class DeathZone : MonoBehaviour
    {
        private void OnTriggerEnter2D(Collider2D other)
        {
            var player = other.GetComponentInParent<NetworkLevelPlayer>();
            if (player == null) return;
            if (!player.IsServerInitialized) return;
            if (player.IsDead.Value) return;

            player.ServerKill();
        }
    }
}
