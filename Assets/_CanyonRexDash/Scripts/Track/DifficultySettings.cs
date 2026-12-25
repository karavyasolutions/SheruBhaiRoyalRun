using System;
using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Run pacing (Docs/VisualPlan.md §6): speed ramps on an ease-out curve, the obstacle
    /// pool widens with distance and gap randomness narrows. Everything is a pure function
    /// of the distance travelled, so the planner, the game loop and the tests agree exactly.
    /// </summary>
    [Serializable]
    public sealed class DifficultySettings
    {
        [Header("Speed (m/s)")]
        [Min(1f)] public float startSpeed = 9f;
        [Min(1f)] public float maxSpeed = 20f;
        [Tooltip("Distance over which ~63% of the speed ramp is reached (ease-out).")]
        [Min(1f)] public float speedRampDistance = 1400f;

        [Header("Difficulty")]
        [Tooltip("Distance over which ~63% of the gap tightening is reached.")]
        [Min(1f)] public float difficultyRampDistance = 2000f;
        [Min(5f)] public float firstObstacleDistance = 32f;
        [Tooltip("Minimum time between landing and the next required take-off.")]
        [Min(0.1f)] public float reactionTime = 0.35f;
        [Tooltip("Extra random time added to every gap at the start of a run (min, max seconds).")]
        public Vector2 extraGapEasy = new Vector2(0.55f, 1.6f);
        [Tooltip("Extra random time added to every gap at top difficulty (min, max seconds).")]
        public Vector2 extraGapHard = new Vector2(0.12f, 0.7f);
        [Tooltip("Every obstacle group must leave at least this much take-off timing error on each side (seconds).")]
        [Min(0.01f)] public float minTimingSlack = 0.05f;
        [Tooltip("Vertical safety margin the rex's lowest point must clear above an obstacle hitbox (metres).")]
        [Min(0f)] public float clearance = 0.05f;

        [Header("Unlock distances (m)")]
        public float tallCactusFrom = 100f;
        public float hurdleFrom = 150f;
        public float doubleCactusFrom = 300f;
        public float boulderFrom = 400f;
        public float pairFrom = 550f;
        public float gliderFrom = 800f;
        public float gemFrom = 300f;
        [Tooltip("Tall obstacles that need a double jump.")]
        public float towerFrom = 200f;
        [Tooltip("Crates and barricades made to be shot. Negative = never in this stage.")]
        public float breakableFrom = -1f;

        [Header("Terrain (non-flat road)")]
        [Tooltip("Highest the road rises above the base level, metres. 0 = flat.")]
        [Min(0f)] public float terrainMaxHeight = 2.5f;
        [Tooltip("Steepest average ramp (rise over run). The steepest point of a ramp is 1.5× this.")]
        [Range(0f, 0.6f)] public float terrainMaxSlope = 0.28f;
        [Tooltip("Chance that a gap is lengthened to make room for a hill.")]
        [Range(0f, 1f)] public float hillChance = 0.35f;
        [Tooltip("Extra seconds of open road added for a hill.")]
        [Min(0f)] public float hillExtraTime = 1.2f;
        [Tooltip("Chance that a long enough stretch rolls up and down instead of being a single ramp.")]
        [Range(0f, 1f)] public float rollChance = 0.6f;
        [Tooltip("Flat road at the start of a run, metres.")]
        [Min(0f)] public float flatRunway = 18f;

        [Header("Collectibles")]
        [Range(0f, 1f)] public float coinArcChance = 0.45f;
        [Range(0f, 1f)] public float coinLineChance = 0.35f;
        [Range(0f, 1f)] public float gemChance = 0.08f;
        [Tooltip("Chance that a coin arc or line carries cash, a gold bar or a crown.")]
        [Range(0f, 1f)] public float treasureChance = 0.5f;

        [Header("Power-ups")]
        [Tooltip("Run distance of the earliest power-up, metres. Negative = none.")]
        public float powerUpFrom = 110f;
        [Tooltip("Seconds of running between two power-ups (min, max).")]
        public Vector2 powerUpEvery = new Vector2(11f, 20f);

        public float Speed(float distance) =>
            startSpeed + (maxSpeed - startSpeed) * (1f - Mathf.Exp(-Mathf.Max(0f, distance) / speedRampDistance));

        public float Difficulty01(float distance) =>
            1f - Mathf.Exp(-Mathf.Max(0f, distance) / difficultyRampDistance);
    }

    /// <summary>Analytic shape of a full (held) jump, matching <see cref="RexMotor"/> exactly.</summary>
    public readonly struct JumpProfile
    {
        public readonly float Apex, RiseGravity, FallGravity, JumpVelocity, RiseTime, AirTime;
        /// <summary>Double jump with the second tap at the top of the first: highest point, when it is reached, total air time.</summary>
        public readonly float DoubleApex, DoubleApexTime, DoubleAirTime;
        readonly float _tapApex, _tapApexTime; // the same with two short taps

        public JumpProfile(RexMotorSettings s)
        {
            Apex = s.maxJumpHeight;
            RiseGravity = s.riseGravity;
            FallGravity = s.FallGravity;
            JumpVelocity = s.JumpVelocity;
            RiseTime = JumpVelocity / RiseGravity;
            AirTime = s.FullJumpAirTime;
            float second = Mathf.Sqrt(2f * s.airJumpHeight / s.riseGravity);
            DoubleApex = s.maxJumpHeight + s.airJumpHeight;
            DoubleApexTime = RiseTime + second;
            DoubleAirTime = DoubleApexTime + Mathf.Sqrt(2f * DoubleApex / FallGravity);
            _tapApex = s.minJumpHeight + s.airJumpHeight;
            _tapApexTime = Mathf.Sqrt(2f * s.minJumpHeight / s.riseGravity) + second;
        }

        /// <summary>Height of the feet <paramref name="t"/> seconds after take-off.</summary>
        public float HeightAt(float t)
        {
            if (t <= 0f || t >= AirTime) return 0f;
            if (t <= RiseTime) return JumpVelocity * t - 0.5f * RiseGravity * t * t;
            float f = t - RiseTime;
            return Mathf.Max(0f, Apex - 0.5f * FallGravity * f * f);
        }

        /// <summary>Feet height during a double jump, <paramref name="t"/> seconds after take-off.</summary>
        public float DoubleHeightAt(float t)
        {
            if (t <= RiseTime) return HeightAt(t);
            float u = t - DoubleApexTime;
            return Mathf.Max(0f, DoubleApex - 0.5f * (u < 0f ? RiseGravity : FallGravity) * u * u);
        }

        /// <summary>Seconds after take-off between which every double jump, long presses or short taps, is above height h.</summary>
        public bool DoubleWindow(float h, out float from, out float to)
        {
            from = to = 0f;
            if (h >= _tapApex || h >= DoubleApex) return false;
            from = Mathf.Max(DoubleApexTime - Mathf.Sqrt(2f * (DoubleApex - h) / RiseGravity), _tapApexTime - Mathf.Sqrt(2f * (_tapApex - h) / RiseGravity));
            to = Mathf.Min(DoubleApexTime + Mathf.Sqrt(2f * (DoubleApex - h) / FallGravity), _tapApexTime + Mathf.Sqrt(2f * (_tapApex - h) / FallGravity));
            return to > from;
        }

        /// <summary>Time spent above height h before (rise) and after (fall) the apex.</summary>
        public void TimeAbove(float h, out float beforeApex, out float afterApex)
        {
            float d = Apex - h;
            if (d <= 0f) { beforeApex = afterApex = 0f; return; }
            beforeApex = Mathf.Sqrt(2f * d / RiseGravity);
            afterApex = Mathf.Sqrt(2f * d / FallGravity);
        }
    }
}
