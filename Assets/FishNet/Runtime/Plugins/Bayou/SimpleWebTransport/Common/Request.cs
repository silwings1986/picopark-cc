using System;
using System.Collections.Generic;

namespace JamesFrowen.SimpleWeb
{
    /// <summary>
    /// Parsed HTTP request from WebSocket handshake (GET request headers).
    /// </summary>
    public class Request
    {
        public IReadOnlyDictionary<string, string> Headers { get; }

        public Request(string message)
        {
            if (string.IsNullOrEmpty(message))
                throw new ArgumentException("Message cannot be null or empty.", nameof(message));

            Headers = ParseHeaders(message);
        }

        static IReadOnlyDictionary<string, string> ParseHeaders(string message)
        {
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] lines = message.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);

            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrEmpty(line))
                    break;

                int colon = line.IndexOf(':');
                if (colon <= 0)
                    continue;

                string name = line.Substring(0, colon).Trim();
                string value = line.Substring(colon + 1).Trim();
                if (name.Length > 0)
                    headers[name] = value;
            }

            return headers;
        }
    }
}
