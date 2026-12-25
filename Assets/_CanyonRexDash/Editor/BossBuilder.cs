using UnityEngine;

namespace CanyonRexDash.EditorTools
{
    /// <summary>
    /// Stage 2, Boss Boulevard: a rich man's strip at sunset. Casino, bank with an open vault and the boss's
    /// club in black marble, emerald and gold, on a road like a card table; its obstacles are his toys
    /// (bomb, slot machine, barrels, road barrier, poker table, rolling casino chip, security drone, chip tower).
    /// </summary>
    static partial class CityBuilder
    {
        static readonly Color Onyx = H("#24222E"), OnyxLight = H("#3A3546"), Emerald = H("#0F7A55"), EmeraldDeep = H("#0A5040"), Felt = H("#138A5C");
        static readonly Color CashGreen = H("#58B368"), CashPale = H("#DDF0CF"), Ivory = H("#FFF4DE"), Ruby = H("#D3213F"), Amber = H("#FFC65C");

        static void Ball(MeshKit k, Vector3 c, Vector3 r, Color col, int sub = 1) =>
            k.Blob(c, r, Quaternion.identity, sub, 0f, 1f, 0, (_, __) => col);
        static void Rod(MeshKit k, Vector3 a, Vector3 b, float r0, float r1, Color c, int sides = 8, bool caps = true) =>
            k.Tube(new[] { a, b }, new[] { r0, r1 }, sides, _ => c, caps, caps);

        /// <summary>Flat card suit (0 spade, 1 heart, 2 club, 3 diamond), about 1.1 × s tall; faces the camera, or lies on the ground stretched so the low view reads it.</summary>
        static void Suit(MeshKit k, int kind, Vector3 c, float s, Color col, bool floor)
        {
            var face = floor ? Vector3.up : Vector3.back;
            Vector3 P(float u, float v) => floor ? c + V(u * s, 0f, v * s * 1.9f) : c + V(u * s, v * s, 0f);
            void Tri(float ax, float ay, float bx, float by, float cx, float cy) => k.Tri(k.Add(P(ax, ay), col), k.Add(P(bx, by), col), k.Add(P(cx, cy), col), face);
            void Disc(float x, float y, float r)
            {
                for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f, b = a + Mathf.PI / 6f; Tri(x, y, x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r, x + Mathf.Cos(b) * r, y + Mathf.Sin(b) * r); }
            }
            if (kind == 3) { Tri(-0.38f, 0f, 0f, 0.55f, 0.38f, 0f); Tri(-0.38f, 0f, 0f, -0.55f, 0.38f, 0f); return; }
            if (kind == 1) { Disc(-0.23f, 0.18f, 0.25f); Disc(0.23f, 0.18f, 0.25f); Tri(-0.46f, 0.08f, 0.46f, 0.08f, 0f, -0.52f); return; }
            Tri(0f, 0.05f, -0.2f, -0.52f, 0.2f, -0.52f); // stem
            if (kind == 0) { Disc(-0.23f, -0.1f, 0.24f); Disc(0.23f, -0.1f, 0.24f); Tri(-0.45f, -0.02f, 0.45f, -0.02f, 0f, 0.55f); }
            else { Disc(-0.24f, -0.08f, 0.23f); Disc(0.24f, -0.08f, 0.23f); Disc(0f, 0.28f, 0.23f); }
        }

        static void Bulbs(MeshKit k, Vector3 a, Vector3 b, int n, float s)
        {
            k.emission = 0.75f;
            for (int i = 0; i <= n; i++) k.Box(Vector3.Lerp(a, b, i / (float)n), Vector3.one * s, i % 2 == 0 ? Bulb : Amber);
            k.emission = 0f;
        }

        /// <summary>One strapped bundle of notes.</summary>
        static void Bundle(MeshKit k, Vector3 c, float s, float yaw = 0f)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            k.Box(c, V(0.42f, 0.13f, 0.22f) * s, CashGreen, q); k.Box(c, V(0.1f, 0.138f, 0.228f) * s, CashPale, q); k.Box(c + V(0f, 0.067f, 0f) * s, V(0.34f, 0.008f, 0.15f) * s, H("#86CF8C"), q);
        }

        static void ChipStack(MeshKit k, Vector3 p, float r, float h, int n, int first = 0)
        {
            var cols = new[] { Ruby, Onyx, Emerald, H("#6B2FA0"), H("#E8A321") };
            for (int i = 0; i < n; i++)
            {
                var c = cols[(i + first) % cols.Length]; var b = p + V(i % 2 == 0 ? 0.012f : -0.012f, i * h, 0f);
                k.Tube(new[] { b, b + V(0f, 0.02f * h, 0f), b + V(0f, 0.96f * h, 0f) }, new[] { r * 0.96f, r, r }, 18, _ => c, false, i == n - 1);
                for (int m = 0; m < 6; m++) { float a = (m + i * 0.4f) * Mathf.PI / 3f; k.Box(b + V(Mathf.Cos(a) * r * 0.96f, h * 0.48f, Mathf.Sin(a) * r * 0.96f), V(r * 0.36f, h * 0.86f, r * 0.14f), Ivory, Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f)); }
            }
        }

        static void GoldPile(MeshKit k, Vector3 p, float s, int wide)
        {
            Anchor(k, p);
            for (int row = 0; row < wide; row++) for (int i = 0; i < wide - row; i++)
                k.Frustum(p + V((i - (wide - row - 1) * 0.5f) * 0.62f, row * 0.3f, 0f) * s, new Vector2(0.6f, 0.8f) * s, 0.29f * s, new Vector2(0.44f, 0.64f) * s, 0f, (i + row) % 2 == 0 ? Gold : GoldPale);
        }

        static void Gemstone(MeshKit k, Vector3 p, float r, Color c)
        {
            var hi = Color.Lerp(c, Color.white, 0.45f);
            k.emission = 0.25f; k.Lathe(p, new[] { 0f, r * 1.05f, r * 1.45f, r * 1.46f }, new[] { 0.01f, r, r * 0.62f, 0.01f }, 8, 0f, 1, y => y > r * 1.2f ? hi : c, true); k.emission = 0f;
        }

        // ------------------------------------------------------------------ buildings

        static void DecoWindows(MeshKit k, float x0, float x1, float y0, float y1, float z, System.Random rng)
        {
            int nx = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 1.7f)), ny = Mathf.Max(1, Mathf.RoundToInt((y1 - y0) / 2.3f)); float w = (x1 - x0) / nx, h = (y1 - y0) / ny;
            for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++)
            {
                float x = x0 + (i + 0.5f) * w, y = y0 + (j + 0.5f) * h; bool lit = rng.NextDouble() < 0.62;
                k.Box(V(x, y, z - 0.03f), V(w * 0.62f, h * 0.78f, 0.1f), Gold);
                k.emission = lit ? 0.35f : 0f; k.Panel(x - w * 0.25f, x + w * 0.25f, y - h * 0.34f, y + h * 0.34f, z - 0.09f, lit ? Amber : H("#4A3A5C")); k.emission = 0f;
            }
        }

        static void DecoWing(MeshKit k, float x0, float x1, float h, float z, Color wall, int suit, System.Random rng)
        {
            float w = x1 - x0, cx = (x0 + x1) * 0.5f;
            k.Box(V(cx, h * 0.5f - 0.5f, z + 2.5f), V(w, h + 1f, 5f), wall);
            for (float x = x0; x <= x1 + 0.01f; x += w) k.Box(V(x, h * 0.5f, z - 0.05f), V(0.35f, h + 0.6f, 0.4f), Gold);
            k.Box(V(cx, h, z + 2.3f), V(w + 0.2f, 0.35f, 5.6f), Gold); k.Box(V(cx, h + 0.5f, z + 2.4f), V(w - 1f, 0.7f, 4.6f), wall); k.Box(V(cx, h + 0.9f, z + 2.3f), V(w - 0.9f, 0.18f, 4.8f), GoldPale);
            k.emission = 0.28f; k.Panel(x0 + 0.5f, x1 - 0.5f, 0.35f, 2.9f, z - 0.02f, H("#FFD08A")); k.emission = 0f; // shop window
            for (float x = x0 + 0.5f; x <= x1 - 0.4f; x += (w - 1f) / 3f) k.Box(V(x, 1.6f, z - 0.06f), V(0.12f, 2.6f, 0.12f), GoldDeep);
            k.Slope(x0 + 0.3f, x1 - 0.3f, 3.9f, z - 0.05f, 3.2f, z - 1.2f, suit % 2 == 1 ? Ruby : Emerald); k.Box(V(cx, 3.15f, z - 1.2f), V(w - 0.6f, 0.14f, 0.08f), Gold);
            for (int i = 0; i < 3; i++) Suit(k, suit, V(cx + (i - 1) * w * 0.28f, 1.7f, z - 0.1f), 1f, suit % 2 == 1 ? Ruby : Onyx, false);
            DecoWindows(k, x0 + 0.6f, x1 - 0.6f, 4.5f, h - 0.5f, z, rng);
        }

        static void Casino(MeshKit k, float w, float z)
        {
            // Stepped tower front with gold fins that rise to a crest.
            for (int s = 0; s < 4; s++)
            {
                float sw = w * (1f - s * 0.21f), sh = 9f + s * 2.4f;
                k.Box(V(0f, sh * 0.5f - 0.5f, z + 2.4f - s * 0.12f), V(sw, sh + 1f, 5f), s % 2 == 0 ? Onyx : EmeraldDeep);
                k.Box(V(0f, sh, z + 2.3f - s * 0.12f), V(sw + 0.25f, 0.3f, 5.4f), Gold);
                foreach (float x in new[] { -0.5f, 0.5f }) { k.Box(V(x * (sw - 0.4f), sh * 0.5f + 0.4f, z - 0.2f - s * 0.12f), V(0.35f, sh + 1.4f, 0.4f), Gold); k.Frustum(V(x * (sw - 0.4f), sh + 1.1f, z - 0.2f - s * 0.12f), new Vector2(0.4f, 0.4f), 0.9f, new Vector2(0.05f, 0.05f), 0f, GoldPale); }
            }
            float f = z - 0.62f;
            // Sunburst with a giant chip.
            for (int i = 0; i < 11; i++) { float a = Mathf.PI * i / 10f; k.Box(V(Mathf.Cos(a) * 2.4f, 12.6f + Mathf.Sin(a) * 2.4f, f + 0.35f), V(1.9f, 0.18f, 0.12f), i % 2 == 0 ? Gold : GoldPale, Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg)); }
            Rod(k, V(0f, 12.6f, f - 0.05f), V(0f, 12.6f, f + 0.4f), 1.7f, 1.7f, Ruby, 28); Rod(k, V(0f, 12.6f, f - 0.1f), V(0f, 12.6f, f), 1.15f, 1.15f, Ivory, 24);
            for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; k.Box(V(Mathf.Cos(a) * 1.44f, 12.6f + Mathf.Sin(a) * 1.44f, f - 0.06f), V(0.5f, 0.4f, 0.08f), Ivory, Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg)); }
            Suit(k, 0, V(0f, 12.6f, f - 0.13f), 1.5f, Onyx, false);
            // Marquee.
            k.Box(V(0f, 6.9f, f - 0.3f), V(w * 0.8f, 2.7f, 0.8f), H("#7A1230")); k.Box(V(0f, 6.9f, f - 0.35f), V(w * 0.8f + 0.3f, 3f, 0.6f), Gold);
            k.emission = 0.8f; Text(k, "CASINO", V(0f, 6.9f, f - 0.74f), 0.34f, H("#FFE9A0")); k.emission = 0f;
            foreach (float y in new[] { 5.6f, 8.2f }) Bulbs(k, V(-w * 0.39f, y, f - 0.72f), V(w * 0.39f, y, f - 0.72f), 18, 0.17f);
            // Doors under a glowing canopy, on a red carpet.
            k.Box(V(0f, 4.4f, f - 1.1f), V(9f, 0.45f, 2.6f), Gold); Bulbs(k, V(-4.3f, 4.12f, f - 2.3f), V(4.3f, 4.12f, f - 2.3f), 16, 0.15f);
            foreach (float x in new[] { -4.1f, 4.1f }) { Rod(k, V(x, 0f, f - 2f), V(x, 4.2f, f - 2f), 0.22f, 0.18f, Gold, 10, false); k.Box(V(x, 0.2f, f - 2f), V(0.7f, 0.4f, 0.7f), Onyx); }
            for (int i = -1; i <= 1; i++) { k.Box(V(i * 2.5f, 1.9f, f + 0.1f), V(2.1f, 3.8f, 0.3f), Gold); k.emission = 0.3f; k.Panel(i * 2.5f - 0.85f, i * 2.5f + 0.85f, 0.2f, 3.5f, f - 0.08f, Amber); k.emission = 0f; k.Box(V(i * 2.5f, 1.8f, f - 0.1f), V(0.12f, 3.4f, 0.08f), GoldDeep); Ball(k, V(i * 2.5f, 1.7f, f - 0.18f), Vector3.one * 0.16f, GoldPale); }
        }

        /// <summary>
        /// A light marble promenade, as calm as the airport hall: one plain low wall, slim columns far apart and open sky.
        /// Everything between the runner and the horizon stays pale and close in tone, so that only he, the obstacles and the money stand out.
        /// </summary>
        static void BossNear(MeshKit k, float width)
        {
            const float z = 11.5f; float half = width * 0.5f; var wall = H("#B8ABA6"); var rail = H("#CDC1BA"); var post = H("#A99B99");
            k.Panel(-half, half, 0f, 1.3f, z, wall); k.Box(V(0f, 1.34f, z - 0.1f), V(width, 0.12f, 0.35f), rail);
            for (int i = 0; i < 3; i++)
            {
                float x = -half + 5f + i * 10f;
                Rod(k, V(x, 1.4f, z), V(x, 8.3f, z), 0.17f, 0.15f, post, 10, false);
                k.Box(V(x, 1.5f, z), V(0.5f, 0.2f, 0.5f), rail); k.Box(V(x, 8.2f, z), V(0.5f, 0.22f, 0.5f), rail);
            }
            k.Box(V(0f, 8.5f, z), V(width, 0.3f, 0.3f), rail);
            k.Panel(-half, half, 8.5f, 16f, z + 0.05f, wall);
        }

        /// <summary>One pale grand casino far out in the haze now and then: a dome between two wings.</summary>
        static void BossMid(MeshKit k, int variant)
        {
            if (variant == 2) return;
            var body = H("#D8CDCC"); var roof = H("#CDBFBF"); var c = V(variant == 0 ? -10f : 12f, 0f, 86f);
            k.Box(c + V(0f, 2.4f, 0f), V(22f, 6.8f, 6f), body); k.Box(c + V(0f, 5.9f, 0f), V(22.6f, 0.4f, 6.4f), roof);
            k.Box(c + V(0f, 5f, -0.5f), V(8f, 9f, 6f), body); k.Box(c + V(0f, 9.6f, -0.5f), V(8.6f, 0.4f, 6.4f), roof);
            k.Blob(c + V(0f, 9.7f, -0.5f), V(3.3f, 3f, 3f), Quaternion.identity, 3, 0f, 1f, 0, (_, __) => roof);
            foreach (float x in new[] { -10.4f, 10.4f }) k.Box(c + V(x, 4f, -0.3f), V(2.6f, 8f, 6f), body);
        }

        static void BossSkyline(MeshKit k, float width, System.Random rng)
        {
            for (float x = -width * 0.5f; x < width * 0.5f;) // broad, low, windowless shapes in the haze
            {
                float w = R(rng, 16f, 30f), h = R(rng, 7f, 15f);
                k.Box(V(x + w * 0.5f, h * 0.5f - 2f, R(rng, 0f, 14f)), V(w, h + 4f, 8f), H("#C9BEC4"));
                x += w + R(rng, 4f, 16f);
            }
        }

        // ------------------------------------------------------------------ street

        /// <summary>Card-table felt with a thin gold line along both edges (short pieces, so it bends with the hills). Nothing drawn on it: shapes on the road read as things to jump over.</summary>
        static void BossPaving(MeshKit k, float x)
        {
            foreach (float z in new[] { -1.4f, 1.4f }) for (int j = 0; j < 8; j++) k.Box(V(x - 1.75f + j * 0.5f, 0.012f, z), V(0.51f, 0.03f, 0.08f), H("#C9B07A"));
        }

        static void MoneyHeap(MeshKit k, Vector3 p, float s, System.Random rng)
        {
            Anchor(k, p);
            for (int row = 0; row < 4; row++) for (int i = 0; i < 4 - row; i++) for (int d = 0; d < 2; d++)
                Bundle(k, p + V((i - (3 - row) * 0.5f) * 0.46f + R(rng, -0.04f, 0.04f), 0.07f + row * 0.135f, d * 0.26f - 0.13f) * s, s, R(rng, -9f, 9f));
        }

        // ------------------------------------------------------------------ obstacles (visual sizes: TrackCatalog)

        // Obstacles must never look like loot: no money bags, notes or bars here.
        static Color BossSmall(MeshKit k) // bomb with a burning fuse
        {
            const float r = 0.29f; var c = V(0f, r + 0.05f, 0f); var red = H("#E5263B");
            k.Tube(new[] { V(0f, 0f, 0f), V(0f, 0.07f, 0f) }, new[] { 0.25f, 0.19f }, 14, _ => red, true, true); // stand
            Ball(k, c, Vector3.one * r, H("#17151F"), 3);
            for (int i = 0; i < 20; i++) // danger band
            {
                float a = i * Mathf.PI / 10f, b = a + Mathf.PI / 10f; var col = i % 2 == 0 ? red : Ivory; const float q = r * 1.015f, h = 0.05f;
                Vector3 E(float t, float y) => c + V(Mathf.Cos(t) * q, y, Mathf.Sin(t) * q);
                var o = V(Mathf.Cos((a + b) * 0.5f), 0f, Mathf.Sin((a + b) * 0.5f));
                k.Quad(k.Add(E(a, -h), col), k.Add(E(b, -h), col), k.Add(E(b, h), col), k.Add(E(a, h), col), o);
            }
            Ball(k, c + V(-0.11f, 0.13f, -0.2f), V(0.05f, 0.035f, 0.02f), H("#6C6A7C"), 1); // shine
            Rod(k, c + V(0.05f, r * 0.93f, 0f), c + V(0.08f, r + 0.08f, 0f), 0.085f, 0.085f, Steel, 12);
            k.Tube(new[] { c + V(0.08f, r + 0.07f, 0f), c + V(0.11f, r + 0.15f, 0f), c + V(0.19f, r + 0.18f, 0f), c + V(0.25f, r + 0.13f, 0f) }, new[] { 0.024f, 0.022f, 0.02f, 0.018f }, 6, _ => H("#D9B27A"), true, true);
            var s = c + V(0.26f, r + 0.13f, 0f); k.emission = 0.9f; Ball(k, s, Vector3.one * 0.055f, H("#FFF0A0"), 1);
            for (int i = 0; i < 7; i++) { var q = Quaternion.Euler(0f, 0f, i * 360f / 7f + 10f); k.Box(s + q * V(0.095f, 0f, 0f), V(0.075f, 0.022f, 0.022f), i % 2 == 0 ? H("#FF8A1F") : H("#FFD23C"), q); }
            k.emission = 0f;
            return H("#FF7A2A");
        }

        static Color BossTall(MeshKit k) // slot machine
        {
            k.Box(V(0f, 0.27f, 0f), V(0.72f, 0.54f, 0.52f), H("#8E1230")); k.Box(V(0f, 0.55f, -0.06f), V(0.78f, 0.07f, 0.62f), Gold); k.Box(V(0f, 0.86f, 0.03f), V(0.7f, 0.58f, 0.44f), Ruby); k.Box(V(0f, 0.04f, 0f), V(0.78f, 0.08f, 0.58f), Gold);
            k.Box(V(0f, 0.86f, -0.2f), V(0.6f, 0.4f, 0.04f), Gold);
            for (int i = 0; i < 3; i++) { float x = (i - 1) * 0.18f; k.emission = 0.3f; k.Panel(x - 0.08f, x + 0.08f, 0.7f, 1.02f, -0.225f, Ivory); k.emission = 0f; Suit(k, i == 1 ? 3 : 1, V(x, 0.86f, -0.23f), 0.15f, i == 1 ? Emerald : Ruby, false); }
            Rod(k, V(0f, 1.14f, -0.16f), V(0f, 1.14f, 0.22f), 0.33f, 0.33f, Gold, 20); k.emission = 0.6f; Rod(k, V(0f, 1.16f, -0.19f), V(0f, 1.16f, -0.12f), 0.24f, 0.24f, Amber, 18); k.emission = 0f; Suit(k, 0, V(0f, 1.18f, -0.195f), 0.26f, Onyx, false);
            Rod(k, V(0.37f, 0.72f, 0f), V(0.43f, 0.76f, 0f), 0.05f, 0.05f, Steel); Rod(k, V(0.42f, 0.74f, 0f), V(0.43f, 1.08f, 0f), 0.022f, 0.022f, Steel, 6); Ball(k, V(0.43f, 1.12f, 0f), Vector3.one * 0.06f, Onyx);
            k.Box(V(0f, 0.3f, -0.27f), V(0.42f, 0.16f, 0.04f), Onyx); for (int i = 0; i < 5; i++) Rod(k, V(-0.14f + i * 0.07f, 0.26f, -0.31f), V(-0.14f + i * 0.07f, 0.26f, -0.29f), 0.05f, 0.05f, i % 2 == 0 ? Gold : GoldPale, 10);
            return Ruby;
        }

        static Color BossTable(MeshKit k) // poker table
        {
            float w = TrackCatalog.RockW * 0.5f, h = TrackCatalog.RockH;
            Rod(k, V(0f, 0f, 0f), V(0f, 0.08f, 0f), 0.36f, 0.3f, Gold, 16); Rod(k, V(0f, 0.08f, 0f), V(0f, h - 0.2f, 0f), 0.13f, 0.17f, Onyx, 12, false);
            Vector3 E(float a, float s, float y) => V(Mathf.Cos(a) * w * s, y, Mathf.Sin(a) * 0.62f * s);
            const int n = 28; int mid = k.Add(V(0f, h - 0.09f, 0f), Felt);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n, b = (i + 1) * Mathf.PI * 2f / n; var wood = Onyx; // black lacquer
                k.Tri(mid, k.Add(E(a, 0.9f, h - 0.09f), Felt), k.Add(E(b, 0.9f, h - 0.09f), Felt), Vector3.up);
                k.Quad(k.Add(E(a, 0.9f, h - 0.2f), wood), k.Add(E(b, 0.9f, h - 0.2f), wood), k.Add(E(b, 0.4f, h - 0.27f), wood), k.Add(E(a, 0.4f, h - 0.27f), wood), Vector3.down);
                k.Tube(new[] { E(a, 0.93f, h - 0.13f), E(b, 0.93f, h - 0.13f) }, new[] { 0.075f, 0.075f }, 8, _ => i % 7 == 0 ? Gold : wood, false, false);
            }
            ChipStack(k, V(-0.28f, h - 0.09f, -0.18f), 0.075f, 0.026f, 6); ChipStack(k, V(-0.1f, h - 0.09f, -0.26f), 0.075f, 0.026f, 4, 2); Bundle(k, V(0.24f, h - 0.055f, 0.1f), 0.6f, 20f);
            for (int i = 0; i < 3; i++) k.Box(V(0.1f + i * 0.12f, h - 0.02f, -0.24f), V(0.11f, 0.16f, 0.012f), Ivory, Quaternion.Euler(-24f, 0f, 10f - i * 10f));
            return Felt;
        }

        static Color BossRoller(MeshKit k) // runaway casino chip
        {
            float r = TrackCatalog.BoulderR;
            Rod(k, V(0f, 0f, -0.14f), V(0f, 0f, 0.14f), r, r, Ruby, 32);
            for (int i = 0; i < 8; i++) { var q = Quaternion.Euler(0f, 0f, i * 45f); k.Box(q * V(r * 0.88f, 0f, 0f), V(r * 0.27f, 0.17f, 0.31f), Ivory, q); }
            foreach (float s in new[] { -1f, 1f }) { Rod(k, V(0f, 0f, s * 0.1f), V(0f, 0f, s * 0.165f), r * 0.68f, r * 0.68f, Gold, 26); Rod(k, V(0f, 0f, s * 0.1f), V(0f, 0f, s * 0.175f), r * 0.6f, r * 0.6f, Ivory, 26); }
            Suit(k, 0, V(0f, 0f, -0.185f), r * 0.95f, Onyx, false);
            return Ruby;
        }

        static float BossFlyer(MeshKit k, out Color fx) // security drone
        {
            fx = H("#FF4B4B");
            Ball(k, V(0f, 0.06f, 0f), V(0.3f, 0.12f, 0.24f), Onyx, 2); k.Box(V(0f, 0.06f, 0f), V(0.56f, 0.03f, 0.44f), Gold); k.Box(V(0f, -0.12f, 0f), V(0.3f, 0.16f, 0.24f), H("#E5263B")); k.Box(V(0f, -0.12f, 0f), V(0.31f, 0.05f, 0.25f), Ivory); Rod(k, V(-0.16f, -0.12f, 0f), V(-0.24f, -0.12f, 0f), 0.06f, 0.075f, Onyx, 10);
            k.emission = 0.8f; Ball(k, V(-0.28f, 0.06f, 0f), V(0.05f, 0.05f, 0.09f), H("#FF4B4B")); k.emission = 0f;
            foreach (float x in new[] { -0.52f, 0.52f }) foreach (float z in new[] { -0.32f, 0.32f }) { Rod(k, V(0f, 0.08f, 0f), V(x, 0.12f, z), 0.04f, 0.03f, Onyx, 6); Rod(k, V(x, 0.08f, z), V(x, 0.2f, z), 0.055f, 0.045f, Gold); Rod(k, V(x, 0.205f, z), V(x, 0.215f, z), 0.24f, 0.24f, Steel, 14); }
            return 0f;
        }

        static Color BossTower(MeshKit k) // chips stacked sky high
        {
            ChipStack(k, Vector3.zero, 0.55f, 0.205f, 13); Gemstone(k, V(0f, 2.66f, 0f), 0.24f, H("#54D8E8"));
            k.Box(V(0f, 1.42f, -0.58f), V(0.56f, 0.7f, 0.05f), Dark); k.Box(V(0f, 1.42f, -0.57f), V(0.62f, 0.76f, 0.04f), Gold); DoubleUp(k, 1.27f, -0.62f, 1f, H("#FFD23C"));
            return Ruby;
        }

        /// <summary>A single banknote for the home screen's money show.</summary>
        public static void Note(MeshKit k)
        {
            k.Box(Vector3.zero, V(0.4f, 0.19f, 0.008f), CashGreen); foreach (float s in new[] { -1f, 1f }) { k.Box(V(0f, 0f, s * 0.003f), V(0.35f, 0.14f, 0.008f), CashPale); k.Box(V(0f, 0f, s * 0.005f), V(0.31f, 0.105f, 0.008f), H("#7CC98A")); Rod(k, V(0f, 0f, s * 0.004f), V(0f, 0f, s * 0.012f), 0.045f, 0.045f, CashPale, 12); }
        }

        /// <summary>Miniature strip for the home screen carousel (island units, radius 11).</summary>
        static void BossWorld(System.Func<string, Vector3, float, MeshKit> part, MeshKit b, System.Random rng)
        {
            b.Box(V(0f, 0.12f, -5.2f), V(18.6f, 0.1f, 3.8f), Felt); foreach (float z in new[] { -7f, -3.4f }) b.Box(V(0f, 0.17f, z), V(18.5f, 0.06f, 0.25f), Gold);
            for (int i = 0; i < 4; i++) Suit(b, i, V(-6.9f + i * 4.6f, 0.2f, -5.2f), 1.9f, i % 2 == 1 ? Ruby : Ivory, true);
            var c = part("Casino", Vector3.zero, 0.66f); Casino(c, 15f, 3f); DecoWing(c, -13.4f, -7.7f, 8.5f, 3.4f, H("#4B1F4E"), 1, rng); DecoWing(c, 7.7f, 13.4f, 8.5f, 3.4f, EmeraldDeep, 2, rng);
            Car(part("Car", V(-2.2f, 0.16f, -4.6f), 1.45f), Vector3.zero, Gold, Onyx, false); ChipStack(part("Chips", V(5f, 0.16f, -4.4f), 1.7f), Vector3.zero, 0.62f, 0.2f, 8); MoneyHeap(part("Money", V(7.6f, 0.16f, -3.4f), 1.7f), Vector3.zero, 1f, rng);
            Palm(part("Palm", V(-8.8f, 0f, -1.6f), 1f), Vector3.zero, 6f, rng);
        }
    }
}
