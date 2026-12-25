using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CanyonRexDash.EditorTools
{
    /// <summary>
    /// Small procedural mesh toolkit for the stylised scenery: noisy ellipsoids, lathes
    /// (hoodoos/buttes), tubes (trunks/arches), ridges (mesas). Vertex-coloured, smooth-shaded,
    /// shared seam vertices so recalculated normals have no seams. Vertex alpha = texture weight.
    /// </summary>
    public sealed class MeshKit
    {
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Color> _c = new List<Color>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<Vector2> _uv2 = new List<Vector2>();

        /// <summary>Self-illumination written to UV1.x of every vertex added while set (lava, embers).</summary>
        public float emission;
        /// <summary>Written to UV1.y: the distance from the road at which GroundDeformer lifts the whole
        /// prop, so cars and stalls rise with the road without shearing. 0 = each vertex on its own.</summary>
        public float anchorZ;
        readonly List<int> _t = new List<int>();

        public int VertexCount => _v.Count;

        /// <summary>Scales everything added so far, about the origin.</summary>
        public void Scale(Vector3 s) { for (int i = 0; i < _v.Count; i++) _v[i] = Vector3.Scale(_v[i], s); }
        public void Offset(Vector3 by) { for (int i = 0; i < _v.Count; i++) _v[i] += by; }

        public void Turn(Quaternion q) { for (int i = 0; i < _v.Count; i++) _v[i] = q * _v[i]; }

        /// <summary>Changes colours and glow of everything built so far; the shape stays the same.</summary>
        public void Recolor(Func<Color, float, (Color color, float emission)> grade)
        {
            for (int i = 0; i < _c.Count; i++)
            {
                var g = grade(_c[i], _uv2[i].x);
                _c[i] = g.color;
                _uv2[i] = new Vector2(g.emission, _uv2[i].y);
            }
        }

        public void Scale(float s) => Scale(Vector3.one * s);

        public int Add(Vector3 p, Color c, Vector2 uv = default)
        {
            _v.Add(p);
            _c.Add(c);
            _uv.Add(uv);
            _uv2.Add(new Vector2(emission, anchorZ));
            return _v.Count - 1;
        }

        /// <summary>Adds a triangle, flipping it if needed so it faces <paramref name="facing"/>.</summary>
        public void Tri(int a, int b, int c, Vector3 facing)
        {
            var n = Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]);
            if (Vector3.Dot(n, facing) < 0f) { (b, c) = (c, b); }
            _t.Add(a); _t.Add(b); _t.Add(c);
        }

        public void Quad(int a, int b, int c, int d, Vector3 facing)
        {
            Tri(a, b, c, facing);
            Tri(a, c, d, facing);
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            if (_v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(_v);
            // Vertex colours are not colour-space converted by Unity: authored values are sRGB,
            // so convert them when the project renders in linear space (alpha stays a weight).
            if (UnityEditor.PlayerSettings.colorSpace == ColorSpace.Linear)
            {
                var linear = new List<Color>(_c.Count);
                foreach (var c in _c) { var l = c.linear; l.a = c.a; linear.Add(l); }
                m.SetColors(linear);
            }
            else m.SetColors(_c);
            m.SetUVs(0, _uv);
            // Always present: the toon shader reads UV1.x, and an unbound attribute is undefined on Vulkan.
            m.SetUVs(1, _uv2);
            m.SetTriangles(_t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            m.UploadMeshData(false);
            return m;
        }

        // ---------------------------------------------------------------- noise

        static float Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + z * 1274126177 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0x7fffffff) / (float)int.MaxValue * 2f - 1f;
            }
        }

        /// <summary>Smooth value noise in [-1, 1].</summary>
        public static float Noise(Vector3 p, int seed)
        {
            int x0 = Mathf.FloorToInt(p.x), y0 = Mathf.FloorToInt(p.y), z0 = Mathf.FloorToInt(p.z);
            float fx = p.x - x0, fy = p.y - y0, fz = p.z - z0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy); fz = fz * fz * (3f - 2f * fz);
            float L(int dx, int dy, int dz) => Hash(x0 + dx, y0 + dy, z0 + dz, seed);
            float x00 = Mathf.Lerp(L(0, 0, 0), L(1, 0, 0), fx), x10 = Mathf.Lerp(L(0, 1, 0), L(1, 1, 0), fx);
            float x01 = Mathf.Lerp(L(0, 0, 1), L(1, 0, 1), fx), x11 = Mathf.Lerp(L(0, 1, 1), L(1, 1, 1), fx);
            return Mathf.Lerp(Mathf.Lerp(x00, x10, fy), Mathf.Lerp(x01, x11, fy), fz);
        }

        // ---------------------------------------------------------------- shapes

        static readonly Vector3[] IcoVerts;
        static readonly int[] IcoTris =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };

        static MeshKit()
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            IcoVerts = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < IcoVerts.Length; i++) IcoVerts[i] = IcoVerts[i].normalized;
        }

        /// <summary>
        /// Noisy ellipsoid. <paramref name="color"/> receives the unit direction (object space,
        /// before rotation) and the final position.
        /// </summary>
        public void Blob(Vector3 center, Vector3 radii, Quaternion rotation, int subdivisions, float noiseAmp,
            float noiseFreq, int seed, Func<Vector3, Vector3, Color> color, float flattenBelow = float.NegativeInfinity)
        {
            var dirs = new List<Vector3>(IcoVerts);
            var tris = new List<int>(IcoTris);
            for (int s = 0; s < subdivisions; s++)
            {
                var cache = new Dictionary<long, int>();
                var next = new List<int>(tris.Count * 4);
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (cache.TryGetValue(key, out int idx)) return idx;
                    dirs.Add(((dirs[a] + dirs[b]) * 0.5f).normalized);
                    cache[key] = dirs.Count - 1;
                    return dirs.Count - 1;
                }
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = next;
            }

            int start = _v.Count;
            for (int i = 0; i < dirs.Count; i++)
            {
                var d = dirs[i];
                float n = 1f + noiseAmp * Noise(d * noiseFreq + new Vector3(seed * 3.1f, seed * 1.7f, 0f), seed);
                var local = Vector3.Scale(d * n, radii);
                if (local.y < flattenBelow) local.y = flattenBelow;
                var p = center + rotation * local;
                Add(p, color(d, p));
            }
            for (int i = 0; i < tris.Count; i += 3)
            {
                int a = start + tris[i], b = start + tris[i + 1], c = start + tris[i + 2];
                var centroid = (_v[a] + _v[b] + _v[c]) / 3f;
                Tri(a, b, c, centroid - center);
            }
        }

        /// <summary>
        /// Surface of revolution around +Y at <paramref name="basePos"/>. Rings at the given
        /// heights/radii; radius wobbles with noise for an eroded look. Seam vertices are shared.
        /// </summary>
        public void Lathe(Vector3 basePos, float[] heights, float[] radii, int sides, float wobble, int seed,
            Func<float, Color> colorByHeight, bool capTop)
        {
            int rings = heights.Length;
            int start = _v.Count;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float w = 1f + wobble * Noise(new Vector3(dir.x * 1.7f, heights[r] * 0.6f, dir.z * 1.7f), seed);
                    var p = basePos + dir * radii[r] * w + Vector3.up * heights[r];
                    Add(p, colorByHeight(heights[r]));
                }
            }
            for (int r = 0; r < rings - 1; r++)
            for (int s = 0; s < sides; s++)
            {
                int s1 = (s + 1) % sides;
                int a = start + r * sides + s, b = start + r * sides + s1;
                int c = start + (r + 1) * sides + s1, d = start + (r + 1) * sides + s;
                var mid = (_v[a] + _v[c]) * 0.5f;
                var outward = mid - new Vector3(basePos.x, mid.y, basePos.z);
                Quad(a, b, c, d, outward);
            }
            if (capTop)
            {
                float h = heights[rings - 1];
                int centre = Add(basePos + Vector3.up * (h + radii[rings - 1] * 0.08f), colorByHeight(h));
                int ring = start + (rings - 1) * sides;
                for (int s = 0; s < sides; s++)
                    Tri(centre, ring + s, ring + (s + 1) % sides, Vector3.up);
            }
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, Color col) =>
            Quad(Add(a, col), Add(b, col), Add(c, col), Add(d, col), facing);

        /// <summary>Hard-edged box.</summary>
        public void Box(Vector3 centre, Vector3 size, Color color, Quaternion? rotation = null)
        {
            var q = rotation ?? Quaternion.identity;
            var h = size * 0.5f;
            Vector3 P(float x, float y, float z) => centre + q * new Vector3(x * h.x, y * h.y, z * h.z);
            Hexa(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), color);
        }

        /// <summary>Box with a different top size, standing on <paramref name="basePos"/>. Sizes are (x, z).</summary>
        public void Frustum(Vector3 basePos, Vector2 bottom, float height, Vector2 top, float topShiftX, Color color)
        {
            Vector3 P(Vector2 s, float x, float z, float y, float dx) => basePos + new Vector3(x * s.x * 0.5f + dx, y, z * s.y * 0.5f);
            Hexa(P(bottom, -1, -1, 0, 0), P(bottom, 1, -1, 0, 0), P(bottom, 1, 1, 0, 0), P(bottom, -1, 1, 0, 0),
                P(top, -1, -1, height, topShiftX), P(top, 1, -1, height, topShiftX), P(top, 1, 1, height, topShiftX), P(top, -1, 1, height, topShiftX), color);
        }

        void Hexa(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 e, Vector3 f, Vector3 g, Vector3 h, Color col)
        {
            var m = (a + b + c + d + e + f + g + h) / 8f;
            Face(a, b, c, d, (a + c) * 0.5f - m, col);
            Face(e, f, g, h, (e + g) * 0.5f - m, col);
            Face(a, b, f, e, (a + f) * 0.5f - m, col);
            Face(b, c, g, f, (b + g) * 0.5f - m, col);
            Face(c, d, h, g, (c + h) * 0.5f - m, col);
            Face(d, a, e, h, (d + e) * 0.5f - m, col);
        }

        /// <summary>Flat rectangle facing the side camera (-Z).</summary>
        public void Panel(float x0, float x1, float y0, float y1, float z, Color color) =>
            Face(new Vector3(x0, y0, z), new Vector3(x0, y1, z), new Vector3(x1, y1, z), new Vector3(x1, y0, z), Vector3.back, color);

        /// <summary>Sloped sheet (awning) from a back edge down to a front edge.</summary>
        public void Slope(float x0, float x1, float yBack, float zBack, float yFront, float zFront, Color color) =>
            Face(new Vector3(x0, yBack, zBack), new Vector3(x1, yBack, zBack), new Vector3(x1, yFront, zFront), new Vector3(x0, yFront, zFront),
                Vector3.up + Vector3.back * 0.3f, color);

        /// <summary>Tube along a path with per-point radius. Caps optional.</summary>
        public void Tube(IList<Vector3> path, IList<float> radii, int sides, Func<int, Color> colorByPoint,
            bool capStart, bool capEnd)
        {
            int count = path.Count;
            int start = _v.Count;
            Vector3 prevNormal = Vector3.forward;
            for (int i = 0; i < count; i++)
            {
                var tangent = (i < count - 1 ? path[i + 1] - path[i] : path[i] - path[i - 1]).normalized;
                if (i > 0 && i < count - 1) tangent = (path[i + 1] - path[i - 1]).normalized;
                var normal = Vector3.Cross(tangent, Vector3.Cross(prevNormal, tangent)).normalized;
                if (normal.sqrMagnitude < 0.01f) normal = Vector3.Cross(tangent, Vector3.right).normalized;
                prevNormal = normal;
                var binormal = Vector3.Cross(tangent, normal);
                for (int s = 0; s < sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    var p = path[i] + (normal * Mathf.Cos(a) + binormal * Mathf.Sin(a)) * radii[i];
                    Add(p, colorByPoint(i));
                }
            }
            for (int i = 0; i < count - 1; i++)
            for (int s = 0; s < sides; s++)
            {
                int s1 = (s + 1) % sides;
                int a = start + i * sides + s, b = start + i * sides + s1;
                int c = start + (i + 1) * sides + s1, d = start + (i + 1) * sides + s;
                var mid = (_v[a] + _v[c]) * 0.5f;
                var axis = (path[i] + path[i + 1]) * 0.5f;
                Quad(a, b, c, d, mid - axis);
            }
            if (capStart) Cap(start, sides, path[0], (path[0] - path[1]).normalized, colorByPoint(0));
            if (capEnd) Cap(start + (count - 1) * sides, sides, path[count - 1],
                (path[count - 1] - path[count - 2]).normalized, colorByPoint(count - 1));
        }

        void Cap(int ringStart, int sides, Vector3 centre, Vector3 facing, Color color)
        {
            int c = Add(centre + facing * 0.02f, color);
            for (int s = 0; s < sides; s++) Tri(c, ringStart + s, ringStart + (s + 1) % sides, facing);
        }

        /// <summary>
        /// Mesa ridge: a silhouette profile (x, height) extruded from the front plane back by
        /// <paramref name="depth"/>, with a sloped top. Faces -Z (towards the camera) and up.
        /// </summary>
        public void Ridge(Vector3 origin, IList<Vector2> profile, float depth, Func<float, float, Color> colorAtXH)
        {
            int n = profile.Count;
            int front0 = _v.Count;
            for (int i = 0; i < n; i++)
            {
                var pr = profile[i];
                Add(origin + new Vector3(pr.x, -0.5f, 0f), colorAtXH(pr.x, 0f));
                Add(origin + new Vector3(pr.x, pr.y, 0f), colorAtXH(pr.x, pr.y));
            }
            for (int i = 0; i < n - 1; i++)
            {
                int b0 = front0 + i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                Quad(b0, t0, t1, b1, Vector3.back);
            }
            int top0 = _v.Count;
            for (int i = 0; i < n; i++)
            {
                var pr = profile[i];
                var topColor = Color.Lerp(colorAtXH(pr.x, pr.y), Color.white, 0.12f);
                Add(origin + new Vector3(pr.x, pr.y, 0f), topColor);
                Add(origin + new Vector3(pr.x, pr.y * 0.82f, depth), topColor);
            }
            for (int i = 0; i < n - 1; i++)
            {
                int f0 = top0 + i * 2, k0 = f0 + 1, f1 = f0 + 2, k1 = f0 + 3;
                Quad(f0, k0, k1, f1, Vector3.up + Vector3.back * 0.2f);
            }
        }
    }
}
