namespace CanyonRexDash
{
    /// <summary>Everything a character presentation needs for one frame. Read-only.</summary>
    public readonly struct RexAnimContext
    {
        public readonly RexState State;
        public readonly float TimeInState;
        public readonly float Height;
        public readonly float VerticalVelocity;
        /// <summary>World run speed normalised against the reference speed (0 = standing, 1 = top speed).</summary>
        public readonly float RunSpeed01;
        public readonly float DeltaTime;
        /// <summary>Seconds until touchdown while in the air, otherwise 0.</summary>
        public readonly float TimeToLand;

        public RexAnimContext(RexState state, float timeInState, float height, float verticalVelocity,
            float runSpeed01, float deltaTime, float timeToLand = 0f)
        {
            State = state;
            TimeInState = timeInState;
            Height = height;
            VerticalVelocity = verticalVelocity;
            RunSpeed01 = runSpeed01;
            DeltaTime = deltaTime;
            TimeToLand = timeToLand;
        }
    }

    /// <summary>
    /// Presentation layer for the rex. Implemented by ProceduralRexAnimator (placeholder rig)
    /// and AnimatorRexAnimator (imported rigged model + Animator Controller).
    /// </summary>
    public interface IRexAnimator
    {
        void OnStateChanged(RexState from, RexState to);
        void Tick(in RexAnimContext ctx);
        void ResetPose();
    }
}
