using System.Collections.Generic;
using UnityEngine;
using Theme = CanyonRexDash.EditorTools.EnvironmentBuilder.Theme;

namespace CanyonRexDash.EditorTools
{
    /// <summary>
    /// Sheru Bhai's world, all original low-poly geometry:
    ///   Fern   = Royal Airport (marble terminal hall, arched windows, jets outside)
    ///   Canyon = Boss Boulevard (casino, bank vault and club at sunset; see BossBuilder)
    ///   Ember  = Commando Camp  (army base at dusk; see CampBuilder)
    /// Scenery stands on the far side of the road (+Z); the camera is on the near side.
    /// </summary>
    static partial class CityBuilder
    {
        static Color H(string hex) { var c = Palette.Hex(hex); c.a = 0f; return c; }
        static Color Mul(Color c, float f) => new Color(c.r * f, c.g * f, c.b * f, 0f);
        static float R(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
        static T Pick<T>(System.Random r, params T[] a) => a[r.Next(a.Length)];
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static readonly Color Dark = H("#2B2A33"), White = H("#F6F1E7"), Gold = H("#EDB235"), GoldDeep = H("#C48A22"), GoldPale = H("#F7D98A");
        static readonly Color Cream = H("#F3E3C3"), Glass = H("#3C5670"), Steel = H("#B9BEC8"), Red = H("#C2202F"), Velvet = H("#8E1B2C");
        static readonly Color Leaf = H("#3F8F45"), LeafLight = H("#7CC05C"), Wood = H("#7A4A2B"), Bulb = H("#FFF0B8");
        // Airport: calm, cool and mid-toned so white Sheru, the coins and the luggage stand out. Brass only in small touches.
        static readonly Color AirWall = H("#6F8998"), AirPanel = H("#839BA8"), AirStone = H("#9FB1BB"), AirSlate = H("#48616F"), AirFrame = H("#48606F"), Brass = H("#B59C6E");
        static readonly Color AirTeal = H("#2F6F7A"), AirWhite = H("#DCE3E7");
        static readonly Color[] Neon = { H("#35C8FF"), H("#FF3F6E"), H("#FFC93C"), H("#A66BFF"), H("#FF7A3D") };

        /// <summary>True while building the ground layer, whose props ride up and down with the road.</summary>
        static bool _street;
        static void Anchor(MeshKit k, Vector3 p) => k.anchorZ = _street ? p.z : 0f;

        // ------------------------------------------------------------------ layers

        /// <summary>Right behind the road (30 m segments).</summary>
        public static void Near(MeshKit k, Theme theme, int variant, float width, System.Random rng)
        {
            float half = width * 0.5f;
            if (theme == Theme.Fern) { Gallery(k, width); return; }
            if (theme == Theme.Ember) { CampNear(k, variant, width, rng); return; }
            BossNear(k, width);
        }

        /// <summary>Taller silhouettes behind them (60 m segments).</summary>
        public static void Mid(MeshKit k, Theme theme, int variant, float width, System.Random rng)
        {
            float half = width * 0.5f;
            if (theme == Theme.Fern) // seen through the terminal windows
            {
                // One small jet far out on the apron now and then; nothing else moves past the glass.
                if (variant != 2) Jet(k, V(variant == 0 ? -9f : 14f, 1.7f, 86f), 13f, H("#C3D0D8"), H("#8CA3B0"), true, null);
                return;
            }
            if (theme == Theme.Ember) { CampMid(k, variant, width, rng); return; }
            BossMid(k, variant);
        }

        /// <summary>Hazy skyline on the horizon. Faces -Z.</summary>
        public static void Skyline(MeshKit k, Theme theme, float width, System.Random rng)
        {
            if (theme == Theme.Canyon) { BossSkyline(k, width, rng); return; }
            if (theme == Theme.Ember) { CampSkyline(k, width, rng); return; }
            for (float x = -width * 0.5f; x < width * 0.5f;) // airport: two or three soft, low hills
            {
                float w = R(rng, 26f, 44f);
                k.Blob(V(x, -1f, R(rng, 0f, 14f)), V(w * 1.4f, R(rng, 6f, 10f), 9f), Quaternion.identity, 3, 0.04f, 2f, rng.Next(999), (_, __) => H("#A9BBC7"));
                x += w;
            }
        }

        /// <summary>Road markings plus props on the pavement (20 m ground segments).</summary>
        public static void Street(MeshKit k, Theme theme, int variant, float width, System.Random rng)
        {
            float half = width * 0.5f;
            for (int i = 0; i < Mathf.RoundToInt(width / 4f); i++)
            {
                float x = -half + 2f + i * 4f;
                if (theme == Theme.Fern) // gold trim on the red carpet
                {
                    foreach (float z in new[] { -1.4f, 1.4f })
                    for (int j = 0; j < 4; j++) k.Box(V(x - 1.5f + j, 0.012f, z), V(1f, 0.03f, 0.08f), Brass);
                    continue;
                }
                if (theme == Theme.Canyon) { BossPaving(k, x); continue; }
                CampRoad(k, x);
            }
            _street = true;
            if (theme == Theme.Fern)
            {
                if (variant == 0) Planter(k, V(0f, 0f, 9.4f)); // one quiet plant every 60 m
            }
            else if (theme == Theme.Ember) CampStreet(k, variant, half, rng);
            _street = false;
            k.anchorZ = 0f;
        }

        // ------------------------------------------------------------------ lettering

        static readonly Dictionary<char, string> Font = new Dictionary<char, string>
        {
            { 'A', "010101111101101" }, { 'B', "110101110101110" }, { 'C', "011100100100011" }, { 'D', "110101101101110" }, { 'E', "111100110100111" },
            { 'G', "011100101101011" }, { 'H', "101101111101101" }, { 'I', "111010010010111" }, { 'J', "001001001101010" }, { 'K', "101101110101101" },
            { 'L', "100100100100111" }, { 'M', "101111111101101" }, { 'N', "110101101101101" }, { 'O', "010101101101010" }, { 'P', "110101110100100" },
            { 'R', "110101110101101" }, { 'S', "011100010001110" }, { 'T', "111010010010010" }, { 'U', "101101101101111" }, { 'W', "101101111111101" }, { 'Y', "101101010010010" },
        };

        /// <summary>Pixel lettering facing the camera, centred on <paramref name="c"/>. <paramref name="px"/> = pixel size.</summary>
        static void Text(MeshKit k, string s, Vector3 c, float px, Color col, bool vertical = false)
        {
            for (int i = 0; i < s.Length; i++)
            {
                if (!Font.TryGetValue(s[i], out var g)) continue;
                float ox = vertical ? c.x - 1.5f * px : c.x + (i * 4 - s.Length * 2 + 0.5f) * px;
                float oy = vertical ? c.y + (s.Length * 3 - i * 6 - 0.5f) * px : c.y + 2.5f * px;
                for (int p = 0; p < 15; p++)
                    if (g[p] == '1') k.Panel(ox + p % 3 * px, ox + (p % 3 + 1.02f) * px, oy - (p / 3 + 1.02f) * px, oy - p / 3 * px, c.z, col);
            }
        }

        // ------------------------------------------------------------------ buildings

        static void Terminal(MeshKit k, float width, int variant, System.Random rng)
        {
            const float z = 11.5f, top = 15f, spring = 5.6f, r = 3.7f;
            float half = width * 0.5f, bay = width / 3f;
            var wall = AirWall;
            for (int b = 0; b < 3; b++)
            {
                float x = -half + (b + 0.5f) * bay;
                // Wall with an arched opening onto the apron.
                k.Panel(x - bay * 0.5f, x - r, 0f, top, z, wall); k.Panel(x + r, x + bay * 0.5f, 0f, top, z, wall);
                k.Panel(x - r, x + r, 0f, 0.7f, z, AirStone);
                const int seg = 14;
                for (int s = 0; s < seg; s++)
                {
                    float a0 = Mathf.PI * s / seg, a1 = Mathf.PI * (s + 1) / seg;
                    Vector3 p0 = V(x + Mathf.Cos(a0) * r, spring + Mathf.Sin(a0) * r, z), p1 = V(x + Mathf.Cos(a1) * r, spring + Mathf.Sin(a1) * r, z);
                    k.Quad(k.Add(p0, wall), k.Add(p1, wall), k.Add(V(p1.x, top, z), wall), k.Add(V(p0.x, top, z), wall), Vector3.back);
                    k.Tube(new[] { p0 + Vector3.back * 0.1f, p1 + Vector3.back * 0.1f }, new[] { 0.17f, 0.17f }, 6, _ => AirStone, false, false);
                }
                foreach (float s in new[] { -r, r }) k.Box(V(x + s, spring * 0.5f, z - 0.1f), V(0.32f, spring, 0.34f), AirStone);
                // Window bars.
                foreach (float mx in new[] { -r * 0.34f, r * 0.34f }) k.Box(V(x + mx, (spring + r * 0.94f) * 0.5f, z + 0.05f), V(0.12f, spring + r * 0.94f, 0.12f), AirFrame);
                foreach (float my in new[] { 2.9f, spring }) k.Box(V(x, my, z + 0.05f), V(r * 2f, 0.12f, 0.12f), AirFrame);
                k.Blob(V(x, spring + r + 0.35f, z - 0.2f), V(0.55f, 0.6f, 0.25f), Quaternion.identity, 2, 0.12f, 4f, b, (_, __) => Brass); // keystone

                // Slate column between the bays.
                float cx = x - bay * 0.5f;
                k.Box(V(cx, 0.4f, z - 0.9f), V(1.5f, 0.8f, 1.5f), AirStone); k.Box(V(cx, 0.85f, z - 0.9f), V(1.3f, 0.16f, 1.3f), Brass);
                k.Tube(new[] { V(cx, 0.8f, z - 0.9f), V(cx, 4.5f, z - 0.9f), V(cx, 9.2f, z - 0.9f) }, new[] { 0.5f, 0.47f, 0.42f }, 14, _ => AirSlate, false, false);
                for (int f = 0; f < 3; f++) k.Tube(new[] { V(cx, 2.4f + f * 2.6f, z - 0.9f), V(cx, 2.56f + f * 2.6f, z - 0.9f) }, new[] { 0.55f, 0.55f }, 14, _ => Brass, true, true);
                k.Frustum(V(cx, 9.1f, z - 0.9f), new Vector2(0.9f, 0.9f), 0.9f, new Vector2(1.7f, 1.7f), 0f, AirStone);
                k.emission = 0.15f; k.Blob(V(cx, 5.2f, z - 1.55f), V(0.16f, 0.26f, 0.16f), Quaternion.identity, 1, 0f, 1f, 0, (_, __) => Bulb); k.emission = 0f;
            }
            k.Box(V(0f, 10.3f, z - 0.8f), V(width, 0.5f, 2f), AirStone);
            k.Box(V(0f, 10.75f, z - 0.9f), V(width, 0.3f, 2.3f), AirSlate);
            k.Box(V(0f, 14f, z - 0.2f), V(width, 3f, 0.6f), AirWall);
            for (float x = -half + 1.25f; x < half; x += 2.5f) k.Box(V(x, 12f, z - 0.35f), V(1.7f, 1.6f, 0.3f), AirPanel);

            if (variant == 1) // departures board
            {
                k.Box(V(0f, 7.4f, z - 1.6f), V(7.4f, 3.3f, 0.3f), H("#1D222C")); k.Box(V(0f, 9.1f, z - 1.6f), V(7.7f, 0.2f, 0.4f), AirSlate); k.Box(V(0f, 5.7f, z - 1.6f), V(7.7f, 0.2f, 0.4f), AirSlate);
                foreach (float x in new[] { -3f, 3f }) k.Box(V(x, 9.8f, z - 1.6f), V(0.1f, 1.4f, 0.1f), AirFrame);
                k.emission = 0.2f;
                Text(k, "SHERU AIR", V(0f, 8.5f, z - 1.77f), 0.13f, AirWhite);
                for (int row = 0; row < 4; row++)
                {
                    float y = 7.65f - row * 0.48f;
                    k.Panel(-3.3f, -2.3f, y - 0.11f, y + 0.11f, z - 1.77f, AirWhite); k.Panel(-2f, R(rng, -0.4f, 0.9f), y - 0.11f, y + 0.11f, z - 1.77f, White);
                    k.Panel(1.8f, 3.3f, y - 0.11f, y + 0.11f, z - 1.77f, row == 2 ? H("#FF5A4A") : H("#5BE08A"));
                }
                k.emission = 0f;
            }
            else Chandelier(k, V(0f, 8.6f, z - 2.6f));
            Crowd(k, -half + 1.5f, half - 1.5f, 9.4f, 2, rng); // a few travellers, not a crowd
        }

        static void Chandelier(MeshKit k, Vector3 c)
        {
            k.Tube(new[] { c, c + Vector3.up * 5f }, new[] { 0.04f, 0.04f }, 6, _ => Brass, false, false);
            for (int t = 0; t < 3; t++)
            {
                float r = 1.35f - t * 0.42f, y = c.y - 0.3f + t * 0.5f;
                k.Tube(new[] { V(c.x, y, c.z), V(c.x, y + 0.1f, c.z) }, new[] { r, r }, 18, _ => Brass, true, true);
                k.emission = 0.12f;
                int n = 14 - t * 4;
                for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2f / n; k.Blob(V(c.x + Mathf.Cos(a) * r, y - 0.13f, c.z + Mathf.Sin(a) * r), V(0.09f, 0.17f, 0.09f), Quaternion.identity, 0, 0f, 1f, 0, (_, __) => Bulb); }
                k.emission = 0f;
            }
        }

        static void Dome(MeshKit k, Vector3 b, float r, Color c, bool lights, System.Random rng)
        {
            float[] h = { 0f, 0.25f, 0.6f, 0.95f, 1.2f, 1.36f }, w = { 0.9f, 1f, 0.92f, 0.62f, 0.27f, 0.05f };
            k.Lathe(b, System.Array.ConvertAll(h, v => v * r), System.Array.ConvertAll(w, v => v * r), 18, 0f, 1, _ => c, true);
            k.Tube(new[] { b + Vector3.up * r * 1.3f, b + Vector3.up * r * 1.85f }, new[] { r * 0.05f, r * 0.015f }, 6, _ => Gold, false, true);
            k.Blob(b + Vector3.up * r * 1.55f, Vector3.one * r * 0.09f, Quaternion.identity, 1, 0f, 1f, 0, (_, __) => Gold);
            if (!lights) return;
            k.emission = 0.6f;
            for (int row = 1; row < 5; row++)
            for (int i = 0; i < 13; i++)
            {
                float a = Mathf.PI * (1f + (i + (row % 2) * 0.5f) / 13f); // camera side only
                k.Box(b + V(Mathf.Cos(a) * w[row] * r * 1.01f, h[row] * r, Mathf.Sin(a) * w[row] * r * 1.01f), Vector3.one * Mathf.Max(0.12f, r * 0.045f), Bulb);
            }
            k.emission = 0f;
        }

        /// <summary>Palace-like terminal: arcade of glowing arches under light-covered domes.</summary>
        static void DomeHall(MeshKit k, Vector3 p, float w)
        {
            float h = w * 0.2f, z = p.z;
            k.Box(V(p.x, h * 0.5f - 0.5f, z + 2f), V(w, h + 1f, 4f), Cream);
            k.Box(V(p.x, h + 0.1f, z + 1.9f), V(w + 0.5f, 0.35f, 4.4f), Gold); k.Box(V(p.x, 0.2f, z - 0.1f), V(w + 0.3f, 0.5f, 0.4f), GoldDeep);
            int n = Mathf.RoundToInt(w / 2.6f); float bw = w / n;
            for (int i = 0; i < n; i++)
            {
                float x = p.x - w * 0.5f + (i + 0.5f) * bw, r = bw * 0.3f, sp = h * 0.55f;
                k.emission = 0.3f;
                k.Panel(x - r, x + r, 0.4f, sp, z - 0.02f, H("#FFCF6B"));
                int centre = k.Add(V(x, sp, z - 0.02f), H("#FFCF6B")), prev = -1;
                for (int s = 0; s <= 8; s++)
                {
                    float a = Mathf.PI * s / 8f; int v = k.Add(V(x + Mathf.Cos(a) * r, sp + Mathf.Sin(a) * r, z - 0.02f), H("#FFCF6B"));
                    if (prev >= 0) k.Tri(centre, prev, v, Vector3.back); prev = v;
                }
                k.emission = 0.6f;
                k.Box(V(x, h - 0.35f, z - 0.1f), Vector3.one * 0.16f, Bulb); k.Box(V(x + bw * 0.5f, h - 0.35f, z - 0.1f), Vector3.one * 0.16f, Bulb);
                k.emission = 0f;
                k.Tube(new[] { V(x - bw * 0.5f, 0f, z - 0.15f), V(x - bw * 0.5f, h, z - 0.15f) }, new[] { 0.2f, 0.17f }, 8, _ => Gold, false, false);
            }
            k.Tube(new[] { V(p.x, h, z + 2.2f), V(p.x, h + w * 0.07f, z + 2.2f) }, new[] { w * 0.17f, w * 0.17f }, 18, _ => Cream, false, true);
            Dome(k, V(p.x, h + w * 0.07f, z + 2.2f), w * 0.17f, Gold, true, null);
            foreach (float s in new[] { -0.36f, 0.36f }) Dome(k, V(p.x + s * w, h + 0.2f, z + 2f), w * 0.09f, Gold, true, null);
        }

        static void Tower(MeshKit k, Vector3 p, float h)
        {
            k.Tube(new[] { p + Vector3.down, p + Vector3.up * h * 0.5f, p + Vector3.up * h * 0.8f }, new[] { h * 0.075f, h * 0.055f, h * 0.06f }, 12, _ => AirWhite, false, false);
            for (int i = 1; i < 5; i++) k.Tube(new[] { p + Vector3.up * h * 0.16f * i, p + Vector3.up * (h * 0.16f * i + 0.25f) }, new[] { h * 0.072f, h * 0.072f }, 12, _ => AirSlate, true, true);
            k.Lathe(p + Vector3.up * h * 0.78f, new[] { 0f, h * 0.05f, h * 0.055f }, new[] { h * 0.06f, h * 0.13f, h * 0.13f }, 12, 0f, 1, _ => AirSlate, true);
            k.Lathe(p + Vector3.up * h * 0.835f, new[] { 0f, h * 0.075f }, new[] { h * 0.1f, h * 0.125f }, 12, 0f, 1, _ => Glass, true);
            k.Lathe(p + Vector3.up * h * 0.91f, new[] { 0f, h * 0.02f, h * 0.05f }, new[] { h * 0.14f, h * 0.13f, h * 0.02f }, 12, 0f, 1, _ => AirSlate, true);
            k.Tube(new[] { p + Vector3.up * h * 0.95f, p + Vector3.up * h * 1.1f }, new[] { 0.09f, 0.04f }, 6, _ => Steel, false, true);
            k.emission = 0.8f; k.Blob(p + Vector3.up * h * 1.1f, Vector3.one * 0.22f, Quaternion.identity, 1, 0f, 1f, 0, (_, __) => H("#FF4B3A")); k.emission = 0f;
        }

        // ------------------------------------------------------------------ vehicles

        /// <summary>Airliner pointing +X. <paramref name="c"/> is the fuselage centre, L the length.</summary>
        static void Jet(MeshKit k, Vector3 c, float L, Color body, Color trim, bool gear, string livery)
        {
            float r = L * 0.056f;
            float[] px = { -0.5f, -0.42f, -0.28f, 0.3f, 0.41f, 0.47f, 0.5f }, pr = { 0.15f, 0.6f, 1f, 1f, 0.82f, 0.45f, 0.06f }, py = { 0.75f, 0.42f, 0f, 0f, -0.06f, -0.18f, -0.26f };
            var path = new Vector3[7]; var rad = new float[7];
            for (int i = 0; i < 7; i++) { path[i] = c + V(px[i] * L, py[i] * r, 0f); rad[i] = pr[i] * r; }
            k.Tube(path, rad, 16, _ => body, true, true);
            k.Box(c + V(0f, -r * 0.18f, -r * 0.985f), V(L * 0.62f, r * 0.12f, r * 0.08f), trim);
            for (float x = -0.26f; x < 0.32f; x += 0.028f) k.Box(c + V(x * L, r * 0.28f, -r * 0.95f), V(L * 0.012f, r * 0.24f, r * 0.08f), Glass);
            k.Blob(c + V(L * 0.437f, r * 0.33f, 0f), V(L * 0.028f, r * 0.26f, r * 0.56f), Quaternion.Euler(0f, 0f, -24f), 1, 0f, 1f, 0, (_, __) => Dark);
            if (livery != null) Text(k, livery, c + V(L * 0.12f, r * 0.68f, -r * 1.02f), r * 0.085f, trim);
            k.Box(c + V(-L * 0.45f, r * 2f, 0f), V(L * 0.075f, r * 2.9f, r * 0.14f), trim, Quaternion.Euler(0f, 0f, 28f));
            foreach (float s in new[] { -1f, 1f })
            {
                k.Box(c + V(-L * 0.05f, -r * 0.35f, s * L * 0.2f), V(L * 0.12f, r * 0.16f, L * 0.38f), Mul(body, 0.93f), Quaternion.Euler(s * -4f, s * -27f, 0f));
                k.Box(c + V(-L * 0.46f, r * 0.6f, s * L * 0.075f), V(L * 0.06f, r * 0.12f, L * 0.13f), Mul(body, 0.93f), Quaternion.Euler(0f, s * -27f, 0f));
                var e = c + V(L * 0.035f, -r * 0.95f, s * L * 0.145f);
                k.Tube(new[] { e + V(-L * 0.05f, 0f, 0f), e, e + V(L * 0.035f, 0f, 0f) }, new[] { r * 0.24f, r * 0.46f, r * 0.42f }, 12, _ => trim, true, false);
                k.Tube(new[] { e, e + V(L * 0.034f, 0f, 0f) }, new[] { r * 0.35f, r * 0.35f }, 10, _ => Dark, false, true);
            }
            if (!gear) return;
            foreach (var g in new[] { V(L * 0.36f, 0f, 0f), V(-L * 0.06f, 0f, -r * 1.1f), V(-L * 0.06f, 0f, r * 1.1f) })
            {
                k.Tube(new[] { c + g, V(c.x + g.x, 0.3f, c.z + g.z) }, new[] { r * 0.08f, r * 0.08f }, 6, _ => Steel, false, false);
                foreach (float dx in new[] { -0.3f, 0.3f }) Wheel(k, V(c.x + g.x + dx * r, r * 0.3f, c.z + g.z), r * 0.3f, r * 0.35f, Steel);
            }
        }

        static void Wheel(MeshKit k, Vector3 c, float r, float w, Color rim)
        {
            k.Tube(new[] { c + Vector3.back * w * 0.5f, c + Vector3.forward * w * 0.5f }, new[] { r, r }, 14, _ => Dark, true, true);
            k.Tube(new[] { c + Vector3.back * (w * 0.5f + 0.025f), c }, new[] { r * 0.6f, r * 0.6f }, 12, _ => rim, true, false);
        }

        static void Car(MeshKit k, Vector3 p, Color body, Color trim, bool suv)
        {
            Anchor(k, p);
            float cab = suv ? 0.72f : 0.55f, hood = suv ? 0.42f : 0.34f;
            k.Frustum(p + V(0f, 0.28f, 0f), new Vector2(4.6f, 1.9f), 0.34f, new Vector2(4.7f, 1.95f), 0f, body);
            k.Frustum(p + V(0f, 0.62f, 0f), new Vector2(4.7f, 1.95f), hood, new Vector2(4.5f, 1.85f), -0.03f, body);
            float cy = 0.62f + hood;
            k.Frustum(p + V(-0.45f, cy, 0f), new Vector2(3f, 1.76f), cab, new Vector2(suv ? 2.5f : 1.9f, 1.45f), -0.12f, H("#26384C"));
            k.Box(p + V(-0.57f, cy + cab + 0.03f, 0f), V(suv ? 2.55f : 1.95f, 0.08f, 1.48f), body);
            k.Frustum(p + V(-0.5f, cy, 0f), new Vector2(0.14f, 1.82f), cab, new Vector2(0.12f, 1.5f), 0f, body);
            k.Box(p + V(0f, 0.72f, -0.985f), V(4.1f, 0.05f, 0.03f), trim);
            foreach (float x in new[] { -0.9f, 0.25f }) k.Box(p + V(x, cy - 0.12f, -0.96f), V(0.24f, 0.05f, 0.05f), trim);
            k.Box(p + V(2.36f, 0.72f, 0f), V(0.1f, 0.52f, 0.8f), trim); // upright grille, no badge
            k.Tube(new[] { p + V(2.2f, cy, 0f), p + V(2.16f, cy + 0.17f, 0f) }, new[] { 0.03f, 0.05f }, 6, _ => Gold, false, true); // golden mascot
            foreach (float x in new[] { -1.45f, 1.48f })
            foreach (float z in new[] { -0.86f, 0.86f }) Wheel(k, p + V(x, 0.38f, z), 0.38f, 0.25f, trim);
            k.emission = 0.7f;
            foreach (float z in new[] { -0.7f, 0.7f }) { k.Box(p + V(2.35f, 0.8f, z), V(0.1f, 0.18f, 0.36f), H("#FFF6D8")); k.Box(p + V(-2.36f, 0.8f, z), V(0.08f, 0.16f, 0.36f), H("#FF4B4B")); }
            k.emission = 0f;
        }

        static void Helicopter(MeshKit k, Vector3 c, float s, Color body, bool rotor = true)
        {
            k.Blob(c, V(1f, 0.55f, 0.5f) * s, Quaternion.identity, 2, 0f, 1f, 0, (d, _) => d.x < -0.45f && d.y > -0.25f ? H("#8FD0EE") : body); // flies to the left
            k.Tube(new[] { c + V(0.6f, 0.12f, 0f) * s, c + V(2f, 0.32f, 0f) * s }, new[] { 0.26f * s, 0.08f * s }, 8, _ => body, false, true);
            k.Box(c + V(2f, 0.55f, 0f) * s, V(0.26f, 0.65f, 0.06f) * s, Mul(body, 0.8f), Quaternion.Euler(0f, 0f, -18f));
            foreach (float z in new[] { -0.4f, 0.4f })
            {
                k.Tube(new[] { c + V(-0.9f, -0.72f, z) * s, c + V(0.8f, -0.72f, z) * s }, new[] { 0.045f * s, 0.045f * s }, 6, _ => Dark, true, true);
                foreach (float x in new[] { -0.4f, 0.4f }) k.Tube(new[] { c + V(x, -0.4f, z * 0.7f) * s, c + V(x, -0.72f, z) * s }, new[] { 0.035f * s, 0.035f * s }, 5, _ => Dark, false, false);
            }
            k.Tube(new[] { c + V(0f, 0.5f, 0f) * s, c + V(0f, 0.75f, 0f) * s }, new[] { 0.08f * s, 0.06f * s }, 6, _ => Dark, false, true);
            if (rotor) k.Box(c + V(0f, 0.76f, 0f) * s, V(3.6f, 0.04f, 0.16f) * s, Dark, Quaternion.Euler(0f, 25f, 0f));
            k.emission = 0.9f; k.Blob(c + V(2.05f, 0.9f, 0f) * s, Vector3.one * 0.09f * s, Quaternion.identity, 1, 0f, 1f, 0, (_, __) => H("#FF3A30"));
            k.Blob(c + V(-0.6f, -0.45f, 0f) * s, V(0.16f, 0.1f, 0.16f) * s, Quaternion.identity, 1, 0f, 1f, 0, (_, __) => White); k.emission = 0f;
        }

        // ------------------------------------------------------------------ animal staff and fans

        enum Animal { Fox, Bear, Elephant, Zebra, Tiger, Bull, Rabbit, Giraffe, Leopard, Wolf, Monkey }
        static readonly Color[] Suits = { H("#26304A"), H("#3A3A46"), H("#5E3B28"), H("#6A2433"), H("#2E4A48"), H("#E6DDCB") };

        static void Crowd(MeshKit k, float x0, float x1, float z, int n, System.Random rng)
        {
            for (int i = 0; i < n; i++)
            {
                var a = (Animal)rng.Next(11);
                float h = a == Animal.Elephant ? 2.15f : a == Animal.Giraffe ? 2.4f : a == Animal.Bear || a == Animal.Bull ? 1.95f : a == Animal.Rabbit || a == Animal.Monkey ? 1.35f : 1.7f;
                Person(k, V(Mathf.Lerp(x0, x1, (i + R(rng, 0.2f, 0.8f)) / n), 0f, z + R(rng, -0.6f, 0.5f)), a, h, Pick(rng, Suits), rng.NextDouble() < 0.5);
            }
        }

        /// <summary>A small animal in a suit, facing the camera, optionally cheering.</summary>
        static void Person(MeshKit k, Vector3 p, Animal a, float h, Color suit, bool cheer = false)
        {
            Anchor(k, p);
            float wide = a == Animal.Elephant || a == Animal.Bear || a == Animal.Bull ? 1.3f : 1f;
            Color fur, light = H("#F3E6D2");
            switch (a)
            {
                case Animal.Fox: fur = H("#DB6A2A"); break;
                case Animal.Bear: fur = H("#6B452C"); light = H("#A87C56"); break;
                case Animal.Elephant: fur = H("#8E8C94"); light = H("#B5B1B6"); break;
                case Animal.Zebra: fur = White; light = H("#4A4650"); break;
                case Animal.Tiger: fur = H("#E88B30"); break;
                case Animal.Bull: fur = H("#5E3A28"); light = H("#9A6E58"); break;
                case Animal.Rabbit: fur = H("#D8CEC4"); break;
                case Animal.Giraffe: fur = H("#E2B15E"); break;
                case Animal.Leopard: fur = H("#E3B261"); break;
                case Animal.Wolf: fur = H("#7C8796"); light = H("#D5DAE0"); break;
                default: fur = H("#8A5A36"); light = H("#E0B48C"); break;
            }
            foreach (float s in new[] { -1f, 1f })
            {
                k.Tube(new[] { p + V(s * 0.075f * wide, 0.04f, 0f) * h, p + V(s * 0.07f * wide, 0.44f, 0f) * h }, new[] { 0.055f * h, 0.07f * wide * h }, 8, _ => Mul(suit, 0.85f), false, false);
                k.Blob(p + V(s * 0.075f * wide, 0.025f, -0.04f) * h, V(0.055f, 0.035f, 0.09f) * h, Quaternion.identity, 1, 0f, 1f, 0, (_, __) => Dark);
                var sh = p + V(s * 0.14f * wide, 0.71f, 0f) * h;
                var hand = cheer ? p + V(s * 0.21f * wide, 0.98f, -0.06f) * h : p + V(s * 0.06f, 0.55f, -0.17f * wide) * h;
                var elbow = cheer ? p + V(s * 0.26f * wide, 0.8f, -0.02f) * h : p + V(s * 0.2f * wide, 0.56f, -0.05f) * h;
                k.Tube(new[] { sh, elbow, hand }, new[] { 0.05f * h, 0.042f * h, 0.036f * h }, 7, _ => suit, true, true);
                k.Blob(hand, Vector3.one * 0.042f * h, Quaternion.identity, 1, 0f, 1f, 0, (_, __) => fur);
            }
            k.Lathe(p, new[] { 0.4f * h, 0.52f * h, 0.68f * h, 0.76f * h, 0.8f * h }, new[] { 0.125f * wide * h, 0.13f * wide * h, 0.16f * wide * h, 0.12f * wide * h, 0.05f * h }, 12, 0f, 1, _ => suit, true);
            float front = -0.158f * wide * h;
            k.Quad(k.Add(p + V(-0.05f * h, 0.76f * h, front * 0.86f), White), k.Add(p + V(0.05f * h, 0.76f * h, front * 0.86f), White), k.Add(p + V(0.012f * h, 0.55f * h, front), White), k.Add(p + V(-0.012f * h, 0.55f * h, front), White), Vector3.back);
            k.Box(p + V(0f, 0.68f * h, front * 1.02f), V(0.022f, 0.14f, 0.012f) * h, a == Animal.Zebra ? Gold : Red);

            var c = p + Vector3.up * h * (a == Animal.Giraffe ? 1.06f : 0.9f);
            if (a == Animal.Giraffe) k.Tube(new[] { p + Vector3.up * h * 0.76f, c }, new[] { 0.055f * h, 0.045f * h }, 8, _ => fur, false, false);
            float r = 0.115f * h * (wide > 1f ? 1.12f : 1f);
            k.Blob(c, V(r, r * 1.02f, r * 0.95f), Quaternion.identity, 2, 0f, 1f, 0, (d, _) =>
            {
                if (a == Animal.Tiger || a == Animal.Zebra) return Mathf.Sin(d.y * 17f + Mathf.Abs(d.x) * 5f) > 0.45f && d.z > -0.75f ? Dark : fur;
                if (a == Animal.Leopard || a == Animal.Giraffe) return MeshKit.Noise(d * 5f, 3) > 0.3f && d.z > -0.8f ? H("#8A5A2A") : fur;
                return fur;
            });
            float sn = a == Animal.Fox || a == Animal.Wolf || a == Animal.Zebra || a == Animal.Giraffe ? 0.75f : 0.45f;
            if (a != Animal.Elephant)
            {
                k.Blob(c + V(0f, -0.28f, -0.8f) * r, V(0.52f, 0.4f, sn) * r, Quaternion.identity, 1, 0f, 1f, 0, (_, __) => light);
                k.Blob(c + V(0f, -0.12f, -0.8f - sn * 0.9f) * r, V(0.17f, 0.13f, 0.12f) * r, Quaternion.identity, 1, 0f, 1f, 0, (_, __) => Dark);
            }
            else k.Tube(new[] { c + V(0f, -0.1f, -0.9f) * r, c + V(0f, -0.9f, -1.25f) * r, c + V(0.15f, -1.7f, -1.15f) * r }, new[] { r * 0.32f, r * 0.24f, r * 0.15f }, 8, _ => fur, true, true);
            foreach (float s in new[] { -1f, 1f })
            {
                k.Blob(c + V(s * 0.38f, 0.22f, -0.86f) * r, V(0.17f, 0.21f, 0.1f) * r, Quaternion.identity, 1, 0f, 1f, 0, (_, __) => White);
                k.Blob(c + V(s * 0.36f, 0.2f, -0.95f) * r, V(0.09f, 0.12f, 0.06f) * r, Quaternion.identity, 1, 0f, 1f, 0, (_, __) => Dark);
                if (a == Animal.Elephant) { k.Blob(c + V(s * 1.35f, 0.1f, 0.1f) * r, V(0.85f, 1f, 0.14f) * r, Quaternion.identity, 2, 0f, 1f, 0, (_, __) => fur); k.Tube(new[] { c + V(s * 0.35f, -0.5f, -0.85f) * r, c + V(s * 0.5f, -0.95f, -1.3f) * r }, new[] { r * 0.12f, r * 0.03f }, 6, _ => White, false, true); }
                else if (a == Animal.Rabbit) k.Blob(c + V(s * 0.35f, 1.6f, 0f) * r, V(0.2f, 0.85f, 0.13f) * r, Quaternion.identity, 1, 0f, 1f, 0, (_, __) => fur);
                else if (a == Animal.Fox || a == Animal.Wolf) k.Tube(new[] { c + V(s * 0.55f, 0.6f, 0f) * r, c + V(s * 0.75f, 1.5f, 0f) * r }, new[] { r * 0.36f, 0.01f }, 6, _ => fur, false, false);
                else if (a == Animal.Bull)
                {
                    k.Tube(new[] { c + V(s * 0.6f, 0.65f, 0f) * r, c + V(s * 1.35f, 0.8f, 0f) * r, c + V(s * 1.5f, 1.6f, 0f) * r }, new[] { r * 0.2f, r * 0.15f, 0.01f }, 7, _ => H("#D9C9A8"), true, false);
                    k.Blob(c + V(s * 1.1f, 0.3f, 0f) * r, V(0.4f, 0.17f, 0.12f) * r, Quaternion.identity, 1, 0f, 1f, 0, (_, __) => fur);
                }
                else k.Blob(c + V(s * (a == Animal.Monkey ? 1.05f : 0.72f), a == Animal.Monkey ? 0.1f : 0.78f, 0f) * r, V(0.32f, 0.34f, 0.16f) * r, Quaternion.identity, 1, 0f, 1f, 0, (_, __) => a == Animal.Monkey ? light : fur);
            }
        }

        // ------------------------------------------------------------------ props

        static void Lamp(MeshKit k, Vector3 p)
        {
            Anchor(k, p);
            k.Tube(new[] { p, p + Vector3.up * 4f }, new[] { 0.09f, 0.05f }, 8, _ => Dark, false, true);
            k.Tube(new[] { p + Vector3.up * 3.95f, p + V(0.4f, 4.25f, 0f), p + V(1f, 4.2f, 0f) }, new[] { 0.045f, 0.04f, 0.04f }, 6, _ => Dark, false, true);
            k.emission = 0.8f; k.Blob(p + V(1f, 4.08f, 0f), V(0.26f, 0.13f, 0.2f), Quaternion.identity, 1, 0f, 1f, 0, (_, __) => H("#FFC673")); k.emission = 0f;
        }

        static void Palm(MeshKit k, Vector3 p, float h, System.Random rng)
        {
            Anchor(k, p);
            if (_street) k.Lathe(p, new[] { 0f, 0.1f, 0.6f, 0.68f }, new[] { 0.4f, 0.45f, 0.6f, 0.64f }, 14, 0f, 1, y => y > 0.55f || y < 0.05f ? Gold : White, true);
            float lean = R(rng, -0.5f, 0.5f); var top = p + V(lean, h, 0f);
            k.Tube(new[] { p + Vector3.up * 0.3f, p + V(lean * 0.3f, h * 0.5f, 0f), top }, new[] { h * 0.032f, h * 0.025f, h * 0.02f }, 8, _ => H("#9A6C42"), false, true);
            float len = h * 0.36f;
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.PI * 2f / 9f + R(rng, -0.15f, 0.15f); var o = V(Mathf.Cos(a), 0f, Mathf.Sin(a));
                k.Tube(new[] { top, top + o * len * 0.4f + Vector3.up * len * 0.22f, top + o * len * 0.8f + Vector3.up * len * 0.05f, top + o * len * 1.05f + Vector3.down * len * 0.4f },
                    new[] { len * 0.05f, len * 0.11f, len * 0.09f, 0.01f }, 5, s => Color.Lerp(Leaf, LeafLight, s / 3f), false, false);
            }
        }

        /// <summary>Slate urn with pale flowers.</summary>
        static void Urn(MeshKit k, Vector3 p, System.Random rng)
        {
            Anchor(k, p);
            k.Lathe(p, new[] { 0f, 0.1f, 0.25f, 0.7f, 0.95f, 1.05f }, new[] { 0.36f, 0.34f, 0.14f, 0.42f, 0.3f, 0.4f }, 14, 0f, 1, _ => AirSlate, true);
            k.Blob(p + Vector3.up * 1.35f, V(0.55f, 0.5f, 0.5f), Quaternion.identity, 2, 0.15f, 4f, 3, (_, __) => Leaf);
            for (int i = 0; i < 16; i++)
            {
                var d = V(R(rng, -1f, 1f), R(rng, -0.3f, 1f), R(rng, -1f, 0.2f)).normalized; var c = Pick(rng, AirWhite, H("#E3B7BF"), H("#C9D6DC"));
                k.Blob(p + Vector3.up * 1.35f + Vector3.Scale(d, V(0.58f, 0.55f, 0.52f)), Vector3.one * 0.13f, Quaternion.identity, 1, 0.2f, 5f, i, (_, __) => c);
            }
        }

        static void Armchair(MeshKit k, Vector3 p)
        {
            Anchor(k, p);
            var cloth = AirTeal;
            foreach (float x in new[] { -0.55f, 0.55f }) { k.Tube(new[] { p + V(x, 0f, -0.35f), p + V(x, 0.3f, -0.35f) }, new[] { 0.05f, 0.08f }, 6, _ => AirFrame, true, true); k.Box(p + V(x, 0.62f, 0f), V(0.24f, 0.6f, 0.95f), cloth); k.Tube(new[] { p + V(x, 0.95f, -0.52f), p + V(x, 0.95f, 0.45f) }, new[] { 0.14f, 0.14f }, 8, _ => H("#4B8792"), true, true); }
            k.Box(p + V(0f, 0.48f, 0f), V(1f, 0.36f, 0.95f), cloth); k.Blob(p + V(0f, 0.7f, -0.05f), V(0.44f, 0.12f, 0.44f), Quaternion.identity, 2, 0f, 1f, 0, (_, __) => H("#4B8792"));
            k.Box(p + V(0f, 1.05f, 0.42f), V(1.1f, 1.1f, 0.2f), cloth); k.Blob(p + V(0f, 1.62f, 0.42f), V(0.6f, 0.22f, 0.14f), Quaternion.identity, 2, 0f, 1f, 0, (_, __) => AirTeal);
        }

        static void Suitcase(MeshKit k, Vector3 p, Vector3 s, Color c, bool handle)
        {
            k.Box(p + Vector3.up * (s.y * 0.5f + 0.05f), s, c);
            for (int i = -1; i <= 1; i++) k.Box(p + V(i * s.x * 0.27f, s.y * 0.5f + 0.05f, 0f), V(s.x * 0.07f, s.y * 1.015f, s.z * 1.05f), Mul(c, 0.8f));
            foreach (float x in new[] { -0.36f, 0.36f }) k.Tube(new[] { p + V(x * s.x, 0.05f, -s.z * 0.45f), p + V(x * s.x, 0.05f, s.z * 0.45f) }, new[] { 0.05f, 0.05f }, 8, _ => Dark, true, true);
            k.Box(p + V(0f, s.y * 0.72f, -s.z * 0.53f), V(0.12f, 0.12f, 0.03f), Gold);
            if (!handle) { k.Tube(new[] { p + V(-0.09f, s.y + 0.04f, 0f), p + V(0f, s.y + 0.12f, 0f), p + V(0.09f, s.y + 0.04f, 0f) }, new[] { 0.02f, 0.02f, 0.02f }, 6, _ => Dark, false, false); return; }
            float hy = s.y + 0.27f;
            foreach (float x in new[] { -0.1f, 0.1f }) k.Tube(new[] { p + V(x, s.y, 0f), p + V(x, hy, 0f) }, new[] { 0.014f, 0.014f }, 6, _ => Steel, false, false);
            k.Tube(new[] { p + V(-0.12f, hy, 0f), p + V(0.12f, hy, 0f) }, new[] { 0.028f, 0.028f }, 6, _ => Dark, true, true);
        }

        /// <summary>Hotel-style golden luggage cart loaded with bags (0.8 m × 1.35 m at scale 1).</summary>
        static void BellCart(MeshKit k, Vector3 p, float s)
        {
            Anchor(k, p);
            k.Box(p + V(0f, 0.17f, 0f) * s, V(0.8f, 0.07f, 0.62f) * s, Velvet); k.Box(p + V(0f, 0.12f, 0f) * s, V(0.84f, 0.05f, 0.66f) * s, Gold);
            foreach (float x in new[] { -0.3f, 0.3f }) foreach (float z in new[] { -0.24f, 0.24f }) Wheel(k, p + V(x, 0.07f, z) * s, 0.07f * s, 0.06f * s, Gold);
            foreach (float z in new[] { -0.26f, 0.26f })
                k.Tube(new[] { p + V(-0.37f, 0.18f, z) * s, p + V(-0.37f, 1.05f, z) * s, p + V(-0.2f, 1.28f, z) * s, p + V(0.2f, 1.28f, z) * s, p + V(0.37f, 1.05f, z) * s, p + V(0.37f, 0.18f, z) * s },
                    new[] { 0.028f * s, 0.028f * s, 0.028f * s, 0.028f * s, 0.028f * s, 0.028f * s }, 8, _ => Gold, false, false);
            k.Tube(new[] { p + V(0f, 1.28f, -0.26f) * s, p + V(0f, 1.28f, 0.26f) * s }, new[] { 0.028f * s, 0.028f * s }, 6, _ => Gold, false, false);
            k.Box(p + V(0f, 0.38f, 0f) * s, V(0.66f, 0.34f, 0.44f) * s, H("#7A3FA0")); k.Box(p + V(-0.02f, 0.68f, 0f) * s, V(0.56f, 0.24f, 0.4f) * s, H("#1F5E63")); k.Box(p + V(0.04f, 0.9f, 0f) * s, V(0.4f, 0.18f, 0.34f) * s, White);
            foreach (float x in new[] { -0.2f, 0.2f }) k.Box(p + V(x, 0.38f, -0.01f) * s, V(0.06f, 0.35f, 0.45f) * s, Gold);
        }

        // ------------------------------------------------------------------ obstacles
        // Different objects in every stage, all built to the visual sizes in TrackCatalog, so the
        // hitboxes and the fairness checks are unchanged. Return value = burst colour.

        public static Color Small(MeshKit k, Theme t)
        {
            if (t == Theme.Fern) return AirSmall(k);
            if (t == Theme.Canyon) { var c = BossSmall(k); k.Scale(1.3f); return c; }
            return CampBarrel(k);
        }

        public static Color Tall(MeshKit k, Theme t)
        {
            if (t == Theme.Fern) { BellCart(k, Vector3.zero, 1.2f); return Gold; }
            if (t == Theme.Canyon) { var c = BossTall(k); k.Scale(1.14f); return c; }
            return CampTarget(k);
        }

        public static Color Double(MeshKit k, Theme t) => t == Theme.Fern ? AirTug(k) : t == Theme.Canyon ? BossSafe(k) : CampDrums(k);

        public static Color Low(MeshKit k, Theme t) => t == Theme.Fern ? AirConveyor(k) : t == Theme.Canyon ? BossTable(k) : CampSandbags(k);

        public static Color Hurdle(MeshKit k, Theme t)
        {
            if (t == Theme.Fern) return AirEngine(k);
            if (t == Theme.Ember) return CampJeep(k);
            return BossCar(k);
        }

        /// <summary>Rolling obstacle, centred on its axis (Z).</summary>
        public static Color Roller(MeshKit k, Theme t)
        {
            float r = TrackCatalog.BoulderR;
            if (t == Theme.Fern) // golden globe off its stand
            {
                k.Blob(Vector3.zero, Vector3.one * r, Quaternion.identity, 4, 0f, 1f, 0, (d, _) => Mathf.Abs(d.z) < 0.03f ? GoldDeep : MeshKit.Noise(d * 2.3f, 11) > 0.08f ? Gold : H("#2F6E9E"));
                return Gold;
            }
            if (t == Theme.Ember) return CampMine(k);
            return BossRoller(k);
        }

        /// <summary>Flying obstacle without flapping wings; rotors go in <paramref name="rotor"/>, spinning about Y at the returned height.</summary>
        public static float Flyer(MeshKit k, MeshKit rotor, Theme t, out Color fx)
        {
            if (t == Theme.Ember)
            {
                Helicopter(k, V(-0.12f, -0.03f, 0f), 0.4f, H("#7F8C5C"), false); fx = H("#A9B57A");
                foreach (float a in new[] { 0f, 90f }) rotor.Box(Vector3.zero, V(1.25f, 0.02f, 0.08f), Dark, Quaternion.Euler(0f, a, 0f));
                return 0.27f;
            }
            if (t == Theme.Fern) { AirJet(k); fx = Gold; return 0f; }
            return BossFlyer(k, out fx);
        }

        /// <summary>Dollar sign embossed on both faces of the coin (disc axis along Z).</summary>
        public static void Dollar(MeshKit k, float r, float z, Color c)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 P(float x, float y) => V(-s * x * r, y * r, s * z);
                float w = r * 0.075f;
                var path = new Vector3[15]; var radii = new float[15];
                for (int i = 0; i < 15; i++)
                {
                    float a = Mathf.Deg2Rad * (i < 8 ? Mathf.Lerp(20f, 270f, i / 7f) : Mathf.Lerp(90f, -160f, (i - 7) / 7f));
                    path[i] = P(Mathf.Cos(a) * 0.29f, (i < 8 ? 0.235f : -0.235f) + Mathf.Sin(a) * 0.235f); radii[i] = w * 1.15f;
                }
                k.Tube(path, radii, 6, _ => c, true, true);
                k.Tube(new[] { P(0f, 0.64f), P(0f, -0.64f) }, new[] { w, w }, 6, _ => c, true, true);
            }
        }

        /// <summary>The everyday pickup: a plump yellow money bag, tied at the neck, with a dollar sign on front and back.</summary>
        public static void MoneyBag(MeshKit k)
        {
            // Soft colours and few, thick shapes: it is seen small, moving and often.
            var cloth = H("#E9BC55"); var light = H("#EFC96E"); var fold = H("#D2A040"); var rope = H("#A0703A"); var ink = H("#6A4B1F");
            float[] y = { -0.34f, -0.33f, -0.28f, -0.2f, -0.1f, 0f, 0.09f, 0.16f, 0.205f, 0.23f };
            float[] r = { 0.17f, 0.24f, 0.305f, 0.34f, 0.35f, 0.32f, 0.255f, 0.175f, 0.115f, 0.1f };
            k.Lathe(Vector3.zero, y, r, 28, 0f, 1, h => h < -0.3f ? fold : h > 0.15f ? light : cloth, false);
            k.Lathe(Vector3.zero, new[] { -0.341f, -0.34f }, new[] { 0.0f, 0.17f }, 28, 0f, 1, _ => fold, false);
            // Rope round the neck.
            k.Lathe(Vector3.zero, new[] { 0.2f, 0.215f, 0.245f, 0.26f }, new[] { 0.1f, 0.14f, 0.14f, 0.1f }, 20, 0f, 1, _ => rope, true);
            // Gathered cloth above the rope.
            k.Lathe(Vector3.zero, new[] { 0.25f, 0.3f, 0.36f, 0.33f }, new[] { 0.09f, 0.15f, 0.2f, 0.06f }, 20, 0f, 1, h => h > 0.34f ? light : cloth, true);
            // The dollar sign follows the round belly.
            float Radius(float h) { for (int i = 1; i < y.Length; i++) if (h <= y[i]) return Mathf.Lerp(r[i - 1], r[i], (h - y[i - 1]) / (y[i] - y[i - 1])); return r[r.Length - 1]; }
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 P(float x, float h) { float q = Radius(h); return V(-s * x, h, s * (Mathf.Sqrt(Mathf.Max(0f, q * q - x * x)) + 0.008f)); }
                void Line(float w, Vector2[] p) => k.Tube(System.Array.ConvertAll(p, v => P(v.x, v.y)), System.Array.ConvertAll(p, _ => w), 7, _ => ink, true, true);
                var curve = new Vector2[17];
                for (int i = 0; i <= 8; i++) { float a = Mathf.Deg2Rad * Mathf.Lerp(25f, 270f, i / 8f); curve[i] = new Vector2(Mathf.Cos(a) * -0.115f * -1f, -0.055f + Mathf.Sin(a) * 0.07f); }
                for (int i = 1; i <= 8; i++) { float a = Mathf.Deg2Rad * Mathf.Lerp(90f, -155f, i / 8f); curve[8 + i] = new Vector2(Mathf.Cos(a) * 0.115f, -0.195f + Mathf.Sin(a) * 0.07f); }
                Line(0.036f, curve);
                Line(0.028f, new[] { new Vector2(0f, 0.065f), new Vector2(0f, 0f), new Vector2(0f, -0.06f), new Vector2(0f, -0.125f), new Vector2(0f, -0.19f), new Vector2(0f, -0.25f), new Vector2(0f, -0.3f) });
            }
        }

        /// <summary>The cyan bullseye that marks obstacles made for the gun.</summary>
        static void Bullseye(MeshKit k, float y, float z, float r)
        {
            k.emission = 0.45f;
            for (int i = 0; i < 3; i++)
            {
                var c = i % 2 == 0 ? H("#58D8EE") : H("#163446"); float q = r * (1f - i * 0.34f);
                k.Tube(new[] { V(0f, y, z - i * 0.012f), V(0f, y, z - 0.03f - i * 0.012f) }, new[] { q, q }, 18, _ => c, true, true);
            }
            k.emission = 0f;
        }

        /// <summary>Two street crates, one on the other. Breakable.</summary>
        public static Color CrateStack(MeshKit k)
        {
            Color plank = H("#2F6FB5"), edge = H("#F2C230");
            void Crate(float y, float w, float h, float turn)
            {
                var q = Quaternion.Euler(0f, turn, 0f); var c = V(0f, y + h * 0.5f, 0f);
                k.Box(c, V(w * 0.94f, h * 0.94f, w * 0.84f), plank, q);
                foreach (float s in new[] { -1f, 1f })
                {
                    k.Box(c + V(0f, s * h * 0.44f, 0f), V(w, h * 0.12f, w * 0.9f), edge, q);
                    foreach (float t in new[] { -1f, 1f }) k.Box(c + q * V(s * w * 0.45f, 0f, t * w * 0.4f), V(w * 0.1f, h, w * 0.1f), edge, q);
                }
            }
            Crate(0f, 1.25f, 0.8f, 0f); Crate(0.8f, 0.84f, 0.65f, 0f);
            Bullseye(k, 0.4f, -0.55f, 0.26f); Bullseye(k, 1.125f, -0.37f, 0.2f);
            return plank;
        }

        /// <summary>Striped roadworks barrier. Breakable.</summary>
        public static Color Barricade(MeshKit k)
        {
            Color orange = H("#F0803A"), pale = H("#EFE8E0"), leg = H("#3A4258");
            foreach (float x in new[] { -0.62f, 0.62f })
            {
                k.Box(V(x, 0.5f, 0f), V(0.1f, 1f, 0.12f), leg);
                k.Box(V(x, 0.05f, 0f), V(0.16f, 0.1f, 0.8f), leg);
            }
            foreach (float y in new[] { 0.36f, 0.86f })
                for (int i = 0; i < 6; i++) k.Box(V(-0.665f + i * 0.266f, y, -0.05f), V(0.267f, 0.34f, 0.1f), i % 2 == 0 ? orange : pale);
            Bullseye(k, 0.62f, -0.12f, 0.27f);
            return orange;
        }

        /// <summary>Bundle of banknotes with a paper band.</summary>
        public static void Cash(MeshKit k)
        {
            var note = H("#3FA45A"); var edge = H("#E9F3DC");
            for (int i = 0; i < 5; i++) k.Box(V(i % 2 == 0 ? 0f : 0.012f, 0f, -0.08f + i * 0.04f), V(0.66f, 0.36f, 0.03f), i % 2 == 0 ? note : edge);
            k.Box(Vector3.zero, V(0.6f, 0.3f, 0.2f), H("#63C27B"));
            k.Box(V(-0.21f, 0f, 0f), V(0.09f, 0.38f, 0.215f), edge); k.Box(V(0.21f, 0f, 0f), V(0.09f, 0.38f, 0.215f), edge);
            Dollar(k, 0.21f, 0.105f, White);
        }

        public static void GoldBar(MeshKit k)
        {
            k.Frustum(V(0f, -0.15f, 0f), new Vector2(0.72f, 0.36f), 0.3f, new Vector2(0.54f, 0.24f), 0f, Gold);
            k.Box(V(0f, 0.152f, 0f), V(0.44f, 0.02f, 0.15f), GoldPale);
        }

        public static void Crown(MeshKit k)
        {
            k.Blob(V(0f, -0.02f, 0f), V(0.29f, 0.24f, 0.29f), Quaternion.identity, 3, 0f, 1f, 0, (_, __) => Velvet);
            k.Lathe(V(0f, -0.28f, 0f), new[] { 0f, 0.02f, 0.05f, 0.14f, 0.17f, 0.19f }, new[] { 0.33f, 0.35f, 0.335f, 0.335f, 0.36f, 0.33f }, 24, 0f, 1, _ => Gold, true);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f; var d = V(Mathf.Cos(a), 0f, Mathf.Sin(a)); bool tall = i % 2 == 0;
                float top = tall ? 0.24f : 0.1f;
                k.Tube(new[] { d * 0.32f + V(0f, -0.12f, 0f), d * 0.37f + V(0f, top, 0f) }, new[] { 0.1f, 0.02f }, 8, _ => Gold, false, true);
                k.Blob(d * 0.375f + V(0f, top + 0.03f, 0f), Vector3.one * (tall ? 0.055f : 0.04f), Quaternion.identity, 2, 0f, 1f, 0, (_, __) => GoldPale);
                k.Blob(d * 0.34f + V(0f, -0.185f, 0f), Vector3.one * 0.045f, Quaternion.identity, 1, 0f, 1f, 0, (_, __) => tall ? H("#E02440") : H("#5CCBF5"));
            }
            k.Blob(V(0f, 0.24f, 0f), Vector3.one * 0.06f, Quaternion.identity, 2, 0f, 1f, 0, (_, __) => Gold);
        }

        /// <summary>Glowing double "up" arrows facing the player: this one needs a double jump.</summary>
        static void DoubleUp(MeshKit k, float y, float z, float s, Color c)
        {
            k.emission = 0.85f;
            for (int i = 0; i < 2; i++) foreach (float x in new[] { -1f, 1f })
                k.Box(V(x * 0.12f * s, y + i * 0.27f * s, z), V(0.36f * s, 0.1f * s, 0.05f), c, Quaternion.Euler(0f, 0f, x * -42f));
            k.emission = 0f;
        }

        /// <summary>Three metres tall: only a double jump clears it.</summary>
        public static Color Tower(MeshKit k, Theme t)
        {
            if (t == Theme.Fern) return AirTower(k);
            if (t == Theme.Canyon) return BossTower(k);
            return CampTower(k);
        }

        public static void Diamond(MeshKit k, float r)
        {
            var a = H("#BFF4FF"); var b = H("#5CCBF5"); var top = H("#F2FDFF");
            const int n = 8;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Vector3 G(float ang, float rad, float y) => V(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad) * r;
                var mid = G((a0 + a1) * 0.5f, 1f, 0f); var c = i % 2 == 0 ? a : b; var c2 = i % 2 == 0 ? b : a;
                k.Tri(k.Add(G(a0, 0.95f, 0.28f), c), k.Add(G(a1, 0.95f, 0.28f), c), k.Add(V(0f, -r, 0f), c), mid);
                k.Quad(k.Add(G(a0, 0.95f, 0.28f), c2), k.Add(G(a1, 0.95f, 0.28f), c2), k.Add(G(a1, 0.56f, 0.72f), c2), k.Add(G(a0, 0.56f, 0.72f), c2), mid + Vector3.up * r);
                k.Tri(k.Add(G(a0, 0.56f, 0.72f), top), k.Add(G(a1, 0.56f, 0.72f), top), k.Add(V(0f, 0.72f * r, 0f), top), Vector3.up);
            }
        }
    }
}
