using UnityEngine;

namespace CanyonRexDash.EditorTools
{
    /// <summary>
    /// Stage 3, Commando Camp: an army base at dusk, made for the gun and the other power-ups. Blast walls, watchtowers,
    /// hangars and hills in quiet greens and sand; the things to shoot on the road (fuel drums, targets, ammo crates) are bright.
    /// Colours are hex values on purpose: this class is spread over several files and may not have set shared ones yet.
    /// </summary>
    static partial class CityBuilder
    {
        static readonly Color Olive = H("#66734A"), OliveDark = H("#47523A"), OliveLight = H("#8A9563"), Canvas = H("#8B8562"), Concrete = H("#8F8C82"), ConcreteDark = H("#747168");
        static readonly Color SandBag = H("#C2AA7E"), SandBagDark = H("#A28B63"), CampMetal = H("#5A6163"), CampBlack = H("#2A2C2B"), CampAmber = H("#FFB347"), DrumRed = H("#D8402C"), CampLamp = H("#FFE3B0");

        static readonly Color BarrierRed = H("#D9412F"), BarrierWhite = H("#F1ECE2"); // red and white: stands out from the sandy ground

        static void Bag(MeshKit k, Vector3 c, float s, Color col, float turn = 0f) =>
            k.Blob(c, V(0.3f, 0.125f, 0.2f) * s, Quaternion.Euler(0f, turn, 0f), 2, 0.03f, 3f, 3, (d, _) => Color.Lerp(Mul(col, 0.82f), col, d.y * 0.6f + 0.6f));

        static void BagWall(MeshKit k, Vector3 p, int n, int rows, float s)
        {
            Anchor(k, p);
            for (int y = 0; y < rows; y++)
                for (int i = 0; i < n - y; i++) Bag(k, p + V((i - (n - y - 1) * 0.5f) * 0.56f * s, (0.12f + y * 0.21f) * s, 0f), s, (i + y) % 2 == 0 ? SandBag : SandBagDark, (i * 37 + y * 53) % 11 - 5);
        }

        static void Watchtower(MeshKit k, Vector3 p, float h)
        {
            Anchor(k, p);
            foreach (float x in new[] { -1f, 1f })
            foreach (float z in new[] { -1f, 1f }) k.Tube(new[] { p + V(x * 1.35f, 0f, z * 1.35f), p + V(x, h, z) }, new[] { 0.11f, 0.1f }, 6, _ => OliveDark, false, false);
            for (int i = 0; i < 3; i++)
            {
                float y0 = h * (0.08f + i * 0.3f), y1 = y0 + h * 0.28f, w = 1.3f - i * 0.1f;
                foreach (float s in new[] { -1f, 1f }) k.Tube(new[] { p + V(-s * w, y0, -w), p + V(s * w, y1, -w) }, new[] { 0.05f, 0.05f }, 5, _ => OliveDark, false, false);
            }
            k.Box(p + V(0f, h, 0f), V(2.9f, 0.18f, 2.9f), OliveDark);
            k.Box(p + V(0f, h + 0.55f, -1.32f), V(2.8f, 0.95f, 0.1f), Olive); k.Box(p + V(-1.35f, h + 0.55f, 0f), V(0.1f, 0.95f, 2.7f), Olive); k.Box(p + V(1.35f, h + 0.55f, 0f), V(0.1f, 0.95f, 2.7f), Olive);
            foreach (float x in new[] { -1.3f, 1.3f }) k.Box(p + V(x, h + 1.4f, -1.3f), V(0.12f, 1.5f, 0.12f), OliveDark);
            k.Box(p + V(0f, h + 1.3f, 1.2f), V(2.7f, 1.4f, 0.1f), H("#39422F"));
            k.Frustum(p + V(0f, h + 2.1f, 0f), new Vector2(3.5f, 3.5f), 0.7f, new Vector2(0.9f, 0.9f), 0f, OliveDark);
            k.Tube(new[] { p + V(0.7f, h + 1.2f, -1.5f), p + V(0.55f, h + 1.12f, -1.95f) }, new[] { 0.22f, 0.32f }, 12, _ => CampMetal, true, false); // searchlight
            k.emission = 0.5f; k.Tube(new[] { p + V(0.56f, h + 1.125f, -1.92f), p + V(0.55f, h + 1.12f, -1.94f) }, new[] { 0.28f, 0.28f }, 12, _ => CampLamp, false, true); k.emission = 0f;
        }

        static void Tent(MeshKit k, Vector3 p, float w, float d, float h, Color c)
        {
            Vector3 A(float x, float y, float z) => p + V(x, y, z);
            float a = w * 0.5f, b = d * 0.5f, wall = h * 0.42f; var front = Mul(c, 0.86f); var dark = H("#3B3B2C");
            k.Box(A(0f, wall * 0.5f, 0f), V(w, wall, d), front);
            k.Tri(k.Add(A(-a, wall, -b), front), k.Add(A(a, wall, -b), front), k.Add(A(0f, h, -b), front), Vector3.back);
            foreach (float s in new[] { -1f, 1f }) k.Quad(k.Add(A(s * (a + 0.25f), wall - 0.12f, -b - 0.2f), c), k.Add(A(s * (a + 0.25f), wall - 0.12f, b), c), k.Add(A(0f, h + 0.06f, b), c), k.Add(A(0f, h + 0.06f, -b - 0.2f), c), V(s, 1f, 0f));
            k.Tri(k.Add(A(-w * 0.17f, 0f, -b - 0.03f), dark), k.Add(A(w * 0.17f, 0f, -b - 0.03f), dark), k.Add(A(0f, h * 0.72f, -b - 0.03f), dark), Vector3.back);
        }

        /// <summary>Round-roofed hangar, door towards the road.</summary>
        static void Hangar(MeshKit k, Vector3 p, float r, float depth, string word)
        {
            var shell = H("#737C66"); var rib = H("#5C6552"); var door = H("#4E564A");
            k.Tube(new[] { p, p + V(0f, 0f, depth) }, new[] { r, r }, 32, _ => shell, true, false);
            for (int i = 0; i < 4; i++) k.Tube(new[] { p + V(0f, 0f, i * depth / 3.2f), p + V(0f, 0f, i * depth / 3.2f + 0.35f) }, new[] { r * 1.025f, r * 1.025f }, 32, _ => rib, true, false);
            k.Panel(p.x - r * 0.62f, p.x + r * 0.62f, 0f, r * 0.6f, p.z - 0.08f, door);
            for (int i = -3; i <= 3; i++) k.Panel(p.x + i * r * 0.2f - 0.05f, p.x + i * r * 0.2f + 0.05f, 0f, r * 0.6f, p.z - 0.12f, rib);
            if (word != null) Text(k, word, p + V(0f, r * 0.74f, -0.12f), r * 0.032f, H("#B9BB9C"));
        }

        static void CampNear(MeshKit k, int variant, float width, System.Random rng)
        {
            float half = width * 0.5f; const float z = 11.2f;
            for (int i = 0; i < 12; i++) // blast wall
            {
                float x = -half + 1.25f + i * 2.5f;
                k.Frustum(V(x, 0f, z), new Vector2(2.46f, 1.3f), 0.5f, new Vector2(2.46f, 0.5f), 0f, ConcreteDark);
                k.Box(V(x, 1.55f, z), V(2.46f, 2.2f, 0.42f), i % 2 == 0 ? Concrete : H("#88857B"));
            }
            var wire = new Vector3[97]; var thin = new float[97];
            for (int i = 0; i <= 96; i++) { float a = i * Mathf.PI * 0.5f; wire[i] = V(-half + width * i / 96f, 2.95f + Mathf.Sin(a) * 0.26f, z + Mathf.Cos(a) * 0.26f); thin[i] = 0.022f; }
            k.Tube(wire, thin, 3, _ => CampMetal, false, false);

            if (variant == 0) { Watchtower(k, V(-7f, 0f, 15f), 5.2f); Tent(k, V(5f, 0f, 16.5f), 7.5f, 5f, 4.6f, Canvas); }
            else if (variant == 1)
            {
                k.Tube(new[] { V(-9f, 0f, 18f), V(7f, 0f, 18f) }, new[] { 4.4f, 4.4f }, 24, _ => Olive, true, true); // barracks
                for (int i = 0; i < 6; i++) k.Tube(new[] { V(-8.8f + i * 3.1f, 0f, 18f), V(-8.5f + i * 3.1f, 0f, 18f) }, new[] { 4.47f, 4.47f }, 24, _ => OliveDark, false, false);
            }
            else
            {
                k.Box(V(-5f, 1.9f, 15.5f), V(7.5f, 3.8f, 2.8f), H("#5F6F63")); k.Box(V(-3.8f, 4.9f, 15.8f), V(6.4f, 2.2f, 2.8f), H("#86704F")); // containers
                for (int i = 0; i < 14; i++) k.Box(V(-8.4f + i * 0.52f, 1.9f, 14.08f), V(0.12f, 3.5f, 0.06f), H("#556357"));
                Text(k, "SHERU", V(-3.8f, 4.9f, 14.36f), 0.2f, H("#D8CDA8"));
                Tent(k, V(7f, 0f, 16.5f), 6.5f, 5f, 4.2f, H("#7B7C5B"));
            }
        }

        static void CampMid(MeshKit k, int variant, float width, System.Random rng)
        {
            if (variant == 0) { Hangar(k, V(-13f, 0f, 34f), 9.5f, 16f, "SHERU"); Watchtower(k, V(12f, 0f, 30f), 9f); }
            else if (variant == 1)
            {
                foreach (float x in new[] { -12f, -4f }) { k.Tube(new[] { V(x, 0f, 38f), V(x, 7f, 38f) }, new[] { 3.4f, 3.4f }, 20, _ => H("#8D907C"), false, false); k.Lathe(V(x, 7f, 38f), new[] { 0f, 0.9f }, new[] { 3.4f, 0.2f }, 20, 0f, 1, _ => H("#7B7E6C"), true); k.Tube(new[] { V(x, 4.6f, 38f), V(x, 5.3f, 38f) }, new[] { 3.44f, 3.44f }, 20, _ => H("#9A5A40"), false, false); }
                // Radar on a mast.
                k.Tube(new[] { V(15f, 0f, 36f), V(15f, 9f, 36f) }, new[] { 0.8f, 0.45f }, 10, _ => CampMetal, false, false);
                k.Blob(V(15f, 11f, 35.4f), V(3.6f, 2.8f, 0.6f), Quaternion.Euler(-22f, 24f, 0f), 3, 0f, 1f, 0, (_, __) => H("#A8AA98"));
                k.Tube(new[] { V(15f, 11f, 35.2f), V(14f, 12.1f, 32.6f) }, new[] { 0.12f, 0.08f }, 6, _ => CampMetal, false, true);
            }
            else { Hangar(k, V(9f, 0f, 36f), 8.5f, 14f, "BHAI"); Helicopter(k, V(-14f, 2.2f, 27f), 2.6f, H("#5F6B49")); }
        }

        static void CampSkyline(MeshKit k, float width, System.Random rng)
        {
            for (float x = -width * 0.5f; x < width * 0.5f; x += R(rng, 13f, 24f)) // two ranges of hills
            {
                var far = Color.Lerp(H("#7D8391"), H("#8A8C97"), (float)rng.NextDouble()); var near = Color.Lerp(H("#646B5E"), H("#6E7363"), (float)rng.NextDouble());
                k.Blob(V(x, -2f, 14f), V(R(rng, 22f, 34f), R(rng, 20f, 34f), 7f), Quaternion.identity, 3, 0.08f, 2f, rng.Next(999), (_, __) => far);
                k.Blob(V(x + 8f, -2f, 0f), V(R(rng, 18f, 28f), R(rng, 9f, 17f), 6f), Quaternion.identity, 3, 0.06f, 2f, rng.Next(999), (_, __) => near);
            }
        }

        static void CampRoad(MeshKit k, float x)
        {
            k.Box(V(x, 0.012f, 0f), V(1.7f, 0.03f, 0.12f), H("#D9C27C"));
            foreach (float z in new[] { -1.42f, 1.42f }) k.Box(V(x, 0.012f, z), V(4f, 0.03f, 0.07f), H("#A9A390"));
        }

        static void CampStreet(MeshKit k, int variant, float half, System.Random rng)
        {
            if (variant == 0) BagWall(k, V(2f, 0f, 7.2f), 5, 3, 1.25f);
            else if (variant == 1) FloodLight(k, V(-half + 3f, 0f, 8.4f));
            else
            {
                var p = V(3f, 0f, 7.6f); Anchor(k, p); // ammunition boxes under a net
                k.Box(p + V(0f, 0.45f, 0f), V(2f, 0.9f, 1f), OliveDark); k.Box(p + V(-0.3f, 1.2f, 0f), V(1.3f, 0.6f, 0.9f), Olive); k.Box(p + V(0f, 0.45f, -0.51f), V(1.6f, 0.08f, 0.04f), OliveLight);
            }
        }

        static void FloodLight(MeshKit k, Vector3 p)
        {
            Anchor(k, p);
            k.Box(p + V(0f, 0.2f, 0f), V(0.7f, 0.4f, 0.7f), ConcreteDark);
            k.Tube(new[] { p + V(0f, 0.3f, 0f), p + V(0f, 5.2f, 0f) }, new[] { 0.1f, 0.07f }, 8, _ => CampMetal, false, false);
            k.Box(p + V(0f, 5.3f, 0f), V(1.7f, 0.1f, 0.12f), CampMetal);
            foreach (float x in new[] { -0.55f, 0.55f })
            {
                k.Box(p + V(x, 5.05f, -0.1f), V(0.6f, 0.4f, 0.22f), CampBlack, Quaternion.Euler(-20f, 0f, 0f));
                k.emission = 0.6f; k.Box(p + V(x, 5.01f, -0.22f), V(0.5f, 0.3f, 0.04f), CampLamp, Quaternion.Euler(-20f, 0f, 0f)); k.emission = 0f;
            }
        }

        // ------------------------------------------------------------------ obstacles (sizes in TrackCatalog)

        static void Drum(MeshKit k, Vector3 p, float r, float h, Color c, Color band)
        {
            k.Tube(new[] { p, p + V(0f, h, 0f) }, new[] { r, r }, 20, _ => c, true, true);
            foreach (float y in new[] { 0.02f, 0.33f, 0.66f, 0.98f }) k.Tube(new[] { p + V(0f, h * y - 0.022f, 0f), p + V(0f, h * y + 0.022f, 0f) }, new[] { r * 1.06f, r * 1.06f }, 20, _ => Mul(c, 0.72f), true, true);
            k.Tube(new[] { p + V(0f, h * 0.41f, 0f), p + V(0f, h * 0.58f, 0f) }, new[] { r * 1.015f, r * 1.015f }, 20, _ => band, false, false);
            k.Tube(new[] { p + V(r * 0.45f, h, 0f), p + V(r * 0.45f, h + 0.04f, 0f) }, new[] { 0.05f, 0.05f }, 8, _ => CampBlack, false, true);
        }

        static void AmmoBox(MeshKit k, Vector3 c, Vector3 s, Color col)
        {
            k.Box(c, s, col);
            foreach (float y in new[] { -0.4f, 0.4f }) k.Box(c + V(0f, y * s.y, 0f), V(s.x * 1.03f, s.y * 0.1f, s.z * 1.03f), Mul(col, 0.68f));
            foreach (float x in new[] { -0.3f, 0.3f }) k.Box(c + V(x * s.x, s.y * 0.28f, -s.z * 0.53f), V(0.07f, 0.13f, 0.04f), H("#C8CBC0"));
            k.Box(c + V(0f, -s.y * 0.06f, -s.z * 0.51f), V(s.x * 0.34f, s.y * 0.26f, 0.02f), H("#E9D48A"));
        }

        static Color CampBarrel(MeshKit k) // fuel drum
        {
            Drum(k, Vector3.zero, 0.36f, 1.04f, DrumRed, H("#F3D35B"));
            k.emission = 0.2f; // flame sign
            k.Blob(V(0f, 0.5f, -0.375f), V(0.075f, 0.09f, 0.02f), Quaternion.identity, 2, 0f, 1f, 0, (_, __) => CampBlack);
            k.emission = 0f;
            return DrumRed;
        }

        static Color CampTarget(MeshKit k) // a figure from the shooting range
        {
            var board = H("#F1E8D2"); var ink = H("#33363A");
            foreach (float x in new[] { -0.3f, 0.3f }) { k.Box(V(x, 0.3f, 0.02f), V(0.07f, 0.6f, 0.07f), H("#8A5C36")); k.Box(V(x, 0.04f, 0f), V(0.12f, 0.08f, 0.6f), H("#8A5C36")); }
            k.Box(V(0f, 0.96f, 0f), V(0.94f, 1.24f, 0.07f), board);
            Rod(k, V(0f, 1.33f, -0.03f), V(0f, 1.33f, -0.055f), 0.17f, 0.17f, ink, 20);
            k.Frustum(V(0f, 0.42f, -0.045f), new Vector2(0.62f, 0.02f), 0.62f, new Vector2(0.72f, 0.02f), 0f, ink); k.Frustum(V(0f, 1.04f, -0.045f), new Vector2(0.72f, 0.02f), 0.14f, new Vector2(0.2f, 0.02f), 0f, ink);
            k.emission = 0.3f;
            for (int i = 0; i < 4; i++) { float q = 0.25f - i * 0.065f; Rod(k, V(0f, 0.82f, -0.06f - i * 0.01f), V(0f, 0.82f, -0.075f - i * 0.01f), q, q, i % 2 == 0 ? H("#F5F1E6") : H("#E3402F"), 22); }
            k.emission = 0f;
            foreach (var h in new[] { V(0.3f, 1.35f, 0f), V(-0.27f, 0.62f, 0f), V(0.2f, 0.66f, 0f) }) Rod(k, h + V(0f, 0f, -0.05f), h + V(0f, 0f, -0.075f), 0.022f, 0.022f, H("#6E6250"), 8);
            return board;
        }

        static Color CampDrums(MeshKit k) // ammunition and fuel
        {
            AmmoBox(k, V(-0.3f, 0.29f, 0f), V(1.08f, 0.58f, 0.66f), H("#8FA052")); AmmoBox(k, V(-0.34f, 0.86f, 0f), V(0.86f, 0.54f, 0.58f), H("#7E8F47"));
            Drum(k, V(0.55f, 0f, -0.05f), 0.28f, 0.92f, DrumRed, H("#F3D35B"));
            return H("#A9B860");
        }

        static Color CampSandbags(MeshKit k) // laid like bricks, so it is as tall at the ends as in the middle
        {
            foreach (float z in new[] { -0.17f, 0.17f })
            for (int y = 0; y < 4; y++)
                for (int i = 0, n = y % 2 == 0 ? 3 : 2; i < n; i++) Bag(k, V((i - (n - 1) * 0.5f) * 0.565f, 0.12f + y * 0.215f, z), 1.05f, y % 2 == 0 ? BarrierRed : BarrierWhite, (i * 37 + y * 53) % 9 - 4);
            return BarrierRed;
        }

        static Color CampJeep(MeshKit k) // open jeep, facing left
        {
            var paint = H("#7F9148"); var deep = H("#5F6E38");
            foreach (float x in new[] { -0.58f, 0.58f }) foreach (float z in new[] { -0.38f, 0.38f }) Wheel(k, V(x, 0.25f, z), 0.25f, 0.2f, H("#A9AE93"));
            k.Box(V(0f, 0.42f, 0f), V(1.72f, 0.26f, 0.66f), paint);
            k.Frustum(V(-0.55f, 0.54f, 0f), new Vector2(0.68f, 0.64f), 0.2f, new Vector2(0.62f, 0.56f), 0.03f, paint);
            foreach (float x in new[] { -0.58f, 0.58f }) foreach (float z in new[] { -0.4f, 0.4f }) k.Box(V(x, 0.54f, z), V(0.62f, 0.06f, 0.24f), deep);
            k.Box(V(-0.9f, 0.5f, 0f), V(0.05f, 0.32f, 0.6f), deep); for (int i = 0; i < 6; i++) k.Box(V(-0.93f, 0.53f, -0.15f + i * 0.06f), V(0.02f, 0.2f, 0.025f), CampBlack);
            k.Box(V(-0.95f, 0.3f, 0f), V(0.08f, 0.09f, 0.84f), CampBlack);
            k.Box(V(0.3f, 0.6f, -0.34f), V(1f, 0.16f, 0.05f), paint); k.Box(V(0.3f, 0.6f, 0.34f), V(1f, 0.16f, 0.05f), paint); k.Box(V(0.82f, 0.6f, 0f), V(0.05f, 0.24f, 0.7f), paint);
            foreach (float z in new[] { -0.17f, 0.17f }) { k.Box(V(0.12f, 0.62f, z), V(0.26f, 0.1f, 0.26f), CampBlack); k.Box(V(0.27f, 0.8f, z), V(0.08f, 0.34f, 0.26f), CampBlack, Quaternion.Euler(0f, 0f, -8f)); }
            foreach (float z in new[] { -0.31f, 0.31f }) { k.Box(V(-0.17f, 0.9f, z), V(0.05f, 0.4f, 0.04f), deep, Quaternion.Euler(0f, 0f, -14f)); Rod(k, V(0.56f, 0.6f, z), V(0.56f, 1.13f, z), 0.028f, 0.028f, CampBlack, 8); }
            k.Box(V(-0.12f, 1.09f, 0f), V(0.05f, 0.05f, 0.66f), deep, Quaternion.Euler(0f, 0f, -14f)); k.Box(V(-0.17f, 0.9f, 0f), V(0.02f, 0.34f, 0.58f), H("#A9C6CF"), Quaternion.Euler(0f, 0f, -14f));
            Rod(k, V(0.56f, 1.12f, -0.33f), V(0.56f, 1.12f, 0.33f), 0.028f, 0.028f, CampBlack, 8);
            Rod(k, V(0.86f, 0.62f, 0f), V(0.96f, 0.62f, 0f), 0.22f, 0.22f, CampBlack, 18);
            SheruStar(k, V(-0.05f, 0.44f, -0.345f), 0.13f);
            k.emission = 0.85f; foreach (float z in new[] { -0.23f, 0.23f }) Ball(k, V(-0.93f, 0.56f, z), V(0.04f, 0.075f, 0.075f), Bulb, 2); k.emission = 0f;
            return paint;
        }

        /// <summary>Flat white star facing the camera.</summary>
        static void SheruStar(MeshKit k, Vector3 c, float r)
        {
            var col = H("#F1ECD9"); int mid = k.Add(c, col); var p = new int[10];
            for (int i = 0; i < 10; i++) { float a = Mathf.PI * (0.5f + i * 0.2f), q = i % 2 == 0 ? r : r * 0.42f; p[i] = k.Add(c + V(Mathf.Cos(a) * q, Mathf.Sin(a) * q, 0f), col); }
            for (int i = 0; i < 10; i++) k.Tri(mid, p[i], p[(i + 1) % 10], Vector3.back);
        }

        static Color CampMine(MeshKit k) // a truck tyre that got away
        {
            float r = TrackCatalog.BoulderR; var rubber = H("#3A3C40"); var tread = H("#4C4F54"); var rim = H("#D9A53A"); const float w = 0.26f;
            Hoop(k, Vector3.zero, r * 0.74f, r * 0.24f, Vector3.right, Vector3.up, rubber, 36);
            k.Tube(new[] { V(0f, 0f, -w * 0.62f), V(0f, 0f, w * 0.62f) }, new[] { r * 0.9f, r * 0.9f }, 30, _ => rubber, false, false);
            for (int i = 0; i < 20; i++) { float a = i * 18f; var q = Quaternion.Euler(0f, 0f, a); foreach (float s in new[] { -1f, 1f }) k.Box(q * V(r * 0.95f, 0f, s * w * 0.34f), V(r * 0.1f, r * 0.17f, w * 0.62f), tread, q * Quaternion.Euler(s * 16f, 0f, 0f)); }
            Rod(k, V(0f, 0f, -w * 0.5f), V(0f, 0f, w * 0.5f), r * 0.54f, r * 0.54f, rim, 24); Rod(k, V(0f, 0f, -w * 0.62f), V(0f, 0f, w * 0.62f), r * 0.2f, r * 0.2f, CampBlack, 14);
            for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; var c = V(Mathf.Cos(a), Mathf.Sin(a), 0f) * r * 0.38f; Rod(k, c + V(0f, 0f, -w * 0.56f), c + V(0f, 0f, w * 0.56f), r * 0.075f, r * 0.075f, CampBlack, 10); }
            return H("#8B8E94");
        }

        static Color CampTower(MeshKit k) // guard post three metres tall
        {
            k.Box(V(0f, 0.14f, 0f), V(1.14f, 0.28f, 0.9f), Concrete);
            Stripes(k, -0.57f, 0.57f, 0.04f, 0.24f, -0.46f, 6, H("#F2B93B"), CampBlack);
            foreach (float x in new[] { -0.44f, 0.44f }) foreach (float z in new[] { -0.32f, 0.32f }) k.Box(V(x, 1.25f, z), V(0.09f, 2f, 0.09f), OliveDark);
            k.Box(V(0f, 1.28f, -0.3f), V(0.82f, 1.62f, 0.08f), H("#343A33"));
            k.Box(V(0f, 2.24f, 0f), V(1.14f, 0.1f, 0.94f), OliveDark);
            k.Box(V(0f, 2.44f, -0.42f), V(1.12f, 0.34f, 0.06f), H("#7F9148")); foreach (float x in new[] { -0.54f, 0.54f }) { k.Box(V(x, 2.44f, 0f), V(0.06f, 0.34f, 0.86f), H("#7F9148")); k.Box(V(x, 2.66f, 0f), V(0.05f, 0.36f, 0.05f), OliveDark); }
            k.Frustum(V(0f, 2.8f, 0f), new Vector2(1.16f, 1f), 0.17f, new Vector2(0.4f, 0.34f), 0f, OliveDark);
            DoubleUp(k, 0.72f, -0.37f, 1.15f, H("#FFC93C")); DoubleUp(k, 1.42f, -0.37f, 1.15f, H("#FFC93C"));
            k.emission = 0.9f; Ball(k, V(0f, 2.99f, 0f), Vector3.one * 0.05f, H("#FF4632"), 2); k.emission = 0f;
            return H("#7F9148");
        }

        // ------------------------------------------------------------------ airport, kept plain so that the road is what you see

        static void Gallery(MeshKit k, float width)
        {
            const float z = 11.5f; float half = width * 0.5f; var wall = H("#7E95A2"); var rail = H("#8CA2AE"); var post = H("#738A97");
            k.Panel(-half, half, 0f, 1.3f, z, wall); k.Box(V(0f, 1.34f, z - 0.1f), V(width, 0.12f, 0.35f), rail);
            for (int i = 0; i < 3; i++) k.Box(V(-half + 5f + i * 10f, 4.9f, z), V(0.22f, 7.2f, 0.22f), post); // wide panes
            k.Box(V(0f, 8.5f, z), V(width, 0.3f, 0.3f), rail);
            k.Panel(-half, half, 8.5f, 16f, z + 0.05f, wall);
        }

        static void Planter(MeshKit k, Vector3 p)
        {
            Anchor(k, p);
            k.Box(p + V(0f, 0.35f, 0f), V(3f, 0.7f, 0.8f), H("#8CA0AB"));
            for (int i = 0; i < 5; i++) k.Blob(p + V(-1.1f + i * 0.55f, 0.85f, 0f), V(0.42f, 0.36f, 0.34f), Quaternion.identity, 2, 0.06f, 3f, i, (_, __) => H("#5E8573"));
        }

        /// <summary>Miniature camp for the home screen (island units). Same piece names as before, so the saved scene keeps its objects.</summary>
        static void CampWorld(System.Func<string, Vector3, float, MeshKit> part, MeshKit b, System.Random rng)
        {
            b.Box(V(0f, 0.12f, -4.4f), V(19.4f, 0.1f, 5.4f), H("#45474A"));
            for (int i = -3; i <= 3; i++) b.Box(V(i * 2.6f, 0.18f, -4.4f), V(1.4f, 0.06f, 0.25f), H("#D9C27C"));
            var t = part("Shops", Vector3.zero, 1f);
            Hangar(t, V(-1f, 0f, 0.5f), 6f, 6f, "SHERU"); Watchtower(t, V(6.6f, 0f, 1f), 6f); Tent(t, V(-7.6f, 0f, -0.2f), 4f, 3f, 3f, Canvas);
            var j = part("Car", V(-1.6f, 0.16f, -4.8f), 1.5f); CampJeep(j); j.Scale(1.9f);
            FloodLight(part("Lamp", V(6.6f, 0.1f, -1.4f), 1.3f), V(1.2f, 0f, 0f));
            Person(part("Tiger", V(4.4f, 0.16f, -5f), 1.6f), Vector3.zero, Animal.Tiger, 1.9f, H("#5C6A3E"));
        }
    }
}
