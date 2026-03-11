using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game
{
    /// <summary>
    /// On client only: additively loads the lobby UI scene so the client sees the lobby.
    /// The dedicated server never loads this scene, so it never loads any UI shaders.
    /// Place this in the ServerBootstrap scene; set the lobby UI scene name (e.g. "LobbyUI").
    /// </summary>
    public class LoadLobbyUIOnClient : MonoBehaviour
    {
        [Tooltip("Scene to load additively on client for lobby UI (e.g. LobbyUI). Server never loads this.")]
        [SerializeField] private string _lobbyUISceneName = "LobbyUI";

#if !UNITY_SERVER
        private void Start()
        {
            if (string.IsNullOrEmpty(_lobbyUISceneName)) return;
            SceneManager.LoadScene(_lobbyUISceneName, LoadSceneMode.Additive);
        }
#endif
    }
}
