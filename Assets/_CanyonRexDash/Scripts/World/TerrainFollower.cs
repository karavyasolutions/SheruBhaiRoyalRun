using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Keeps the rex on the (non-flat) road: sets its ground height from the planned terrain
    /// before RexController moves, and leans it into slopes while running.
    /// </summary>
    [DefaultExecutionOrder(-60)] // after WorldScroller (-100), before RexController (0)
    public sealed class TerrainFollower : MonoBehaviour
    {
        public RexController rex;
        public TrackSpawner spawner;
        public WorldScroller scroller;
        [Range(0f, 45f)] public float maxLean = 9f; // people stay close to upright on a slope
        [Min(0.1f)] public float leanSharpness = 10f;

        float _lean;

        void Update()
        {
            if (!rex || !spawner || !scroller || spawner.Planner == null) return;
            float d = scroller.Distance;
            rex.groundY = spawner.GroundHeightAt(d);
            float target = rex.IsGrounded
                ? Mathf.Clamp(Mathf.Atan(spawner.Terrain.SlopeAt(d)) * Mathf.Rad2Deg, -maxLean, maxLean)
                : 0f;
            _lean = Mathf.Lerp(_lean, target, 1f - Mathf.Exp(-leanSharpness * FrameStep.Delta));
            rex.transform.rotation = Quaternion.Euler(0f, 0f, _lean);
        }
    }
}
