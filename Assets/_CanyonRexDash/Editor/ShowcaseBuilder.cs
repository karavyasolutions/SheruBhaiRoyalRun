using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CanyonRexDash.EditorTools
{
    /// <summary>Geometry of the splash/home set (uses the same building blocks as the stages).</summary>
    static partial class CityBuilder
    {
        static void Disc(MeshKit k, Vector3 c, float r, float h, Color col, int sides = 40) =>
            k.Tube(new[] { c, c + Vector3.up * h }, new[] { r, r }, sides, _ => col, false, true);

        /// <summary>Night penthouse: dark polished floor, glass wall over a skyline, lines of light.</summary>
        public static void ShowHall(MeshKit k)
        {
            var rng = new System.Random(21);
            Color ink = H("#151A38"), fin = H("#1D2347"), brass = H("#A87C38"), warm = H("#F2A64A");
            void Flat(float x0, float x1, float z0, float z1, float y, Color near, Color far, Vector3 up) =>
                k.Quad(k.Add(V(x0, y, z0), near), k.Add(V(x1, y, z0), near), k.Add(V(x1, y, z1), far), k.Add(V(x0, y, z1), far), up);

            Flat(-26f, 26f, -9f, 11.6f, 0f, H("#0E1229"), H("#262C5A"), Vector3.up);
            Flat(-26f, 26f, -9f, 11.6f, 6.1f, H("#0B0E22"), H("#171C3C"), Vector3.down);
            // Slim runner with lit edges.
            k.Box(V(0f, 0.012f, 4f), V(2.1f, 0.024f, 15f), H("#6E0F26"));
            k.emission = 0.16f;
            foreach (float s in new[] { -1f, 1f })
            {
                k.Box(V(s * 1.07f, 0.016f, 4f), V(0.035f, 0.032f, 15f), warm);
                foreach (float x in new[] { 3.6f, 7.2f, 10.8f })
                {
                    k.Box(V(s * x, 6.08f, 1.5f), V(0.05f, 0.03f, 20f), warm);        // light line in the ceiling
                }
            }
            k.emission = 0f;
            // Glass wall: thin brass mullions and one rail.
            for (int i = -7; i <= 7; i++) k.Box(V(i * 3.4f + 1.7f, 3.05f, 11.5f), V(0.07f, 6.1f, 0.14f), brass);
            k.Box(V(0f, 4.7f, 11.5f), V(52f, 0.05f, 0.12f), brass); k.Box(V(0f, 0.1f, 11.5f), V(52f, 0.2f, 0.3f), fin);
            // Dark fins with a vertical line of light.
            foreach (float s in new[] { -1f, 1f })
            foreach (float z in new[] { 4.2f, 9.2f })
            {
                k.Box(V(s * 7.6f, 3.05f, z), V(0.9f, 6.1f, 0.5f), fin);
                k.emission = 0.2f; k.Box(V(s * 7.6f, 3.05f, z - 0.26f), V(0.035f, 6.1f, 0.03f), warm); k.emission = 0f;
            }
            // Sky and city.
            Color low = H("#7A3E8E"), mid = H("#2C2A6B"), high = H("#0A0E2A");
            k.Quad(k.Add(V(-70f, -6f, 40f), low), k.Add(V(70f, -6f, 40f), low), k.Add(V(70f, 7f, 40f), mid), k.Add(V(-70f, 7f, 40f), mid), Vector3.back);
            k.Quad(k.Add(V(-70f, 7f, 40f), mid), k.Add(V(70f, 7f, 40f), mid), k.Add(V(70f, 30f, 40f), high), k.Add(V(-70f, 30f, 40f), high), Vector3.back);
            for (int row = 0; row < 2; row++)
            for (float x = -44f; x < 44f;)
            {
                float w = 2.4f + (float)rng.NextDouble() * 2.6f, h = (row == 0 ? 6.5f : 3f) + (float)rng.NextDouble() * (row == 0 ? 6.5f : 4f), z = row == 0 ? 35f : 28f;
                var wall = row == 0 ? H("#232A5C") : H("#141939");
                k.emission = 0f; k.Box(V(x + w * 0.5f, h * 0.5f - 3f, z + 1f), V(w, h + 6f, 2f), wall);
                k.emission = 0.04f;
                for (float y = 0.3f; y < h - 0.5f; y += 0.62f)
                for (float wx = x + 0.3f; wx + 0.3f < x + w; wx += 0.52f)
                    if (rng.NextDouble() < 0.4) k.Panel(wx, wx + 0.17f, y, y + 0.24f, z - 0.03f, Color.Lerp(wall, rng.NextDouble() < 0.78 ? H("#FFB95E") : H("#7FB2F5"), 0.35f + 0.55f * (float)rng.NextDouble()));
                x += w + (float)rng.NextDouble() * 1.2f;
            }
            k.emission = 1f;
            for (int i = 0; i < 60; i++) { float sx = -44f + (float)rng.NextDouble() * 88f, sy = 11f + (float)rng.NextDouble() * 12f, sr = 0.03f + (float)rng.NextDouble() * 0.04f; k.Panel(sx - sr, sx + sr, sy - sr, sy + sr, 39.8f, White); }
            k.emission = 0f;
        }

        public static void ShowPodium(MeshKit k)
        {
            Color ink = H("#1B2147"), top = H("#252C5C"), warm = H("#F5AC50");
            Disc(k, V(0f, 0f, 0f), 1.5f, 0.16f, ink, 64); Disc(k, V(0f, 0.16f, 0f), 1.12f, 0.195f, top, 64);
            k.emission = 0.22f;
            Ring(k, V(0f, 0.035f, 0f), 1.51f, 0.016f, Vector3.right, Vector3.forward, warm);
            Ring(k, V(0f, 0.19f, 0f), 1.13f, 0.014f, Vector3.right, Vector3.forward, warm);
            Ring(k, V(0f, 0.357f, 0f), 0.92f, 0.008f, Vector3.right, Vector3.forward, warm);
            k.emission = 0f;
        }

        /// <summary>The ring of light Sheru walks through; it ends up behind him like a halo.</summary>
        public static void ShowHalo(MeshKit k)
        {
            k.emission = 0.3f;
            Ring(k, Vector3.zero, 1.78f, 0.022f, Vector3.right, Vector3.up, H("#FFC060"));
            k.emission = 0f;
            Ring(k, V(0f, 0f, 0.05f), 1.85f, 0.026f, Vector3.right, Vector3.up, H("#B98A3E"));
        }

        static void Ring(MeshKit k, Vector3 c, float r, float tube, Vector3 a, Vector3 b, Color col)
        {
            const int n = 72; var pts = new Vector3[n + 1]; var rad = new float[n + 1];
            for (int i = 0; i <= n; i++) { float t = i * Mathf.PI * 2f / n; pts[i] = c + (a * Mathf.Cos(t) + b * Mathf.Sin(t)) * r; rad[i] = tube; }
            k.Tube(pts, rad, 8, _ => col, false, false);
        }

        public static void ShowPerson(MeshKit k, int i) =>
            Person(k, Vector3.zero, (Animal)(new[] { 0, 1, 4, 5, 2, 9, 8, 7, 3, 6 }[i % 10]), i % 10 == 4 || i % 10 == 7 ? 2f : 1.65f, Suits[i % Suits.Length], i % 3 != 2);

        /// <summary>One piece of a miniature stage world: geometry, position and scale (island units, radius 11).</summary>
        public struct WorldPart { public string name; public MeshKit kit; public Vector3 pos; public float scale; }

        public static List<WorldPart> World(int stage)
        {
            var list = new List<WorldPart>();
            var rng = new System.Random(40 + stage);
            MeshKit Part(string name, Vector3 pos, float scale) { var k = new MeshKit(); list.Add(new WorldPart { name = name, kit = k, pos = pos, scale = scale }); return k; }

            var ground = stage == 0 ? H("#8799A3") : stage == 1 ? H("#4A4054") : H("#7C7257");
            var b = Part("Base", Vector3.zero, 1f);
            b.Lathe(V(0f, -1.7f, 0f), new[] { 0f, 0.7f, 1.7f, 1.71f }, new[] { 7.5f, 11.2f, 11.5f, 10.9f }, 64, 0f, 1, _ => H("#1E254F"), false);
            Disc(b, V(0f, -0.02f, 0f), 11f, 0.1f, ground, 64);
            b.emission = 0.25f;
            Ring(b, V(0f, -0.1f, 0f), 11.5f, 0.13f, Vector3.right, Vector3.forward, stage == 2 ? H("#FF7A45") : H("#F5AC50"));
            b.emission = 0f;

            if (stage == 0)
            {
                Terminal(Part("Hall", V(0f, 0.08f, -2f), 0.62f), 26f, 1, rng);
                b.Box(V(0f, 0.12f, -2.6f), V(3.6f, 0.1f, 13f), Red); foreach (float s in new[] { -1f, 1f }) b.Box(V(s * 1.7f, 0.16f, -2.6f), V(0.2f, 0.1f, 13f), Gold);
                Suitcase(Part("Suitcase", V(-5.4f, 0.1f, -4f), 5.4f), Vector3.zero, V(0.46f, 0.55f, 0.34f), H("#D8434E"), true);
                BellCart(Part("Cart", V(5.4f, 0.1f, -3.6f), 3.6f), Vector3.zero, 1f);
                Urn(Part("Urn", V(-8f, 0.1f, 0.5f), 1.9f), Vector3.zero, rng); Urn(Part("Urn2", V(8f, 0.1f, 0.5f), 1.9f), Vector3.zero, rng);
            }
            else if (stage == 1)
            {
                BossWorld(Part, b, rng);
            }
            else
            {
                CampWorld(Part, b, rng);
            }
            return list;
        }

        public static void WorldFlyer(MeshKit k, int stage)
        {
            if (stage == 2) Helicopter(k, Vector3.zero, 1.5f, H("#7F8C5C"));
            else Jet(k, Vector3.zero, 6.5f, stage == 0 ? White : Gold, stage == 0 ? Gold : Onyx, false, null);
        }

        public static void PassingJet(MeshKit k) => Jet(k, Vector3.zero, 17f, Gold, GoldDeep, false, null);

        public static void Padlock(MeshKit k)
        {
            k.Tube(new[] { V(-1.5f, 0f, 0f), V(-1.5f, 1.7f, 0f), V(-1.05f, 2.75f, 0f), V(0f, 3.2f, 0f), V(1.05f, 2.75f, 0f), V(1.5f, 1.7f, 0f), V(1.5f, 0f, 0f) }, new[] { 0.42f, 0.42f, 0.42f, 0.42f, 0.42f, 0.42f, 0.42f }, 12, _ => Steel, false, false);
            k.Box(V(0f, -1.4f, 0f), V(4.8f, 3.8f, 1.7f), Gold); k.Box(V(0f, -1.4f, 0f), V(5.1f, 2.9f, 1.4f), GoldDeep);
            k.Box(V(0f, -1.4f, -0.1f), V(4.2f, 3.2f, 1.7f), GoldPale);
            k.Tube(new[] { V(0f, -1f, -1f), V(0f, -1f, -0.5f) }, new[] { 0.62f, 0.62f }, 16, _ => Dark, true, false); k.Box(V(0f, -1.9f, -0.95f), V(0.5f, 1.4f, 0.12f), Dark);
        }
    }

    /// <summary>Assembles the splash/home set in the Game scene (far above the track, so neither view sees the other).</summary>
    static class ShowcaseBuilder
    {
        /// <summary>New coin and camp shapes on the home screen, in place: the saved scene keeps its objects.</summary>
        internal static void RefreshMeshes()
        {
            Mesh Save(string name, System.Action<MeshKit> shape) { var k = new MeshKit(); shape(k); return EnvironmentBuilder.SaveMesh(k.Build(name), name); }
            foreach (var part in CityBuilder.World(2)) EnvironmentBuilder.SaveMesh(part.kit.Build("Show_World2_" + part.name), "Show_World2_" + part.name);
            Save("Show_Flyer2", k => CityBuilder.WorldFlyer(k, 2));
            foreach (var coin in new[] { "Show_Coin", "Fx_Coin" }) Save(coin, k => TrackContentBuilder.CoinShape(k, Palette.Hex("#FFC93C")));
            Save("Track_Cash", CityBuilder.Cash);
        }

        static Material _toon, _gold;

        public static HomeShowcase Build(GameObject heroPrefab, TMP_FontAsset font, Texture2D gradient, Texture2D glow)
        {
            var shader = Shader.Find("CanyonRexDash/ToonLit");
            // Opening a new scene can unload the font object the caller still holds: fetch the live one.
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_CanyonRexDash/Art/UI/YatraOne SDF.asset");
            // A player build empties dynamic font atlases, so make sure the title's letters are there.
            font.TryAddCharacters("SHERU BHAI ROYAL RUN", out _);
            Atlas.Clear();
            _toon = EnvironmentBuilder.ToonMat("Showcase_Toon", shader, Color.white, null, true, 0.25f, 0f);
            _gold = EnvironmentBuilder.ToonMat("Showcase_Gold", shader, Color.white, null, true, 0.55f, 0.7f);
            var root = new GameObject("HomeShowcase");
            root.transform.position = new Vector3(0f, 500f, 0f);
            var show = root.AddComponent<HomeShowcase>();
            var t = root.transform;

            var hall = new MeshKit(); CityBuilder.ShowHall(hall);
            var dim = EnvironmentBuilder.ToonMat("Showcase_Hall", shader, Color.white, null, true, 0f, 0f);
            Part("Hall", t, hall, "Show_Hall", dim, true);
            var podium = new MeshKit(); CityBuilder.ShowPodium(podium);
            Part("Podium", t, podium, "Show_Podium", _toon, true);
            var halo = new MeshKit(); CityBuilder.ShowHalo(halo);
            Part("Halo", t, halo, "Show_Halo", _toon, false).localPosition = new Vector3(0f, 1.95f, 1.5f);
            Glow(t, "HaloGlow", glow, new Color(1f, 0.72f, 0.36f, 0.34f), new Vector3(0f, 1.95f, 1.7f), Quaternion.identity, 6.4f, 6.4f);
            Glow(t, "FloorGlow", glow, new Color(1f, 0.72f, 0.4f, 0.4f), new Vector3(0f, 0.02f, 0f), Quaternion.Euler(90f, 0f, 0f), 7.5f, 7.5f);
            Glow(t, "CityGlow", glow, new Color(0.75f, 0.42f, 0.95f, 0.22f), new Vector3(0f, 0.03f, 10f), Quaternion.Euler(90f, 0f, 0f), 34f, 9f);

            // Sheru, without the gameplay scripts: HomeShowcase poses the rig directly.
            var hero = Object.Instantiate(heroPrefab, t); hero.name = "Sheru";
            var rig = hero.GetComponent<HumanRunAnimator>();
            show.hero = hero.transform;
            show.body = rig.body; show.neck = rig.neck; show.armL = rig.armL; show.armR = rig.armR;
            show.legL = rig.legL; show.legR = rig.legR; show.kneeL = rig.kneeL; show.kneeR = rig.kneeR;
            show.elbowL = rig.elbowL; show.elbowR = rig.elbowR; show.chest = rig.chest; show.ankleL = rig.ankleL; show.ankleR = rig.ankleR;
            hero.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh = SheruBuilder.Detailed;
            show.tail = new Transform[0];
            show.coat = null;
            Object.DestroyImmediate(hero.GetComponent<RexController>());
            foreach (var m in hero.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(m);
            foreach (var p in hero.GetComponentsInChildren<ParticleSystem>(true)) if (p) Object.DestroyImmediate(p.gameObject);

            // Title
            var title = new GameObject("Title3D").transform; title.SetParent(t, false); show.title = title;
            var letters = new List<Transform>();
            float w1 = Line(title, font, "SHERU BHAI", 0.12f, 1f, "A", letters), w2 = Line(title, font, "ROYAL RUN", -0.98f, 1.12f, "B", letters);
            show.letters = letters.ToArray(); show.titleWidth = Mathf.Max(w1, w2);

            // Stage worlds
            show.worlds = new Transform[3]; show.flyers = new Transform[3]; show.locks = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                var world = new GameObject("World_" + i).transform; world.SetParent(t, false); show.worlds[i] = world;
                foreach (var part in CityBuilder.World(i))
                {
                    var p = Part(part.name, world, part.kit, $"Show_World{i}_{part.name}", _toon, false);
                    p.localPosition = part.pos; p.localScale = Vector3.one * part.scale;
                }
                var fk = new MeshKit(); CityBuilder.WorldFlyer(fk, i); show.flyers[i] = Part("Flyer", world, fk, "Show_Flyer" + i, _toon, false);
                var lk = new MeshKit(); CityBuilder.Padlock(lk); show.locks[i] = Part("Lock", world, lk, "Show_Padlock", _gold, false);
                show.locks[i].localPosition = new Vector3(0f, 7f, -10f); show.locks[i].localScale = Vector3.one * 1.35f;
                show.locks[i].gameObject.SetActive(false);
                world.localScale = Vector3.one * 0.066f;
            }

            var coinMesh = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_CanyonRexDash/Prefabs/Track/Track_Coin.prefab").GetComponentInChildren<MeshFilter>();
            var gold = new MeshKit(); TrackContentBuilder.CoinShape(gold, Palette.Hex("#FFC93C"));
            var goldCoin = Part("GoldCoin", t, gold, "Show_Coin", coinMesh.GetComponent<MeshRenderer>().sharedMaterial, false).GetComponent<MeshFilter>();
            show.coins = new Transform[7];
            for (int i = 0; i < show.coins.Length; i++)
            {
                var c = new GameObject("Coin" + i); c.transform.SetParent(t, false);
                c.AddComponent<MeshFilter>().sharedMesh = goldCoin.sharedMesh;
                var r = c.AddComponent<MeshRenderer>(); r.sharedMaterial = coinMesh.GetComponent<MeshRenderer>().sharedMaterial; r.shadowCastingMode = ShadowCastingMode.Off;
                show.coins[i] = c.transform;
            }
            Object.DestroyImmediate(goldCoin.gameObject);

            // What he throws when he is tapped.
            var noteKit = new MeshKit(); CityBuilder.Note(noteKit); var barKit = new MeshKit(); CityBuilder.GoldBar(barKit);
            Mesh noteMesh = EnvironmentBuilder.SaveMesh(noteKit.Build("Show_Note"), "Show_Note"), barMesh = EnvironmentBuilder.SaveMesh(barKit.Build("Show_Bar"), "Show_Bar");
            show.loot = new Transform[HomeShowcase.ShowNotes + HomeShowcase.ShowBars + HomeShowcase.ShowCoins];
            for (int i = 0; i < show.loot.Length; i++)
            {
                bool note = i < HomeShowcase.ShowNotes, bar = !note && i < HomeShowcase.ShowNotes + HomeShowcase.ShowBars;
                var l = new GameObject("Loot" + i); l.transform.SetParent(t, false);
                l.AddComponent<MeshFilter>().sharedMesh = note ? noteMesh : bar ? barMesh : coinMesh.sharedMesh;
                var r = l.AddComponent<MeshRenderer>(); r.sharedMaterial = note ? _toon : bar ? _gold : coinMesh.GetComponent<MeshRenderer>().sharedMaterial; r.shadowCastingMode = ShadowCastingMode.Off;
                show.loot[i] = l.transform;
            }

            // Four suited bodyguards line the carpet (the same sculpt in black).
            var guardMesh = SheruBuilder.Guard(); var real = SheruBuilder.RealMaterial(true);
            var posts = new[] { new Vector3(-1.95f, 0f, 3.1f), new Vector3(1.95f, 0f, 3.1f), new Vector3(-2.7f, 0f, 6.3f), new Vector3(2.7f, 0f, 6.3f) };
            show.crowd = new Transform[posts.Length];
            for (int i = 0; i < posts.Length; i++)
            {
                var g = new GameObject("Bodyguard" + i); g.transform.SetParent(t, false);
                g.AddComponent<MeshFilter>().sharedMesh = guardMesh;
                g.AddComponent<MeshRenderer>().sharedMaterial = real;
                g.transform.localPosition = posts[i]; g.transform.localScale = Vector3.one * 1.06f;
                show.crowd[i] = g.transform;
            }

            var beamMat = EnvironmentBuilder.AdditiveMat("Showcase_Beam", gradient, new Color(1f, 0.85f, 0.6f, 0.07f));
            beamMat.SetFloat("_Cull", 0f);
            show.beams = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var pivot = new GameObject("Beam" + i).transform; pivot.SetParent(t, false); pivot.localPosition = new Vector3(-6f + i * 4f, 6.05f, 7.6f);
                var mesh = new Mesh { name = "Show_Beam" };
                mesh.vertices = new[] { new Vector3(-0.12f, 0f, 0f), new Vector3(0.12f, 0f, 0f), new Vector3(1.3f, -9f, 0f), new Vector3(-1.3f, -9f, 0f) };
                mesh.uv = new[] { new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f) };
                mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                mesh.uv2 = mesh.uv; mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
                mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                pivot.gameObject.AddComponent<MeshFilter>().sharedMesh = EnvironmentBuilder.SaveMesh(mesh, "Show_Beam");
                var r = pivot.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = beamMat; r.shadowCastingMode = ShadowCastingMode.Off;
                show.beams[i] = pivot;
            }
            var jk = new MeshKit(); CityBuilder.PassingJet(jk); show.passingJet = Part("PassingJet", t, jk, "Show_PassingJet", _toon, false); show.passingJet.localScale = Vector3.one * 0.3f;
            // Pose once for the saved scene, but keep the rest positions the animation starts from.
            var movers = new List<Transform>(show.crowd); movers.AddRange(show.letters);
            var rest = movers.ConvertAll(m => m.localPosition);
            show.Tick(0f, 16f / 9f);
            for (int i = 0; i < movers.Count; i++) movers[i].localPosition = rest[i];
            return show;
        }

        static void Glow(Transform parent, string name, Texture2D tex, Color color, Vector3 pos, Quaternion rot, float w, float h)
        {
            var mat = EnvironmentBuilder.AdditiveMat("Showcase_" + name, tex, color); mat.SetFloat("_Cull", 0f);
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = name; Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.transform.localRotation = rot; go.transform.localScale = new Vector3(w, h, 1f);
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }

        static Transform Part(string name, Transform parent, MeshKit k, string mesh, Material mat, bool shadows)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = EnvironmentBuilder.SaveMesh(k.Build(mesh), mesh);
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go.transform;
        }

        // ------------------------------------------------------------------ solid letters from the game font

        /// <summary>One centred line of extruded letters, each its own object. Returns the width.</summary>
        static float Line(Transform parent, TMP_FontAsset font, string text, float y, float size, string id, List<Transform> letters)
        {
            const float em = 1f / 90f; // the font atlas is sampled at 90 px
            float s = size * em, width = 0f;
            foreach (char ch in text) width += font.characterLookupTable[ch].glyph.metrics.horizontalAdvance * s;
            float x = -width * 0.5f;
            for (int i = 0; i < text.Length; i++)
            {
                var g = font.characterLookupTable[text[i]].glyph; float adv = g.metrics.horizontalAdvance * s;
                if (text[i] != ' ')
                {
                    var k = new MeshKit();
                    var centre = new Vector2(g.metrics.horizontalBearingX + g.metrics.width * 0.5f, 32f);
                    Extrude(k, font, g, centre, s, -4.5f, 0.02f * size, 0.24f * size, P("#241238"), P("#170B28"), P("#0C0618"));
                    Extrude(k, font, g, centre, s, 0f, -0.1f * size, 0.03f * size, P("#FFF3CC"), P("#E3A93F"), P("#8A5A1E"));
                    var t = Part("Letter_" + text[i], parent, k, $"Show_Letter_{id}{i}", _gold, false);
                    t.localPosition = new Vector3(x + centre.x * s, y + centre.y * s, 0f);
                    letters.Add(t);
                }
                x += adv;
            }
            return width;
        }

        static Color P(string hex) { var c = Palette.Hex(hex); c.a = 0f; return c; }

        static readonly Dictionary<int, Color32[]> Atlas = new Dictionary<int, Color32[]>();

        static Color32[] AtlasPixels(Texture2D tex)
        {
            int id = tex.GetHashCode();
            if (Atlas.TryGetValue(id, out var px)) return px;
            if (!tex.isReadable) throw new Exception("Font atlas is not readable: " + tex.name);
            return Atlas[id] = tex.GetPixels32();
        }

        /// <summary>Marching squares over the glyph's distance field: a filled front face plus side walls.
        /// <paramref name="inset"/> in atlas pixels (negative = fatter outline).</summary>
        static void Extrude(MeshKit k, TMP_FontAsset font, UnityEngine.TextCore.Glyph g, Vector2 centre, float s, float inset, float z0, float z1, Color top, Color bottom, Color side)
        {
            var tex = font.atlasTextures[g.atlasIndex]; var px = AtlasPixels(tex); int tw = tex.width, th = tex.height;
            const float step = 2f; const int pad = 8;
            var r = g.glyphRect; float spread = 2f * (font.atlasPadding + 1);
            int nx = Mathf.CeilToInt((r.width + pad * 2) / step), ny = Mathf.CeilToInt((r.height + pad * 2) / step);
            float F(int ix, int iy)
            {
                if (ix <= 0 || iy <= 0 || ix >= nx || iy >= ny) return -1f;
                float ax = r.x - pad + ix * step, ay = r.y - pad + iy * step;
                int x0 = Mathf.Clamp(Mathf.FloorToInt(ax), 0, tw - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(ay), 0, th - 1);
                return (px[y0 * tw + x0].a / 255f - 0.5f) * spread - inset;
            }
            Vector2 Pt(float ix, float iy) => new Vector2(g.metrics.horizontalBearingX - pad + ix * step - centre.x, g.metrics.horizontalBearingY - g.metrics.height - pad + iy * step - centre.y) * s;
            float yMin = -34f * s, yMax = 34f * s;
            int Front(Vector2 p) => k.Add(new Vector3(p.x, p.y, z0), Color.Lerp(bottom, top, Mathf.InverseLerp(yMin, yMax, p.y)));

            var poly = new List<Vector2>(6); var cross = new List<Vector2>(4);
            for (int iy = 0; iy < ny; iy++)
            for (int ix = 0; ix < nx; ix++)
            {
                float a = F(ix, iy), b = F(ix + 1, iy), c = F(ix + 1, iy + 1), d = F(ix, iy + 1);
                if (a <= 0f && b <= 0f && c <= 0f && d <= 0f) continue;
                if (a > 0f && b > 0f && c > 0f && d > 0f)
                {
                    int run = ix + 1; // merge solid cells along the row
                    while (run < nx && F(run, iy) > 0f && F(run + 1, iy) > 0f && F(run + 1, iy + 1) > 0f && F(run, iy + 1) > 0f) run++;
                    k.Quad(Front(Pt(ix, iy)), Front(Pt(run, iy)), Front(Pt(run, iy + 1)), Front(Pt(ix, iy + 1)), Vector3.back);
                    ix = run - 1; continue;
                }
                poly.Clear(); cross.Clear();
                float[] v = { a, b, c, d }; Vector2[] q = { Pt(ix, iy), Pt(ix + 1, iy), Pt(ix + 1, iy + 1), Pt(ix, iy + 1) };
                for (int e = 0; e < 4; e++)
                {
                    int f = (e + 1) % 4;
                    if (v[e] > 0f) poly.Add(q[e]);
                    if (v[e] > 0f != v[f] > 0f) { var m = Vector2.Lerp(q[e], q[f], v[e] / (v[e] - v[f])); poly.Add(m); cross.Add(m); }
                }
                int first = Front(poly[0]);
                for (int i = 1; i + 1 < poly.Count; i++) k.Tri(first, Front(poly[i]), Front(poly[i + 1]), Vector3.back);
                var inside = Vector2.zero; foreach (var p in poly) inside += p / poly.Count;
                for (int i = 0; i + 1 < cross.Count; i += 2)
                {
                    Vector2 p0 = cross[i], p1 = cross[i + 1], dir = p1 - p0; if (dir.sqrMagnitude < 1e-12f) continue;
                    var n = new Vector2(dir.y, -dir.x); if (Vector2.Dot(n, inside - p0) > 0f) n = -n;
                    k.Quad(k.Add(new Vector3(p0.x, p0.y, z0), side), k.Add(new Vector3(p1.x, p1.y, z0), side), k.Add(new Vector3(p1.x, p1.y, z1), side), k.Add(new Vector3(p0.x, p0.y, z1), side), n.normalized);
                }
            }
        }
    }
}
