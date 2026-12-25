using System.Collections.Generic;
using System.Linq;
using CanyonRexDash.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CanyonRexDash.EditorTools
{
    /// <summary>
    /// Adds the power-ups, jump styles and the casino suit to the existing game: makes their assets and wires them
    /// into the open scene, the stages and Sheru's prefab. Safe to run again; nothing else is rebuilt.
    /// </summary>
    public static class PowerUpBuilder
    {
        const string Root = "Assets/_CanyonRexDash";
        const string SettingsDir = Root + "/Settings";
        const string SheruPath = Root + "/Prefabs/Sheru_Bhai.prefab";
        const string MaskPath = Root + "/Art/Characters/Sheru_SuitMask.png";
        static Color H(string hex) => Palette.Hex(hex);
        static Color N(string hex) { var c = H(hex); c.a = 0f; return c; }
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>Bakes the scenery and palettes of all stages in place, and the shapes of the home screen.</summary>
        [MenuItem("Tools/Sheru Bhai/Rebake Scenery")]
        public static void RebakeScenery()
        {
            EnvironmentBuilder.RebakeScenery(EnvironmentBuilder.Theme.Canyon);
            EnvironmentBuilder.RebakeScenery(EnvironmentBuilder.Theme.Fern);
            EnvironmentBuilder.RebakeScenery(EnvironmentBuilder.Theme.Ember);
            ShowcaseBuilder.RefreshMeshes();
            AssetDatabase.SaveAssets();
        }

        /// <summary>Only the casino: its scenery and the black suit. No scene or prefab is touched.</summary>
        [MenuItem("Tools/Sheru Bhai/Refresh Casino Look")]
        public static void RefreshCasino()
        {
            EnvironmentBuilder.RebakeScenery(EnvironmentBuilder.Theme.Canyon);
            SuitMaterial();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Sheru Bhai/Install Power-Ups")]
        public static void Install()
        {
            var skin = AssetDatabase.LoadAssetAtPath<UiSkin>(UiBuilder.SkinPath);
            UiBuilder.BuildPowerUpSprites(skin);
            EditorUtility.SetDirty(skin);

            var star = Definition(PowerUpId.Star, TrackItemKind.Star, "STAR POWER!", 15f, "#FFD98A");
            var gun = Definition(PowerUpId.Gun, TrackItemKind.Gun, "GUN POWER!", 17f, "#7FDCEB");
            var magnet = Definition(PowerUpId.Magnet, TrackItemKind.Magnet, "MONEY MAGNET!", 15f, "#FF6A74");
            var board = Definition(PowerUpId.Board, TrackItemKind.Hoverboard, "HOVERBOARD!", 20f, "#8CF06A");
            var styles = Asset<JumpStyleSettings>("JumpStyles", s => s.rules = JumpStyleSettings.DefaultRules());
            var items = TrackContentBuilder.BuildPowerUpItems();
            Stages(items, TrackContentBuilder.BuildCampObstacles());
            Character();
            Scene(new[] { star, gun, magnet, board }, styles);
            AssetDatabase.SaveAssets();
        }

        /// <summary>New pictures of all stages. Leaves the scene as saved.</summary>
        [MenuItem("Tools/Sheru Bhai/Refresh Stage Pictures")]
        public static void RefreshThumbnails()
        {
            EditorSceneManager.OpenScene(ContentBuilder.ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<GameManager>(FindObjectsInactive.Include);
            foreach (var env in Object.FindObjectsByType<StageEnvironment>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var st = game.stages.First(s => s.id == env.id);
                game.rex.GetComponent<SheruOutfit>().Wear(env.id);
                UiBuilder.RenderThumbnail(env.id, game.director, env, st.palettes, Camera.main); // same file, so the stage keeps its link
            }
            EditorSceneManager.OpenScene(ContentBuilder.ScenePath, OpenSceneMode.Single);
        }

        static T Asset<T>(string name, System.Action<T> init) where T : ScriptableObject
        {
            string path = $"{SettingsDir}/{name}.asset";
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a) return a; // tuned values stay
            a = ScriptableObject.CreateInstance<T>();
            init(a);
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        static PowerUpDefinition Definition(PowerUpId id, TrackItemKind pickup, string title, float seconds, string color) =>
            Asset<PowerUpDefinition>("PowerUp_" + id, d => { d.id = id; d.pickup = pickup; d.title = title; d.duration = seconds; d.color = H(color); });

        // ------------------------------------------------------------------ stages

        static void Stages(TrackObject[] items, TrackObject[] camp)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:StageDefinition", new[] { SettingsDir }))
            {
                var st = AssetDatabase.LoadAssetAtPath<StageDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                bool army = st.id == StageId.EmberPeaks;
                var list = st.trackPrefabs.Where(p => p && !items.Any(i => i.kind == p.kind) && !(army && camp.Any(c => c.kind == p.kind))).ToList();
                if (army)
                {
                    list.InsertRange(0, camp);
                    st.displayName = StagePresets.Names[(int)st.id]; st.tagline = StagePresets.Taglines[(int)st.id]; st.accent = new Color(1f, 0.44f, 0.24f);
                }
                list.AddRange(items.Where(i => army || TrackCatalog.IsPowerUp(i.kind)));
                st.trackPrefabs = list.ToArray();
                st.difficulty.breakableFrom = army ? 70f : -1f;
                st.difficulty.powerUpEvery = new DifficultySettings().powerUpEvery; // four kinds now, so a little more often
                EditorUtility.SetDirty(st);
            }
        }

        // ------------------------------------------------------------------ Sheru: suit and gun

        static Material SuitMaterial()
        {
            AssetDatabase.ImportAsset(MaskPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(MaskPath);
            if (imp.sRGBTexture || imp.wrapMode != TextureWrapMode.Clamp)
            {
                imp.sRGBTexture = false; imp.wrapMode = TextureWrapMode.Clamp; imp.maxTextureSize = 1024; // half size is plenty for a mask
                imp.SaveAndReimport();
            }
            string path = Root + "/Art/Materials/Sheru_BlackSuit.mat";
            var usual = SheruBuilder.RealMaterial();
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(usual) { name = "Sheru_BlackSuit" }; AssetDatabase.CreateAsset(m, path); }
            m.CopyPropertiesFromMaterial(usual);
            m.SetFloat("_Suit", 1f);
            MarkArms();
            m.SetTexture("_SuitMap", AssetDatabase.LoadAssetAtPath<Texture2D>(MaskPath));
            m.SetColor("_SuitColor", new Color(0.13f, 0.133f, 0.15f)); m.SetFloat("_SuitShine", 1.45f); // deep black that shines
            m.SetFloat("_RimStrength", 0.6f); // keeps the dark outline readable against the street
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// Second value of the mesh's extra channel (the first is fur): 1 on the forearms. Hands and hips share a part of
        /// the photo, so the mask alone cannot tell them apart. Shape, skinning and textures stay as they are.
        /// </summary>
        static void MarkArms()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(SheruPath);
            var mesh = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.sharedMaterials.Length > 1).sharedMesh;
            var uv = mesh.uv2; var w = mesh.boneWeights;
            float On(BoneWeight b, int bone) => (b.boneIndex0 == bone ? b.weight0 : 0f) + (b.boneIndex1 == bone ? b.weight1 : 0f) + (b.boneIndex2 == bone ? b.weight2 : 0f) + (b.boneIndex3 == bone ? b.weight3 : 0f);
            for (int i = 0; i < uv.Length; i++) uv[i].y = On(w[i], 3) + On(w[i], 5) + On(w[i], 16) + On(w[i], 17) > 0.3f ? 1f : 0f;
            mesh.uv2 = uv;
            EditorUtility.SetDirty(mesh);
        }

        static void Character()
        {
            var suit = SuitMaterial();
            const float size = 0.76f;
            var mesh = Shape("Sheru_Gun", k => { PowerShapes.PistolFrame(k); k.Scale(size); });
            var slideMesh = Shape("Sheru_GunSlide", k => { PowerShapes.PistolSlide(k); k.Scale(size); });
            var boardMesh = Shape("Sheru_Board", PowerShapes.Board);
            var matte = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Prop_Toon.mat"); // flat faces flash white with a glossy one
            var root = PrefabUtility.LoadPrefabContents(SheruPath);
            try
            {
                var human = root.GetComponent<HumanRunAnimator>();
                var hand = human.handL ? human.handL : human.elbowL; // the near hand
                var old = hand.Find("Gun");
                if (old) Object.DestroyImmediate(old.gameObject);
                var gun = Part("Gun", hand, mesh, matte);
                // Arm straight down in the rig: turned so that the barrel follows the forearm.
                gun.localPosition = V(0.077f, -0.335f, 0.075f) - (human.handL ? human.handL.localPosition : Vector3.zero); // the grip sits inside his fist
                gun.localRotation = Quaternion.Euler(0f, 0f, -90f);
                var muzzle = new GameObject("Muzzle").transform;
                muzzle.SetParent(gun, false);
                muzzle.localPosition = V(0.41f, 0.09f, 0f) * size;
                var slide = Part("Slide", gun, slideMesh, matte);
                gun.gameObject.SetActive(false);
                var oldBoard = human.visualRoot.Find("Hoverboard");
                if (oldBoard) Object.DestroyImmediate(oldBoard.gameObject);
                var board = Part("Hoverboard", human.visualRoot, boardMesh, matte);
                board.gameObject.SetActive(false);

                var outfit = root.GetComponent<SheruOutfit>();
                if (!outfit) outfit = root.AddComponent<SheruOutfit>();
                var skin = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.sharedMaterials.Length > 1);
                outfit.body = skin;
                outfit.usual = skin.sharedMaterials[0];
                outfit.suits = new[] { new SheruOutfit.StageSuit { stage = StageId.RedCanyon, material = suit } };
                outfit.gun = gun;
                outfit.muzzle = muzzle;
                outfit.slide = slide;
                outfit.board = board;
                PrefabUtility.SaveAsPrefabAsset(root, SheruPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ------------------------------------------------------------------ scene

        /// <summary>One end of the board, broken off along a jagged line across the middle.</summary>
        static Mesh Half(Mesh whole, float side)
        {
            Vector3[] v = whole.vertices, n = whole.normals; var c = whole.colors; var uv = whole.uv; var tris = whole.triangles;
            var ov = new System.Collections.Generic.List<Vector3>(); var on = new System.Collections.Generic.List<Vector3>();
            var oc = new System.Collections.Generic.List<Color>(); var ou = new System.Collections.Generic.List<Vector2>(); var ot = new System.Collections.Generic.List<int>();
            float Cut(Vector3 p) => side * (p.x - 0.06f * Mathf.Sin(p.z * 26f));
            void Add(int a, int b, float t)
            {
                ov.Add(Vector3.Lerp(v[a], v[b], t)); on.Add(Vector3.Lerp(n[a], n[b], t).normalized);
                if (c.Length > 0) oc.Add(Color.Lerp(c[a], c[b], t));
                if (uv.Length > 0) ou.Add(Vector2.Lerp(uv[a], uv[b], t));
            }
            for (int i = 0; i < tris.Length; i += 3)
            {
                int first = ov.Count;
                for (int k = 0; k < 3; k++)
                {
                    int a = tris[i + k], b = tris[i + (k + 1) % 3]; float da = Cut(v[a]), db = Cut(v[b]);
                    if (da >= 0f) Add(a, a, 0f);
                    if (da >= 0f != db >= 0f) Add(a, b, da / (da - db));
                }
                for (int k = first + 2; k < ov.Count; k++) { ot.Add(first); ot.Add(k - 1); ot.Add(k); }
            }
            var m = new Mesh(); m.SetVertices(ov); m.SetNormals(on); if (oc.Count > 0) m.SetColors(oc); if (ou.Count > 0) m.SetUVs(0, ou); m.SetTriangles(ot, 0); m.RecalculateBounds();
            return m;
        }

        static Mesh Shape(string name, System.Action<MeshKit> shape)
        {
            var k = new MeshKit();
            shape(k);
            return EnvironmentBuilder.SaveMesh(k.Build(name), name);
        }

        static Transform Part(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go.transform;
        }

        /// <summary>Flat picture facing the camera.</summary>
        static Renderer Card(string name, Transform parent, Material mat)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = name;
            q.transform.SetParent(parent, false);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return r;
        }

        static T On<T>(GameObject go) where T : Component { var c = go.GetComponent<T>(); return c ? c : go.AddComponent<T>(); }

        static void Scene(PowerUpDefinition[] definitions, JumpStyleSettings styles)
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ContentBuilder.ScenePath) scene = EditorSceneManager.OpenScene(ContentBuilder.ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<GameManager>(FindObjectsInactive.Include);
            var ui = Object.FindAnyObjectByType<UiController>(FindObjectsInactive.Include);
            var toon = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Prop_Toon.mat");

            var old = game.transform.Find("PowerUps");
            if (old) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("PowerUps");
            go.transform.SetParent(game.transform, false);

            var power = go.AddComponent<PowerUpController>();
            power.game = game;
            power.definitions = definitions;

            var jumps = go.AddComponent<JumpStyleDirector>();
            jumps.game = game; jumps.powerUps = power; jumps.settings = styles;

            var bulletMesh = Shape("Fx_Bullet", k =>
            {
                k.emission = 0.9f;
                k.Blob(Vector3.zero, V(0.3f, 0.055f, 0.055f), Quaternion.identity, 2, 0f, 1f, 0, (d, _) => Color.Lerp(N("#7FDCEB"), N("#F2FDFF"), d.x * 0.5f + 0.5f));
            });
            var flashMesh = Shape("Fx_Muzzle", k =>
            {
                k.emission = 0.9f;
                k.Blob(V(0.16f, 0f, 0f), V(0.26f, 0.1f, 0.1f), Quaternion.identity, 2, 0f, 1f, 0, (_, __) => N("#FFF1C4"));
                for (int i = 0; i < 4; i++) k.Blob(V(0.06f, 0f, 0f), V(0.05f, 0.2f, 0.04f), Quaternion.Euler(i * 45f, 0f, 0f), 1, 0f, 1f, 0, (_, __) => N("#FFC46A"));
            });
            var weapon = go.AddComponent<GunWeapon>();
            weapon.game = game; weapon.powerUps = power;
            var shots = new GameObject("Bullets").transform;
            shots.SetParent(go.transform, false);
            weapon.bullets = new Transform[4];
            for (int i = 0; i < weapon.bullets.Length; i++) { weapon.bullets[i] = Part("Bullet_" + i, shots, bulletMesh, toon); weapon.bullets[i].gameObject.SetActive(false); }
            weapon.flash = Part("MuzzleFlash", shots, flashMesh, toon);
            weapon.flash.gameObject.SetActive(false);

            var aura = go.AddComponent<StarAura>();
            aura.game = game; aura.powerUps = power;
            aura.ring = new GameObject("StarAura").transform;
            aura.ring.SetParent(go.transform, false);
            var starMesh = Shape("Fx_AuraStar", k => { k.emission = 0.45f; SheruJewels.Star(k, 0.15f); });
            aura.stars = new Transform[5];
            for (int i = 0; i < aura.stars.Length; i++) aura.stars[i] = Part("Star_" + i, aura.ring, starMesh, toon);
            var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(glow.GetComponent<Collider>());
            glow.name = "Glow";
            glow.transform.SetParent(aura.ring, false);
            glow.transform.localPosition = V(0f, 0f, 0.7f);
            glow.transform.localScale = V(3.6f, 4.2f, 1f);
            var gr = glow.GetComponent<MeshRenderer>();
            gr.sharedMaterial = TrackContentBuilder.AuraMaterial();
            gr.shadowCastingMode = ShadowCastingMode.Off; gr.receiveShadows = false;
            aura.glow = gr;
            var ringMat = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Fx_Ring.mat");
            aura.shell = Card("Shell", aura.ring, ringMat);
            aura.shell.transform.localPosition = V(0f, 0f, -0.6f);
            aura.floor = Card("Floor", aura.ring, ringMat);
            aura.floor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            aura.ring.gameObject.SetActive(false);

            var pull = go.AddComponent<MagnetAura>();
            pull.game = game; pull.powerUps = power;
            pull.magnet = Part("Magnet", go.transform, Shape("Fx_Magnet", k => PowerShapes.Magnet(k, 0.48f)), AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Prop_Gloss.mat"));
            pull.magnet.gameObject.SetActive(false);
            pull.rings = new Renderer[3];
            for (int i = 0; i < pull.rings.Length; i++) { pull.rings[i] = Card("MagnetRing_" + i, go.transform, ringMat); pull.rings[i].gameObject.SetActive(false); }

            var rider = go.AddComponent<HoverboardRider>();
            rider.game = game; rider.powerUps = power;
            rider.loose = Part("LooseBoard", go.transform, AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Art/Meshes/Sheru_Board.asset"), toon);
            rider.loose.gameObject.SetActive(false);
            var whole = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Art/Meshes/Sheru_Board.asset");
            rider.halves = new[] { Part("BoardNose", go.transform, EnvironmentBuilder.SaveMesh(Half(whole, 1f), "Fx_BoardNose"), toon), Part("BoardTail", go.transform, EnvironmentBuilder.SaveMesh(Half(whole, -1f), "Fx_BoardTail"), toon) };
            foreach (var h in rider.halves) h.gameObject.SetActive(false);

            var am = game.audioManager;
            am.powerUps = power; am.gun = weapon;
            AudioBuilder.BuildPowerUps(am);
            EditorUtility.SetDirty(am);
            ui.powerUps = power;
            EditorUtility.SetDirty(ui);

            // Few drifting specks; none in the airport.
            foreach (var env in Object.FindObjectsByType<StageEnvironment>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!env.ambientParticles) continue;
                var emission = env.ambientParticles.emission;
                emission.rateOverTime = env.id == StageId.FernValley ? 0f : 4f;
                EditorUtility.SetDirty(env.ambientParticles);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
