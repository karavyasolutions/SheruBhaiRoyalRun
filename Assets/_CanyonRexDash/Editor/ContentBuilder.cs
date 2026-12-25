using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CanyonRexDash.EditorTools
{
    /// <summary>
    /// Generates all game content: palettes, toon materials, soft-dot texture, the placeholder
    /// rex prefab (primitives, clearly a stand-in for the real model), the environment
    /// (EnvironmentBuilder) and the Game scene. Safe to re-run; it overwrites only the files it
    /// generated (palette assets are created once and then left alone so tweaks survive).
    ///
    /// Menu: Tools ▸ Sheru Bhai Royal Run ▸ Rebuild All Content
    /// Batch: unity run &lt;project&gt; -- -executeMethod CanyonRexDash.EditorTools.ContentBuilder.BuildAll
    /// </summary>
    public static class ContentBuilder
    {
        const string Root = "Assets/_CanyonRexDash";
        const string MatDir = Root + "/Art/Materials";
        const string TexDir = Root + "/Art/Textures";
        const string PrefabDir = Root + "/Prefabs";
        const string SceneDir = Root + "/Scenes";
        const string SettingsDir = Root + "/Settings";

        public const string PalettePath = SettingsDir + "/Palette_Morning.asset";
        public const string SoftDotPath = TexDir + "/SoftDot.png";
        public const string RexPrefabPath = PrefabDir + "/Rex_Placeholder.prefab";
        public const string ScenePath = SceneDir + "/Game.unity";

        [MenuItem("Tools/Sheru Bhai Royal Run/Rebuild All Content")]
        public static void BuildAll()
        {
            EnsureFolders();
            var palette = EnsurePalette();
            var softDot = EnsureSoftDot();
            var mats = new Mats(palette, softDot);
            BuildRexPrefab(palette, mats); // kept so the rex can be switched back in
            var rexPrefab = SheruBuilder.BuildPrefab();
            ConfigurePlayer();
            var skin = UiBuilder.BuildSkin();
            BuildScene(palette, mats, rexPrefab, softDot, skin);
            AssetDatabase.SaveAssets();
            Debug.Log("[CanyonRexDash] Content built: " + RexPrefabPath + ", " + ScenePath);
        }

        /// <summary>Display name and splash only: the application ID is never touched.</summary>
        static void ConfigurePlayer()
        {
            const string title = "Sheru Bhai Royal Run";
            if (PlayerSettings.productName != title)
            {
                // Editor scores are stored under the product name: carry them over to the new one.
                string key = $"HKCU\\Software\\Unity\\UnityEditor\\{PlayerSettings.companyName}\\";
                PlayerPrefs.Save();
                var copy = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("reg", $"copy \"{key}{PlayerSettings.productName}\" \"{key}{title}\" /s /f") { UseShellExecute = false, CreateNoWindow = true });
                copy.WaitForExit(5000);
                PlayerSettings.productName = title;
            }
            PlayerSettings.SplashScreen.show = false;       // the game shows its own splash
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.17f, 0.09f, 0.25f);
            AndroidBuilder.ConfigureOrientation(); // landscape phone game
        }

        // ------------------------------------------------------------------ assets

        static void EnsureFolders()
        {
            foreach (var dir in new[] { MatDir, TexDir, PrefabDir, SceneDir, SettingsDir })
            {
                var parts = dir.Split('/');
                var path = parts[0];
                for (int i = 1; i < parts.Length; i++)
                {
                    var next = path + "/" + parts[i];
                    if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(path, parts[i]);
                    path = next;
                }
            }
        }

        static Palette EnsurePalette()
        {
            var p = AssetDatabase.LoadAssetAtPath<Palette>(PalettePath);
            if (p) return p;
            p = ScriptableObject.CreateInstance<Palette>();
            AssetDatabase.CreateAsset(p, PalettePath);
            return p;
        }

        static Texture2D EnsureSoftDot()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                float a = 1f - Mathf.SmoothStep(0f, 1f, d);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
            tex.SetPixels32(px);
            File.WriteAllBytes(SoftDotPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(SoftDotPath, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(SoftDotPath);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(SoftDotPath);
        }

        sealed class Mats
        {
            public readonly Material primary, belly, dark, scarf, eyeWhite, pupil, blush, shadow, dust, trail;

            public Mats(Palette p, Texture2D softDot)
            {
                primary = Lit("Rex_Primary", p.rexPrimary, 0.3f);
                belly = Lit("Rex_Belly", p.rexBelly, 0.2f);
                dark = Lit("Rex_Dark", p.rexDark, 0.25f);
                scarf = Lit("Rex_Scarf", p.scarf, 0.15f);
                eyeWhite = Lit("Rex_EyeWhite", p.eyeWhite, 0.6f);
                pupil = Lit("Rex_Pupil", p.eyePupil, 0.8f);
                blush = Lit("Rex_Blush", p.cactusFlower, 0.2f);
                var shadowColor = p.shadowTint; shadowColor.a = 0.55f;
                // Follows the curved-world bend (URP Unlit would not).
                shadow = LoadOrCreate("BlobShadow", "CanyonRexDash/ShadowBlob");
                shadow.shaderKeywords = System.Array.Empty<string>();
                shadow.SetColor("_BaseColor", shadowColor);
                shadow.SetTexture("_BaseMap", softDot);
                shadow.renderQueue = (int)RenderQueue.Transparent;
                EditorUtility.SetDirty(shadow);
                dust = Transparent("Fx_Dust", "Universal Render Pipeline/Particles/Unlit", Color.white, softDot);
                trail = Transparent("Fx_Trail", "Universal Render Pipeline/Particles/Unlit", Color.white, softDot);
            }

            /// <summary>Character material on the shared toon shader (glossy when smoothness ≥ 0.6).</summary>
            static Material Lit(string name, Color c, float smoothness)
            {
                var m = LoadOrCreate(name, "CanyonRexDash/ToonLit");
                m.shaderKeywords = System.Array.Empty<string>();
                m.SetColor("_BaseColor", c);
                m.SetFloat("_UseVertexColor", 0f);
                m.SetFloat("_RimStrength", 0.45f);
                m.SetFloat("_BandSoftness", 0.08f);
                m.SetFloat("_Gloss", smoothness >= 0.6f ? 1f : 0f);
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                return m;
            }

            static Material Transparent(string name, string shader, Color c, Texture2D tex)
            {
                var m = LoadOrCreate(name, shader);
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
                m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", c);
                EditorUtility.SetDirty(m);
                return m;
            }

            static Material LoadOrCreate(string name, string shaderName)
            {
                string path = $"{MatDir}/{name}.mat";
                var shader = Shader.Find(shaderName);
                if (!shader) throw new System.Exception("Shader not found: " + shaderName);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m) { m.shader = shader; return m; }
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
                return m;
            }
        }

        // ------------------------------------------------------------------ rex

        static GameObject BuildRexPrefab(Palette palette, Mats m)
        {
            var root = new GameObject("Rex");
            var visual = Pivot("Visual", root.transform, Vector3.zero);
            var body = Pivot("Body", visual, new Vector3(0f, 0.52f, 0f));

            var torso = Part(PrimitiveType.Sphere, "Torso", body, new Vector3(0f, 0.12f, 0f), new Vector3(0.78f, 0.68f, 0.62f), m.primary);
            Part(PrimitiveType.Sphere, "Belly", body, new Vector3(0.17f, -0.02f, -0.03f), new Vector3(0.5f, 0.5f, 0.58f), m.belly);
            Part(PrimitiveType.Sphere, "Spot_A", body, new Vector3(-0.12f, 0.43f, -0.1f), new Vector3(0.16f, 0.07f, 0.14f), m.dark, -10f);
            Part(PrimitiveType.Sphere, "Spot_B", body, new Vector3(0.08f, 0.44f, -0.13f), new Vector3(0.12f, 0.06f, 0.1f), m.dark, 5f);
            Part(PrimitiveType.Sphere, "Spot_C", body, new Vector3(-0.3f, 0.3f, -0.2f), new Vector3(0.12f, 0.08f, 0.06f), m.dark, -35f);

            // Neck + head (head is ~40% of total height: chibi proportions).
            var neck = Pivot("Neck", body, new Vector3(0.28f, 0.36f, 0f));
            Part(PrimitiveType.Sphere, "Head", neck, new Vector3(0.18f, 0.22f, 0f), new Vector3(0.66f, 0.58f, 0.56f), m.primary);
            Part(PrimitiveType.Sphere, "Snout", neck, new Vector3(0.44f, 0.12f, 0f), new Vector3(0.42f, 0.3f, 0.42f), m.primary);
            Part(PrimitiveType.Sphere, "Nostril", neck, new Vector3(0.63f, 0.2f, -0.1f), Vector3.one * 0.04f, m.dark);
            Part(PrimitiveType.Sphere, "Smile", neck, new Vector3(0.5f, 0.02f, -0.15f), new Vector3(0.16f, 0.025f, 0.04f), m.dark, -12f);
            Part(PrimitiveType.Sphere, "Blush_L", neck, new Vector3(0.36f, 0.08f, -0.22f), new Vector3(0.11f, 0.06f, 0.04f), m.blush);
            Part(PrimitiveType.Sphere, "Blush_R", neck, new Vector3(0.36f, 0.08f, 0.22f), new Vector3(0.11f, 0.06f, 0.04f), m.blush);
            Part(PrimitiveType.Sphere, "Crest_A", neck, new Vector3(0.08f, 0.52f, 0f), new Vector3(0.24f, 0.12f, 0.07f), m.dark, 28f);
            Part(PrimitiveType.Sphere, "Crest_B", neck, new Vector3(-0.08f, 0.46f, 0f), new Vector3(0.2f, 0.1f, 0.07f), m.dark, 50f);

            var eyeL = Pivot("Eye_L", neck, new Vector3(0.3f, 0.3f, -0.22f));
            Part(PrimitiveType.Sphere, "White", eyeL, Vector3.zero, new Vector3(0.2f, 0.23f, 0.1f), m.eyeWhite);
            var pupilL = Part(PrimitiveType.Sphere, "Pupil", eyeL, new Vector3(0.035f, 0f, -0.035f), new Vector3(0.11f, 0.14f, 0.06f), m.pupil);
            Part(PrimitiveType.Sphere, "Glint", pupilL, new Vector3(0.25f, 0.3f, -0.4f), Vector3.one * 0.35f, m.eyeWhite);
            var eyeR = Pivot("Eye_R", neck, new Vector3(0.3f, 0.3f, 0.22f));
            Part(PrimitiveType.Sphere, "White", eyeR, Vector3.zero, new Vector3(0.2f, 0.23f, 0.1f), m.eyeWhite);
            var pupilR = Part(PrimitiveType.Sphere, "Pupil", eyeR, new Vector3(0.035f, 0f, 0.035f), new Vector3(0.11f, 0.14f, 0.06f), m.pupil);

            // Scarf: ring + two-tail spring chain.
            Part(PrimitiveType.Cylinder, "Scarf_Ring", neck, new Vector3(0f, 0.02f, 0f), new Vector3(0.48f, 0.07f, 0.48f), m.scarf, -18f);
            var scarf0 = Pivot("Scarf_0", neck, new Vector3(-0.2f, 0.08f, -0.17f), 5f);
            Part(PrimitiveType.Cube, "Cloth", scarf0, new Vector3(-0.12f, 0f, 0f), new Vector3(0.26f, 0.07f, 0.13f), m.scarf);
            var scarf1 = Pivot("Scarf_1", scarf0, new Vector3(-0.24f, 0f, 0f));
            Part(PrimitiveType.Cube, "Cloth", scarf1, new Vector3(-0.11f, 0f, 0f), new Vector3(0.24f, 0.06f, 0.12f), m.scarf);
            var scarf2 = Pivot("Scarf_2", scarf1, new Vector3(-0.22f, 0f, 0f));
            Part(PrimitiveType.Cube, "Cloth", scarf2, new Vector3(-0.1f, 0f, 0f), new Vector3(0.2f, 0.05f, 0.11f), m.scarf);

            // Tiny arms.
            var armL = Pivot("Arm_L", body, new Vector3(0.34f, 0f, -0.2f));
            Part(PrimitiveType.Capsule, "Upper", armL, new Vector3(0f, -0.09f, 0f), new Vector3(0.09f, 0.1f, 0.09f), m.primary);
            Part(PrimitiveType.Sphere, "Hand", armL, new Vector3(0f, -0.19f, 0f), Vector3.one * 0.08f, m.dark);
            var armR = Pivot("Arm_R", body, new Vector3(0.34f, 0f, 0.2f));
            Part(PrimitiveType.Capsule, "Upper", armR, new Vector3(0f, -0.09f, 0f), new Vector3(0.09f, 0.1f, 0.09f), m.primary);
            Part(PrimitiveType.Sphere, "Hand", armR, new Vector3(0f, -0.19f, 0f), Vector3.one * 0.08f, m.dark);

            // Legs: hip at y 0.50, sole at ~0.0.
            var legL = Leg("Leg_L", body, -0.2f, m);
            var legR = Leg("Leg_R", body, 0.2f, m);

            // Tail: 3-bone spring chain, tapering.
            var tail0 = Pivot("Tail_0", body, new Vector3(-0.32f, 0.08f, 0f), -10f);
            Part(PrimitiveType.Sphere, "Seg", tail0, new Vector3(-0.18f, 0f, 0f), new Vector3(0.5f, 0.35f, 0.36f), m.primary);
            Part(PrimitiveType.Sphere, "Spot", tail0, new Vector3(-0.2f, 0.15f, -0.08f), new Vector3(0.12f, 0.06f, 0.12f), m.dark);
            var tail1 = Pivot("Tail_1", tail0, new Vector3(-0.33f, 0f, 0f));
            Part(PrimitiveType.Sphere, "Seg", tail1, new Vector3(-0.13f, 0f, 0f), new Vector3(0.46f, 0.26f, 0.27f), m.primary);
            var tail2 = Pivot("Tail_2", tail1, new Vector3(-0.27f, 0f, 0f));
            Part(PrimitiveType.Sphere, "Seg", tail2, new Vector3(-0.12f, 0f, 0f), new Vector3(0.38f, 0.18f, 0.19f), m.primary);
            var tailTip = Pivot("Tail_Tip", tail2, new Vector3(-0.26f, 0f, 0f));

            // Blob shadow (child of root, pinned to the ground by BlobShadow).
            var shadowGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadowGo.name = "BlobShadow";
            Object.DestroyImmediate(shadowGo.GetComponent<Collider>());
            shadowGo.transform.SetParent(root.transform, false);
            shadowGo.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            shadowGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadowGo.transform.localScale = new Vector3(1.5f, 0.8f, 1f);
            var shadowRenderer = shadowGo.GetComponent<MeshRenderer>();
            shadowRenderer.sharedMaterial = m.shadow;
            shadowRenderer.shadowCastingMode = ShadowCastingMode.Off;
            shadowRenderer.receiveShadows = false;
            var blob = shadowGo.AddComponent<BlobShadow>();
            blob.shadowRenderer = shadowRenderer;

            // FX
            var fxRoot = Pivot("Fx", root.transform, Vector3.zero);
            var dust = MakeEmitter("Dust", fxRoot, m.dust, 96, 0.35f, true);
            var trail = MakeEmitter("AirTrail", fxRoot, m.trail, 64, 0f, false);
            var fx = root.AddComponent<RexDustFx>();
            fx.dust = dust;
            fx.trail = trail;
            fx.trailAnchor = tailTip;
            var dustColor = Color.Lerp(palette.dust, Color.white, 0.55f); dustColor.a = 0.95f;
            fx.dustColor = dustColor;

            // Gameplay hitbox lives on RexController (RexHitbox): no physics colliders needed.

            // Presentation
            var squash = visual.gameObject.AddComponent<RexSquash>();
            var flash = visual.gameObject.AddComponent<RexFlash>();
            flash.renderers = visual.GetComponentsInChildren<Renderer>();

            var tailChain = tail0.gameObject.AddComponent<SpringChain>();
            tailChain.bones = new[] { tail0, tail1, tail2 };
            tailChain.stiffness = 16f;
            var scarfChain = scarf0.gameObject.AddComponent<SpringChain>();
            scarfChain.bones = new[] { scarf0, scarf1, scarf2 };
            scarfChain.stiffness = 11f;
            scarfChain.tipLooseness = 2.8f;
            scarfChain.bendWeight = AnimationCurve.Linear(0f, 1f, 1f, 0.35f);

            var anim = root.AddComponent<ProceduralRexAnimator>();
            anim.visualRoot = visual;
            anim.body = body;
            anim.torso = torso;
            anim.neck = neck;
            anim.legL = legL; anim.legR = legR;
            anim.armL = armL; anim.armR = armR;
            anim.eyeL = eyeL; anim.eyeR = eyeR;
            anim.pupilL = pupilL; anim.pupilR = pupilR;
            anim.tailChain = tailChain;
            anim.scarfChain = scarfChain;
            anim.legLength = 0.48f;

            var controller = root.AddComponent<RexController>();
            var so = new SerializedObject(controller);
            so.FindProperty("animatorBehaviour").objectReferenceValue = anim;
            so.FindProperty("squash").objectReferenceValue = squash;
            so.FindProperty("flash").objectReferenceValue = flash;
            so.FindProperty("blobShadow").objectReferenceValue = blob;
            so.FindProperty("dustFx").objectReferenceValue = fx;
            so.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, RexPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static Transform Leg(string name, Transform body, float z, Mats m)
        {
            var hip = Pivot(name, body, new Vector3(-0.02f, -0.02f, z));
            Part(PrimitiveType.Sphere, "Thigh", hip, new Vector3(0f, -0.12f, 0f), new Vector3(0.3f, 0.38f, 0.26f), m.primary);
            Part(PrimitiveType.Capsule, "Shin", hip, new Vector3(0f, -0.3f, 0f), new Vector3(0.15f, 0.12f, 0.15f), m.primary);
            Part(PrimitiveType.Sphere, "Foot", hip, new Vector3(0.08f, -0.42f, 0f), new Vector3(0.28f, 0.12f, 0.2f), m.dark);
            return hip;
        }

        internal static Transform Pivot(string name, Transform parent, Vector3 pos, float rotZ = 0f)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            return t;
        }

        static Transform Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale,
            Material mat, float rotZ = 0f)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            t.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off; // the blob shadow grounds the rex
            return t;
        }

        internal static ParticleSystem MakeEmitter(string name, Transform parent, Material mat, int max, float gravity, bool grow)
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

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = grow
                ? new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.3f, 1f), new Keyframe(1f, 1.25f)))
                : new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.drag = 2.5f;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        // ------------------------------------------------------------------ scene

        static void BuildScene(Palette p, Mats m, GameObject rexPrefab, Texture2D softDot, CanyonRexDash.UI.UiSkin skin)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            p = AssetDatabase.LoadAssetAtPath<Palette>(PalettePath); // earlier imports can invalidate the handle

            // Camera: chase view behind the rex, looking down the road (+X). CameraRig animates it.
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 320f;
            camGo.transform.SetPositionAndRotation(EnvironmentBuilder.CameraPos,
                Quaternion.LookRotation(new Vector3(10f, 0.3f, 0f) - EnvironmentBuilder.CameraPos));
            camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            camGo.AddComponent<AudioListener>();

            // Sun: low, warm, from behind camera-left.
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = p.sunLight;
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.6f;
            sunGo.transform.rotation = Quaternion.Euler(42f, 125f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = p.skyTop;
            RenderSettings.ambientEquatorColor = p.skyHorizon;
            RenderSettings.ambientGroundColor = p.shadowTint;
            RenderSettings.sun = sun;

            var env = EnvironmentBuilder.Build(p, sun, cam, softDot, Shader.Find("CanyonRexDash/ToonLit"));

            var rex = (GameObject)PrefabUtility.InstantiatePrefab(rexPrefab);
            rex.transform.position = Vector3.zero;
            var rexController = rex.GetComponent<RexController>();

            // Phase 4: track content, game loop, camera rig.
            var track = TrackContentBuilder.Build(p, Shader.Find("CanyonRexDash/ToonLit"), softDot, m.shadow);

            var rig = camGo.AddComponent<CameraRig>();
            rig.target = rex.transform;
            rig.scroller = env.scroller;

            var curvedGo = new GameObject("CurvedWorld");
            var curved = curvedGo.AddComponent<CurvedWorld>();
            curved.scroller = env.scroller;
            curved.origin = rex.transform;

            rig.terrainSource = null; // set below once the spawner exists

            var show = ShowcaseBuilder.Build(rexPrefab, skin.font, skin.gradient.texture, skin.glow.texture);
            rig.showcase = show;

            var audio = AudioBuilder.Build();
            var stages = BuildStageAssets(env, track, audio);

            var gameGo = new GameObject("Game");
            var spawner = gameGo.AddComponent<TrackSpawner>();
            spawner.scroller = env.scroller;
            spawner.rex = rexController;
            spawner.prefabs = track.sets[(int)StageId.FernValley];
            rig.terrainSource = spawner;
            var follower = gameGo.AddComponent<TerrainFollower>();
            follower.rex = rexController;
            follower.spawner = spawner;
            follower.scroller = env.scroller;
            foreach (var se in env.stages)
            {
                if (!se.env || !se.env.ground) continue;
                se.env.ground.spawner = spawner;
                se.env.ground.scroller = env.scroller;
                se.env.ground.rex = rex.transform;
            }
            var fxGo = (GameObject)PrefabUtility.InstantiatePrefab(track.fxPrefab);
            fxGo.transform.SetParent(gameGo.transform, false);

            var audioGo = new GameObject("Audio");
            var am = audioGo.AddComponent<AudioManager>();
            am.jump = audio.jump; am.land = audio.land; am.coin = audio.coin; am.gem = audio.gem; am.hit = audio.hit;
            am.milestone = audio.milestone; am.record = audio.record; am.click = audio.click; am.whoosh = audio.whoosh;
            am.gameOver = audio.gameOver; am.homeMusic = audio.homeMusic; am.layers = audio.layers; am.voices = audio.voices;
            am.rex = rexController;

            var game = gameGo.AddComponent<GameManager>();
            game.rex = rexController;
            game.scroller = env.scroller;
            game.spawner = spawner;
            game.director = env.director;
            game.cameraRig = rig;
            game.fx = fxGo.GetComponent<GameFx>();
            game.audioManager = am;
            game.stages = stages;
            game.difficulty = JsonUtility.FromJson<DifficultySettings>(JsonUtility.ToJson(stages[0].difficulty));
            am.game = game;

            var uiGo = new GameObject("UI");
            var ui = uiGo.AddComponent<CanyonRexDash.UI.UiController>();
            ui.game = game;
            ui.audioManager = am;
            ui.skin = skin;
            ui.showcase = show;

            // Sheru is drawn larger in a run than in the prefab (home screen, portraits). His hitbox stays the same.
            var runVisual = rex.transform.Find("Visual"); var runShadow = rex.transform.Find("BlobShadow");
            var shadowScale = runShadow ? runShadow.localScale : Vector3.one;
            if (runVisual) runVisual.localScale = Vector3.one * RunScale;
            if (runShadow) runShadow.localScale = shadowScale * RunScale;
            EditorSceneManager.SaveScene(scene, ScenePath);
            if (runVisual) runVisual.localScale = Vector3.one; // the portraits below use the normal size
            if (runShadow) runShadow.localScale = shadowScale;

            // Game scene first; keep the template scene listed but disabled.
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(ScenePath, true),
            };
            foreach (var s in EditorBuildSettings.scenes)
                if (s.path != ScenePath) scenes.Add(new EditorBuildSettingsScene(s.path, false));
            EditorBuildSettings.scenes = scenes.ToArray();

            // Renders (need a GPU): rex emblem, stage thumbnails, app icon. The scene is already
            // saved; the palette previews below only touch the open copy, which is reloaded after.
            // (Re-load by path: asset imports during the renders can invalidate earlier handles.)
            var emblem = UiBuilder.RenderRexEmblem(rex);
            skin = AssetDatabase.LoadAssetAtPath<CanyonRexDash.UI.UiSkin>(UiBuilder.SkinPath);
            skin.rexEmblem = emblem;
            skin.boss = UiBuilder.RenderBoss(rex);
            EditorUtility.SetDirty(skin);
            for (int i = 0; i < env.stages.Length; i++)
            {
                var thumb = UiBuilder.RenderThumbnail(env.stages[i].id, env.director, env.stages[i].env, env.stages[i].palettes, cam);
                var stage = AssetDatabase.LoadAssetAtPath<StageDefinition>($"{SettingsDir}/Stage_{env.stages[i].id}.asset");
                stage.thumbnail = thumb;
                EditorUtility.SetDirty(stage);
            }
            UiBuilder.BuildAppIcon(skin.rexEmblem);
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            PowerUpBuilder.Install();
        }

        /// <summary>Size of Sheru while running.</summary>
        const float RunScale = 1.7f;

        static readonly Color[] StageAccents = { new Color(1f, 0.6f, 0.2f), new Color(0.22f, 0.86f, 0.52f), new Color(1f, 0.44f, 0.24f) };

        static StageDefinition[] BuildStageAssets(EnvironmentBuilder.Result env, TrackContentBuilder.Result track, AudioBuilder.Result audio)
        {
            var list = new StageDefinition[env.stages.Length];
            for (int i = 0; i < env.stages.Length; i++)
            {
                var se = env.stages[i];
                int id = (int)se.id;
                string path = $"{SettingsDir}/Stage_{se.id}.asset";
                var st = AssetDatabase.LoadAssetAtPath<StageDefinition>(path);
                if (!st)
                {
                    st = ScriptableObject.CreateInstance<StageDefinition>();
                    AssetDatabase.CreateAsset(st, path);
                }
                st.id = se.id;
                st.displayName = StagePresets.Names[id];
                st.tagline = StagePresets.Taglines[id];
                st.unlockScore = StagePresets.UnlockScores[id];
                st.accent = StageAccents[id];
                st.environmentRoot = se.env ? se.env.name : "";
                st.palettes = se.palettes;
                st.trackPrefabs = track.sets[id];
                st.music = audio.music != null && id < audio.music.Length ? audio.music[id] : null;
                st.difficulty = StagePresets.Difficulty(se.id);
                EditorUtility.SetDirty(st);
                list[id] = st;
            }
            AssetDatabase.SaveAssets();
            return list;
        }
    }
}
