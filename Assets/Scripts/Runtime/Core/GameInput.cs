using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace HowToVibeCoder.Core
{
    /// <summary>
    /// Unity 6 unified input wrapper supporting both the new Input System package
    /// and legacy Input Manager seamlessly without runtime InvalidOperationException.
    /// </summary>
    public static class GameInput
    {
        // Closing with Escape must not also pause or dismiss the screen underneath.
        private static bool ConsoleCapturesInput => DeveloperConsoleController.IsOpen ||
            DeveloperConsoleController.IsFloorChangePending ||
            DeveloperConsoleController.InputTransitionFrame == Time.frameCount;

        private const float MaxWheelSteps = 4f;
        private const double WheelBufferSeconds = 0.18;
        private static int _wheelFrame = -1;
        private static float _wheelPending;
        private static float _wheelStep;
        private static double _lastScrollTime;

#if ENABLE_INPUT_SYSTEM
        private static InputActionAsset _movementAsset;
        private static InputAction _moveAction;
#endif

        public static Vector2 MoveAxis
        {
            get
            {
                if (ConsoleCapturesInput) return Vector2.zero;
#if ENABLE_INPUT_SYSTEM
                var actions = InputSystem.actions;
                if (!ReferenceEquals(actions, _movementAsset))
                {
                    _movementAsset = actions;
                    _moveAction = actions != null ? actions.FindAction("Player/Move") : null;
                }

                // Read the configured action, even when disabled or explicitly unbound.
                // Only projects without a Move action use the original keyboard fallback.
                if (actions != null && _moveAction != null)
                {
                    if (_moveAction.activeValueType != typeof(Vector2)) return Vector2.zero;
                    return Vector2.ClampMagnitude(_moveAction.ReadValue<Vector2>(), 1f);
                }

                var kb = Keyboard.current;
                if (kb == null) return Vector2.zero;
                float x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f) -
                          (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                float y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f) -
                          (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
                Vector2 v = new Vector2(x, y);
                return v.sqrMagnitude > 1f ? v.normalized : v;
#else
                Vector2 v = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
                return v.sqrMagnitude > 1f ? v.normalized : v;
#endif
            }
        }

        public static Vector2 MouseDelta
        {
            get
            {
                if (ConsoleCapturesInput) return Vector2.zero;
#if ENABLE_INPUT_SYSTEM
                var m = Mouse.current;
                return m != null ? m.delta.ReadValue() * 0.1f : Vector2.zero;
#else
                return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
#endif
            }
        }

        public static void ClearScrollWheel()
        {
            _wheelPending = 0f;
            _wheelStep = 0f;
        }

        public static float MouseScrollY
        {
            get
            {
                int frame = Time.frameCount;
                var game = GameStateManager.Instance;
                if (ConsoleCapturesInput || (game != null && (game.CurrentScreen != GameScreen.Playing ||
                    game.ScreenChangedFrame == frame)) || HowToVibeCoder.Floor2.VibeCodePromptSystem.ClosedFrame == frame)
                {
                    _wheelFrame = frame;
                    _wheelPending = _wheelStep = 0f;
                    return 0f;
                }
                if (_wheelFrame == frame) return _wheelStep;

#if ENABLE_INPUT_SYSTEM
                var m = Mouse.current;
                float delta = m != null ? m.scroll.ReadValue().y : 0f;
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
                // Input System already normalizes a Windows wheel tick unless explicitly opted out.
                if (InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange)
                    delta /= 120f;
#endif
#else
                float delta = Input.mouseScrollDelta.y;
#endif
                double now = Time.unscaledTimeAsDouble;
                // The hotbar advances once per frame. Keep fine-wheel fractions and fast detents,
                // but never replay the old direction or a gesture from before a menu/carry lock.
                if (_wheelFrame != frame - 1 || now - _lastScrollTime > WheelBufferSeconds ||
                    delta * _wheelPending < 0f)
                    _wheelPending = 0f;
                _wheelFrame = frame;
                if (delta != 0f) _lastScrollTime = now;
                _wheelPending = Mathf.Clamp(_wheelPending + delta, -MaxWheelSteps, MaxWheelSteps);
                _wheelStep = Mathf.Abs(_wheelPending) >= 1f ? Mathf.Sign(_wheelPending) : 0f;
                _wheelPending -= _wheelStep;
                return _wheelStep;
            }
        }

        public static Vector2 MousePosition
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = Mouse.current;
                return m != null ? m.position.ReadValue() : Vector2.zero;
#else
                return Input.mousePosition;
#endif
            }
        }

        public static bool GetMouseButton(int button)
        {
            if (ConsoleCapturesInput) return false;
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            if (m == null) return false;
            return button switch
            {
                0 => m.leftButton.isPressed,
                1 => m.rightButton.isPressed,
                2 => m.middleButton.isPressed,
                _ => false
            };
#else
            return Input.GetMouseButton(button);
#endif
        }

        public static bool GetMouseButtonDown(int button)
        {
            if (ConsoleCapturesInput) return false;
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            if (m == null) return false;
            return button switch
            {
                0 => m.leftButton.wasPressedThisFrame,
                1 => m.rightButton.wasPressedThisFrame,
                2 => m.middleButton.wasPressedThisFrame,
                _ => false
            };
#else
            return Input.GetMouseButtonDown(button);
#endif
        }

        public static bool GetKey(KeyCode code)
        {
            if (ConsoleCapturesInput) return false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            var key = ToInputSystemKey(code);
            return key != Key.None && kb[key].isPressed;
#else
            return Input.GetKey(code);
#endif
        }

        public static bool GetKeyDown(KeyCode code)
        {
            if (ConsoleCapturesInput || !GetRawKeyDown(code)) return false;
            // An explicit weapon selection takes precedence over leftover wheel detents.
            if (code == KeyCode.Q || (code >= KeyCode.Alpha0 && code <= KeyCode.Alpha5) ||
                (code >= KeyCode.Keypad0 && code <= KeyCode.Keypad5))
                _wheelPending = 0f;
            return true;
        }

        // The console itself still needs its toggle, history and editing keys while it owns input.
        internal static bool GetRawKeyDown(KeyCode code)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            var key = ToInputSystemKey(code);
            return key != Key.None && kb[key].wasPressedThisFrame;
#else
            return Input.GetKeyDown(code);
#endif
        }

#if ENABLE_INPUT_SYSTEM
        private static Key ToInputSystemKey(KeyCode code)
        {
            return code switch
            {
                KeyCode.A => Key.A,
                KeyCode.B => Key.B,
                KeyCode.C => Key.C,
                KeyCode.D => Key.D,
                KeyCode.E => Key.E,
                KeyCode.F => Key.F,
                KeyCode.G => Key.G,
                KeyCode.H => Key.H,
                KeyCode.I => Key.I,
                KeyCode.J => Key.J,
                KeyCode.K => Key.K,
                KeyCode.L => Key.L,
                KeyCode.M => Key.M,
                KeyCode.N => Key.N,
                KeyCode.O => Key.O,
                KeyCode.P => Key.P,
                KeyCode.Q => Key.Q,
                KeyCode.R => Key.R,
                KeyCode.S => Key.S,
                KeyCode.T => Key.T,
                KeyCode.U => Key.U,
                KeyCode.V => Key.V,
                KeyCode.W => Key.W,
                KeyCode.X => Key.X,
                KeyCode.Y => Key.Y,
                KeyCode.Z => Key.Z,
                KeyCode.Alpha0 => Key.Digit0,
                KeyCode.Alpha1 => Key.Digit1,
                KeyCode.Alpha2 => Key.Digit2,
                KeyCode.Alpha3 => Key.Digit3,
                KeyCode.Alpha4 => Key.Digit4,
                KeyCode.Alpha5 => Key.Digit5,
                KeyCode.Alpha6 => Key.Digit6,
                KeyCode.Alpha7 => Key.Digit7,
                KeyCode.Alpha8 => Key.Digit8,
                KeyCode.Alpha9 => Key.Digit9,
                KeyCode.Keypad0 => Key.Numpad0,
                KeyCode.Keypad1 => Key.Numpad1,
                KeyCode.Keypad2 => Key.Numpad2,
                KeyCode.Keypad3 => Key.Numpad3,
                KeyCode.Keypad4 => Key.Numpad4,
                KeyCode.Keypad5 => Key.Numpad5,
                KeyCode.Keypad6 => Key.Numpad6,
                KeyCode.Keypad7 => Key.Numpad7,
                KeyCode.Keypad8 => Key.Numpad8,
                KeyCode.Keypad9 => Key.Numpad9,
                KeyCode.Backspace => Key.Backspace,
                KeyCode.Space => Key.Space,
                KeyCode.Escape => Key.Escape,
                KeyCode.BackQuote => Key.Backquote,
                KeyCode.Return => Key.Enter,
                KeyCode.KeypadEnter => Key.NumpadEnter,
                KeyCode.Tab => Key.Tab,
                KeyCode.LeftShift => Key.LeftShift,
                KeyCode.RightShift => Key.RightShift,
                KeyCode.LeftControl => Key.LeftCtrl,
                KeyCode.RightControl => Key.RightCtrl,
                KeyCode.LeftArrow => Key.LeftArrow,
                KeyCode.RightArrow => Key.RightArrow,
                KeyCode.UpArrow => Key.UpArrow,
                KeyCode.DownArrow => Key.DownArrow,
                KeyCode.F1 => Key.F1,
                KeyCode.F2 => Key.F2,
                KeyCode.F3 => Key.F3,
                KeyCode.F5 => Key.F5,
                KeyCode.F9 => Key.F9,
                _ => Key.None
            };
        }
#endif
    }
}
