using System.Collections.Generic;
using UnityEngine;

namespace CanyonRexDash.EditorTools
{
    /// <summary>The shapes of the power-ups: pistol, magnet and hoverboard. Used in his hand, under his feet, on the road and on the home screen alike.</summary>
    static class PowerShapes
    {
        static Color H(string hex) { var c = Palette.Hex(hex); c.a = 0f; return c; }
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector2 P(float x, float y) => new Vector2(x, y);

        /// <summary>
        /// Solid plate with the convex outline <paramref name="pts"/> in the plane of u and v, 2 × <paramref name="half"/> thick,
        /// its edges cut by <paramref name="bevel"/> so that they catch the light.
        /// </summary>
        static void Plate(MeshKit k, Vector3 o, Vector3 u, Vector3 v, Vector2[] pts, float half, float bevel, Color face, Color edge)
        {
            var w = Vector3.Cross(u, v).normalized; int n = pts.Length; var mid = Vector2.zero;
            foreach (var p in pts) mid += p / n;
            Vector3 At(Vector2 p, float d) => o + u * p.x + v * p.y + w * d;
            Vector2 In(int i) { var p = pts[i % n]; var d = mid - p; return p + d.normalized * Mathf.Min(bevel * 1.3f, d.magnitude * 0.5f); }
            for (int i = 0; i < n; i++)
            {
                var a = pts[i]; var b = pts[(i + 1) % n]; var ia = In(i); var ib = In(i + 1); var outward = At((a + b) * 0.5f, 0f) - At(mid, 0f);
                k.Quad(k.Add(At(a, -half + bevel), face), k.Add(At(b, -half + bevel), face), k.Add(At(b, half - bevel), face), k.Add(At(a, half - bevel), face), outward);
                foreach (float s in new[] { -1f, 1f })
                {
                    k.Quad(k.Add(At(a, s * (half - bevel)), edge), k.Add(At(b, s * (half - bevel)), edge), k.Add(At(ib, s * half), edge), k.Add(At(ia, s * half), edge), outward.normalized + w * s);
                    k.Tri(k.Add(At(mid, s * half), face), k.Add(At(ia, s * half), face), k.Add(At(ib, s * half), face), w * s);
                }
            }
        }

        /// <summary>Round bar with flat ends.</summary>
        static void Rod(MeshKit k, Vector3 a, Vector3 b, float r, Color c, int sides = 14)
        {
            k.Tube(new[] { a, b }, new[] { r, r }, sides, _ => c, false, false);
            var d = (b - a).normalized; var u = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized; var v = Vector3.Cross(d, u);
            foreach (var (o, f) in new[] { (a, -d), (b, d) })
            {
                int mid = k.Add(o, c), first = k.Add(o + u * r, c), last = first;
                for (int i = 1; i <= sides; i++)
                {
                    float t = i * Mathf.PI * 2f / sides; int next = k.Add(o + (u * Mathf.Cos(t) + v * Mathf.Sin(t)) * r, c);
                    k.Tri(mid, last, next, f); last = next;
                }
            }
        }

        // ------------------------------------------------------------------ pistol: barrel along +X, the hand at the origin

        static readonly Color Steel = H("#7A828C"), SteelEdge = H("#A9B1BA"), Black = H("#2B2E33"), BlackEdge = H("#4A4F57"), Bore = H("#111215"), Walnut = H("#70452A"), WalnutDark = H("#4F2F1D"), WalnutEdge = H("#8E5C39");

        /// <summary>Everything but the slide: frame, trigger, grips, hammer and the barrel that shows when the slide is back.</summary>
        public static void PistolFrame(MeshKit k)
        {
            Vector3 x = Vector3.right, y = Vector3.up;
            Plate(k, Vector3.zero, x, y, new[] { P(-0.085f, 0.03f), P(0.355f, 0.03f), P(0.365f, 0.045f), P(0.365f, 0.062f), P(-0.095f, 0.062f) }, 0.03f, 0.005f, Black, BlackEdge); // frame and dust cover
            for (int i = 0; i < 3; i++) k.Box(V(0.245f + i * 0.034f, 0.026f, 0f), V(0.016f, 0.012f, 0.05f), Black); // rail
            Plate(k, Vector3.zero, x, y, new[] { P(-0.085f, 0.05f), P(-0.075f, 0.005f), P(-0.128f, -0.168f), P(-0.028f, -0.178f), P(0.018f, 0.005f), P(0.03f, 0.05f) }, 0.029f, 0.006f, Black, BlackEdge); // grip
            Plate(k, Vector3.zero, x, y, new[] { P(-0.085f, 0.055f), P(-0.13f, 0.062f), P(-0.122f, 0.046f), P(-0.085f, 0.022f) }, 0.022f, 0.004f, Black, BlackEdge); // beavertail
            foreach (float s in new[] { -1f, 1f })
            {
                Plate(k, V(0f, 0f, s * 0.031f), x, y, new[] { P(-0.066f, 0.005f), P(-0.107f, -0.145f), P(-0.036f, -0.153f), P(0.004f, 0.005f) }, 0.009f, 0.005f, Walnut, WalnutEdge);
                for (int i = 0; i < 6; i++) k.Box(V(-0.043f - i * 0.0062f, -0.025f - i * 0.021f, s * 0.0402f), V(0.05f, 0.0045f, 0.0022f), WalnutDark, Quaternion.Euler(0f, 0f, 24f)); // chequering
                foreach (var c in new[] { V(-0.034f, -0.006f, 0f), V(-0.072f, -0.14f, 0f) }) Rod(k, c + V(0f, 0f, s * 0.036f), c + V(0f, 0f, s * 0.0425f), 0.0075f, SteelEdge, 10);
                k.Box(V(0.055f, 0.05f, s * 0.031f), V(0.075f, 0.011f, 0.007f), Steel); // slide stop
            }
            k.Box(V(-0.083f, -0.181f, 0f), V(0.112f, 0.016f, 0.056f), BlackEdge, Quaternion.Euler(0f, 0f, -5f)); // foot of the magazine
            var guard = new[] { V(0.014f, -0.008f, 0f), V(0.03f, -0.036f, 0f), V(0.062f, -0.047f, 0f), V(0.1f, -0.042f, 0f), V(0.118f, -0.018f, 0f), V(0.12f, 0.034f, 0f) };
            k.Tube(guard, new[] { 0.0085f, 0.0085f, 0.0085f, 0.0085f, 0.0085f, 0.0085f }, 7, _ => Black, true, true);
            k.Tube(new[] { V(0.06f, 0.034f, 0f), V(0.068f, 0.008f, 0f), V(0.06f, -0.02f, 0f) }, new[] { 0.009f, 0.007f, 0.005f }, 7, _ => SteelEdge, true, true); // trigger
            Plate(k, Vector3.zero, x, y, new[] { P(-0.092f, 0.06f), P(-0.118f, 0.1f), P(-0.105f, 0.108f), P(-0.08f, 0.075f) }, 0.009f, 0.002f, BlackEdge, Steel); // hammer
            Rod(k, V(0.05f, 0.09f, 0f), V(0.392f, 0.09f, 0f), 0.0185f, SteelEdge); // barrel
            Rod(k, V(0.385f, 0.09f, 0f), V(0.3935f, 0.09f, 0f), 0.0115f, Bore);
        }

        /// <summary>The slide; it kicks back with every shot.</summary>
        public static void PistolSlide(MeshKit k)
        {
            // Cross-section with sloping shoulders, seen from the front.
            Plate(k, V(0.137f, 0f, 0f), Vector3.forward, Vector3.up, new[] { P(-0.034f, 0.06f), P(0.034f, 0.06f), P(0.034f, 0.106f), P(0.021f, 0.126f), P(-0.021f, 0.126f), P(-0.034f, 0.106f) }, 0.241f, 0.007f, Steel, SteelEdge);
            foreach (float s in new[] { -1f, 1f })
            {
                for (int i = 0; i < 6; i++) k.Box(V(-0.086f + i * 0.0125f, 0.083f, s * 0.0345f), V(0.0055f, 0.04f, 0.003f), Black, Quaternion.Euler(0f, 0f, -10f)); // serrations
                k.Box(V(0.23f, 0.066f, s * 0.0345f), V(0.26f, 0.004f, 0.002f), Black);
            }
            k.Box(V(0.125f, 0.106f, -0.0275f), V(0.085f, 0.026f, 0.016f), Bore); k.Box(V(0.125f, 0.121f, -0.012f), V(0.085f, 0.012f, 0.022f), Bore); // ejection port
            k.Box(V(0.122f, 0.103f, -0.0335f), V(0.07f, 0.014f, 0.006f), SteelEdge);
            foreach (float s in new[] { -1f, 1f }) k.Box(V(-0.082f, 0.133f, s * 0.012f), V(0.02f, 0.016f, 0.012f), Black); // sights
            Plate(k, Vector3.zero, Vector3.right, Vector3.up, new[] { P(0.33f, 0.125f), P(0.365f, 0.125f), P(0.358f, 0.144f), P(0.35f, 0.144f) }, 0.005f, 0.001f, Black, Black);
            k.emission = 0.6f; k.Box(V(0.3485f, 0.1395f, 0f), V(0.003f, 0.006f, 0.006f), H("#FF7A3A")); k.emission = 0f;
            Rod(k, V(0.376f, 0.09f, 0f), V(0.3795f, 0.09f, 0f), 0.0255f, Black, 16); // muzzle
        }

        public static void Pistol(MeshKit k) { PistolFrame(k); PistolSlide(k); }

        // ------------------------------------------------------------------ horseshoe magnet, open to the right

        public static void Magnet(MeshKit k, float size)
        {
            var red = H("#E5323E"); var steel = H("#E4E9EE"); const float r = 0.25f, t = 0.095f;
            var path = new List<Vector3>(); var radii = new List<float>();
            path.Add(V(0.2f, r, 0f));
            for (int i = 0; i <= 16; i++) { float a = Mathf.Deg2Rad * (90f + i * 180f / 16f); path.Add(V(Mathf.Cos(a) * r - 0.04f, Mathf.Sin(a) * r, 0f)); }
            path.Add(V(0.2f, -r, 0f));
            foreach (var _ in path) radii.Add(t);
            k.Tube(path, radii, 14, _ => red, false, false);
            foreach (float s in new[] { -1f, 1f })
            {
                Rod(k, V(0.19f, s * r, 0f), V(0.33f, s * r, 0f), t * 1.06f, steel, 16);
                k.emission = 0.7f; // little sparks jump between the poles
                k.Tube(new[] { V(0.42f, s * 0.2f, 0f), V(0.47f, s * 0.12f, 0f), V(0.43f, s * 0.08f, 0f), V(0.48f, 0f, 0f) }, new[] { 0.012f, 0.014f, 0.014f, 0.01f }, 5, _ => H("#9BE8FF"), true, true);
                k.emission = 0f;
            }
            k.Scale(size); k.Offset(V(-0.07f * size, 0f, 0f));
        }

        // ------------------------------------------------------------------ hoverboard: nose to +X, top of the deck at y = 0

        public static void Board(MeshKit k)
        {
            var deck = H("#2E7BE0"); var trim = H("#9CFF70"); var under = H("#3C465E"); var grip = H("#1B2742");
            const int n = 26; const float length = 0.56f, width = 0.165f, thick = 0.045f;
            float Half(float x) { float q = Mathf.Clamp01((Mathf.Abs(x) - 0.66f) / 0.34f); return width * Mathf.Sqrt(Mathf.Max(0.0004f, 1f - q * q)); }
            float Rise(float x) { float q = Mathf.Clamp01((Mathf.Abs(x) - 0.62f) / 0.38f); return q * q * 0.1f; }
            for (int i = 0; i < n; i++)
            {
                float a = -1f + 2f * i / n, b = -1f + 2f * (i + 1) / n; float wa = Half(a), wb = Half(b), ya = Rise(a), yb = Rise(b), xa = a * length, xb = b * length;
                k.Quad(k.Add(V(xa, ya, -wa), deck), k.Add(V(xb, yb, -wb), deck), k.Add(V(xb, yb, wb), deck), k.Add(V(xa, ya, wa), deck), Vector3.up);
                k.Quad(k.Add(V(xa, ya + 0.003f, -wa * 0.78f), grip), k.Add(V(xb, yb + 0.003f, -wb * 0.78f), grip), k.Add(V(xb, yb + 0.003f, wb * 0.78f), grip), k.Add(V(xa, ya + 0.003f, wa * 0.78f), grip), Vector3.up);
                k.Quad(k.Add(V(xa, ya - thick, -wa * 0.86f), under), k.Add(V(xb, yb - thick, -wb * 0.86f), under), k.Add(V(xb, yb - thick, wb * 0.86f), under), k.Add(V(xa, ya - thick, wa * 0.86f), under), Vector3.down);
                foreach (float s in new[] { -1f, 1f })
                {
                    k.emission = 0.55f; // light strip all round
                    k.Quad(k.Add(V(xa, ya, s * wa), trim), k.Add(V(xb, yb, s * wb), trim), k.Add(V(xb, yb - thick * 0.45f, s * wb), trim), k.Add(V(xa, ya - thick * 0.45f, s * wa), trim), V(0f, 0f, s));
                    k.emission = 0f;
                    k.Quad(k.Add(V(xa, ya - thick * 0.45f, s * wa), under), k.Add(V(xb, yb - thick * 0.45f, s * wb), under), k.Add(V(xb, yb - thick, s * wb * 0.86f), under), k.Add(V(xa, ya - thick, s * wa * 0.86f), under), V(0f, -0.3f, s));
                }
            }
            foreach (float x in new[] { -0.31f, 0.31f })
            {
                Rod(k, V(x, -thick, 0f), V(x, -0.085f, 0f), 0.1f, H("#6C7690"), 18);
                k.emission = 0.8f; Rod(k, V(x, -0.083f, 0f), V(x, -0.092f, 0f), 0.08f, trim, 18); k.emission = 0f;
            }
            k.emission = 0.5f; k.Box(V(0f, 0.006f, 0f), V(0.05f, 0.004f, 0.24f), trim); foreach (float x in new[] { -0.045f, 0.045f }) k.Box(V(x * 1.9f, 0.006f, 0f), V(0.02f, 0.004f, 0.24f), trim); k.emission = 0f;
        }
    }
}
