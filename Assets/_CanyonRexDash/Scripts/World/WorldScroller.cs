using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Single source of truth for how fast the world moves past the (stationary) rex and how
    /// far it has travelled. Every scrolling system reads <see cref="Speed"/>; nothing else
    /// integrates its own speed. Runs before everything that reads it.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class WorldScroller : MonoBehaviour
    {
        [Tooltip("Acceleration towards TargetSpeed, m/s².")]
        [Min(0.1f)] public float acceleration = 18f;
        [Tooltip("Deceleration when stopping (e.g. after a hit), m/s².")]
        [Min(0.1f)] public float braking = 40f;
        [Tooltip("World z of the running track (where the rex and obstacles are). Parallax depth is measured from here.")]
        public float trackZ;

        public float TargetSpeed { get; set; }
        public float Speed { get; private set; }
        /// <summary>Metres travelled since the last ResetRun.</summary>
        public float Distance { get; private set; }
        /// <summary>Metres scrolled in the current frame.</summary>
        public float FrameDelta { get; private set; }

        public void ResetRun()
        {
            Distance = 0f;
            Speed = 0f;
            TargetSpeed = 0f;
        }

        /// <summary>
        /// Impact: the world instantly bounces back towards the camera-left at
        /// <paramref name="backSpeed"/> and then settles to a stop (TargetSpeed = 0).
        /// </summary>
        public void Knockback(float backSpeed)
        {
            Speed = -Mathf.Abs(backSpeed);
            TargetSpeed = 0f;
        }

        /// <summary>He ran into something and goes on: nearly all speed is gone and comes back within a moment.</summary>
        public void Stall(float keep) => Speed *= Mathf.Clamp01(keep);

        /// <summary>Jump the travelled distance (debug / time-of-day preview).</summary>
        public void AddDistance(float metres) => Distance += metres;

        void Update()
        {
            float dt = FrameStep.Delta;
            float rate = TargetSpeed >= Speed ? acceleration : braking;
            Speed = Mathf.MoveTowards(Speed, TargetSpeed, rate * dt);
            FrameDelta = Speed * dt;
            Distance += FrameDelta;
        }
    }
}
