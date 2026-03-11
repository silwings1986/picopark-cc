using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Bridge controlled by a PressureButton. Extended when button is pressed, retracted when released.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class RetractableBridge : NetworkBehaviour
    {
        private enum ExtendDirection
        {
            Right = 1,
            Left = -1,
        }

        public readonly SyncVar<float> Extension = new SyncVar<float>(new SyncTypeSettings(0.05f));
        public readonly SyncVar<bool> PressedState = new SyncVar<bool>(new SyncTypeSettings(0.05f));
        public bool ButtonPressed => _buttonPressed;

        [SerializeField] private Color _extendedColor = new Color(0.6f, 0.4f, 0.2f);
        [SerializeField] private Color _retractedColor = new Color(0.3f, 0.2f, 0.1f, 0.3f);
        [SerializeField] private float _extendSpeed = 2.5f;
        [SerializeField] private float _minVisibleLength = 0.02f;
        [SerializeField] private ExtendDirection _extendDirection = ExtendDirection.Right;

        private Collider2D _collider;
        private SpriteRenderer _sr;
        private MeshRenderer _mr;
        private MeshFilter _mf;
        private Vector3 _extendedPosition;
        private Vector3 _extendedScale;
        private bool _buttonPressed;
        private float _visualExtension;

        private void OnEnable()
        {
            if (!Application.isPlaying)
            {
                CacheComponents();
                CacheExtendedShape();
            }
        }

        protected override void OnValidate()
        {
            if (!Application.isPlaying)
            {
                CacheComponents();
                CacheExtendedShape();
            }
        }

        public override void OnStartNetwork()
        {
            EnsureRootVisualComponents();
            CacheComponents();
            CacheExtendedShape();

            Extension.OnChange += OnExtensionChanged;
            PressedState.OnChange += OnPressedStateChanged;
            _buttonPressed = PressedState.Value;
            _visualExtension = Mathf.Clamp01(Extension.Value);
            UpdateVisual();
        }

        public override void OnStopNetwork()
        {
            Extension.OnChange -= OnExtensionChanged;
            PressedState.OnChange -= OnPressedStateChanged;
        }

        private void Update()
        {
            if (!IsSpawned)
                return;

            float target = _buttonPressed ? 1f : 0f;
            if (IsServerInitialized)
            {
                float next = Mathf.MoveTowards(Extension.Value, target, _extendSpeed * Time.deltaTime);
                if (!Mathf.Approximately(next, Extension.Value))
                {
                    Extension.Value = next;
                    _visualExtension = next;
                    UpdateVisual();
                }
            }
            else if (IsClientInitialized)
            {
                float next = Mathf.MoveTowards(_visualExtension, target, _extendSpeed * Time.deltaTime);
                if (!Mathf.Approximately(next, _visualExtension))
                {
                    _visualExtension = next;
                    UpdateVisual();
                }
            }
        }

        public void SetButtonPressed(bool pressed)
        {
            _buttonPressed = pressed;
            if (IsServerInitialized)
                PressedState.Value = pressed;
        }

        private void OnExtensionChanged(float prev, float next, bool asServer)
        {
            _visualExtension = Mathf.Clamp01(next);
            UpdateVisual();
        }

        private void OnPressedStateChanged(bool prev, bool next, bool asServer)
        {
            _buttonPressed = next;
        }

        private void EnsureRootVisualComponents()
        {
            CacheComponents();
            CacheExtendedShape();

            if (!Application.isPlaying)
            {
                if (_sr != null && _sr.sprite == null)
                    _sr.enabled = false;
                return;
            }

            if (_mf == null) _mf = gameObject.AddComponent<MeshFilter>();
            if (_mr == null) _mr = gameObject.AddComponent<MeshRenderer>();

            if (!HasUsableMesh(_mf) || _mr.sharedMaterial == null)
                ApplyBuiltinCubeVisual(_mf, _mr);

            if (_sr != null && _sr.sprite == null)
                _sr.enabled = false;
        }

        private void CacheComponents()
        {
            _collider = GetComponent<Collider2D>();
            _sr = GetComponent<SpriteRenderer>();
            _mf = GetComponent<MeshFilter>();
            _mr = GetComponent<MeshRenderer>();
        }

        private void CacheExtendedShape()
        {
            if (_extendedScale == Vector3.zero ||
                transform.localScale.x > _extendedScale.x + 0.01f ||
                (!Application.isPlaying && transform.localScale.x > _minVisibleLength + 0.01f))
            {
                _extendedPosition = transform.position;
                _extendedScale = transform.localScale;
            }
        }

        private static bool HasUsableMesh(MeshFilter meshFilter)
        {
            return meshFilter != null &&
                   meshFilter.sharedMesh != null &&
                   meshFilter.sharedMesh.vertexCount > 0 &&
                   meshFilter.sharedMesh.bounds.size.sqrMagnitude > 0f;
        }

        private static void ApplyBuiltinCubeVisual(MeshFilter meshFilter, MeshRenderer meshRenderer)
        {
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var tempMeshFilter = temp.GetComponent<MeshFilter>();
                var tempMeshRenderer = temp.GetComponent<MeshRenderer>();
                if (tempMeshFilter != null && tempMeshFilter.sharedMesh != null)
                    meshFilter.sharedMesh = tempMeshFilter.sharedMesh;
                if (meshRenderer.sharedMaterial == null && tempMeshRenderer != null)
                    meshRenderer.sharedMaterial = tempMeshRenderer.sharedMaterial;
            }
            finally
            {
                if (Application.isPlaying)
                    Destroy(temp);
                else
                    DestroyImmediate(temp);
            }
        }

        private void UpdateVisual()
        {
            EnsureRootVisualComponents();
            ApplyVisualState();
        }

        private void ApplyVisualState()
        {
            float extension = Mathf.Clamp01(_visualExtension);
            float currentLength = Mathf.Max(_extendedScale.x * extension, _minVisibleLength);
            bool visible = extension > 0.001f;
            float directionSign = (float)_extendDirection;

            transform.localScale = new Vector3(currentLength, _extendedScale.y, _extendedScale.z);
            transform.position = _extendedPosition + new Vector3((currentLength - _extendedScale.x) * 0.5f * directionSign, 0f, 0f);

            if (_collider != null) _collider.enabled = visible;
            if (_sr != null && _sr.sprite != null)
            {
                _sr.enabled = visible;
                _sr.color = Color.Lerp(_retractedColor, _extendedColor, extension);
            }
            if (_mr != null)
            {
                _mr.enabled = visible;
                var material = Application.isPlaying ? _mr.material : _mr.sharedMaterial;
                if (material != null)
                    material.color = Color.Lerp(_retractedColor, _extendedColor, extension);
            }
        }
    }
}
