using System.Collections.Generic;
using FishNet;
using FishNet.Component.Transforming;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// A lift platform that rises only when enough players are standing on it.
    /// Required player count is frozen from the level's starting player count.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(NetworkTransform))]
    [RequireComponent(typeof(BoxCollider2D))]
    public class PressureLiftPlatform : NetworkBehaviour
    {
        public readonly SyncVar<int> RequiredPlayers = new SyncVar<int>(new SyncTypeSettings(0.1f));
        public readonly SyncVar<int> OccupantCount = new SyncVar<int>(new SyncTypeSettings(0.1f));

        [Header("Movement")]
        [SerializeField] private float _liftHeight = 4f;
        [SerializeField] private float _moveSpeed = 2f;
        [SerializeField] private float _occupantDetectionHeight = 2.2f;
        [SerializeField] private float _occupantDetectionInset = 0f;
        [SerializeField] private float _occupantFootTolerance = 0.24f;

        [Header("Display")]
        [SerializeField] private Vector3 _signLocalPosition = new Vector3(0f, 1.78f, 0f);
        [SerializeField] private Vector3 _signLocalScale = new Vector3(1.05f, 1.0f, 1f);
        [SerializeField] private Color _signColor = new Color32(255, 150, 90, 255);
        [SerializeField] private Color _signBorderColor = new Color32(244, 134, 70, 255);
        [SerializeField] private Color _signPanelColor = new Color32(255, 248, 238, 255);
        [SerializeField] private Color _textColor = new Color32(196, 92, 36, 255);
        [SerializeField] private int _signSortingOrder = 20;
        [SerializeField] private Vector3 _signWorldScale = new Vector3(0.82f, 0.82f, 1f);
        [SerializeField] private SpriteRenderer _signRenderer;
        [SerializeField] private TextMesh _countText;
        [SerializeField] private TextMesh _countShadowText;

        private readonly Collider2D[] _overlapResults = new Collider2D[32];
        private readonly HashSet<int> _occupants = new HashSet<int>();

        private BoxCollider2D _platformCollider;
        private Vector3 _basePosition;
        private Vector3 _topPosition;
        private bool _requiredPlayersLocked;

        private static Sprite s_SignSprite;

        private void Awake()
        {
            CachePlatformGeometry();
            EnsureDisplay();
            UpdateDisplay();
        }

        public override void OnStartNetwork()
        {
            CachePlatformGeometry();
            EnsureDisplay();

            RequiredPlayers.OnChange += OnCountChanged;
            OccupantCount.OnChange += OnCountChanged;

            if (IsServerInitialized)
            {
                OccupantCount.Value = 0;
                _requiredPlayersLocked = false;
            }

            UpdateDisplay();
        }

        public override void OnStopNetwork()
        {
            RequiredPlayers.OnChange -= OnCountChanged;
            OccupantCount.OnChange -= OnCountChanged;
        }

        private void Update()
        {
            if (!IsServerInitialized)
                return;

            TryLockRequiredPlayers();
            RefreshOccupants();
            UpdateLiftMovement();
        }

        private void LateUpdate()
        {
            if (_countText == null || _countShadowText == null || _signRenderer == null)
                EnsureDisplay();

            UpdateDisplay();
        }

        private void OnCountChanged(int prev, int next, bool asServer)
        {
            UpdateDisplay();
        }

        private void CachePlatformGeometry()
        {
            _platformCollider = GetComponent<BoxCollider2D>();
            _basePosition = transform.position;
            _topPosition = _basePosition + Vector3.up * _liftHeight;
        }

        private void TryLockRequiredPlayers()
        {
            if (_requiredPlayersLocked)
                return;

            int activeClients = 0;
            var serverManager = InstanceFinder.ServerManager;
            if (serverManager != null)
            {
                foreach (var kv in serverManager.Clients)
                {
                    if (kv.Value != null && kv.Value.IsActive)
                        activeClients++;
                }
            }

            if (activeClients <= 0 || GameLevelManager.Instance == null)
                return;

            int scenePlayers = GameLevelManager.Instance.GetAllPlayers().Count;
            if (scenePlayers < activeClients)
                return;

            RequiredPlayers.Value = Mathf.Max(1, activeClients);
            _requiredPlayersLocked = true;
        }

        private void RefreshOccupants()
        {
            if (_platformCollider == null)
                return;

            _occupants.Clear();
            Bounds bounds = _platformCollider.bounds;
            if (GameLevelManager.Instance == null)
                return;

            var players = GameLevelManager.Instance.GetAllPlayers();
            for (int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (player == null || player.IsDead.Value)
                    continue;

                Collider2D playerCollider = player.GetComponent<BoxCollider2D>();
                if (playerCollider == null)
                    playerCollider = player.GetComponent<Collider2D>();
                if (playerCollider == null)
                    continue;

                Bounds playerBounds = playerCollider.bounds;
                float footHeight = playerBounds.min.y - bounds.max.y;
                bool horizontallyOverPlatform =
                    playerBounds.max.x >= bounds.min.x + _occupantDetectionInset &&
                    playerBounds.min.x <= bounds.max.x - _occupantDetectionInset;
                bool verticallySupported =
                    footHeight >= -_occupantFootTolerance &&
                    footHeight <= _occupantDetectionHeight;
                if (!horizontallyOverPlatform || !verticallySupported)
                    continue;

                _occupants.Add(player.OwnerClientId);
            }

            if (OccupantCount.Value != _occupants.Count)
                OccupantCount.Value = _occupants.Count;
        }

        private void UpdateLiftMovement()
        {
            bool enoughPlayers = RequiredPlayers.Value > 0 && OccupantCount.Value >= RequiredPlayers.Value;
            Vector3 current = transform.position;
            Vector3 target = enoughPlayers ? _topPosition : _basePosition;
            Vector3 next = Vector3.MoveTowards(current, target, _moveSpeed * Time.deltaTime);

            if (next == current)
                return;

            Vector3 delta = next - current;
            transform.position = next;
            CarryOccupants(delta);
        }

        private void CarryOccupants(Vector3 delta)
        {
            if (delta == Vector3.zero || GameLevelManager.Instance == null)
                return;

            var players = GameLevelManager.Instance.GetAllPlayers();
            for (int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (player == null || player.IsDead.Value)
                    continue;

                if (!_occupants.Contains(player.OwnerClientId))
                    continue;

                player.ApplyExternalTransport(delta);
            }
        }

        private void EnsureDisplay()
        {
            Transform signRoot = transform.Find("LiftRequirementSignRoot");
            if (signRoot == null)
            {
                var rootGo = new GameObject("LiftRequirementSignRoot");
                rootGo.transform.SetParent(transform, false);
                signRoot = rootGo.transform;
            }

            if (_signRenderer == null)
            {
                Transform sign = signRoot.Find("LiftRequirementSign");
                if (sign == null)
                {
                    var signGo = new GameObject("LiftRequirementSign");
                    signGo.transform.SetParent(signRoot, false);
                    sign = signGo.transform;
                }

                _signRenderer = sign.GetComponent<SpriteRenderer>();
                if (_signRenderer == null)
                    _signRenderer = sign.gameObject.AddComponent<SpriteRenderer>();
            }

            if (_countText == null)
            {
                Transform text = _signRenderer.transform.Find("CountText");
                if (text == null)
                {
                    var textGo = new GameObject("CountText");
                    textGo.transform.SetParent(_signRenderer.transform, false);
                    text = textGo.transform;
                }

                _countText = text.GetComponent<TextMesh>();
                if (_countText == null)
                    _countText = text.gameObject.AddComponent<TextMesh>();
            }

            if (_countShadowText == null)
            {
                Transform shadow = _signRenderer.transform.Find("CountShadowText");
                if (shadow == null)
                {
                    var shadowGo = new GameObject("CountShadowText");
                    shadowGo.transform.SetParent(_signRenderer.transform, false);
                    shadow = shadowGo.transform;
                }

                _countShadowText = shadow.GetComponent<TextMesh>();
                if (_countShadowText == null)
                    _countShadowText = shadow.gameObject.AddComponent<TextMesh>();
            }

            _signRenderer.sprite = GetOrCreateSignSprite();
            _signRenderer.color = _signColor;
            _signRenderer.sortingOrder = _signSortingOrder;
            signRoot.localPosition = _signLocalPosition;
            signRoot.localRotation = Quaternion.identity;
            signRoot.localScale = GetInverseParentScale();
            _signRenderer.transform.localPosition = Vector3.zero;
            _signRenderer.transform.localRotation = Quaternion.identity;
            _signRenderer.transform.localScale = Vector3.Scale(_signLocalScale, _signWorldScale);

            _countShadowText.transform.localPosition = new Vector3(0.035f, 0.88f, -0.11f);
            _countShadowText.transform.localRotation = Quaternion.identity;
            _countShadowText.transform.localScale = Vector3.one * 0.4f;
            _countShadowText.alignment = TextAlignment.Center;
            _countShadowText.anchor = TextAnchor.MiddleCenter;
            _countShadowText.color = new Color32(108, 57, 22, 255);
            _countShadowText.fontSize = 128;
            _countShadowText.characterSize = 0.2f;
            _countShadowText.text = "?";

            _countText.transform.localPosition = new Vector3(0f, 0.92f, -0.1f);
            _countText.transform.localRotation = Quaternion.identity;
            _countText.transform.localScale = Vector3.one * 0.4f;
            _countText.alignment = TextAlignment.Center;
            _countText.anchor = TextAnchor.MiddleCenter;
            _countText.color = _textColor;
            _countText.fontSize = 128;
            _countText.characterSize = 0.2f;
            _countText.text = "?";
            var shadowRenderer = _countShadowText.GetComponent<MeshRenderer>();
            if (shadowRenderer != null)
                shadowRenderer.sortingOrder = _signSortingOrder + 1;
            var meshRenderer = _countText.GetComponent<MeshRenderer>();
            if (meshRenderer != null)
                meshRenderer.sortingOrder = _signSortingOrder + 2;
        }

        private Vector3 GetInverseParentScale()
        {
            Vector3 local = transform.localScale;
            float x = Mathf.Approximately(local.x, 0f) ? 1f : 1f / local.x;
            float y = Mathf.Approximately(local.y, 0f) ? 1f : 1f / local.y;
            float z = Mathf.Approximately(local.z, 0f) ? 1f : 1f / local.z;
            return new Vector3(x, y, z);
        }

        private void UpdateDisplay()
        {
            if (_countText == null || _countShadowText == null)
                return;

            if (RequiredPlayers.Value <= 0)
            {
                _countText.text = "?";
                _countShadowText.text = "?";
                return;
            }

            int remaining = Mathf.Max(0, RequiredPlayers.Value - OccupantCount.Value);
            string text = remaining.ToString();
            _countText.text = text;
            _countShadowText.text = text;
        }

        private Sprite GetOrCreateSignSprite()
        {
            if (s_SignSprite != null)
                return s_SignSprite;

            const int width = 48;
            const int height = 44;
            var pixels = new Color[width * height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = Color.clear;

            // Single centered post, intentionally tall enough to read as a real sign support.
            FillRect(pixels, width, 21, 0, 6, 16, _signColor);
            DrawRectOutline(pixels, width, height, 21, 0, 6, 16, _signBorderColor, 1);

            // Outer rectangular sign frame.
            FillRect(pixels, width, 7, 14, width - 14, 22, _signColor);
            DrawRectOutline(pixels, width, height, 7, 14, width - 14, 22, _signBorderColor, 2);

            // Inner light panel.
            FillRect(pixels, width, 11, 18, width - 22, 14, _signPanelColor);
            DrawRectOutline(pixels, width, height, 11, 18, width - 22, 14, _signBorderColor, 1);

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels(pixels);
            texture.Apply();

            s_SignSprite = Sprite.Create(
                texture,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0f),
                16f);
            s_SignSprite.name = "RuntimeLiftRequirementSign";
            return s_SignSprite;
        }

        private static void FillRect(Color[] pixels, int width, int x, int y, int rectWidth, int rectHeight, Color color)
        {
            for (int iy = y; iy < y + rectHeight; iy++)
            {
                for (int ix = x; ix < x + rectWidth; ix++)
                    pixels[iy * width + ix] = color;
            }
        }

        private static void DrawRectOutline(Color[] pixels, int width, int height, int x, int y, int rectWidth, int rectHeight, Color color, int thickness)
        {
            for (int t = 0; t < thickness; t++)
            {
                int left = x + t;
                int right = x + rectWidth - 1 - t;
                int bottom = y + t;
                int top = y + rectHeight - 1 - t;

                for (int ix = left; ix <= right; ix++)
                {
                    if (bottom >= 0 && bottom < height)
                        pixels[bottom * width + ix] = color;
                    if (top >= 0 && top < height)
                        pixels[top * width + ix] = color;
                }

                for (int iy = bottom; iy <= top; iy++)
                {
                    if (left >= 0 && left < width)
                        pixels[iy * width + left] = color;
                    if (right >= 0 && right < width)
                        pixels[iy * width + right] = color;
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (_platformCollider == null)
                _platformCollider = GetComponent<BoxCollider2D>();
            if (_platformCollider == null)
                return;

            Bounds bounds = _platformCollider.bounds;
            Vector3 size = new Vector3(
                Mathf.Max(0.1f, bounds.size.x - _occupantDetectionInset * 2f),
                Mathf.Max(0.5f, _occupantDetectionHeight),
                0.1f);
            Vector3 center = new Vector3(
                bounds.center.x,
                bounds.max.y + size.y * 0.5f - 0.05f,
                transform.position.z);

            Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.4f);
            Gizmos.DrawCube(center, size);
            Gizmos.color = new Color(0.2f, 1f, 0.5f, 0.5f);
            Gizmos.DrawLine(_basePosition, _topPosition);
        }
    }
}
