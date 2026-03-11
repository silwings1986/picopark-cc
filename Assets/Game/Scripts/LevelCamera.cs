using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Shared camera that follows the center of all alive players.
    /// Fixed orthographic size (Pico Park style); screen edges act as invisible walls.
    /// Attach to the Main Camera in level scenes.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class LevelCamera : MonoBehaviour
    {
        public static LevelCamera Instance { get; private set; }

        [Header("Follow")]
        [SerializeField] private Vector2 _offset = new Vector2(0f, 1f);
        [SerializeField] private float _minOrthographicSize = 5f;
        [SerializeField] private float _maxOrthographicSize = 8f;
        [SerializeField] private Vector2 _multiPlayerPadding = new Vector2(2f, 1.5f);

        [Header("Level Bounds")]
        [SerializeField] private float _levelMinX = -10f;
        [SerializeField] private float _levelMaxX = 25f;
        [SerializeField] private float _levelMinY = -5f;
        [SerializeField] private float _levelMaxY = 5f;

        private Camera _cam;
        private readonly List<NetworkLevelPlayer> _fallbackPlayers = new List<NetworkLevelPlayer>();

        private void Awake()
        {
            Instance = this;
            _cam = GetComponent<Camera>();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void LateUpdate()
        {
            if (_cam == null) return;

            IReadOnlyList<NetworkLevelPlayer> alive = GetAlivePlayers();
            if (alive == null || alive.Count == 0) return;

            _cam.orthographicSize = ComputeTargetOrthographicSize(alive);

            Vector3 center = ComputeCenter(alive);
            Vector3 target = new Vector3(
                center.x + _offset.x,
                center.y + _offset.y,
                transform.position.z);

            float halfH = _cam.orthographicSize;
            float halfW = halfH * _cam.aspect;

            target.x = Mathf.Clamp(target.x, _levelMinX + halfW, _levelMaxX - halfW);
            target.y = Mathf.Clamp(target.y, _levelMinY + halfH, _levelMaxY - halfH);

            transform.position = target;
        }

        private IReadOnlyList<NetworkLevelPlayer> GetAlivePlayers()
        {
            if (GameLevelManager.Instance != null)
                return GameLevelManager.Instance.GetAlivePlayers();

            _fallbackPlayers.Clear();
            var all = FindObjectsOfType<NetworkLevelPlayer>();
            foreach (var p in all)
            {
                if (p != null && !p.IsDead.Value)
                    _fallbackPlayers.Add(p);
            }
            return _fallbackPlayers;
        }

        /// <summary>
        /// Returns the current camera viewport as a world-space Rect.
        /// Used by players to clamp their position within the visible area.
        /// </summary>
        public Rect GetWorldViewportRect()
        {
            if (_cam == null) return new Rect(-100, -100, 200, 200);

            float halfH = _cam.orthographicSize;
            float halfW = halfH * _cam.aspect;
            return new Rect(
                transform.position.x - halfW,
                transform.position.y - halfH,
                halfW * 2f,
                halfH * 2f);
        }

        private static Vector3 ComputeCenter(IReadOnlyList<NetworkLevelPlayer> players)
        {
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < players.Count; i++)
                sum += players[i].transform.position;
            return sum / players.Count;
        }

        private float ComputeTargetOrthographicSize(IReadOnlyList<NetworkLevelPlayer> players)
        {
            if (players == null || players.Count <= 1 || _cam == null)
                return _minOrthographicSize;

            float minX = float.MaxValue;
            float maxX = float.MinValue;
            float minY = float.MaxValue;
            float maxY = float.MinValue;

            for (int i = 0; i < players.Count; i++)
            {
                Vector3 pos = players[i].transform.position;
                minX = Mathf.Min(minX, pos.x);
                maxX = Mathf.Max(maxX, pos.x);
                minY = Mathf.Min(minY, pos.y);
                maxY = Mathf.Max(maxY, pos.y);
            }

            float requiredHalfHeight = (maxY - minY) * 0.5f + _multiPlayerPadding.y;
            float requiredHalfWidth = (maxX - minX) * 0.5f + _multiPlayerPadding.x;
            float requiredFromWidth = requiredHalfWidth / Mathf.Max(0.01f, _cam.aspect);
            float targetSize = Mathf.Max(_minOrthographicSize, requiredHalfHeight, requiredFromWidth);
            return Mathf.Clamp(targetSize, _minOrthographicSize, _maxOrthographicSize);
        }
    }
}
