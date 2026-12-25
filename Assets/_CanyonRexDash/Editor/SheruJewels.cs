using System;
using System.Collections.Generic;
using UnityEngine;

namespace CanyonRexDash.EditorTools
{
    /// <summary>
    /// Sheru Bhai's gold: a thick chain with an "S" medallion over the sculpted necklace, a longer
    /// rope chain, watch, bracelet, rings, waistcoat buttons and a lapel pin. No glasses.
    /// Positions are in the sculpt's bind pose (he faces +X, his left is -Z). The pieces are added to
    /// his skinned mesh as a second submesh, so they move exactly with the body.
    /// </summary>
    public static class SheruJewels
    {
        static readonly Color Gold = Palette.Hex("#F2B01E"), Deep = Palette.Hex("#B97A12"), Pale = Palette.Hex("#FFD866");
        static readonly Color Ruby = Palette.Hex("#C4122F"), Emerald = Palette.Hex("#0E8F56"), Diamond = Palette.Hex("#F4FBFF"), Dial = Palette.Hex("#0B3B2E");
        const int Torso = 0, Neck = 1, ForearmL = 3, ForearmR = 5;

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>Appends the jewellery to the vertex lists and returns its triangles.</summary>
        public static int[] Append(List<Vector3> v, List<Vector3> n, List<Color> c, List<Vector2> uv, List<Vector2> uv2, List<BoneWeight> w, bool detailed)
        {
            var tris = new List<int>();
            void Piece(MeshKit k, Func<Vector3, BoneWeight> weight)
            {
                var m = k.Build("Jewel"); int at = v.Count;
                v.AddRange(m.vertices); n.AddRange(m.normals); c.AddRange(m.colors); uv.AddRange(m.uv); uv2.AddRange(m.uv2);
                foreach (var p in m.vertices) w.Add(weight(p));
                foreach (int i in m.triangles) tris.Add(at + i);
                UnityEngine.Object.DestroyImmediate(m);
            }
            var chest = new MeshKit(); Chains(chest, detailed); Medallion(chest); Buttons(chest); LapelPin(chest);
            // Near the neck the sculpted necklace follows the head a little; so does the gold on top of it.
            Piece(chest, p => { float s = 0.16f * Mathf.InverseLerp(1.1f, 1.16f, p.y); return new BoneWeight { boneIndex0 = Torso, weight0 = 1f - s, boneIndex1 = Neck, weight1 = s }; });
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f; int bone = i == 0 ? ForearmL : ForearmR; var k = new MeshKit();
                if (i == 0) Watch(k, side); else Bracelet(k, side, detailed);
                Rings(k, side);
                Piece(k, _ => new BoneWeight { boneIndex0 = bone, weight0 = 1f });
            }
            return tris.ToArray();
        }

        // ------------------------------------------------------------------ pieces

        static void Chains(MeshKit k, bool detailed)
        {
            // Thick chain: a gold core hides the sculpted cord, heavy curb links lie on top.
            var thick = Mirror(V(0.066f, 1.3f, 0.106f), V(0.1f, 1.27f, 0.095f), V(0.11f, 1.25f, 0.086f), V(0.118f, 1.23f, 0.079f), V(0.125f, 1.21f, 0.07f),
                V(0.131f, 1.19f, 0.059f), V(0.136f, 1.17f, 0.047f), V(0.139f, 1.15f, 0.035f), V(0.142f, 1.13f, 0.02f), V(0.144f, 1.115f, 0f));
            var core = Spaced(thick, 0.02f);
            k.Tube(core, core.ConvertAll(_ => 0.0155f), 7, _ => Deep, false, false);
            var under = core.ConvertAll(p => p - V(0.014f, 0f, 0f)); k.Tube(under, under.ConvertAll(_ => 0.019f), 7, _ => Deep, false, false);
            Links(k, Spaced(thick, 0.0205f), 0.0185f, 0.0165f, 0.0068f, 0.014f, 28f, detailed);
            // Longer, finer chain that lies on the lapels and the waistcoat.
            var fine = Mirror(V(0.1f, 1.265f, 0.108f), V(0.118f, 1.2f, 0.113f), V(0.123f, 1.14f, 0.106f), V(0.128f, 1.08f, 0.093f), V(0.126f, 1.02f, 0.072f),
                V(0.124f, 0.98f, 0.048f), V(0.112f, 0.957f, 0.022f), V(0.108f, 0.95f, 0f));
            Links(k, Spaced(fine, 0.0135f), 0.0105f, 0.0085f, 0.0036f, 0.002f, 38f, detailed);
        }

        /// <summary>Overlapping links along the path, each turned a little so they catch the light.</summary>
        static void Links(MeshKit k, List<Vector3> path, float along, float across, float wire, float lift, float twist, bool detailed)
        {
            int ring = detailed ? 14 : 8, sides = detailed ? 6 : 3;
            for (int i = 0; i < path.Count; i++)
            {
                var t = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                var outward = (Vector3.right - t * t.x).normalized; // away from the chest
                var q = Quaternion.AngleAxis(twist, t);
                Loop(k, path[i] + outward * lift, t * along, q * Vector3.Cross(outward, t) * across, wire, ring, sides, i % 2 == 0 ? Gold : Pale);
            }
        }

        static void Medallion(MeshKit k)
        {
            var o = V(0.158f, 1.058f, 0f); const float r = 0.05f;
            Loop(k, o + V(0.004f, r + 0.004f, 0f), V(0f, 0.014f, 0f), V(0.009f, 0f, 0f), 0.0048f, 12, 6, Gold); // bail
            Disc(k, o - V(0.008f, 0f, 0f), o + V(0.006f, 0f, 0f), r, 32, Gold);
            Disc(k, o, o + V(0.0075f, 0f, 0f), r * 0.76f, 32, Deep);
            Loop(k, o + V(0.007f, 0f, 0f), V(0f, r * 0.98f, 0f), V(0f, 0f, r * 0.98f), 0.0042f, 32, 6, Pale);
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f;
                Gem(k, o + V(0.0075f, Mathf.Sin(a) * r * 0.86f, Mathf.Cos(a) * r * 0.86f), V(0.004f, 0.0046f, 0.0046f), Diamond);
            }
            var s = new List<Vector3>();
            for (int i = 0; i <= 8; i++) { float a = Mathf.Deg2Rad * Mathf.Lerp(20f, 270f, i / 8f); s.Add(o + V(0.0105f, 0.0115f + Mathf.Sin(a) * 0.0115f, Mathf.Cos(a) * 0.016f)); }
            for (int i = 1; i <= 8; i++) { float a = Mathf.Deg2Rad * Mathf.Lerp(90f, -160f, i / 8f); s.Add(o + V(0.0105f, -0.0115f + Mathf.Sin(a) * 0.0115f, Mathf.Cos(a) * 0.016f)); }
            k.Tube(s, s.ConvertAll(_ => 0.0045f), 7, _ => Pale, false, false);
        }

        static void Buttons(MeshKit k)
        {
            foreach (float y in new[] { 0.932f, 0.886f, 0.84f })
                Gem(k, V(0.105f, y, 0.012f), V(0.007f, 0.0105f, 0.0105f), Gold);
        }

        /// <summary>A little crown with a ruby on his left lapel.</summary>
        static void LapelPin(MeshKit k)
        {
            var o = V(0.119f, 1.165f, -0.137f); const float x = 0.008f;
            k.Box(o + V(x, -0.008f, 0f), V(0.012f, 0.009f, 0.036f), Gold);
            for (int i = -1; i <= 1; i++)
            {
                var foot = o + V(x, -0.006f, i * 0.0125f); var tip = o + V(x, i == 0 ? 0.018f : 0.013f, i * 0.0155f);
                k.Tube(new[] { foot, tip }, new[] { 0.0062f, 0.0018f }, 6, _ => Gold, false, false); Gem(k, tip, Vector3.one * 0.0038f, Pale);
            }
            Gem(k, o + V(x + 0.006f, -0.008f, 0f), V(0.003f, 0.0042f, 0.0042f), Ruby);
        }

        static void Watch(MeshKit k, float side)
        {
            const float y = 0.737f, rx = 0.041f, rz = 0.04f; var o = V(0.036f, y, side * 0.284f); const int count = 20;
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count; var p = o + V(Mathf.Cos(a) * rx, 0f, Mathf.Sin(a) * rz);
                var q = Quaternion.LookRotation(V(Mathf.Cos(a) / rx, 0f, Mathf.Sin(a) / rz), Vector3.up);
                k.Box(p, V(0.0125f, 0.026f, 0.008f), Gold, q); k.Box(p, V(0.0125f, 0.01f, 0.0105f), Pale, q);
            }
            Vector3 F(float x, float h, float z) => o + V(x, h, side * (rz + z));
            Disc(k, F(0f, 0f, 0f), F(0f, 0f, 0.013f), 0.027f, 24, Gold);
            Disc(k, F(0f, 0f, 0.01f), F(0f, 0f, 0.0138f), 0.0215f, 24, Dial);
            Loop(k, F(0f, 0f, 0.0135f), V(0.0232f, 0f, 0f), V(0f, 0.0232f, 0f), 0.0032f, 24, 5, Pale);
            for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; Gem(k, F(Mathf.Cos(a) * 0.0165f, Mathf.Sin(a) * 0.0165f, 0.015f), Vector3.one * 0.0016f, Pale); }
            k.Tube(new[] { F(0f, 0f, 0.0155f), F(0.0085f, 0.007f, 0.0155f) }, new[] { 0.0014f, 0.001f }, 5, _ => Pale, false, false);
            k.Tube(new[] { F(0f, 0f, 0.0155f), F(-0.009f, 0.0105f, 0.0155f) }, new[] { 0.0012f, 0.0008f }, 5, _ => Pale, false, false);
        }

        static void Bracelet(MeshKit k, float side, bool detailed)
        {
            const int count = 18; var o = V(0.036f, 0.735f, side * 0.284f);
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count; var dir = V(Mathf.Cos(a), 0f, Mathf.Sin(a)); var t = V(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                Loop(k, o + V(dir.x * 0.043f, 0f, dir.z * 0.041f), t * 0.0125f, Quaternion.AngleAxis(25f, t) * Vector3.up * 0.0125f, 0.0045f, detailed ? 12 : 8, detailed ? 6 : 4, i % 2 == 0 ? Gold : Pale);
            }
        }

        static void Rings(MeshKit k, float side)
        {
            void Ring(float x, float z, Color stone)
            {
                var o = V(x, 0.606f, side * z);
                for (int i = -1; i <= 1; i += 2) Loop(k, o + V(0f, i * 0.0028f, 0f), V(0.0145f, 0f, 0f), V(0f, side * 0.004f, 0.0205f), 0.0036f, 16, 5, Gold);
                var top = o + V(0f, 0.0035f, side * 0.0225f);
                Disc(k, top - V(0f, 0f, side * 0.004f), top + V(0f, 0f, side * 0.002f), 0.0098f, 10, Gold);
                Gem(k, top + V(0f, 0f, side * 0.002f), V(0.0068f, 0.0068f, 0.0045f), stone);
            }
            Ring(0.04f, 0.26f, side < 0f ? Ruby : Diamond); Ring(0.077f, 0.252f, side < 0f ? Diamond : Emerald);
        }

        /// <summary>A plump five-pointed gold star facing both ways along Z.</summary>
        public static void Star(MeshKit k, float r)
        {
            k.emission = 0.35f;
            var bright = Palette.Hex("#FFD23A");
            for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 10; i++)
            {
                Vector3 P(int n) { float a = Mathf.PI * 0.5f + n * Mathf.PI / 5f, q = n % 2 == 0 ? r : r * 0.47f; return V(Mathf.Cos(a) * q, Mathf.Sin(a) * q, 0f); }
                var tint = (i + (s > 0 ? 1 : 0)) % 2 == 0 ? bright : Pale; // facets
                k.Tri(k.Add(V(0f, 0f, s * r * 0.36f), tint), k.Add(P(i), tint), k.Add(P(i + 1), tint), V(0f, 0f, s));
            }
            k.emission = 0f;
        }

        // ------------------------------------------------------------------ helpers

        static void Gem(MeshKit k, Vector3 at, Vector3 size, Color c) => k.Blob(at, size, Quaternion.identity, 1, 0f, 1f, 0, (_, __) => c);

        /// <summary>A flat-faced round plate from a to b.</summary>
        static void Disc(MeshKit k, Vector3 a, Vector3 b, float r, int sides, Color c)
        {
            var n = (b - a).normalized; var u = Vector3.Cross(n, Vector3.up).normalized; var w = Vector3.Cross(n, u);
            Vector3 R(int i) { float t = i * Mathf.PI * 2f / sides; return (u * Mathf.Cos(t) + w * Mathf.Sin(t)) * r; }
            int face = k.Add(b, c), rim = k.VertexCount;
            for (int i = 0; i < sides; i++) k.Add(b + R(i), c);
            for (int i = 0; i < sides; i++) k.Tri(face, rim + i, rim + (i + 1) % sides, n);
            int side = k.VertexCount;
            for (int i = 0; i < sides; i++) { k.Add(a + R(i), c); k.Add(b + R(i), c); }
            for (int i = 0; i < sides; i++) { int j = (i + 1) % sides; k.Quad(side + i * 2, side + i * 2 + 1, side + j * 2 + 1, side + j * 2, R(i) + R(j)); }
        }

        /// <summary>A closed ring of wire around the ellipse spanned by a and b.</summary>
        static void Loop(MeshKit k, Vector3 centre, Vector3 a, Vector3 b, float wire, int ring, int sides, Color c)
        {
            var axis = Vector3.Cross(a, b).normalized; int start = k.VertexCount;
            for (int i = 0; i < ring; i++)
            {
                float t = i * Mathf.PI * 2f / ring; var p = a * Mathf.Cos(t) + b * Mathf.Sin(t); var d = p.normalized;
                for (int s = 0; s < sides; s++) { float u = s * Mathf.PI * 2f / sides; k.Add(centre + p + (d * Mathf.Cos(u) + axis * Mathf.Sin(u)) * wire, c); }
            }
            for (int i = 0; i < ring; i++) for (int s = 0; s < sides; s++)
            {
                int i1 = (i + 1) % ring, s1 = (s + 1) % sides; float t = (i + 0.5f) * Mathf.PI * 2f / ring, u = (s + 0.5f) * Mathf.PI * 2f / sides;
                k.Quad(start + i * sides + s, start + i * sides + s1, start + i1 * sides + s1, start + i1 * sides + s, (a * Mathf.Cos(t) + b * Mathf.Sin(t)).normalized * Mathf.Cos(u) + axis * Mathf.Sin(u));
            }
        }

        /// <summary>One side of a necklace, top to centre, mirrored into a whole one.</summary>
        static List<Vector3> Mirror(params Vector3[] half)
        {
            var all = new List<Vector3>(half);
            for (int i = half.Length - 2; i >= 0; i--) all.Add(V(half[i].x, half[i].y, -half[i].z));
            return all;
        }

        static List<Vector3> Spaced(List<Vector3> path, float step)
        {
            float length = 0f; for (int i = 1; i < path.Count; i++) length += Vector3.Distance(path[i - 1], path[i]);
            int count = Mathf.RoundToInt(length / step); step = length / count;
            var o = new List<Vector3> { path[0] }; float want = step, done = 0f;
            for (int i = 1; i < path.Count; i++)
            {
                float d = Vector3.Distance(path[i - 1], path[i]);
                while (want <= done + d + 1e-5f && o.Count <= count) { o.Add(Vector3.Lerp(path[i - 1], path[i], (want - done) / d)); want += step; }
                done += d;
            }
            return o;
        }
    }
}
