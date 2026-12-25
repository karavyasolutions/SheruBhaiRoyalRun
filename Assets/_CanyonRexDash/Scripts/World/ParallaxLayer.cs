using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// One endlessly looping scenery layer. Its direct children are equal-width segments laid
    /// side by side along X; when a segment leaves the left edge of the view it jumps exactly
    /// (count × width) to the right, so the loop has no gaps and no drift.
    ///
    /// <see cref="screenSpeed"/> is the layer's on-screen speed relative to the ground
    /// (Docs/VisualPlan.md §5: mountains 0.10, clouds 0.15, hills 0.30, trees 0.50,
    /// ground 1.0, foreground 1.10). Because the camera is perspective, the world-space speed
    /// is derived from the layer's depth so the on-screen ratio matches the table exactly.
    /// </summary>
    public sealed class ParallaxLayer : MonoBehaviour
    {
        public WorldScroller scroller;
        [Tooltip("On-screen speed relative to the ground layer (1 = ground).")]
        [Min(0f)] public float screenSpeed = 1f;
        [Tooltip("Width of every child segment, metres.")]
        [Min(0.1f)] public float segmentWidth = 20f;
        [Tooltip("Extra constant drift, m/s (e.g. clouds moving on their own).")]
        public float drift;
        [Tooltip("How far behind this layer's origin its content reaches (z). Segments are only recycled once invisible at that depth, where the view is widest.")]
        [Min(0f)] public float depthExtent;
        [Tooltip("Chase-camera mode (camera behind the rex, looking along +X): screenSpeed is used directly as the world-speed factor and segments recycle once they are this far behind the camera.")]
        public bool chase;
        [Min(0f)] public float recycleBehind = 14f;

        Transform _cam;
        Camera _camera;
        Transform[] _segments;
        float _worldFactor = 1f;

        public float WorldFactor => _worldFactor;

        void Awake()
        {
            _segments = new Transform[transform.childCount];
            for (int i = 0; i < _segments.Length; i++) _segments[i] = transform.GetChild(i);
        }

        void Start()
        {
            _camera = Camera.main;
            if (_camera) _cam = _camera.transform;
            RecomputeFactor();
        }

        /// <summary>Call if the camera's depth changes significantly.</summary>
        public void RecomputeFactor()
        {
            if (chase || !_cam || !scroller) { _worldFactor = screenSpeed; return; }
            float camZ = _cam.position.z;
            float groundDist = Mathf.Max(0.01f, scroller.trackZ - camZ);
            float layerDist = Mathf.Max(0.01f, transform.position.z - camZ);
            _worldFactor = screenSpeed * layerDist / groundDist;
        }

        void LateUpdate()
        {
            if (_segments == null || _segments.Length == 0) return;
            float dt = FrameStep.Delta;
            float dx = (scroller ? scroller.Speed * _worldFactor : 0f) + drift;
            dx *= dt;
            if (dx == 0f) return;

            float total = _segments.Length * segmentWidth;
            float leftEdge = LeftVisibleEdge() - segmentWidth * 0.5f;
            for (int i = 0; i < _segments.Length; i++)
            {
                var t = _segments[i];
                var p = t.localPosition;
                p.x -= dx;
                // Convert to world X for the visibility test (layers are unrotated/unscaled on X).
                float worldX = transform.position.x + p.x;
                if (worldX < leftEdge) p.x += total;
                t.localPosition = p;
            }
        }

        float LeftVisibleEdge()
        {
            if (!_cam) return transform.position.x - segmentWidth;
            if (chase) return _cam.position.x - recycleBehind;
            var cam = _camera;
            float dist = Mathf.Max(0.01f, transform.position.z + depthExtent - _cam.position.z);
            float halfH = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * dist;
            float halfW = halfH * cam.aspect;
            return _cam.position.x - halfW;
        }
    }
}
