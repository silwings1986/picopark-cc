using FishNet.Managing;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// When running as a Dedicated Server (UNITY_SERVER), disables all Canvas and Renderer components
    /// in the scene at startup so Unity does not load or use GPU shaders (e.g. GUI/Text Shader).
    /// When not UNITY_SERVER, connection is started by LobbyEntryUI (Host or Client choice); no auto-connect here.
    /// Add this to the same GameObject as NetworkManager in the client entry scene (e.g. Lobby).
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    public class DisableGraphicsOnServer : MonoBehaviour
    {
        // 非专用服务器时由 LobbyEntryUI 的「作为 Host 启动」/「作为客户端连接」发起连接，此处不再自动连接

#if UNITY_SERVER
        private void Awake()
        {
            // Order matters: disable Canvas first so GUI/Text Shader is never used on headless
            DisableAllCanvas();
            DisableAllCameras();
            DisableAllRenderers();
        }

        private static void DisableAllCameras()
        {
            Camera[] cameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
            foreach (Camera cam in cameras)
            {
                if (cam != null) cam.enabled = false;
            }
        }

        private static void DisableAllCanvas()
        {
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            foreach (Canvas c in canvases)
            {
                if (c == null) continue;
                c.enabled = false;
                if (c.gameObject.activeSelf)
                    c.gameObject.SetActive(false);
            }
        }

        private static void DisableAllRenderers()
        {
            Renderer[] renderers = FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            foreach (Renderer r in renderers)
            {
                if (r != null) r.enabled = false;
            }
        }
#endif
    }
}
