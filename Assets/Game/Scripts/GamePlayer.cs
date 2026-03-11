using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// NetworkBehaviour for the lobby player. LobbyManager builds the player list from FishNet Objects.Spawned
    /// so the lobby UI can show player list, leader, and ready state on all clients.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class GamePlayer : NetworkBehaviour
    {
        /// <summary>Ready state for lobby: only when all are ready can the leader start the game.</summary>
        public readonly SyncVar<bool> IsReady = new SyncVar<bool>(new SyncTypeSettings(0.2f));

        // Player list is built by LobbyManager from FishNet Objects.Spawned; no need to register here.

        /// <summary>Owner's ClientId. -1 if no owner.</summary>
        public int OwnerClientId => OwnerId;

        /// <summary>True if this client owns this player.</summary>
        public bool IsLocalPlayer => IsOwner;

        /// <summary>Client requests to toggle ready state. Server only allows owner to change.</summary>
        [ServerRpc(RequireOwnership = true)]
        public void ServerSetReady(bool ready)
        {
            IsReady.Value = ready;
        }
    }
}
