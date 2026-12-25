using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CanyonRexDash
{
    /// <summary>
    /// Bends the scrolling ground tiles to the planned road height: the running strip follows
    /// the terrain exactly, with an embankment sloping down towards the camera and a gentler
    /// slope behind, so the road reads as a raised, winding causeway. A tile is re-shaped only
    /// when it is recycled to the far right, a slice per frame, so no single frame is held up.
    /// Attach to the ground ParallaxLayer (screen speed 1, at the track depth).
    /// </summary>
    [DefaultExecutionOrder(100)] // after ParallaxLayer.LateUpdate has recycled segments
    public sealed class GroundDeformer : MonoBehaviour
    {
        public TrackSpawner spawner;
        public WorldScroller scroller;
        public Transform rex;
        [Tooltip("Road surface is fully raised between these z values (relative to the layer).")]
        public Vector2 roadZ = new Vector2(-1.9f, 2.6f);
        [Tooltip("Embankment foot towards the camera / behind the road.")]
        public Vector2 footZ = new Vector2(-3.4f, 7.5f);

        const int PerFrame = 2000;   // vertices shaped per frame: one tile is spread over about five frames
        const int Samples = 128;     // road heights looked up across one tile
        const MeshUpdateFlags Quick = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

        Transform[] _segments;
        Mesh[] _meshes;
        Vector3[][] _base, _baseNormal;
        Vector2[][] _weight;         // how much of the road height a vertex takes, and how fast that changes with z
        Vector2[] _rangeX;
        Vector3[] _work, _workNormal;
        readonly float[] _height = new float[Samples + 2];
        float[] _lastX;
        bool[] _flat;
        readonly Queue<int> _waiting = new Queue<int>();
        int _current = -1, _done;
        bool _currentFlat;

        void Awake()
        {
            int n = transform.childCount;
            _segments = new Transform[n];
            _meshes = new Mesh[n];
            _base = new Vector3[n][];
            _baseNormal = new Vector3[n][];
            _weight = new Vector2[n][];
            _rangeX = new Vector2[n];
            _lastX = new float[n];
            _flat = new bool[n];
            int most = 0;
            for (int i = 0; i < n; i++)
            {
                var seg = transform.GetChild(i);
                _segments[i] = seg;
                var mf = seg.GetComponent<MeshFilter>();
                var mesh = Instantiate(mf.sharedMesh);
                mesh.MarkDynamic();
                var bounds = mesh.bounds; bounds.Expand(new Vector3(0f, 12f, 0f)); mesh.bounds = bounds; // room for the highest hill
                mf.sharedMesh = mesh;
                _meshes[i] = mesh;
                var src = _base[i] = mesh.vertices;
                _baseNormal[i] = mesh.normals;
                var anchor = mesh.uv2;
                var w = _weight[i] = new Vector2[src.Length];
                var range = new Vector2(float.MaxValue, float.MinValue);
                for (int v = 0; v < src.Length; v++)
                {
                    // Props carry their anchor so they rise as one piece (see MeshKit.anchorZ).
                    bool prop = v < anchor.Length && anchor[v].y != 0f;
                    float z = prop ? anchor[v].y : src[v].z;
                    w[v] = new Vector2(Weight(z), prop ? 0f : (Weight(z + 0.02f) - Weight(z - 0.02f)) / 0.04f);
                    range.x = Mathf.Min(range.x, src[v].x); range.y = Mathf.Max(range.y, src[v].x);
                }
                _rangeX[i] = new Vector2(range.x, Mathf.Max(0.01f, range.y - range.x));
                _lastX[i] = seg.position.x;
                _flat[i] = true;
                most = Mathf.Max(most, src.Length);
            }
            _work = new Vector3[most];
            _workNormal = new Vector3[most];
        }

        void OnEnable() { if (spawner) spawner.TerrainReset += RefreshAll; }
        void OnDisable() { if (spawner) spawner.TerrainReset -= RefreshAll; }
        void Start() => RefreshAll();

        public void RefreshAll()
        {
            if (_segments == null) return;
            _waiting.Clear();
            _current = -1;
            for (int i = 0; i < _segments.Length; i++) Deform(i);
        }

        void LateUpdate()
        {
            for (int i = 0; i < _segments.Length; i++)
            {
                float x = _segments[i].position.x;
                if (x > _lastX[i] + 1f) _waiting.Enqueue(i); // recycled to the far right end, long before it is in view
                _lastX[i] = x;
            }
            if (_current < 0 && _waiting.Count > 0 && Begin(_waiting.Peek())) _waiting.Dequeue();
            if (_current >= 0) { FrameWatch.Mark("road"); Shape(PerFrame); }
        }

        float Weight(float z)
        {
            float front = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(footZ.x, roadZ.x, z));
            float back = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(roadZ.y, footZ.y, z));
            return Mathf.Min(front, back);
        }

        void Deform(int i) { if (Begin(i)) Shape(int.MaxValue); }

        bool Begin(int i)
        {
            if (!spawner || spawner.Planner == null || !scroller) return false;
            var terrain = spawner.Terrain;
            float from = scroller.Distance + _segments[i].position.x - (rex ? rex.position.x : 0f) + _rangeX[i].x, step = _rangeX[i].y / Samples;
            _currentFlat = true;
            for (int k = 0; k < _height.Length; k++) { _height[k] = terrain.HeightAt(from + k * step); if (_height[k] != 0f) _currentFlat = false; }
            _current = i;
            _done = 0;
            return true;
        }

        void Shape(int count)
        {
            int i = _current;
            if (_currentFlat && _flat[i]) { _current = -1; return; }
            var src = _base[i]; var normal = _baseNormal[i]; var weight = _weight[i];
            float x0 = _rangeX[i].x, perMetre = Samples / _rangeX[i].y;
            int end = count >= src.Length - _done ? src.Length : _done + count;
            for (int v = _done; v < end; v++)
            {
                var p = src[v]; var n = normal[v]; var w = weight[v];
                float f = (p.x - x0) * perMetre; int k = (int)f; if (k < 0) k = 0; else if (k > Samples) k = Samples;
                float a = _height[k], slope = _height[k + 1] - a, h = a + slope * (f - k);
                // Lifting the surface tilts its normal.
                n.x -= n.y * slope * perMetre * w.x;
                n.z -= n.y * h * w.y;
                float len = 1f / Mathf.Sqrt(n.x * n.x + n.y * n.y + n.z * n.z + 1e-12f);
                n.x *= len; n.y *= len; n.z *= len;
                p.y += h * w.x;
                _work[v] = p; _workNormal[v] = n;
            }
            _done = end;
            if (_done < src.Length) return;
            _meshes[i].SetVertices(_work, 0, src.Length, Quick);
            _meshes[i].SetNormals(_workNormal, 0, src.Length, Quick);
            _flat[i] = _currentFlat;
            _current = -1;
        }
    }
}
