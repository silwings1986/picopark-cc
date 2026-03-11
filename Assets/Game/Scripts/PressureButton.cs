using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Pressure button: pressed while any player stands on it.
    /// Controls a RetractableBridge or other mechanism via inspector reference.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class PressureButton : NetworkBehaviour
    {
        public readonly SyncVar<bool> IsPressed = new SyncVar<bool>(new SyncTypeSettings(0.1f));

        [SerializeField] private RetractableBridge _targetBridge;
        [Tooltip("If _targetBridge is not set, find RetractableBridge by this name at runtime.")]
        [SerializeField] private string _targetBridgeName = "RetractableBridge1";

        [SerializeField] private Color _normalColor = new Color(0.8f, 0.2f, 0.2f);
        [SerializeField] private Color _pressedColor = new Color(0.2f, 0.8f, 0.2f);
        [SerializeField] private Vector3 _pressedOffset = new Vector3(0f, -0.1f, 0f);

        private SpriteRenderer _sr;
        private Vector3 _originalPos;
        private int _occupantCount;

        public override void OnStartNetwork()
        {
            _sr = GetComponent<SpriteRenderer>();
            _originalPos = transform.position;
            ResolveTargetBridge();
            SyncTargetBridge(IsPressed.Value);
            IsPressed.OnChange += OnPressedChanged;
            UpdateVisual();
        }

        public override void OnStopNetwork()
        {
            IsPressed.OnChange -= OnPressedChanged;
        }

        private void OnPressedChanged(bool prev, bool next, bool asServer)
        {
            SyncTargetBridge(next);
            UpdateVisual();
        }

        private void ResolveTargetBridge()
        {
            if (_targetBridge != null)
                return;

            if (string.IsNullOrEmpty(_targetBridgeName))
                return;

            var target = GameObject.Find(_targetBridgeName);
            if (target != null)
                _targetBridge = target.GetComponent<RetractableBridge>();
        }

        private void UpdateVisual()
        {
            if (_sr != null)
                _sr.color = IsPressed.Value ? _pressedColor : _normalColor;
            transform.position = IsPressed.Value ? _originalPos + _pressedOffset : _originalPos;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!IsServerInitialized) return;
            var player = other.GetComponentInParent<NetworkLevelPlayer>();
            if (player == null || player.IsDead.Value) return;
            _occupantCount++;
            IsPressed.Value = _occupantCount > 0;
            SyncTargetBridge(IsPressed.Value);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (!IsServerInitialized) return;
            var player = other.GetComponentInParent<NetworkLevelPlayer>();
            if (player == null) return;
            _occupantCount = Mathf.Max(0, _occupantCount - 1);
            IsPressed.Value = _occupantCount > 0;
            SyncTargetBridge(IsPressed.Value);
        }

        private void SyncTargetBridge(bool pressed)
        {
            ResolveTargetBridge();
            if (_targetBridge != null)
                _targetBridge.SetButtonPressed(pressed);
        }
    }
}
