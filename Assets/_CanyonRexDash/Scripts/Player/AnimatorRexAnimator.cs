using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Drop-in presentation for an imported, rigged rex model. Feeds the Animator Controller
    /// with the parameters below; build the controller's states (Idle, Run, Jump, Fall, Land,
    /// Hit, Victory, GameOver) with short (0.08–0.15 s) cross-fades and drive transitions from
    /// the "State" integer (values match <see cref="RexState"/>).
    ///
    /// Parameters: int State, float VerticalSpeed, float RunSpeed (0–1), trigger StateChanged.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class AnimatorRexAnimator : MonoBehaviour, IRexAnimator
    {
        static readonly int StateId = Animator.StringToHash("State");
        static readonly int VerticalSpeedId = Animator.StringToHash("VerticalSpeed");
        static readonly int RunSpeedId = Animator.StringToHash("RunSpeed");
        static readonly int StateChangedId = Animator.StringToHash("StateChanged");

        [Tooltip("Optional secondary-motion chains on the model's tail/scarf bones.")]
        public SpringChain tailChain;
        public SpringChain scarfChain;

        Animator _animator;

        void Awake() => _animator = GetComponent<Animator>();

        public void OnStateChanged(RexState from, RexState to)
        {
            _animator.SetInteger(StateId, (int)to);
            _animator.SetTrigger(StateChangedId);
        }

        public void Tick(in RexAnimContext c)
        {
            _animator.SetFloat(VerticalSpeedId, c.VerticalVelocity);
            _animator.SetFloat(RunSpeedId, c.RunSpeed01);
            if (scarfChain) scarfChain.bendDegrees = -45f * c.RunSpeed01 + c.VerticalVelocity * 2f;
            if (tailChain) tailChain.bendDegrees = c.State == RexState.Fall ? -12f : 0f;
        }

        public void ResetPose()
        {
            _animator.Rebind();
            _animator.Update(0f);
            _animator.SetInteger(StateId, (int)RexState.Idle);
            if (tailChain) tailChain.Snap();
            if (scarfChain) scarfChain.Snap();
        }
    }
}
