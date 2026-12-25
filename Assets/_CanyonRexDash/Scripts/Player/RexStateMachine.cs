using System;

namespace CanyonRexDash
{
    public enum RexState
    {
        Idle = 0,
        Run = 1,
        Jump = 2,
        Fall = 3,
        Land = 4,
        Hit = 5,
        Victory = 6,
        GameOver = 7,
    }

    /// <summary>
    /// Pure character state machine. Gameplay owns physics (RexMotor); this class only
    /// decides which presentation state is active, so animation never gates input.
    /// </summary>
    public sealed class RexStateMachine
    {
        public float LandDuration = 0.14f;
        public float HitDuration = 0.45f;
        public float VictoryDuration = 1.2f;

        public RexState State { get; private set; } = RexState.Idle;
        public RexState PreviousState { get; private set; } = RexState.Idle;
        public float TimeInState { get; private set; }
        public bool IsRunning { get; private set; }

        /// <summary>(from, to). Subscribe once; invoked synchronously on every change.</summary>
        public event Action<RexState, RexState> Changed;

        public bool IsDefeated => State == RexState.Hit || State == RexState.GameOver;
        public bool CanJump => IsRunning && !IsDefeated;

        public void Reset()
        {
            IsRunning = false;
            Set(RexState.Idle);
        }

        public void StartRun()
        {
            if (IsDefeated) return;
            IsRunning = true;
            if (State == RexState.Idle) Set(RexState.Run);
        }

        public void TriggerHit()
        {
            if (IsDefeated) return;
            Set(RexState.Hit);
        }

        /// <summary>Milestone/new-record celebration. Only starts on the ground while running.</summary>
        public bool TriggerVictory()
        {
            if (State != RexState.Run) return false;
            Set(RexState.Victory);
            return true;
        }

        public void Tick(float dt, RexMotor motor)
        {
            TimeInState += dt;

            switch (State)
            {
                case RexState.Hit:
                    if (TimeInState >= HitDuration) { IsRunning = false; Set(RexState.GameOver); }
                    return;
                case RexState.GameOver:
                    return;
            }

            if (motor.JustJumped) { Set(RexState.Jump); return; }
            if (motor.JustLanded) { Set(RexState.Land); return; }

            if (!motor.IsGrounded)
            {
                if (State != RexState.Fall && motor.VerticalVelocity < 0f) Set(RexState.Fall);
                return;
            }

            switch (State)
            {
                case RexState.Land:
                    if (TimeInState >= LandDuration) Set(IsRunning ? RexState.Run : RexState.Idle);
                    break;
                case RexState.Victory:
                    if (TimeInState >= VictoryDuration) Set(IsRunning ? RexState.Run : RexState.Idle);
                    break;
                case RexState.Jump:
                case RexState.Fall:
                    // Grounded without a landing event (e.g. after Reset) — recover.
                    Set(IsRunning ? RexState.Run : RexState.Idle);
                    break;
            }
        }

        void Set(RexState next)
        {
            var prev = State;
            PreviousState = prev;
            State = next;
            TimeInState = 0f;
            Changed?.Invoke(prev, next);
        }
    }
}
