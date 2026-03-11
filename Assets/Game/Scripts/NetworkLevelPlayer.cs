using System.Collections;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using MoreMountains.CorgiEngine;
using MoreMountains.Tools;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Networked player in level scenes. Integrates Corgi Engine (CorgiController + Character +
    /// abilities) with FishNet networking. Owner runs the full Corgi stack locally;
    /// non-owners receive position via NetworkTransform and animation via NetworkAnimator.
    /// Server handles game logic: death, respawn, key holding, and stacking.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class NetworkLevelPlayer : NetworkBehaviour
    {
        [Header("Stacking")]
        [SerializeField] private Vector2 _headCheckSize = new Vector2(0.8f, 0.15f);
        [SerializeField] private Vector2 _headCheckOffset = new Vector2(0f, 0.55f);
        [SerializeField] private float _stackRideHeight = 1.08f;
        [SerializeField] private float _stackSupportHalfWidth = 0.55f;
        [SerializeField] private float _stackCarriedMoveSpeed = 6.0f;
        [SerializeField] private float _stackEdgeOverhang = 0.18f;
        [SerializeField] private float _stackDetachHorizontalSlack = 1.0f;
        [SerializeField] private float _stackMinVerticalSeparation = 0.35f;
        [SerializeField] private float _stackDetachReattachDelay = 0.2f;

        [Header("Player Collision")]
        [SerializeField] private float _playerCollisionSkinWidth = 0.02f;
        [SerializeField] private float _playerCollisionMinVerticalOverlap = 0.08f;

        [Header("Stack Feedback")]
        [SerializeField] private Color _carryingColor = new Color(0.78f, 1f, 0.84f, 1f);
        [SerializeField] private Color _carriedColor = new Color(1f, 0.92f, 0.72f, 1f);
        [SerializeField] private Color _stackMiddleColor = new Color(0.92f, 0.88f, 1f, 1f);
        [SerializeField] private Vector3 _stackFeedbackScale = new Vector3(1.03f, 1f, 1f);
        [SerializeField] private Vector3 _stackMiddleScale = new Vector3(1.05f, 1f, 1f);
        [SerializeField] private Vector3 _carryingVisualOffset = new Vector3(0f, -0.04f, 0f);
        [SerializeField] private Vector3 _carriedVisualOffset = new Vector3(0f, 0.12f, 0f);
        [SerializeField] private Vector3 _stackMiddleVisualOffset = new Vector3(0f, 0.04f, 0f);

        public readonly SyncVar<bool> IsDead = new SyncVar<bool>(new SyncTypeSettings(0.1f));
        public readonly SyncVar<int> CarriedBy = new SyncVar<int>(new SyncTypeSettings(0.1f));
        public readonly SyncVar<int> Carrying = new SyncVar<int>(new SyncTypeSettings(0.1f));

        public int OwnerClientId => OwnerId;
        public int CarriedByClientId => CarriedBy.Value;
        public int CarryingClientId => Carrying.Value;
        public float VisualFacingSign => _sr != null && _sr.flipX ? -1f : 1f;
        public int VisualSortingLayerId => _sr != null ? _sr.sortingLayerID : 0;
        public int VisualSortingOrder => _sr != null ? _sr.sortingOrder : 0;

        public bool HasKey
        {
            get
            {
                var key = FindObjectOfType<LevelKey>();
                return key != null && key.HolderClientId.Value == OwnerClientId;
            }
        }

        private CorgiController _controller;
        private Character _character;
        private CharacterHorizontalMovement _horizontalMovementAbility;
        private CharacterJump _jumpAbility;
        private Animator _animator;
        private SpriteRenderer _sr;
        private Collider2D _collider;
        private BoxCollider2D _boxCollider;
        private Rigidbody2D _rb;
        private Transform _modelTransform;
        private int _playerLayer = -1;

        private Vector3 _spawnPosition;
        private Color _defaultSpriteColor = Color.white;
        private Vector3 _defaultModelLocalScale = Vector3.one;
        private Vector3 _defaultModelLocalPosition = Vector3.zero;
        private float _lastCarrierX;
        private bool _lastCarrierXInitialized;
        private bool _detachRequestSent;
        private int _debugDetectionClears;
        private int _debugDetachRequests;
        private bool _debugLastHasDetachInput;
        private Vector2 _debugLastDetachMovement;
        private int _debugCarriedMovementCalls;
        private int _detachBlockedCarrierId = -1;
        private float _detachBlockedUntil;
        private bool _detachRequiresInputNeutral;
        private bool _carriedOwnerStateApplied;
        private bool _carriedIdleStateApplied;
        private float _externalTransportUntilTime = -1f;
        private bool _pendingDetachJump;
        private float _stackHorizontalOffset;
        private bool _stackHorizontalOffsetInitialized;

        private void Awake()
        {
            _controller = GetComponent<CorgiController>();
            _character = GetComponent<Character>();
            _horizontalMovementAbility = GetComponent<CharacterHorizontalMovement>();
            _jumpAbility = GetComponent<CharacterJump>();
            _sr = GetComponentInChildren<SpriteRenderer>();
            _animator = GetComponentInChildren<Animator>();
            _collider = GetComponent<Collider2D>();
            _boxCollider = GetComponent<BoxCollider2D>();
            _rb = GetComponent<Rigidbody2D>();
            _playerLayer = LayerMask.NameToLayer("Player");
            _modelTransform = _sr != null ? _sr.transform : transform;

            if (_sr != null)
                _defaultSpriteColor = _sr.color;
            if (_modelTransform != null)
            {
                _defaultModelLocalScale = _modelTransform.localScale;
                _defaultModelLocalPosition = _modelTransform.localPosition;
            }

            EnsurePlayerLayerInPlatformMask();
            SetCorgiEnabled(false);
            ApplyStackVisualFeedback();
        }

        public override void OnStartNetwork()
        {
            _spawnPosition = transform.position;
            EnsurePlayerLayerInPlatformMask();
            _lastCarrierXInitialized = false;

            if (IsServerInitialized)
            {
                CarriedBy.Value = -1;
                Carrying.Value = -1;
            }

            IsDead.OnChange += OnDeadChanged;
            CarriedBy.OnChange += OnCarriedByChanged;
            Carrying.OnChange += OnCarryingChanged;

            ApplyStackVisualFeedback();
            RefreshJumpAbilityState();
        }

        public override void OnStopNetwork()
        {
            IsDead.OnChange -= OnDeadChanged;
            CarriedBy.OnChange -= OnCarriedByChanged;
            Carrying.OnChange -= OnCarryingChanged;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (IsOwner)
                StartCoroutine(DelayedEnableCorgi());
        }

        private IEnumerator DelayedEnableCorgi()
        {
            for (int i = 0; i < 5; i++)
            {
                transform.position = _spawnPosition;
                yield return null;
            }
            yield return new WaitForFixedUpdate();
            transform.position = _spawnPosition;

            EnsurePlayerLayerInPlatformMask();

            if (_controller != null)
            {
                _controller.enabled = true;
                _controller.SetTransformPosition(_spawnPosition);
                _controller.SetForce(Vector2.zero);
                _controller.SetHorizontalForce(0f);
                _controller.SetVerticalForce(0f);
                _controller.GravityActive(true);
            }

            if (_character != null)
            {
                _character.enabled = true;
                _character.SetInputManager();
            }

            var abilities = GetComponents<CharacterAbility>();
            foreach (var ab in abilities)
                ab.enabled = true;

            for (int i = 0; i < 3; i++)
            {
                if (_controller != null)
                {
                    _controller.SetForce(Vector2.zero);
                    _controller.SetHorizontalForce(0f);
                    _controller.SetVerticalForce(0f);
                }
                yield return null;
            }

            RefreshJumpAbilityState();
            ApplyStackVisualFeedback();
        }

        private void SetCorgiEnabled(bool enabled)
        {
            if (_controller != null) _controller.enabled = enabled;
            if (_character != null) _character.enabled = enabled;

            var abilities = GetComponents<CharacterAbility>();
            foreach (var ab in abilities)
                ab.enabled = enabled;
        }

        private void EnsurePlayerLayerInPlatformMask()
        {
            if (_controller == null || _playerLayer < 0)
                return;

            _controller.PlatformMask |= 1 << _playerLayer;
        }
        private void FixedUpdate()
        {
            if (!IsOwner && _rb != null)
                _rb.position = (Vector2)transform.position;

            if (IsOwner && CarriedBy.Value >= 0 && !IsDead.Value)
                TryDetachFromCarrier();

            if (IsServerInitialized && !IsDead.Value)
                UpdateCurrentRiderMovement();

            if (!IsServerInitialized || IsDead.Value)
                return;
            if (Carrying.Value >= 0)
                return;

            DetectPlayerOnHead();
        }
        [Server]
        private void DetectPlayerOnHead()
        {
            NetworkLevelPlayer riderFound = null;
            int currentCarrying = Carrying.Value;
            if (currentCarrying >= 0)
            {
                var currentRider = FindPlayerByClientId(currentCarrying);
                if (ShouldKeepCurrentRider(currentRider))
                {
                    riderFound = currentRider;
                }
                else
                {
                    string riderPos = currentRider != null ? currentRider.transform.position.ToString("F3") : "null";
                    int riderCarriedBy = currentRider != null ? currentRider.CarriedBy.Value : -999;
                    float verticalSeparation = currentRider != null ? currentRider.transform.position.y - transform.position.y : -999f;
                    float horizontalSeparation = currentRider != null ? Mathf.Abs(currentRider.transform.position.x - transform.position.x) : -999f;
                    Debug.Log($"[StackDebug] Release carrier={OwnerClientId} rider={currentCarrying} riderCarriedBy={riderCarriedBy} carrierPos={transform.position:F3} riderPos={riderPos} hSep={horizontalSeparation:F3} vSep={verticalSeparation:F3}");
                }
            }

            if (riderFound == null)
            {
                Vector2 center = (Vector2)transform.position + _headCheckOffset;
                var hits = Physics2D.OverlapBoxAll(center, _headCheckSize, 0f);

                foreach (var hit in hits)
                {
                    var other = hit.GetComponentInParent<NetworkLevelPlayer>();
                    if (other == null || other == this || other.IsDead.Value)
                        continue;
                    if (other.IsDetachReattachBlockedBy(OwnerClientId))
                        continue;

                    float otherSpeedY = 0f;
                    if (other._controller != null && other._controller.enabled)
                        otherSpeedY = other._controller.Speed.y;

                    if (otherSpeedY <= 0.1f)
                    {
                        riderFound = other;
                        break;
                    }
                }
            }

            int foundId = riderFound != null ? riderFound.OwnerClientId : -1;

            if (foundId != currentCarrying)
            {
                if (currentCarrying >= 0)
                {
                    _debugDetectionClears++;
                    var oldRider = FindPlayerByClientId(currentCarrying);
                    if (oldRider != null)
                        oldRider.CarriedBy.Value = -1;
                }

                Carrying.Value = foundId;

                if (riderFound != null)
                {
                    if (riderFound.CarriedBy.Value >= 0)
                    {
                        var prevCarrier = FindPlayerByClientId(riderFound.CarriedBy.Value);
                        if (prevCarrier != null)
                            prevCarrier.Carrying.Value = -1;
                    }
                    riderFound.CarriedBy.Value = OwnerClientId;
                }
            }
        }

        [Server]
        public void ServerKill()
        {
            if (IsDead.Value)
                return;

            if (Carrying.Value >= 0)
            {
                var rider = FindPlayerByClientId(Carrying.Value);
                if (rider != null)
                    rider.CarriedBy.Value = -1;
                Carrying.Value = -1;
            }
            if (CarriedBy.Value >= 0)
            {
                var carrier = FindPlayerByClientId(CarriedBy.Value);
                if (carrier != null)
                    carrier.Carrying.Value = -1;
                CarriedBy.Value = -1;
            }

            IsDead.Value = true;

            var lm = GameLevelManager.Instance;
            if (lm != null)
                lm.OnPlayerDied(this);
            else
                Debug.LogWarning("[NetworkLevelPlayer] GameLevelManager.Instance is null! Cannot trigger respawn.");
        }

        [Server]
        public void ServerRespawn(Vector3 position)
        {
            ApplyImmediatePosition(position, true);
            IsDead.Value = false;
            RpcOwnerRespawn(Owner, position);
        }

        [Server]
        public void ServerDebugSetPose(Vector3 position)
        {
            ApplyImmediatePosition(position, true);
            RpcDebugSetPose(position);
        }

        [ObserversRpc]
        private void RpcDebugSetPose(Vector3 position)
        {
            ApplyImmediatePosition(position, true);
        }

        [TargetRpc]
        private void RpcOwnerRespawn(FishNet.Connection.NetworkConnection conn, Vector3 position)
        {
            ApplyImmediatePosition(position, true);
            EnsurePlayerLayerInPlatformMask();

            if (_character != null)
            {
                _character.enabled = true;
                _character.SetInputManager();
            }

            var abilities = GetComponents<CharacterAbility>();
            foreach (var ab in abilities)
                ab.enabled = true;

            RefreshJumpAbilityState();
            ApplyStackVisualFeedback();
        }

        private void OnDeadChanged(bool prev, bool next, bool asServer)
        {
            if (_sr != null) _sr.enabled = !next;
            if (_collider != null) _collider.enabled = !next;

            if (IsOwner)
            {
                if (next)
                {
                    if (_controller != null)
                    {
                        _controller.SetForce(Vector2.zero);
                        _controller.enabled = false;
                    }
                    if (_character != null) _character.enabled = false;
                    var abilities = GetComponents<CharacterAbility>();
                    foreach (var ab in abilities) ab.enabled = false;
                }
                else
                {
                    SetCorgiEnabled(true);
                    EnsurePlayerLayerInPlatformMask();
                    if (_character != null) _character.SetInputManager();
                    if (_controller != null)
                    {
                        _controller.SetForce(Vector2.zero);
                        _controller.SetHorizontalForce(0f);
                        _controller.SetVerticalForce(0f);
                    }
                }
            }

            RefreshJumpAbilityState();
            ApplyStackVisualFeedback();
        }
        private void OnCarriedByChanged(int prev, int next, bool asServer)
        {
            _lastCarrierXInitialized = false;
            _detachRequestSent = false;
            _detachRequiresInputNeutral = next >= 0 && GetCurrentDetachInputState();
            _stackHorizontalOffsetInitialized = false;
            RefreshCarriedOwnerState();
            RefreshJumpAbilityState();
            TryConsumePendingDetachJump();
            ApplyStackVisualFeedback();
        }

        private void OnCarryingChanged(int prev, int next, bool asServer)
        {
            RefreshJumpAbilityState();
            ApplyStackVisualFeedback();
        }

        private bool ShouldKeepCurrentRider(NetworkLevelPlayer rider)
        {
            return rider != null
                && !rider.IsDead.Value
                && rider.CarriedBy.Value == OwnerClientId;
        }

        private bool IsDetachReattachBlockedBy(int carrierId)
        {
            return _detachBlockedCarrierId == carrierId && Time.time < _detachBlockedUntil;
        }

        private void UpdateCurrentRiderMovement()
        {
            if (Carrying.Value < 0 || IsDead.Value)
                return;

            var rider = FindPlayerByClientId(Carrying.Value);
            if (rider == null || rider.IsDead.Value)
                return;
            if (rider.CarriedBy.Value != OwnerClientId)
                return;

            rider.UpdateCarriedMovement();
        }

        [ServerRpc]
        private void ServerRequestDetachFromCarrier()
        {
            _debugDetachRequests++;
            Debug.Log($"[StackDetach] ServerRequestDetachFromCarrier owner={OwnerClientId} carriedBy={CarriedBy.Value}");
            if (CarriedBy.Value < 0)
                return;

            int carrierId = CarriedBy.Value;
            _detachBlockedCarrierId = carrierId;
            _detachBlockedUntil = Time.time + _stackDetachReattachDelay;
            CarriedBy.Value = -1;

            var carrier = FindPlayerByClientId(carrierId);
            if (carrier != null && carrier.Carrying.Value == OwnerClientId)
                carrier.Carrying.Value = -1;
        }

        private void RequestDetachFromCarrier(bool jumpDetach)
        {
            if (!IsOwner || CarriedBy.Value < 0 || _detachRequestSent)
                return;

            Debug.Log($"[StackDetach] RequestDetachFromCarrier owner={OwnerClientId} carriedBy={CarriedBy.Value}");
            _pendingDetachJump |= jumpDetach;
            _detachRequestSent = true;
            ServerRequestDetachFromCarrier();
        }

        private void TryDetachFromCarrier()
        {
            if (CarriedBy.Value < 0 || !HasDetachInput())
                return;

            RequestDetachFromCarrier(HasJumpDetachInput());
        }

        private bool HasDetachInput()
        {
            bool hasDetachInput = GetCurrentDetachInputState();
            if (_detachRequiresInputNeutral)
            {
                if (!hasDetachInput)
                    _detachRequiresInputNeutral = false;
                return false;
            }

            _debugLastHasDetachInput = hasDetachInput;
            return hasDetachInput;
        }

        private bool GetCurrentDetachInputState()
        {
            if (_character == null)
            {
                _debugLastHasDetachInput = false;
                _debugLastDetachMovement = Vector2.zero;
                return false;
            }

            var inputManager = _character.LinkedInputManager;
            if (inputManager == null)
            {
                _debugLastHasDetachInput = false;
                _debugLastDetachMovement = Vector2.zero;
                return false;
            }

            _debugLastDetachMovement = inputManager.PrimaryMovement;
            bool hasHorizontalInput = Mathf.Abs(inputManager.PrimaryMovement.x) > inputManager.Threshold.x;
            var jumpState = inputManager.JumpButton.State.CurrentState;
            bool wantsJump = jumpState == MMInput.ButtonStates.ButtonDown || jumpState == MMInput.ButtonStates.ButtonPressed;
            if (wantsJump)
            {
                _debugLastHasDetachInput = true;
                return true;
            }

            if (!hasHorizontalInput)
            {
                _debugLastHasDetachInput = false;
                return false;
            }

            var carrier = FindPlayerByClientId(CarriedBy.Value);
            if (carrier == null)
            {
                _debugLastHasDetachInput = false;
                return false;
            }

            float supportHalfWidth = GetStackSupportHalfWidth(carrier);
            float detachThreshold = GetStackDetachThreshold(supportHalfWidth);
            float currentOffset = transform.position.x - carrier.transform.position.x;
            float projectedOffset = currentOffset + inputManager.PrimaryMovement.x * GetStackCarriedMoveSpeed() * Time.fixedDeltaTime;
            bool pushingOutward =
                (projectedOffset >= detachThreshold && inputManager.PrimaryMovement.x > inputManager.Threshold.x) ||
                (projectedOffset <= -detachThreshold && inputManager.PrimaryMovement.x < -inputManager.Threshold.x);
            _debugLastHasDetachInput = pushingOutward;

            return _debugLastHasDetachInput;
        }

        private bool HasJumpDetachInput()
        {
            if (_character == null)
                return false;

            var inputManager = _character.LinkedInputManager;
            if (inputManager == null)
                return false;

            var jumpState = inputManager.JumpButton.State.CurrentState;
            return jumpState == MMInput.ButtonStates.ButtonDown || jumpState == MMInput.ButtonStates.ButtonPressed;
        }

        private void UpdateCarriedMovement()
        {
            _debugCarriedMovementCalls++;
            if (CarriedBy.Value < 0 || IsDead.Value)
            {
                _lastCarrierXInitialized = false;
                _stackHorizontalOffsetInitialized = false;
                RefreshCarriedOwnerState();
                return;
            }

            var carrier = FindPlayerByClientId(CarriedBy.Value);
            if (carrier == null || carrier.IsDead.Value)
            {
                _lastCarrierXInitialized = false;
                _stackHorizontalOffsetInitialized = false;
                return;
            }

            float carrierX = carrier.transform.position.x;
            if (!_lastCarrierXInitialized)
            {
                _lastCarrierX = carrierX;
                _lastCarrierXInitialized = true;
            }

            float supportHalfWidth = GetStackSupportHalfWidth(carrier);
            if (!_stackHorizontalOffsetInitialized)
            {
                _stackHorizontalOffset = Mathf.Clamp(transform.position.x - carrierX, -supportHalfWidth, supportHalfWidth);
                _stackHorizontalOffsetInitialized = true;
            }

            if (IsOwner && _detachRequestSent)
            {
                _lastCarrierX = carrierX;
                return;
            }

            float horizontalInput = 0f;
            float desiredOffset = _stackHorizontalOffset;
            if (IsOwner)
            {
                horizontalInput = GetCarriedHorizontalInput();
                desiredOffset += horizontalInput * GetStackCarriedMoveSpeed() * Time.deltaTime;
            }
            else
            {
                desiredOffset = transform.position.x - carrierX;
            }
            float offsetLimit = GetStackOffsetLimit(supportHalfWidth, horizontalInput, _stackHorizontalOffset);

            _stackHorizontalOffset = Mathf.Clamp(desiredOffset, -offsetLimit, offsetLimit);

            Vector3 targetPosition = transform.position;
            targetPosition.x = carrierX + _stackHorizontalOffset;
            targetPosition.y = carrier.transform.position.y + _stackRideHeight;

            ApplyImmediatePosition(targetPosition, false);
            RefreshCarriedOwnerState();

            if (_rb != null)
                _rb.velocity = Vector2.zero;
            if (_controller != null && _controller.enabled)
            {
                _controller.SetHorizontalForce(0f);
                _controller.SetVerticalForce(0f);
                _controller.SetForce(Vector2.zero);
            }

            _lastCarrierX = carrierX;
        }

        private float GetStackSupportHalfWidth(NetworkLevelPlayer carrier)
        {
            float supportHalfWidth = _stackSupportHalfWidth;
            if (carrier != null && carrier._boxCollider != null)
            {
                supportHalfWidth = Mathf.Max(supportHalfWidth, carrier._boxCollider.bounds.extents.x);
            }

            supportHalfWidth = Mathf.Max(supportHalfWidth, _headCheckSize.x * 0.5f);
            return Mathf.Max(0.08f, supportHalfWidth);
        }

        private float GetStackOffsetLimit(float supportHalfWidth, float horizontalInput, float currentOffset)
        {
            float offsetLimit = supportHalfWidth;
            bool inPositiveOverhang = currentOffset > supportHalfWidth + 0.001f;
            bool inNegativeOverhang = currentOffset < -supportHalfWidth - 0.001f;
            bool pushingIntoPositiveOverhang = horizontalInput > 0f && currentOffset >= supportHalfWidth - 0.02f;
            bool pushingIntoNegativeOverhang = horizontalInput < 0f && currentOffset <= -supportHalfWidth + 0.02f;

            if (inPositiveOverhang || inNegativeOverhang || pushingIntoPositiveOverhang || pushingIntoNegativeOverhang)
                offsetLimit += _stackEdgeOverhang;

            return offsetLimit;
        }

        private float GetStackDetachThreshold(float supportHalfWidth)
        {
            return supportHalfWidth + Mathf.Max(0.04f, _stackEdgeOverhang - 0.02f);
        }

        private float GetCarriedHorizontalInput()
        {
            if (_character == null || _character.LinkedInputManager == null)
                return 0f;

            Vector2 movement = _character.LinkedInputManager.PrimaryMovement;
            return Mathf.Abs(movement.x) > _character.LinkedInputManager.Threshold.x ? movement.x : 0f;
        }

        private float GetStackCarriedMoveSpeed()
        {
            if (_horizontalMovementAbility != null && _horizontalMovementAbility.MovementSpeed > 0.01f)
                return _horizontalMovementAbility.MovementSpeed;

            if (_horizontalMovementAbility != null && _horizontalMovementAbility.WalkSpeed > 0.01f)
                return _horizontalMovementAbility.WalkSpeed;

            return Mathf.Max(0.01f, _stackCarriedMoveSpeed);
        }

        private void RefreshCarriedOwnerState()
        {
            if (!IsOwner)
                return;

            bool shouldApply = !IsDead.Value && CarriedBy.Value >= 0;
            if (shouldApply)
            {
                if (_horizontalMovementAbility != null)
                    _horizontalMovementAbility.enabled = false;

                if (_controller != null && _controller.enabled)
                {
                    _controller.GravityActive(false);
                    _controller.SetHorizontalForce(0f);
                    _controller.SetVerticalForce(0f);
                    _controller.SetForce(Vector2.zero);
                }

                if (_rb != null)
                    _rb.velocity = Vector2.zero;

                if (_character != null && _character.MovementState != null)
                    _character.MovementState.ChangeState(CharacterStates.MovementStates.Idle);

                if (_animator != null && !_carriedIdleStateApplied)
                {
                    _animator.Play("PixelCorgiIdle", 0, 0f);
                    _carriedIdleStateApplied = true;
                }

                _carriedOwnerStateApplied = true;
                return;
            }

            if (!_carriedOwnerStateApplied)
                return;

            if (_horizontalMovementAbility != null && !IsDead.Value)
                _horizontalMovementAbility.enabled = true;

            if (_controller != null && _controller.enabled)
                _controller.GravityActive(true);

            _carriedOwnerStateApplied = false;
            _carriedIdleStateApplied = false;
            RefreshJumpAbilityState();
        }

        private void TryConsumePendingDetachJump()
        {
            if (!_pendingDetachJump || !IsOwner || IsDead.Value || CarriedBy.Value >= 0)
                return;

            if (_character == null || !_character.enabled || _jumpAbility == null || !_jumpAbility.enabled)
                return;

            _pendingDetachJump = false;
            _jumpAbility.ResetJumpButtonReleased();
            _jumpAbility.JumpStart();
        }

        public void ApplyExternalTransport(Vector3 delta)
        {
            if (delta == Vector3.zero || IsDead.Value)
                return;

            Vector3 nextPosition = transform.position + delta;
            ApplyImmediatePosition(nextPosition, false);

            if (_rb != null)
                _rb.velocity = new Vector2(0f, Mathf.Min(0f, _rb.velocity.y));

            if (_controller != null && _controller.enabled)
            {
                _controller.SetHorizontalForce(0f);
                _controller.SetVerticalForce(0f);
                _controller.SetForce(Vector2.zero);
            }

            _externalTransportUntilTime = Time.unscaledTime + 0.08f;
        }

        private void ApplyImmediatePosition(Vector3 position, bool zeroMotion)
        {
            transform.position = position;

            if (_rb != null)
            {
                _rb.position = (Vector2)position;
                if (zeroMotion)
                    _rb.velocity = Vector2.zero;
            }

            if (_controller != null && _controller.enabled)
            {
                _controller.SetTransformPosition(position);
                if (zeroMotion)
                {
                    _controller.SetForce(Vector2.zero);
                    _controller.SetHorizontalForce(0f);
                    _controller.SetVerticalForce(0f);
                }
            }
        }

        private void RefreshJumpAbilityState()
        {
            if (!IsOwner || _jumpAbility == null)
                return;

            bool canJump = !IsDead.Value && Carrying.Value < 0 && _character != null && _character.enabled;
            _jumpAbility.enabled = canJump;
        }

        private void ApplyStackVisualFeedback()
        {
            bool isCarrying = Carrying.Value >= 0;
            bool isCarried = CarriedBy.Value >= 0;

            if (_sr != null)
            {
                _sr.color = _defaultSpriteColor;
            }

            if (_modelTransform != null)
            {
                if (isCarrying && isCarried)
                {
                    _modelTransform.localScale = Vector3.Scale(_defaultModelLocalScale, _stackMiddleScale);
                    _modelTransform.localPosition = _defaultModelLocalPosition + _stackMiddleVisualOffset;
                }
                else if (isCarrying || isCarried)
                {
                    _modelTransform.localScale = Vector3.Scale(_defaultModelLocalScale, _stackFeedbackScale);
                    _modelTransform.localPosition = _defaultModelLocalPosition + (isCarried ? _carriedVisualOffset : _carryingVisualOffset);
                }
                else
                {
                    _modelTransform.localScale = _defaultModelLocalScale;
                    _modelTransform.localPosition = _defaultModelLocalPosition;
                }
            }
        }

        private void Update()
        {
            if (IsOwner)
                return;

            if (_rb != null)
                _rb.position = (Vector2)transform.position;
        }

        private void LateUpdate()
        {
            if (IsDead.Value)
                return;

            if (!IsServerInitialized)
                UpdateCarriedMovement();

            if (!IsOwner)
                return;

            TryConsumePendingDetachJump();
            if (_externalTransportUntilTime > Time.unscaledTime && _character != null && _character.MovementState != null)
                _character.MovementState.ChangeState(CharacterStates.MovementStates.Idle);
            ResolvePlayerCollision();
            ClampToViewport();
        }

        private void ResolvePlayerCollision()
        {
            if (_externalTransportUntilTime > Time.unscaledTime)
                return;

            if (_boxCollider == null || !_boxCollider.enabled)
                return;

            float horizontalSpeed = (_controller != null && _controller.enabled) ? _controller.Speed.x : 0f;
            bool corrected = false;

            foreach (var other in FindObjectsOfType<NetworkLevelPlayer>())
            {
                if (!CanResolveAgainst(other))
                    continue;

                Bounds myBounds = _boxCollider.bounds;
                Bounds otherBounds = other._boxCollider.bounds;

                float horizontalOverlap = Mathf.Min(myBounds.max.x, otherBounds.max.x) - Mathf.Max(myBounds.min.x, otherBounds.min.x);
                if (horizontalOverlap <= 0f)
                    continue;

                float verticalOverlap = Mathf.Min(myBounds.max.y, otherBounds.max.y) - Mathf.Max(myBounds.min.y, otherBounds.min.y);
                if (verticalOverlap <= _playerCollisionMinVerticalOverlap)
                    continue;

                float centerOffsetX = myBounds.center.x - transform.position.x;
                bool keepLeftSide = DetermineKeepLeftSide(horizontalSpeed, myBounds, otherBounds);
                float targetCenterX = keepLeftSide
                    ? otherBounds.min.x - myBounds.extents.x - _playerCollisionSkinWidth
                    : otherBounds.max.x + myBounds.extents.x + _playerCollisionSkinWidth;

                Vector3 correctedPosition = transform.position;
                correctedPosition.x = targetCenterX - centerOffsetX;
                transform.position = correctedPosition;

                if (_controller != null && _controller.enabled)
                {
                    _controller.SetTransformPosition(correctedPosition);
                    _controller.SetHorizontalForce(0f);
                }
                if (_rb != null)
                    _rb.position = (Vector2)correctedPosition;

                corrected = true;
            }

            if (corrected && _controller != null && _controller.enabled)
                _controller.SetForce(new Vector2(0f, _controller.Speed.y));
        }

        private bool CanResolveAgainst(NetworkLevelPlayer other)
        {
            if (other == null || other == this || other.IsDead.Value)
                return false;
            if (other._boxCollider == null || !other._boxCollider.enabled)
                return false;
            if (other.OwnerClientId == CarriedBy.Value || other.OwnerClientId == Carrying.Value)
                return false;

            return true;
        }

        private static bool DetermineKeepLeftSide(float horizontalSpeed, Bounds myBounds, Bounds otherBounds)
        {
            if (Mathf.Abs(horizontalSpeed) > 0.01f)
                return horizontalSpeed > 0f;

            return myBounds.center.x <= otherBounds.center.x;
        }

        private void ClampToViewport()
        {
            if (LevelCamera.Instance == null)
                return;

            Rect vp = LevelCamera.Instance.GetWorldViewportRect();
            const float margin = 0.25f;

            Vector3 pos = transform.position;
            Bounds bounds = _boxCollider != null ? _boxCollider.bounds : new Bounds(pos, new Vector3(0.7f, 1f, 0f));
            float minOffsetX = pos.x - bounds.min.x;
            float maxOffsetX = bounds.max.x - pos.x;
            float minOffsetY = pos.y - bounds.min.y;
            float maxOffsetY = bounds.max.y - pos.y;

            float clampedX = Mathf.Clamp(pos.x, vp.xMin + minOffsetX + margin, vp.xMax - maxOffsetX - margin);
            float clampedY = Mathf.Clamp(pos.y, vp.yMin + minOffsetY + margin, vp.yMax - maxOffsetY - margin);
            if (Mathf.Abs(clampedX - pos.x) <= 0.001f && Mathf.Abs(clampedY - pos.y) <= 0.001f)
                return;

            pos.x = clampedX;
            pos.y = clampedY;
            transform.position = pos;

            if (_controller != null && _controller.enabled)
                _controller.SetTransformPosition(pos);
            if (_rb != null)
                _rb.position = (Vector2)pos;
        }

        private NetworkLevelPlayer FindPlayerByClientId(int clientId)
        {
            if (GameLevelManager.Instance == null)
                return null;

            foreach (var p in GameLevelManager.Instance.GetAllPlayers())
            {
                if (p.OwnerClientId == clientId)
                    return p;
            }
            return null;
        }
    }
}
