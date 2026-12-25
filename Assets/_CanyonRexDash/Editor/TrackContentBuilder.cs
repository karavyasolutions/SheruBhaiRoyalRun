using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CanyonRexDash.EditorTools
{
    /// <summary>
    /// Phase 4: generates the obstacle and pickup prefabs (original procedural meshes sized to
    /// TrackCatalog), the gameplay FX object and their materials. Called by ContentBuilder.
    /// </summary>
    public static class TrackContentBuilder
    {
        const string Root = "Assets/_CanyonRexDash";
        const string MatDir = Root + "/Art/Materials";
        const string TexDir = Root + "/Art/Textures";
        const string PrefabDir = Root + "/Prefabs/Track";
        const string RingTexPath = TexDir + "/Ring.png";

        public struct Result
        {
            /// <summary>Indexed by StageId: one prefab per TrackItemKind.</summary>
            public TrackObject[][] sets;
            public GameObject fxPrefab;
        }

        static Palette _p;
        static EnvironmentBuilder.Theme _theme;
        static string Pre => _theme == EnvironmentBuilder.Theme.Canyon ? "" : _theme + "_";
        static Material _toon, _gloss, _shadow;

        public static Result Build(Palette palette, Shader toon, Texture2D softDot, Material blobShadow)
        {
            EnvironmentBuilder.Ensure(PrefabDir);
            _p = palette;
            _toon = EnvironmentBuilder.ToonMat("Prop_Toon", toon, Color.white, null, true, 0.3f, 0f);
            _gloss = EnvironmentBuilder.ToonMat("Prop_Gloss", toon, Color.white, null, true, 0.55f, 1f);
            _shadow = blobShadow;

            _theme = EnvironmentBuilder.Theme.Canyon;
            var coin = Pickup(TrackItemKind.Coin, CityBuilder.MoneyBag, Palette.Hex("#E9BC55"));
            var gem = Gem();
            var cash = Pickup(TrackItemKind.Cash, CityBuilder.Cash, Palette.Hex("#6FD683"));
            var bar = Pickup(TrackItemKind.GoldBar, CityBuilder.GoldBar, _p.coin);
            var crown = Pickup(TrackItemKind.Crown, CityBuilder.Crown, _p.coin);
            var sets = new TrackObject[3][];
            for (int t = 0; t < 3; t++)
            {
                _theme = (EnvironmentBuilder.Theme)t;
                sets[t] = BuildObstacles(coin, gem, cash, bar, crown);
            }
            _theme = EnvironmentBuilder.Theme.Canyon;
            var fx = BuildFx(softDot);
            return new Result { sets = sets, fxPrefab = fx };
        }

        static TrackObject[] BuildObstacles(params TrackObject[] pickups)
        {
            var list = new System.Collections.Generic.List<TrackObject>
            {
                SmallObstacle(), TallObstacle(), DoubleObstacle(), RockObstacle(), HurdleObstacle(), RollingObstacle(),
                Flyer(TrackItemKind.GliderLow, TrackCatalog.GliderLowY),
                Flyer(TrackItemKind.GliderHigh, TrackCatalog.GliderHighY),
                TowerObstacle(),
            };
            list.AddRange(pickups);
            return list.ToArray();
        }

        // ================================================================== helpers

        static Color NoTex(Color c) { c.a = 0f; return c; }
        static Color Shade(Color c, float f) => new Color(c.r * f, c.g * f, c.b * f, c.a);

        static GameObject NewRoot(TrackItemKind kind, out TrackObject obj, Color fxColor)
        {
            var root = new GameObject(kind.ToString());
            obj = root.AddComponent<TrackObject>();
            obj.kind = kind;
            obj.fxColor = fxColor;
            return root;
        }

        static Transform Child(string name, Transform parent, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        static MeshRenderer AddMesh(Transform t, MeshKit k, string meshName, Material mat, bool castShadows)
        {
            if (meshName.StartsWith("Track_") && !SharedPickup(meshName.Substring(6)))
                meshName = "Track_" + Pre + meshName.Substring(6);
            var mesh = EnvironmentBuilder.SaveMesh(k.Build(meshName), meshName);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        /// <summary>Pickups look the same in every stage.</summary>
        static bool SharedPickup(string kind) => System.Enum.TryParse(kind, out TrackItemKind k) && !TrackCatalog.Get(k).IsObstacle;

        static TrackObject Save(GameObject root, TrackObject obj)
        {
            bool shared = SharedPickup(obj.kind.ToString());
            var path = $"{PrefabDir}/Track_{(shared ? "" : Pre)}{obj.kind}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<TrackObject>();
        }

        static void GroundShadow(Transform parent, float width, float depth)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "GroundShadow";
            q.transform.SetParent(parent, false);
            q.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(width, depth, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = _shadow;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // ================================================================== obstacles
        // Shapes come from CityBuilder; gameplay hitboxes stay the x-y sizes in TrackCatalog.

        static readonly Color Ink = Palette.Hex("#2A1A2E");
        static readonly Color Blush = Palette.Hex("#FF8FB1");

        /// <summary>Googly eyes + smile + blush on a -X facing surface. <paramref name="c"/> is the
        /// face centre on the surface, <paramref name="s"/> the eye radius.</summary>
        static void Face(MeshKit k, Vector3 c, float s, float spacing = 1f, bool smile = true, bool cheeks = true)
        {
            var white = NoTex(Color.white);
            var ink = NoTex(Ink);
            float ez = s * 1.15f * spacing;
            for (int i = 0; i < 2; i++)
            {
                float z = i == 0 ? -ez : ez;
                var e = c + new Vector3(-s * 0.15f, s * 0.55f, z);
                k.Blob(e, new Vector3(s * 0.55f, s * 1.15f, s), Quaternion.identity, 1, 0f, 1f, 100 + i, (d, _) => white);
                var pc = e + new Vector3(-s * 0.42f, -s * 0.2f, -z * 0.12f);
                k.Blob(pc, new Vector3(s * 0.3f, s * 0.62f, s * 0.52f), Quaternion.identity, 1, 0f, 1f, 102 + i, (d, _) => ink);
                k.Blob(pc + new Vector3(-s * 0.22f, s * 0.25f, s * 0.15f), Vector3.one * s * 0.17f, Quaternion.identity, 0, 0f, 1f, 104 + i, (d, _) => white);
            }
            if (smile)
            {
                var path = new Vector3[7];
                var radii = new float[7];
                for (int i = 0; i < 7; i++)
                {
                    float t = i / 6f * 2f - 1f;
                    path[i] = c + new Vector3(-s * 0.1f, -s * 0.55f - s * 0.45f * (1f - t * t), t * s * 0.75f);
                    radii[i] = s * 0.13f;
                }
                k.Tube(path, radii, 5, _ => ink, true, true);
            }
            if (cheeks)
            {
                var b = NoTex(Blush);
                foreach (float z in new[] { -ez * 1.55f, ez * 1.55f })
                    k.Blob(c + new Vector3(-s * 0.05f, -s * 0.5f, z), new Vector3(s * 0.12f, s * 0.3f, s * 0.42f), Quaternion.identity, 1, 0f, 1f, 7, (d, _) => b);
            }
        }

        static TrackObject SmallObstacle()
        {
            var root = NewRoot(TrackItemKind.SmallCactus, out var obj, Color.white);
            var k = new MeshKit();
            obj.fxColor = NoTex(CityBuilder.Small(k, _theme)) + new Color(0f, 0f, 0f, 1f);
            AddMesh(Child("Mesh", root.transform, Vector3.zero), k, "Track_SmallCactus", _toon, true);
            GroundShadow(root.transform, 1.3f, 1.4f);
            return Save(root, obj);
        }

        static TrackObject TallObstacle()
        {
            var root = NewRoot(TrackItemKind.TallCactus, out var obj, Color.white);
            var k = new MeshKit();
            obj.fxColor = NoTex(CityBuilder.Tall(k, _theme)) + new Color(0f, 0f, 0f, 1f);
            AddMesh(Child("Mesh", root.transform, Vector3.zero), k, "Track_TallCactus", _toon, true);
            GroundShadow(root.transform, 1.4f, 1.4f);
            return Save(root, obj);
        }

        static TrackObject DoubleObstacle()
        {
            var root = NewRoot(TrackItemKind.DoubleCactus, out var obj, Color.white);
            var k = new MeshKit();
            obj.fxColor = NoTex(CityBuilder.Double(k, _theme)) + new Color(0f, 0f, 0f, 1f);
            AddMesh(Child("Mesh", root.transform, Vector3.zero), k, "Track_DoubleCactus", _toon, true);
            GroundShadow(root.transform, 2.2f, 1.6f);
            return Save(root, obj);
        }

        static TrackObject RockObstacle()
        {
            var root = NewRoot(TrackItemKind.Rock, out var obj, Color.white);
            var k = new MeshKit();
            obj.fxColor = NoTex(CityBuilder.Low(k, _theme)) + new Color(0f, 0f, 0f, 1f);
            AddMesh(Child("Mesh", root.transform, Vector3.zero), k, "Track_Rock", _toon, true);
            GroundShadow(root.transform, 2.2f, 1.6f);
            return Save(root, obj);
        }

        static TrackObject HurdleObstacle()
        {
            var root = NewRoot(TrackItemKind.Hurdle, out var obj, Color.white);
            var k = new MeshKit();
            obj.fxColor = NoTex(CityBuilder.Hurdle(k, _theme)) + new Color(0f, 0f, 0f, 1f);
            AddMesh(Child("Mesh", root.transform, Vector3.zero), k, "Track_Hurdle", _toon, true);
            GroundShadow(root.transform, 2.4f, 1.6f);
            return Save(root, obj);
        }

        static TrackObject TowerObstacle()
        {
            var root = NewRoot(TrackItemKind.Tower, out var obj, Color.white);
            var k = new MeshKit();
            obj.fxColor = NoTex(CityBuilder.Tower(k, _theme)) + new Color(0f, 0f, 0f, 1f);
            AddMesh(Child("Mesh", root.transform, Vector3.zero), k, "Track_Tower", _toon, true);
            GroundShadow(root.transform, 1.8f, 1.7f);
            return Save(root, obj);
        }

        static TrackObject RollingObstacle()
        {
            var root = NewRoot(TrackItemKind.Boulder, out var obj, Color.white);
            float r = TrackCatalog.BoulderR;
            obj.roller = Child("Roller", root.transform, new Vector3(0f, r, 0f));
            var k = new MeshKit();
            obj.fxColor = NoTex(CityBuilder.Roller(k, _theme)) + new Color(0f, 0f, 0f, 1f);
            AddMesh(obj.roller, k, "Track_Boulder", _toon, true);
            GroundShadow(root.transform, 1.45f, 1.3f);
            return Save(root, obj);
        }

        /// <summary>Paper plane, delivery drone or helicopter, depending on the stage.</summary>
        static TrackObject Flyer(TrackItemKind kind, float bodyY)
        {
            var root = NewRoot(kind, out var obj, Color.white);
            var height = Child("Height", root.transform, new Vector3(0f, bodyY, 0f));
            height.localScale = Vector3.one * 1.3f;
            obj.bobber = Child("Bob", height, Vector3.zero);
            var k = new MeshKit(); var blades = new MeshKit();
            float bladeY = CityBuilder.Flyer(k, blades, _theme, out var fx);
            obj.fxColor = NoTex(fx) + new Color(0f, 0f, 0f, 1f);
            AddMesh(Child("Body", obj.bobber, Vector3.zero), k, "Track_Flyer_Body", _toon, true);
            if (blades.VertexCount > 0)
            {
                obj.rotor = Child("Rotor", obj.bobber, new Vector3(-0.12f, bladeY, 0f));
                AddMesh(obj.rotor, blades, "Track_Flyer_Rotor", _toon, true);
            }
            GroundShadow(root.transform, 1.1f, 0.6f);
            return Save(root, obj);
        }

        // ================================================================== pickups

        /// <summary>The gold coin of the home screen.</summary>
        public static void CoinShape(MeshKit k, Color coin)
        {
            float r = TrackCatalog.CoinR;
            var gold = NoTex(coin); var rim = NoTex(Shade(coin, 0.78f)); var shine = NoTex(Color.Lerp(coin, Color.white, 0.45f));
            k.Tube(new[] { new Vector3(0f, 0f, -0.05f), new Vector3(0f, 0f, 0.05f) }, new[] { r, r }, 20, _ => rim, true, true);
            k.Tube(new[] { new Vector3(0f, 0f, -0.065f), new Vector3(0f, 0f, 0.065f) }, new[] { r * 0.78f, r * 0.78f }, 20, _ => gold, true, true);
            CityBuilder.Dollar(k, r, 0.09f, shine);
        }

        static TrackObject Pickup(TrackItemKind kind, System.Action<MeshKit> shape, Color fxColor)
        {
            var root = NewRoot(kind, out var obj, fxColor);
            obj.bobber = Child("Bob", root.transform, Vector3.zero);
            obj.spinner = Child("Spin", obj.bobber, Vector3.zero);
            var k = new MeshKit();
            shape(k);
            AddMesh(obj.spinner, k, "Track_" + kind, kind == TrackItemKind.Coin ? _toon : _gloss, false);
            return Save(root, obj);
        }

        /// <summary>The four power-ups and the two breakable obstacles. Uses the materials of the last full build.</summary>
        internal static TrackObject[] BuildPowerUpItems()
        {
            _p = AssetDatabase.LoadAssetAtPath<Palette>(ContentBuilder.PalettePath);
            _toon = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Prop_Toon.mat");
            _gloss = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Prop_Gloss.mat");
            _shadow = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/BlobShadow.mat");
            _theme = EnvironmentBuilder.Theme.Canyon;
            var star = PowerPickup(TrackItemKind.Star, Palette.Hex("#FFD98A"), k =>
            {
                k.emission = 0.22f; SheruJewels.Star(k, TrackCatalog.PowerUpR * 0.86f); k.emission = 0f;
            });
            var gun = PowerPickup(TrackItemKind.Gun, Palette.Hex("#7FDCEB"), k => { PowerShapes.Pistol(k); k.Scale(1.75f); k.Offset(new Vector3(-0.23f, 0.045f, 0f)); });
            var magnet = PowerPickup(TrackItemKind.Magnet, Palette.Hex("#FF6A74"), k => PowerShapes.Magnet(k, 1.1f));
            var board = PowerPickup(TrackItemKind.Hoverboard, Palette.Hex("#8CF06A"), k => { PowerShapes.Board(k); k.Turn(Quaternion.Euler(-38f, 0f, 24f)); });
            _theme = EnvironmentBuilder.Theme.Ember;
            var crates = Breakable(TrackItemKind.CrateStack, CityBuilder.CrateStack);
            var barricade = Breakable(TrackItemKind.Barricade, CityBuilder.Barricade);
            _theme = EnvironmentBuilder.Theme.Canyon;
            return new[] { star, gun, magnet, board, crates, barricade };
        }

        /// <summary>The obstacles of the army camp, saved over the ones the stage had.</summary>
        internal static TrackObject[] BuildCampObstacles()
        {
            _theme = EnvironmentBuilder.Theme.Ember; // materials: BuildPowerUpItems runs first
            var set = BuildObstacles();
            _theme = EnvironmentBuilder.Theme.Canyon;
            return set;
        }

        /// <summary>Repaints the obstacles that used to be brown. Only colours change: it stops if a shape differs.</summary>
        [MenuItem("Tools/Sheru Bhai/Refresh Obstacle Colours")]
        public static void RefreshObstacleColours()
        {
            Repaint("Ember_Rock", k => CityBuilder.Low(k, EnvironmentBuilder.Theme.Ember));
            Repaint("Ember_CrateStack", CityBuilder.CrateStack);
            Repaint("Rock", k => CityBuilder.Low(k, EnvironmentBuilder.Theme.Canyon));
            Repaint("DoubleCactus", k => CityBuilder.Double(k, EnvironmentBuilder.Theme.Canyon));
            Repaint("Fern_Rock", k => CityBuilder.Low(k, EnvironmentBuilder.Theme.Fern));
            Repaint("Fern_TallCactus", k => CityBuilder.Tall(k, EnvironmentBuilder.Theme.Fern));
            AssetDatabase.SaveAssets();
        }

        static void Repaint(string name, System.Func<MeshKit, Color> shape)
        {
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>($"{EnvironmentBuilder.MeshDir}/Track_{name}.asset");
            var k = new MeshKit();
            var fx = NoTex(shape(k)) + new Color(0f, 0f, 0f, 1f);
            var fresh = k.Build(name);
            Vector3[] a = saved.vertices, b = fresh.vertices;
            bool same = a.Length == b.Length;
            for (int i = 0; same && i < a.Length; i++) same = (a[i] - b[i]).sqrMagnitude < 1e-6f;
            if (!same) throw new System.InvalidOperationException($"Track_{name}: the shape differs, nothing was painted.");
            saved.colors = fresh.colors;
            EditorUtility.SetDirty(saved);
            Object.DestroyImmediate(fresh);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Track_{name}.prefab").GetComponent<TrackObject>();
            if (prefab.fxColor == fx) return;
            prefab.fxColor = fx;
            EditorUtility.SetDirty(prefab);
        }

        /// <summary>The item spins inside a ring that always faces the camera, so power-ups never look like money.</summary>
        static TrackObject PowerPickup(TrackItemKind kind, Color color, System.Action<MeshKit> shape)
        {
            var root = NewRoot(kind, out var obj, color);
            obj.bobber = Child("Bob", root.transform, Vector3.zero);
            obj.spinner = Child("Spin", obj.bobber, Vector3.zero);
            var k = new MeshKit();
            shape(k);
            AddMesh(obj.spinner, k, "Track_" + kind, kind == TrackItemKind.Gun || kind == TrackItemKind.Hoverboard ? _toon : _gloss, false);
            var ring = new MeshKit { emission = 0.4f };
            const int n = 32;
            var path = new Vector3[n + 1]; var radii = new float[n + 1];
            for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2f / n; path[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (TrackCatalog.PowerUpR * 1.32f); radii[i] = 0.035f; }
            var c = NoTex(color);
            ring.Tube(path, radii, 6, _ => c, false, false);
            AddMesh(Child("Ring", obj.bobber, Vector3.zero), ring, "Fx_PowerRing_" + kind, _toon, false);
            return Save(root, obj);
        }

        static TrackObject Breakable(TrackItemKind kind, System.Func<MeshKit, Color> shape)
        {
            var root = NewRoot(kind, out var obj, Color.white);
            var k = new MeshKit();
            obj.fxColor = NoTex(shape(k)) + new Color(0f, 0f, 0f, 1f);
            AddMesh(Child("Mesh", root.transform, Vector3.zero), k, "Track_" + kind, _toon, true);
            GroundShadow(root.transform, 2f, 1.5f);
            return Save(root, obj);
        }

        /// <summary>Soft round glow behind him while the star runs.</summary>
        internal static Material AuraMaterial()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Fx_Trail.mat").mainTexture as Texture2D;
            return ParticleMat("Fx_StarAura", tex, true, false);
        }

        static TrackObject Gem()
        {
            var root = NewRoot(TrackItemKind.Gem, out var obj, _p.gem);
            obj.bobber = Child("Bob", root.transform, Vector3.zero);
            obj.spinner = Child("Spin", obj.bobber, Vector3.zero);
            var k = new MeshKit();
            float r = TrackCatalog.GemR;
            CityBuilder.Diamond(k, r);
            AddMesh(obj.spinner, k, "Track_Gem", _gloss, false);
            return Save(root, obj);
        }

        // ================================================================== FX

        static GameObject BuildFx(Texture2D softDot)
        {
            var ringTex = EnsureRingTexture();
            var additive = ParticleMat("Fx_Sparkle", EnsureStarTexture(), false, false);
            var ringMat = ParticleMat("Fx_Ring", ringTex, true, false);
            var solid = ParticleMat("Fx_Chip", null, false, true);

            var root = new GameObject("GameFx");
            var fx = root.AddComponent<GameFx>();
            fx.sparkle = Emitter("Sparkle", root.transform, additive, 200, 0f, 0f, ShrinkCurve(), null);
            fx.ring = Emitter("Ring", root.transform, ringMat, 16, 0f, 0f,
                AnimationCurve.EaseInOut(0f, 0.25f, 1f, 1f), null);
            fx.chips = Emitter("Chips", root.transform, solid, 64, 1.6f, 0.4f,
                new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f)),
                Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
            var coin = new MeshKit(); CoinShape(coin, Palette.Hex("#FFC93C"));
            fx.coins = Emitter("Coins", root.transform, solid, 48, 1.7f, 0.1f,
                new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.12f, 1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0f)),
                EnvironmentBuilder.SaveMesh(coin.Build("Fx_Coin"), "Fx_Coin"));
            fx.confetti = Emitter("Confetti", root.transform, solid, 320, 0.45f, 1.6f,
                new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0f)),
                Resources.GetBuiltinResource<Mesh>("Quad.fbx"));
            fx.confettiColors = new[]
            {
                Palette.Hex("#FF4D4D"), Palette.Hex("#FF9A3D"), Palette.Hex("#FFD93D"), Palette.Hex("#5CCB5F"),
                Palette.Hex("#3DB8FF"), Palette.Hex("#9B7BFF"), Palette.Hex("#FF6FA8"), Color.white,
            };

            var path = Root + "/Prefabs/GameFx.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static AnimationCurve ShrinkCurve() =>
            new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0f));

        static ParticleSystem Emitter(string name, Transform parent, Material mat, int max, float gravity, float drag,
            AnimationCurve size, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 1f;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.startSpeed = 0f;
            main.startRotation3D = mesh != null;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, size);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            if (drag > 0f)
            {
                var limit = ps.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.drag = drag;
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (mesh)
            {
                r.renderMode = ParticleSystemRenderMode.Mesh;
                r.mesh = mesh;
                r.alignment = ParticleSystemRenderSpace.World;
            }
            else r.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        static Material ParticleMat(string name, Texture2D tex, bool additive, bool doubleSided)
        {
            string path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(shader) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", doubleSided ? 0f : 2f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Soft-edged chubby five-point star for sparkles.</summary>
        static Texture2D EnsureStarTexture()
        {
            string path = TexDir + "/Star.png";
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Atan2(dx, dy); // point up
                // Star radius as a function of angle (5 rounded points).
                float t = Mathf.Abs(Mathf.Repeat(a / (2f * Mathf.PI) * 5f, 1f) - 0.5f) * 2f; // 1 at a point, 0 between
                float edge = Mathf.Lerp(0.5f, 0.92f, t * t * (3f - 2f * t));
                float alpha = Mathf.Clamp01((edge - r) / 0.05f);
                float inner = Mathf.Clamp01((edge - 0.1f - r) / 0.12f);
                byte v = (byte)(Mathf.Lerp(0.82f, 1f, inner) * 255f);
                px[y * size + x] = new Color32(v, v, v, (byte)(alpha * 255f));
            }
            tex.SetPixels32(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Texture2D EnsureRingTexture()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.82f) / 0.12f);
                a = a * a * (3f - 2f * a);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            File.WriteAllBytes(RingTexPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(RingTexPath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(RingTexPath);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(RingTexPath);
        }
    }
}
