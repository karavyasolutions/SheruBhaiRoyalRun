using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Drives the shader-side "curved world" bend (Art/Shaders/CurvedWorld.hlsl): the road ahead
    /// sweeps left and right in long, gentle curves as the run goes on, and the world drops away
    /// over the horizon. Visual only: obstacles, coins and the rex stay on the straight gameplay
    /// track, and the bend starts just behind the rex, so timing is never affected.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(90)]
    public sealed class CurvedWorld : MonoBehaviour
    {
        static readonly int BendId = Shader.PropertyToID("_CRD_Bend");

        public WorldScroller scroller;
        [Tooltip("The bend starts at this transform's X (the rex) plus originOffset.")]
        public Transform origin;
        public float originOffset = -1f;
        [Tooltip("Peak sideways curvature (per m²). 0.002 ≈ 20 m sideways at 100 m ahead.")]
        public float sideAmplitude = 0f;
        [Tooltip("Distance (m) of one full left-right-left sweep.")]
        [Min(50f)] public float wavelength = 300f;
        [Tooltip("Downward curvature (per m²): the horizon roll-off.")]
        public float drop = 0f;

        public float CurrentSide { get; private set; }

        void OnEnable() => Apply();
        void OnDisable() => Shader.SetGlobalVector(BendId, Vector4.zero);
        void LateUpdate() => Apply();

        void Apply()
        {
            if (!Application.isPlaying)
            {
                Shader.SetGlobalVector(BendId, Vector4.zero);
                return;
            }
            float d = scroller ? scroller.Distance : 0f;
            float k = 2f * Mathf.PI / wavelength;
            CurrentSide = sideAmplitude * (0.75f * Mathf.Sin(d * k + 0.9f) + 0.25f * Mathf.Sin(d * k * 2.3f + 2.1f));
            float x = (origin ? origin.position.x : 0f) + originOffset;
            Shader.SetGlobalVector(BendId, new Vector4(CurrentSide, drop, x, 0f));
        }
    }
}
