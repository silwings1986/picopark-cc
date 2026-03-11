using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// One key per level. Players pick it up on contact; it follows the holder.
    /// Holder dies -> key returns to spawn. Holder reaches door -> door unlocks.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class LevelKey : NetworkBehaviour
    {
        [SerializeField] private Vector3 _followOffset = new Vector3(0.55f, 0.45f, 0f);
        [SerializeField] private Vector3 _visualLocalScale = new Vector3(0.45f, 0.45f, 1f);
        [SerializeField] private int _fallbackSortingOrder = 5;

        public readonly SyncVar<int> HolderClientId = new SyncVar<int>(new SyncTypeSettings(0.1f));

        private Vector3 _spawnPosition;
        private Collider2D _collider;
        private SpriteRenderer _sr;
        private Transform _visualTransform;
        private int _defaultSortingLayerId;
        private int _defaultSortingOrder;
        private static Sprite s_FallbackSprite;

        private void Awake()
        {
            EnsureVisual();
        }

        public override void OnStartNetwork()
        {
            _spawnPosition = transform.position;
            _collider = GetComponent<Collider2D>();
            EnsureVisual();
            if (_sr != null)
            {
                _defaultSortingLayerId = _sr.sortingLayerID;
                _defaultSortingOrder = _sr.sortingOrder;
            }
            if (IsServerInitialized)
                HolderClientId.Value = -1;
            HolderClientId.OnChange += OnHolderChanged;
        }

        public override void OnStopNetwork()
        {
            HolderClientId.OnChange -= OnHolderChanged;
        }

        private void OnHolderChanged(int prev, int next, bool asServer)
        {
            bool held = next >= 0;
            if (_collider != null) _collider.enabled = !held;
            if (!held)
            {
                RestoreDefaultVisualOrder();
                RestoreDefaultVisualTransform();
            }
        }

        private void LateUpdate()
        {
            if (HolderClientId.Value < 0) return;

            var holder = FindHolder();
            if (holder != null)
            {
                transform.position = GetFollowPosition(holder);
                UpdateHeldVisualOrder(holder);
            }
        }

        private Vector3 GetFollowPosition(NetworkLevelPlayer holder)
        {
            Vector3 offset = _followOffset;
            offset.x *= holder.VisualFacingSign;
            return holder.transform.position + offset;
        }

        private void UpdateHeldVisualOrder(NetworkLevelPlayer holder)
        {
            if (_sr == null)
                return;

            _sr.sortingLayerID = holder.VisualSortingLayerId;
            _sr.sortingOrder = holder.VisualSortingOrder + 1;
        }

        private void RestoreDefaultVisualOrder()
        {
            if (_sr == null)
                return;

            _sr.sortingLayerID = _defaultSortingLayerId;
            _sr.sortingOrder = _defaultSortingOrder;
        }

        private void RestoreDefaultVisualTransform()
        {
            if (_visualTransform == null)
                return;

            _visualTransform.localPosition = Vector3.zero;
        }

        private void EnsureVisual()
        {
            _sr = GetComponent<SpriteRenderer>();
            if (_sr == null)
            {
                var visual = transform.Find("KeyVisual");
                if (visual == null)
                {
                    var visualGo = new GameObject("KeyVisual");
                    visualGo.transform.SetParent(transform, false);
                    visual = visualGo.transform;
                }

                _visualTransform = visual;
                _sr = visual.GetComponent<SpriteRenderer>();
                if (_sr == null)
                    _sr = visual.gameObject.AddComponent<SpriteRenderer>();
            }
            else
            {
                _visualTransform = _sr.transform;
            }

            if (_visualTransform != null)
                _visualTransform.localScale = _visualLocalScale;

            if (_sr != null)
            {
                if (_sr.sprite == null)
                    _sr.sprite = GetOrCreateFallbackSprite();

                if (_sr.sortingOrder == 0)
                    _sr.sortingOrder = _fallbackSortingOrder;
            }
        }

        private static Sprite GetOrCreateFallbackSprite()
        {
            if (s_FallbackSprite != null)
                return s_FallbackSprite;

            var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color(0f, 0f, 0f, 0f);
            var gold = new Color32(245, 203, 74, 255);
            var outline = new Color32(81, 48, 12, 255);
            var pixels = new Color[16 * 16];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = clear;

            PaintRect(pixels, 16, 2, 6, 5, 4, gold);
            PaintRect(pixels, 16, 7, 7, 6, 2, gold);
            PaintRect(pixels, 16, 10, 6, 3, 4, gold);
            PaintRect(pixels, 16, 12, 7, 2, 2, gold);
            PaintRect(pixels, 16, 9, 3, 2, 3, gold);
            PaintRect(pixels, 16, 12, 3, 2, 2, gold);

            OutlineOpaquePixels(pixels, 16, 16, outline);

            texture.SetPixels(pixels);
            texture.Apply();

            s_FallbackSprite = Sprite.Create(
                texture,
                new Rect(0, 0, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                16f);
            s_FallbackSprite.name = "RuntimeKeySprite";
            return s_FallbackSprite;
        }

        private static void PaintRect(Color[] pixels, int width, int x, int y, int rectWidth, int rectHeight, Color color)
        {
            for (int iy = y; iy < y + rectHeight; iy++)
            {
                for (int ix = x; ix < x + rectWidth; ix++)
                {
                    pixels[iy * width + ix] = color;
                }
            }
        }

        private static void OutlineOpaquePixels(Color[] pixels, int width, int height, Color outline)
        {
            var copy = (Color[])pixels.Clone();
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x;
                    if (copy[index].a > 0.01f)
                        continue;

                    bool adjacentOpaque =
                        IsOpaque(copy, width, height, x - 1, y) ||
                        IsOpaque(copy, width, height, x + 1, y) ||
                        IsOpaque(copy, width, height, x, y - 1) ||
                        IsOpaque(copy, width, height, x, y + 1);

                    if (adjacentOpaque)
                        pixels[index] = outline;
                }
            }
        }

        private static bool IsOpaque(Color[] pixels, int width, int height, int x, int y)
        {
            if (x < 0 || y < 0 || x >= width || y >= height)
                return false;

            return pixels[y * width + x].a > 0.01f;
        }

        private NetworkLevelPlayer FindHolder()
        {
            if (GameLevelManager.Instance == null) return null;
            foreach (var p in GameLevelManager.Instance.GetAllPlayers())
            {
                if (p.OwnerClientId == HolderClientId.Value)
                    return p;
            }
            return null;
        }

        [Server]
        public void ServerReturnToSpawn()
        {
            HolderClientId.Value = -1;
            transform.position = _spawnPosition;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!IsServerInitialized) return;
            if (HolderClientId.Value >= 0) return;

            var player = other.GetComponentInParent<NetworkLevelPlayer>();
            if (player == null || player.IsDead.Value) return;

            HolderClientId.Value = player.OwnerClientId;
            Debug.Log($"[LevelKey] Picked up by client {player.OwnerClientId}");
        }
    }
}
