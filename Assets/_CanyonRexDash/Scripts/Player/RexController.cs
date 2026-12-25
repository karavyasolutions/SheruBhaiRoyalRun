using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace CanyonRexDash
{
    /// <summary>
    /// The player character. Owns jump physics (RexMotor) and the presentation state machine
    /// (RexStateMachine), reads input, and fans events out to presentation components.
    /// The rex never moves horizontally — the world scrolls past at <see cref="WorldSpeed"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RexController : MonoBehaviour
    {
        [Header("Physics")]
        [SerializeField] RexMotorSettings motor = new RexMotorSettings();
        public float groundY;
        [Tooltip("Gameplay hitbox (capsule), smaller than the body for fairness. Used by TrackSpawner.")]
        public RexHitbox hitbox = RexHitbox.Default;

        [Header("Speed")]
        [Tooltip("Current world scroll speed, m/s. Set by the game loop.")]
        [SerializeField] float worldSpeed;
        [Tooltip("World speed that counts as a full sprint for animation purposes.")]
        [Min(0.1f)] public float referenceSpeed = 18f;
        [Tooltip("Landing speed (m/s) that counts as the hardest landing for FX.")]
        [Min(0.1f)] public float hardLandingSpeed = 22f;

        [Header("Input")]
        [Tooltip("Optional. If empty, a Jump action is created (Space / Up / W / gamepad South / tap / click).")]
        [SerializeField] InputActionReference jumpActionReference;

        [Header("Presentation")]
        [Tooltip("Component implementing IRexAnimator (ProceduralRexAnimator or AnimatorRexAnimator).")]
        [SerializeField] MonoBehaviour animatorBehaviour;
        [SerializeField] RexSquash squash;
        [SerializeField] RexFlash flash;
        [SerializeField] BlobShadow blobShadow;
        [SerializeField] RexDustFx dustFx;

        public event Action Jumped;
        /// <summary>Impact strength 0–1.</summary>
        public event Action<float> Landed;
        public event Action<RexState, RexState> StateChanged;
        /// <summary>After a crash: he has landed on the road.</summary>
        public event Action FellDown;

        public RexMotorSettings MotorSettings => motor;
        public RexState State => _sm.State;
        public float Height => _motor.Height;
        public bool IsGrounded => _motor.IsGrounded;
        /// <summary>During Jumped: this is the second jump, started in the air.</summary>
        public bool JustAirJumped => _motor.JustAirJumped;
        public bool IsDefeated => _sm.IsDefeated;
        public float WorldSpeed { get => worldSpeed; set => worldSpeed = Mathf.Max(0f, value); }

        /// <summary>When false, jump input is ignored (menus, pause, UI presses).</summary>
        [NonSerialized] public bool InputEnabled = true;

        /// <summary>
        /// Optional: returns true if a screen position is over an on-screen button (e.g. pause),
        /// so pressing that button never also makes the rex jump.
        /// </summary>
        public static Func<Vector2, bool> PointerGuard;

        RexMotor _motor;
        RexStateMachine _sm;
        IRexAnimator _anim;
        InputAction _jump, _touch;
        TouchControl _finger; // the one that jumped last
        int _fingerId;
        bool _touched;
        bool _ownsAction;

        void Awake()
        {
            _motor = new RexMotor(motor);
            _sm = new RexStateMachine();
            _sm.Changed += OnStateChanged;
            _anim = animatorBehaviour ? animatorBehaviour as IRexAnimator : null;
            if (animatorBehaviour && _anim == null)
                Debug.LogError($"{animatorBehaviour.GetType().Name} does not implement IRexAnimator.", this);

            if (_anim is HumanRunAnimator human) human.SeatHit += OnSeatHit;

            if (jumpActionReference) _jump = jumpActionReference.action;
            else
            {
                _jump = new InputAction("Jump", InputActionType.Button);
                _jump.AddBinding("<Keyboard>/space");
                _jump.AddBinding("<Keyboard>/upArrow");
                _jump.AddBinding("<Keyboard>/w");
                _jump.AddBinding("<Gamepad>/buttonSouth");
                _jump.AddBinding("<Mouse>/leftButton");
                _jump.AddBinding("<Pen>/tip");
                _ownsAction = true;
                // Every finger can jump, also while another one holds the shoot button.
                _touch = new InputAction("JumpTouch", InputActionType.PassThrough, "<Touchscreen>/touch*/press");
                _touch.performed += OnTouch;
            }
        }

        void OnTouch(InputAction.CallbackContext c)
        {
            if (c.ReadValue<float>() < 0.5f || !(c.control.parent is TouchControl finger)) return;
            if (PointerGuard != null && PointerGuard(finger.position.ReadValue())) return;
            _finger = finger;
            _fingerId = finger.touchId.ReadValue(); // the same slot may later hold another finger
            _touched = true;
        }

        void OnEnable() { _jump?.Enable(); _touch?.Enable(); }

        void OnDisable()
        {
            if (_ownsAction) _jump?.Disable();
            _touch?.Disable();
        }

        void OnDestroy()
        {
            if (_ownsAction) _jump?.Dispose();
            _touch?.Dispose();
        }

        void Start() => ResetRex();

        // ---------------------------------------------------------------- commands

        /// <summary>Back to idle on the ground with a clean pose.</summary>
        public void ResetRex()
        {
            _motor.Reset();
            _sm.Reset();
            _queuedPress = _queuedHold = false;
            ApplyHeight();
            if (squash) squash.ResetScale();
            if (dustFx) dustFx.ResetTrail();
            _anim?.ResetPose();
        }

        public void StartRun() => _sm.StartRun();

        public void Hit()
        {
            if (_sm.IsDefeated) return;
            _sm.TriggerHit();
            if (squash) squash.Hit();
            if (flash) flash.Flash();
        }

        public bool Celebrate() => _sm.TriggerVictory();

        /// <summary>
        /// Jump without the input device (on-screen button, tutorial, tests).
        /// <paramref name="fullHeight"/> = treat it as held until landing; otherwise it is a tap.
        /// </summary>
        public void PressJump(bool fullHeight = false)
        {
            _queuedPress = true;
            _queuedHold = fullHeight;
        }

        // ---------------------------------------------------------------- loop

        bool _queuedPress;
        bool _queuedHold;

        void Update()
        {
            float dt = FrameStep.Delta;
            bool acceptInput = InputEnabled && _jump != null;
            bool pressed = acceptInput && _jump.WasPressedThisFrame();
            if (pressed && PointerGuard != null)
            {
                var ptr = Pointer.current;
                if (ptr != null && ptr.press.wasPressedThisFrame && PointerGuard(ptr.position.ReadValue())) pressed = false;
            }
            pressed |= _queuedPress || (acceptInput && _touched);
            _touched = false;
            bool held = (acceptInput && (_jump.IsPressed() || (_finger != null && _finger.press.isPressed && _finger.touchId.ReadValue() == _fingerId))) || _queuedHold;
            _queuedPress = false;
            if (_motor.JustLanded) _queuedHold = false;

            _motor.Step(dt, pressed, held, _sm.CanJump);
            _sm.Tick(dt, _motor);
            ApplyHeight();

            if (_motor.JustJumped)
            {
                if (squash) squash.JumpTakeoff();
                if (dustFx) dustFx.EmitTakeoff(_motor.JustAirJumped ? transform.position : FeetPosition, worldSpeed);
                Jumped?.Invoke();
            }
            if (_motor.JustLanded)
            {
                float impact = Mathf.Clamp01(_motor.LastImpactSpeed / hardLandingSpeed);
                if (squash) squash.Land(impact);
                if (dustFx) dustFx.EmitLanding(FeetPosition, worldSpeed, impact);
                if (dustFx) dustFx.ResetTrail();
                Landed?.Invoke(impact);
            }
            if (!_motor.IsGrounded) dustFx?.TickTrail(dt, worldSpeed);

            if (squash) squash.SetAirborneVelocity(_motor.VerticalVelocity, _motor.IsGrounded);
            if (blobShadow) blobShadow.SetHeight(_motor.Height);

            float speed01 = _sm.IsRunning ? Mathf.Clamp01(worldSpeed / referenceSpeed) : 0f;
            _anim?.Tick(new RexAnimContext(_sm.State, _sm.TimeInState, _motor.Height,
                _motor.VerticalVelocity, speed01, dt, _motor.TimeToLand));
        }

        Vector3 FeetPosition
        {
            get { var p = transform.position; return new Vector3(p.x, groundY, p.z); }
        }

        void ApplyHeight()
        {
            var p = transform.position;
            transform.position = new Vector3(p.x, groundY + _motor.Height, p.z);
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            var p = transform.position;
            float x = p.x + hitbox.centerX;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(new Vector3(x, p.y + hitbox.bottom + hitbox.radius, p.z), hitbox.radius);
            Gizmos.DrawWireSphere(new Vector3(x, p.y + hitbox.top - hitbox.radius, p.z), hitbox.radius);
        }
#endif

        void OnSeatHit()
        {
            if (dustFx) { dustFx.EmitLanding(FeetPosition, 0f, 1f); dustFx.EmitTakeoff(FeetPosition + new Vector3(-0.4f, 0f, 0f), 0f); }
            FellDown?.Invoke();
        }

        void OnStateChanged(RexState from, RexState to)
        {
            _anim?.OnStateChanged(from, to);
            StateChanged?.Invoke(from, to);
        }
    }
}
