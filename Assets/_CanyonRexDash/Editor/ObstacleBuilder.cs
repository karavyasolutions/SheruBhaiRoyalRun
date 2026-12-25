using UnityEngine;

namespace CanyonRexDash.EditorTools
{
    /// <summary>The big set-piece obstacles of each stage, built to the visual sizes in TrackCatalog. They face left, towards Sheru.</summary>
    static partial class CityBuilder
    {
        /// <summary>A hoop round <paramref name="c"/>, in the plane of a and b.</summary>
        static void Hoop(MeshKit k, Vector3 c, float r, float tube, Vector3 a, Vector3 b, Color col, int n = 28)
        {
            var path = new Vector3[n + 1]; var rad = new float[n + 1];
            for (int i = 0; i <= n; i++) { float t = i * Mathf.PI * 2f / n; path[i] = c + (a * Mathf.Cos(t) + b * Mathf.Sin(t)) * r; rad[i] = tube; }
            k.Tube(path, rad, 8, _ => col, false, false);
        }

        /// <summary>Slanted stripes along a board facing the camera.</summary>
        static void Stripes(MeshKit k, float x0, float x1, float y0, float y1, float z, int n, Color a, Color b)
        {
            float w = (x1 - x0) / n, sl = (y1 - y0) * 0.35f;
            k.Panel(x0, x1, y0, y1, z, a);
            for (int i = 0; i < n; i++)
            {
                float x = x0 + (i + 0.25f) * w;
                k.Quad(k.Add(V(x - sl * 0.5f, y0, z - 0.006f), b), k.Add(V(x + w * 0.5f - sl * 0.5f, y0, z - 0.006f), b), k.Add(V(x + w * 0.5f + sl * 0.5f, y1, z - 0.006f), b), k.Add(V(x + sl * 0.5f, y1, z - 0.006f), b), Vector3.back);
            }
        }

        // ------------------------------------------------------------------ airport

        static Color AirSmall(MeshKit k) // a family's worth of cases
        {
            Suitcase(k, V(0.06f, 0f, 0.1f), V(0.64f, 0.78f, 0.4f), H("#D8434E"), true);
            Suitcase(k, V(-0.12f, 0f, -0.32f), V(0.52f, 0.44f, 0.28f), H("#1F7F8A"), false);
            return H("#D8434E");
        }

        static Color AirTug(MeshKit k) // baggage tractor
        {
            var paint = H("#FFB81C"); var deep = H("#D98A0B");
            foreach (float x in new[] { -0.5f, 0.52f }) foreach (float z in new[] { -0.4f, 0.4f }) Wheel(k, V(x, 0.21f, z), 0.21f, 0.18f, White);
            k.Frustum(V(0f, 0.2f, 0f), new Vector2(1.66f, 0.84f), 0.36f, new Vector2(1.6f, 0.8f), 0f, paint);
            k.Frustum(V(-0.45f, 0.55f, 0f), new Vector2(0.72f, 0.76f), 0.24f, new Vector2(0.62f, 0.68f), 0.04f, paint);
            k.Box(V(-0.83f, 0.3f, 0f), V(0.08f, 0.16f, 0.9f), Dark);
            for (int i = 0; i < 4; i++) k.Box(V(-0.805f, 0.5f + i * 0.055f, 0f), V(0.05f, 0.025f, 0.44f), Dark);
            for (int i = 0; i < 12; i++) for (int row = 0; row < 2; row++) // chequered band
                k.Box(V(-0.66f + i * 0.12f, 0.44f + row * 0.07f, -0.412f), V(0.12f, 0.07f, 0.02f), (i + row) % 2 == 0 ? Dark : White);
            k.Box(V(0.32f, 0.66f, 0f), V(0.36f, 0.14f, 0.6f), Dark); k.Box(V(0.52f, 0.84f, 0f), V(0.09f, 0.34f, 0.6f), Dark);
            Rod(k, V(-0.1f, 0.6f, 0f), V(0.05f, 0.86f, 0f), 0.025f, 0.025f, Steel, 8); Hoop(k, V(0.05f, 0.87f, 0f), 0.13f, 0.022f, V(0.5f, 0.86f, 0f), Vector3.forward, Dark, 16);
            foreach (float x in new[] { -0.1f, 0.7f }) foreach (float z in new[] { -0.34f, 0.34f }) Rod(k, V(x, 0.54f, z), V(x, 1.14f, z), 0.028f, 0.028f, Steel, 8, false);
            k.Box(V(0.3f, 1.16f, 0f), V(0.98f, 0.07f, 0.84f), White); k.Box(V(0.3f, 1.125f, 0f), V(1f, 0.03f, 0.86f), deep);
            k.emission = 0.85f;
            foreach (float z in new[] { -0.27f, 0.27f }) Ball(k, V(-0.8f, 0.66f, z), V(0.05f, 0.08f, 0.08f), Bulb, 2);
            Ball(k, V(0.3f, 1.23f, 0f), V(0.1f, 0.08f, 0.1f), H("#FF7A1A"), 2);
            k.emission = 0f;
            return paint;
        }

        static Color AirConveyor(MeshKit k) // baggage belt
        {
            foreach (float x in new[] { -0.62f, 0f, 0.62f }) foreach (float z in new[] { -0.3f, 0.3f }) { Rod(k, V(x, 0f, z), V(x, 0.34f, z), 0.04f, 0.04f, Steel, 8, false); k.Box(V(x, 0.02f, z), V(0.16f, 0.04f, 0.16f), Dark); }
            k.Box(V(0f, 0.38f, 0f), V(1.6f, 0.17f, 0.76f), Dark);
            foreach (float x in new[] { -0.79f, 0.79f }) k.Tube(new[] { V(x, 0.38f, -0.38f), V(x, 0.38f, 0.38f) }, new[] { 0.085f, 0.085f }, 12, _ => Dark, true, true);
            for (int i = 0; i < 11; i++) k.Box(V(-0.75f + i * 0.15f, 0.47f, 0f), V(0.02f, 0.015f, 0.72f), Steel);
            foreach (float z in new[] { -0.4f, 0.4f }) k.Box(V(0f, 0.37f, z), V(1.68f, 0.2f, 0.05f), H("#FFC21F"));
            Stripes(k, -0.82f, 0.82f, 0.29f, 0.45f, -0.43f, 10, H("#FFC21F"), Dark);
            Suitcase(k, V(-0.42f, 0.44f, 0f), V(0.56f, 0.4f, 0.36f), H("#2B5FA8"), false);
            Suitcase(k, V(0.42f, 0.44f, 0.04f), V(0.42f, 0.34f, 0.34f), H("#D8434E"), false);
            k.Blob(V(0.03f, 0.6f, -0.08f), V(0.17f, 0.15f, 0.26f), Quaternion.identity, 2, 0.03f, 2f, 1, (_, __) => H("#7A3FA0"), -0.12f);
            return H("#FFC21F");
        }

        static Color AirEngine(MeshKit k) // a jet engine on its trolley
        {
            const float y = 0.6f; var shell = H("#F2F5F7"); var red = H("#D3263B");
            k.Box(V(0f, 0.1f, 0f), V(1.5f, 0.08f, 0.74f), H("#E0A21B"));
            foreach (float x in new[] { -0.6f, 0.6f }) foreach (float z in new[] { -0.32f, 0.32f }) Wheel(k, V(x, 0.08f, z), 0.08f, 0.08f, Steel);
            foreach (float x in new[] { -0.42f, 0.36f }) k.Frustum(V(x, 0.13f, 0f), new Vector2(0.2f, 0.7f), 0.16f, new Vector2(0.12f, 0.86f), 0f, H("#E0A21B"));
            k.Tube(new[] { V(-0.86f, y, 0f), V(-0.74f, y, 0f), V(-0.3f, y, 0f), V(0.2f, y, 0f), V(0.6f, y, 0f) }, new[] { 0.48f, 0.53f, 0.545f, 0.51f, 0.4f }, 28, _ => shell, false, false);
            k.Tube(new[] { V(-0.36f, y, 0f), V(-0.22f, y, 0f) }, new[] { 0.553f, 0.552f }, 28, _ => red, false, false);
            k.Tube(new[] { V(-0.18f, y, 0f), V(-0.13f, y, 0f) }, new[] { 0.553f, 0.55f }, 28, _ => Gold, false, false);
            Hoop(k, V(-0.87f, y, 0f), 0.475f, 0.045f, Vector3.up, Vector3.forward, Steel, 32);
            k.Tube(new[] { V(-0.8f, y, 0f), V(-0.76f, y, 0f) }, new[] { 0.47f, 0.47f }, 28, _ => H("#1B222B"), true, false); // intake
            for (int i = 0; i < 16; i++) { var q = Quaternion.Euler(i * 22.5f, 0f, 0f); k.Box(V(-0.83f, y, 0f) + q * V(0f, 0.27f, 0f), V(0.02f, 0.34f, 0.075f), i % 2 == 0 ? Steel : H("#8F98A6"), q * Quaternion.Euler(0f, 28f, 0f)); }
            k.Blob(V(-0.85f, y, 0f), V(0.12f, 0.13f, 0.13f), Quaternion.identity, 2, 0f, 1f, 0, (d, _) => d.y + d.z * 0.6f > 0.35f ? red : White);
            k.Tube(new[] { V(0.56f, y, 0f), V(0.76f, y, 0f) }, new[] { 0.33f, 0.27f }, 22, _ => H("#7C8591"), false, false);
            k.Tube(new[] { V(0.72f, y, 0f), V(0.95f, y, 0f) }, new[] { 0.19f, 0.03f }, 18, _ => H("#59616D"), false, true);
            k.Box(V(0.02f, y - 0.05f, -0.52f), V(0.3f, 0.2f, 0.03f), AirWhite); Rod(k, V(0.12f, y - 0.05f, -0.53f), V(0.12f, y - 0.05f, -0.55f), 0.025f, 0.025f, Dark, 8);
            return red;
        }

        static Color AirTower(MeshKit k) // a little control tower
        {
            var white = H("#F3F5F6"); var red = H("#D3263B");
            k.Box(V(0f, 0.1f, 0f), V(1.1f, 0.2f, 0.9f), AirSlate); k.Box(V(0f, 0.22f, 0f), V(0.94f, 0.06f, 0.78f), Gold);
            k.Tube(new[] { V(0f, 0.24f, 0f), V(0f, 0.9f, 0f), V(0f, 1.55f, 0f), V(0f, 1.95f, 0f) }, new[] { 0.36f, 0.3f, 0.27f, 0.4f }, 20, _ => white, false, false);
            foreach (float y in new[] { 0.42f, 1.72f }) k.Tube(new[] { V(0f, y, 0f), V(0f, y + 0.14f, 0f) }, new[] { y < 1f ? 0.352f : 0.325f, y < 1f ? 0.338f : 0.375f }, 20, _ => red, false, false);
            k.Lathe(V(0f, 1.93f, 0f), new[] { 0f, 0.05f, 0.1f }, new[] { 0.44f, 0.52f, 0.5f }, 20, 0f, 1, _ => red, true);
            k.emission = 0.35f; k.Lathe(V(0f, 2.03f, 0f), new[] { 0f, 0.4f }, new[] { 0.42f, 0.53f }, 12, 0f, 1, _ => H("#59C7DE"), true); k.emission = 0f;
            for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; var d = V(Mathf.Cos(a), 0f, Mathf.Sin(a)); Rod(k, V(0f, 2.03f, 0f) + d * 0.425f, V(0f, 2.43f, 0f) + d * 0.535f, 0.018f, 0.018f, white, 6, false); }
            k.Lathe(V(0f, 2.43f, 0f), new[] { 0f, 0.07f, 0.17f }, new[] { 0.57f, 0.57f, 0.2f }, 20, 0f, 1, h => h < 0.08f ? red : white, true);
            Rod(k, V(0f, 2.58f, 0f), V(0f, 2.86f, 0f), 0.025f, 0.015f, Steel, 8); Hoop(k, V(0.16f, 2.7f, 0f), 0.09f, 0.016f, Vector3.up, V(0.3f, 0f, 0.95f), Steel, 14);
            k.emission = 0.9f; Ball(k, V(0f, 2.9f, 0f), Vector3.one * 0.06f, H("#FF3B3B"), 2); k.emission = 0f;
            k.Box(V(0f, 1.15f, -0.38f), V(0.62f, 0.76f, 0.05f), Gold); k.Box(V(0f, 1.15f, -0.4f), V(0.55f, 0.69f, 0.05f), Dark); DoubleUp(k, 1f, -0.44f, 1f, H("#FFD23C"));
            return red;
        }

        static void AirJet(MeshKit k) // a private jet, nose to the left
        {
            var gold = H("#EDB235"); var white = H("#F6F8FA");
            k.Blob(V(0f, 0f, 0f), V(0.66f, 0.14f, 0.14f), Quaternion.identity, 3, 0f, 1f, 0, (d, _) => d.y < -0.2f ? gold : white);
            k.Blob(V(-0.44f, 0.05f, 0f), V(0.12f, 0.075f, 0.1f), Quaternion.Euler(0f, 0f, 14f), 2, 0f, 1f, 0, (_, __) => H("#20344A"));
            for (int i = 0; i < 5; i++) foreach (float s in new[] { -1f, 1f }) Ball(k, V(-0.2f + i * 0.11f, 0.045f, s * 0.132f), V(0.03f, 0.03f, 0.012f), H("#20344A"));
            foreach (float s in new[] { -1f, 1f })
            {
                k.Quad(k.Add(V(-0.12f, -0.03f, s * 0.1f), white), k.Add(V(0.2f, -0.03f, s * 0.1f), white), k.Add(V(0.4f, 0.03f, s * 0.68f), gold), k.Add(V(0.28f, 0.03f, s * 0.68f), gold), Vector3.up);
                k.Quad(k.Add(V(-0.12f, -0.05f, s * 0.1f), gold), k.Add(V(0.2f, -0.05f, s * 0.1f), gold), k.Add(V(0.4f, 0.02f, s * 0.68f), gold), k.Add(V(0.28f, 0.02f, s * 0.68f), gold), Vector3.down);
                Rod(k, V(0.2f, 0.09f, s * 0.2f), V(0.46f, 0.09f, s * 0.2f), 0.065f, 0.05f, H("#C9CFD6"), 12);
                k.Box(V(0.6f, 0.33f, s * 0.13f), V(0.12f, 0.02f, 0.26f), gold);
            }
            k.Frustum(V(0.46f, 0.07f, 0f), new Vector2(0.28f, 0.03f), 0.27f, new Vector2(0.14f, 0.025f), 0.14f, gold);
        }

        // ------------------------------------------------------------------ casino

        static Color BossSafe(MeshKit k) // a locked safe and a barrel
        {
            var steel = H("#4A5673"); var door = H("#5E6C8E"); const float x = -0.26f;
            foreach (float dx in new[] { -0.4f, 0.4f }) foreach (float z in new[] { -0.26f, 0.26f }) k.Box(V(x + dx, 0.05f, z), V(0.16f, 0.1f, 0.16f), Onyx);
            k.Box(V(x, 0.66f, 0f), V(1.12f, 1.14f, 0.76f), steel); k.Box(V(x, 0.66f, -0.37f), V(1f, 1.02f, 0.05f), Gold); k.Box(V(x, 0.66f, -0.39f), V(0.93f, 0.95f, 0.06f), door);
            foreach (float sx in new[] { -1f, 1f }) foreach (float sy in new[] { -1f, 1f }) Rod(k, V(x + sx * 0.38f, 0.66f + sy * 0.39f, -0.41f), V(x + sx * 0.38f, 0.66f + sy * 0.39f, -0.44f), 0.035f, 0.035f, Gold, 10);
            foreach (float y in new[] { 0.36f, 0.96f }) Rod(k, V(x + 0.5f, y - 0.09f, -0.4f), V(x + 0.5f, y + 0.09f, -0.4f), 0.04f, 0.04f, Steel, 10);
            var c = V(x - 0.04f, 0.6f, -0.5f); Rod(k, c + V(0f, 0f, 0.1f), c, 0.05f, 0.05f, Steel, 10); // the wheel
            Hoop(k, c, 0.21f, 0.028f, Vector3.right, Vector3.up, Gold);
            for (int i = 0; i < 5; i++) { float a = (i * 72f + 90f) * Mathf.Deg2Rad; var d = V(Mathf.Cos(a), Mathf.Sin(a), 0f); Rod(k, c, c + d * 0.27f, 0.022f, 0.022f, Gold, 7); Ball(k, c + d * 0.28f, Vector3.one * 0.036f, Ruby); }
            Ball(k, c, V(0.06f, 0.06f, 0.04f), Ruby, 2);
            Rod(k, V(x - 0.04f, 0.96f, -0.41f), V(x - 0.04f, 0.96f, -0.45f), 0.085f, 0.085f, Ivory, 18); Rod(k, V(x - 0.04f, 0.96f, -0.44f), V(x - 0.04f, 0.96f, -0.48f), 0.045f, 0.04f, Onyx, 12);
            var b = V(0.59f, 0f, -0.08f); const float h = 0.94f, r = 0.29f; var wood = Ruby;
            k.Lathe(b, new[] { 0f, h * 0.2f, h * 0.5f, h * 0.8f, h }, new[] { r * 0.8f, r * 0.94f, r, r * 0.94f, r * 0.8f }, 16, 0f, 1, _ => wood, true);
            foreach (float y in new[] { 0.06f, 0.3f, 0.7f, 0.94f }) { float q = r * (y > 0.2f && y < 0.8f ? 1f : 0.87f); k.Tube(new[] { b + V(0f, y * h - 0.028f, 0f), b + V(0f, y * h + 0.028f, 0f) }, new[] { q, q }, 16, _ => Gold, true, true); }
            Suit(k, 0, b + V(0f, h * 0.5f, -r - 0.012f), 0.3f, Ivory, false);
            return Gold;
        }

        static Color BossCar(MeshKit k) // the boss's vintage car
        {
            var paint = H("#7D1230"); var dark = H("#23202B");
            foreach (float x in new[] { -0.58f, 0.58f }) foreach (float z in new[] { -0.36f, 0.36f })
            {
                Wheel(k, V(x, 0.23f, z), 0.23f, 0.14f, Gold); Hoop(k, V(x, 0.23f, z < 0f ? z - 0.075f : z + 0.075f), 0.16f, 0.022f, Vector3.right, Vector3.up, Ivory, 20);
                k.Tube(new[] { V(x - 0.33f, 0.3f, z), V(x - 0.24f, 0.47f, z), V(x, 0.54f, z), V(x + 0.24f, 0.47f, z), V(x + 0.33f, 0.3f, z) }, new[] { 0.06f, 0.1f, 0.11f, 0.1f, 0.06f }, 10, _ => dark, true, true);
            }
            k.Box(V(0f, 0.27f, 0f), V(1.0f, 0.06f, 0.92f), dark); // running boards
            k.Box(V(0.04f, 0.4f, 0f), V(1.66f, 0.26f, 0.6f), paint);
            k.Frustum(V(-0.48f, 0.52f, 0f), new Vector2(0.74f, 0.54f), 0.26f, new Vector2(0.72f, 0.4f), 0f, paint);
            k.Box(V(-0.86f, 0.55f, 0f), V(0.06f, 0.46f, 0.46f), Gold); for (int i = 0; i < 6; i++) k.Box(V(-0.895f, 0.55f, -0.17f + i * 0.068f), V(0.02f, 0.38f, 0.025f), dark);
            for (int i = 0; i < 5; i++) k.Box(V(-0.62f + i * 0.07f, 0.64f, -0.25f), V(0.025f, 0.14f, 0.03f), Gold, Quaternion.Euler(16f, 0f, 0f));
            Rod(k, V(-0.94f, 0.28f, -0.42f), V(-0.94f, 0.28f, 0.42f), 0.03f, 0.03f, Steel, 8);
            k.Frustum(V(0.32f, 0.52f, 0f), new Vector2(0.96f, 0.72f), 0.52f, new Vector2(0.88f, 0.66f), 0.01f, paint);
            foreach (float x in new[] { 0.09f, 0.52f }) { k.Box(V(x, 0.86f, 0f), V(0.32f, 0.24f, 0.715f), Gold); k.Box(V(x, 0.86f, 0f), V(0.27f, 0.19f, 0.735f), H("#A9D6E8")); }
            k.Box(V(-0.12f, 0.86f, 0f), V(0.05f, 0.22f, 0.5f), H("#A9D6E8"));
            k.Box(V(0.32f, 1.07f, 0f), V(1.0f, 0.09f, 0.76f), dark); k.Box(V(0.12f, 0.62f, -0.37f), V(0.09f, 0.025f, 0.03f), Gold); k.Box(V(0.04f, 0.5f, -0.31f), V(1.6f, 0.03f, 0.03f), Gold);
            Rod(k, V(0.84f, 0.6f, 0f), V(0.93f, 0.6f, 0f), 0.21f, 0.21f, Dark, 18); Rod(k, V(0.92f, 0.6f, 0f), V(0.95f, 0.6f, 0f), 0.12f, 0.12f, Gold, 14); // spare wheel
            foreach (float z in new[] { -0.29f, 0.29f }) { Rod(k, V(-0.72f, 0.7f, z), V(-0.84f, 0.7f, z), 0.06f, 0.095f, Gold, 14); k.emission = 0.85f; Ball(k, V(-0.86f, 0.7f, z), V(0.03f, 0.085f, 0.085f), Bulb, 2); k.emission = 0f; }
            return paint;
        }


    }
}
