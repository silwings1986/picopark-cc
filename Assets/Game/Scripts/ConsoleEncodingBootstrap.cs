using System;
using System.Text;
using LiteNetLib;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 在游戏最早阶段将控制台输出编码设为 UTF-8，并接管 FishNet/LiteNetLib 的日志，
    /// 用 Console 输出，避免在 CMD 中显示异常/日志时出现乱码。
    /// 使用方式：在 CMD 中先执行 chcp 65001，再启动构建出的 exe。
    /// </summary>
    public static class ConsoleEncodingBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void SetConsoleEncodingAndNetLogger()
        {
            try
            {
                if (Console.OutputEncoding.CodePage != 65001)
                    Console.OutputEncoding = Encoding.UTF8;
                if (Console.InputEncoding.CodePage != 65001)
                    Console.InputEncoding = Encoding.UTF8;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"ConsoleEncodingBootstrap: Could not set console encoding: {e.Message}");
            }

            EnsureNetLogger();
        }

        /// <summary>
        /// 在服务器启动前再次调用，确保 LiteNetLib 使用我们的 Logger（避免 Bind 异常乱码）。
        /// DedicatedServerCommandLine 在 Awake 中会调用此方法。
        /// </summary>
        public static void EnsureNetLogger()
        {
            try
            {
                if (NetDebug.Logger == null || !(NetDebug.Logger is Utf8ConsoleNetLogger))
                    NetDebug.Logger = new Utf8ConsoleNetLogger();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"ConsoleEncodingBootstrap: Could not set NetDebug.Logger: {e.Message}");
            }
        }

        internal sealed class Utf8ConsoleNetLogger : INetLogger
        {
            private const string BindPrefix =
                "[B]Bind exception: Port is already in use or unavailable. Change port or close the program using it.";

            public void WriteNet(NetLogLevel level, string str, params object[] args)
            {
                try
                {
                    string message = args != null && args.Length > 0 ? string.Format(str, args) : str;
                    if (message.Contains("[B]Bind exception") && message.Contains("SocketException"))
                    {
                        int start = message.IndexOf("errorCode:", StringComparison.OrdinalIgnoreCase);
                        if (start >= 0)
                        {
                            start += "errorCode:".Length;
                            int end = message.IndexOf(',', start);
                            if (end < 0) end = message.Length;
                            string code = message.Substring(start, end - start).Trim();
                            if (!string.IsNullOrEmpty(code))
                                message = BindPrefix + " [SocketErrorCode: " + code + "]";
                            else
                                message = BindPrefix;
                        }
                        else
                            message = BindPrefix;
                    }
                    Console.WriteLine(message);
#if UNITY_EDITOR
                    if (level == NetLogLevel.Error)
                        Debug.LogError(message);
                    else
                        Debug.Log(message);
#endif
                }
                catch { /* ignore */ }
            }
        }
    }
}
