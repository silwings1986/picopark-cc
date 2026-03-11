using System.Reflection;
using MoreMountains.CorgiEngine;
using UnityEngine;

namespace Game
{
    public class RuntimeInputAutomation : MonoBehaviour
    {
        [SerializeField] private bool _active;
        [SerializeField] private Vector2 _primaryMovement;
        [SerializeField] private bool _requestJump;
        [SerializeField] private float _jumpHoldSeconds = 0.12f;

        private static readonly FieldInfo PrimaryMovementField =
            typeof(InputManager).GetField("_primaryMovement", BindingFlags.Instance | BindingFlags.NonPublic);

        private float _jumpUntilTime = -1f;
        private bool _jumpPressed;
        private bool _restoredInputDetection = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (FindObjectOfType<RuntimeInputAutomation>() != null)
                return;

            var go = new GameObject("RuntimeInputAutomation");
            DontDestroyOnLoad(go);
            go.AddComponent<RuntimeInputAutomation>();
        }

        private void Update()
        {
            InputManager input = InputManager.Instance;
            if (input == null)
                return;

            if (_active)
            {
                input.InputDetectionActive = false;
                ApplyMovement(input, _primaryMovement);
                ApplyJump(input);
                _restoredInputDetection = false;
                return;
            }

            if (!_restoredInputDetection)
            {
                RestoreInput(input);
            }
        }

        private void OnDisable()
        {
            RestoreInput();
        }

        private void OnDestroy()
        {
            RestoreInput();
        }

        private void OnApplicationQuit()
        {
            RestoreInput();
        }

        private void ApplyJump(InputManager input)
        {
            if (_requestJump)
            {
                _requestJump = false;
                _jumpUntilTime = Time.unscaledTime + Mathf.Max(0.02f, _jumpHoldSeconds);
            }

            bool shouldHoldJump = Time.unscaledTime < _jumpUntilTime;
            if (shouldHoldJump)
            {
                if (!_jumpPressed)
                {
                    input.JumpButtonDown();
                    _jumpPressed = true;
                }
                else
                {
                    input.JumpButtonPressed();
                }
            }
            else
            {
                ReleaseJump(input);
            }
        }

        private void ReleaseJump(InputManager input)
        {
            _jumpUntilTime = -1f;
            if (!_jumpPressed)
                return;

            input.JumpButtonUp();
            _jumpPressed = false;
        }

        private static void ApplyMovement(InputManager input, Vector2 movement)
        {
            PrimaryMovementField?.SetValue(input, movement);
        }

        private void RestoreInput()
        {
            RestoreInput(InputManager.Instance);
        }

        private void RestoreInput(InputManager input)
        {
            if (input == null)
                return;

            _active = false;
            _primaryMovement = Vector2.zero;
            _requestJump = false;
            ApplyMovement(input, Vector2.zero);
            ReleaseJump(input);
            input.InputDetectionActive = true;
            _restoredInputDetection = true;
        }
    }
}
