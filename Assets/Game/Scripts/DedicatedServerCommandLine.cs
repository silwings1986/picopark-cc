using System;
using System.Reflection;
using System.Text;
using FishNet.Managing;
using FishNet.Transporting;
using FishNet.Transporting.Tugboat;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Optional: parse -port &lt;port&gt; from command line and start server when running as Dedicated Server build.
    /// Attach to the same GameObject as NetworkManager (e.g. in Lobby or bootstrap scene).
    /// If "Start on Headless" is enabled on ServerManager, server may already start; this script overrides port before that.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    [RequireComponent(typeof(NetworkManager))]
    public class DedicatedServerCommandLine : MonoBehaviour
    {
#pragma warning disable 0414 // Field only read inside #if UNITY_SERVER
        [Tooltip("If true and -port is provided, set transport port before server starts.")]
        [SerializeField] private bool _parsePortFromCommandLine = true;
        [Tooltip("Force disable IPv6 on Tugboat before start. Fixes 'port in use' on Windows when both IPv4 and IPv6 bind the same port.")]
        [SerializeField] private bool _forceDisableIPv6 = true;
#pragma warning restore 0414

        private bool _serverStartedLogged;

        private void Awake()
        {
            try
            {
                if (Console.OutputEncoding.CodePage != 65001)
                    Console.OutputEncoding = Encoding.UTF8;
            }
            catch { /* ignore */ }
            ConsoleEncodingBootstrap.EnsureNetLogger();

#if UNITY_SERVER
            var nm = GetComponent<NetworkManager>();
            if (nm != null && nm.TransportManager.Transport is Tugboat tugboat)
            {
                if (_forceDisableIPv6)
                    SetTugboatEnableIpv6(tugboat, false);
                SetTugboatReuseAddress(tugboat, true);
            }
#endif
        }

        private void Start()
        {
#if UNITY_SERVER
            var nm = GetComponent<NetworkManager>();
            if (nm == null) return;

            nm.ServerManager.OnServerConnectionState += OnServerConnectionState;

            if (_parsePortFromCommandLine)
            {
                ushort? port = GetPortFromCommandLine();
                if (port.HasValue)
                {
                    nm.TransportManager.Transport.SetPort(port.Value);
                    nm.Log($"Dedicated server port set to {port} via command line.");
                }
            }

            if (!nm.ServerManager.Started)
                nm.ServerManager.StartConnection();
#endif
        }

        private void OnDestroy()
        {
#if UNITY_SERVER
            var nm = GetComponent<NetworkManager>();
            if (nm != null)
                nm.ServerManager.OnServerConnectionState -= OnServerConnectionState;
#endif
        }

        private void OnServerConnectionState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState != LocalConnectionState.Started || _serverStartedLogged) return;
            _serverStartedLogged = true;
            var nm = GetComponent<NetworkManager>();
            if (nm == null) return;
            var t = nm.TransportManager.GetTransport(args.TransportIndex);
            ushort port = t?.GetPort() ?? 0;
            string msg = $"Server started. Listening on port {port}.";
            Console.WriteLine(msg);
            Debug.Log(msg);
        }

        private static void SetTugboatEnableIpv6(Tugboat tugboat, bool enable)
        {
            try
            {
                Type t = typeof(Tugboat);
                FieldInfo field = t.GetField("_enableIpv6", BindingFlags.Instance | BindingFlags.NonPublic);
                if (field == null)
                {
                    foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                    {
                        if (f.FieldType == typeof(bool) && f.Name.IndexOf("Ipv6", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            field = f;
                            break;
                        }
                    }
                }
                if (field != null)
                {
                    field.SetValue(tugboat, enable);
                    Debug.Log("DedicatedServerCommandLine: Tugboat IPv6 disabled for bind.");
                }
                else
                    Debug.LogWarning("DedicatedServerCommandLine: Tugboat _enableIpv6 field not found (IL2CPP?). Disable IPv6 in Inspector on Tugboat.");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"DedicatedServerCommandLine: Could not set Tugboat IPv6: {e.Message}");
            }
        }

        private static void SetTugboatReuseAddress(Tugboat tugboat, bool reuse)
        {
            try
            {
                FieldInfo field = typeof(Tugboat).GetField("_reuseAddress", BindingFlags.Instance | BindingFlags.NonPublic);
                if (field != null)
                {
                    field.SetValue(tugboat, reuse);
                    Debug.Log("DedicatedServerCommandLine: Tugboat ReuseAddress set to true for bind.");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"DedicatedServerCommandLine: Could not set Tugboat ReuseAddress: {e.Message}");
            }
        }

        private static ushort? GetPortFromCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i].Equals("-port", StringComparison.OrdinalIgnoreCase) && ushort.TryParse(args[i + 1], out ushort port))
                    return port;
            }
            return null;
        }
    }
}
