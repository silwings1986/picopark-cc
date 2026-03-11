using FishNet.Managing;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Attach to the same GameObject as FishNet NetworkManager (e.g. in Lobby / Lobby_Server).
    /// Keeps the NetworkManager from being destroyed when the lobby scene is replaced by a level scene (ReplaceOption.All).
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public class PersistNetworkManager : MonoBehaviour
    {
        private void Awake()
        {
            if (GetComponent<NetworkManager>() != null)
                DontDestroyOnLoad(gameObject);
        }
    }
}
