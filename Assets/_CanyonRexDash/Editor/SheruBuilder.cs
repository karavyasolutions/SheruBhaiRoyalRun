using System;
using System.Collections.Generic;
using CanyonRexDash.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CanyonRexDash.EditorTools
{
    /// <summary>
    /// Builds "Sheru Bhai": a realistic white lion in a tailored ivory three-piece suit. The sculpted,
    /// weighted meshes come from Art/Characters/*.bytes (a detailed one for the menu, a lighter one
    /// for the run); this class turns them into skinned meshes on the rig HumanRunAnimator drives.
    /// The character faces +X; its left side is -Z.
    ///
    /// Menu: Tools ▸ Sheru Bhai Royal Run ▸ Character ▸ Use Sheru Bhai / Use Rex
    /// </summary>
    public static class SheruBuilder
    {
        const string Root = "Assets/_CanyonRexDash";
        public const string PrefabPath = Root + "/Prefabs/Sheru_Bhai.prefab";
        const string MatDir = Root + "/Art/Materials";
        const string SourceDir = Root + "/Art/Characters";
        static readonly string[] BoneNames = { "Torso", "Neck", "Arm_L", "Forearm_L", "Arm_R", "Forearm_R", "Leg_L", "Knee_L", "Leg_R", "Knee_R", "Ankle_L", "Ankle_R", "Chest" };

        // ------------------------------------------------------------------ menu

        [MenuItem("Tools/Sheru Bhai Royal Run/Character/Use Sheru Bhai")]
        public static void UseSheru() => SwapInScene(BuildPrefab());

        [MenuItem("Tools/Sheru Bhai Royal Run/Character/Use Rex")]
        public static void UseRex() => SwapInScene(AssetDatabase.LoadAssetAtPath<GameObject>(ContentBuilder.RexPrefabPath));

        /// <summary>
        /// Replaces the character in the Game scene. Every reference to the old one (game loop,
        /// camera, spawner, audio…) is kept. Also re-renders the logo emblem and app icon.
        /// </summary>
        static void SwapInScene(GameObject prefab)
        {
            if (Application.isPlaying) { Debug.LogError("[CanyonRexDash] Stop Play mode first."); return; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != ContentBuilder.ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(ContentBuilder.ScenePath);
            }

            var current = Object.FindAnyObjectByType<RexController>().gameObject;
            PrefabUtility.ReplacePrefabAssetOfPrefabInstance(current, prefab, new PrefabReplacingSettings
            {
                objectMatchMode = ObjectMatchMode.ByHierarchy,
                prefabOverridesOptions = PrefabOverridesOptions.ClearAllNonDefaultOverrides,
            }, InteractionMode.AutomatedAction);
            current.name = prefab.name;

            var game = Object.FindAnyObjectByType<GameManager>();
            if (!game.rex || !game.cameraRig.target || !game.spawner.rex)
                throw new Exception("Character swap lost scene references; scene not saved.");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            var emblem = UiBuilder.RenderRexEmblem(current);
            var skin = AssetDatabase.LoadAssetAtPath<UiSkin>(UiBuilder.SkinPath);
            skin.rexEmblem = emblem;
            skin.boss = UiBuilder.RenderBoss(current);
            EditorUtility.SetDirty(skin);
            UiBuilder.BuildAppIcon(emblem);
            RenderThumbnails(game);
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(ContentBuilder.ScenePath);
            Debug.Log("[CanyonRexDash] Character is now " + prefab.name);
        }

        /// <summary>The stage cards show the character too. Previews only touch the open copy of the scene.</summary>
        static void RenderThumbnails(GameManager game)
        {
            var envs = Object.FindObjectsByType<StageEnvironment>(FindObjectsInactive.Include);
            foreach (var stage in game.stages)
            {
                var env = Array.Find(envs, e => e.name == stage.environmentRoot);
                if (!env) continue;
                stage.thumbnail = UiBuilder.RenderThumbnail(stage.id, game.director, env, stage.palettes, Camera.main);
                EditorUtility.SetDirty(stage);
            }
        }

        // ------------------------------------------------------------------ prefab

        public static GameObject BuildPrefab()
        {
            var root = new GameObject("Sheru_Bhai");
            var visual = ContentBuilder.Pivot("Visual", root.transform, Vector3.zero);
            var body = ContentBuilder.Pivot("Body", visual, new Vector3(0f, 0.68f, 0f));
            Transform At(string name, Transform parent, float x, float y, float z)
            {
                var t = ContentBuilder.Pivot(name, parent, Vector3.zero);
                t.position = new Vector3(x, y, z);
                return t;
            }
            var torso = At("Torso", body, 0f, 0.68f, 0f);
            var chest = At("Chest", body, 0f, 0.8f, 0f);
            var neck = At("Neck", chest, -0.008f, 1.264f, 0f);
            var bones = new Transform[13];
            bones[0] = torso; bones[1] = neck; bones[12] = chest;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f; string side = i == 0 ? "_L" : "_R";
                var arm = At("Arm" + side, chest, -0.004f, 1.19f, s * 0.212f);
                var fore = At("Forearm" + side, arm, 0f, 0.94f, s * 0.302f);
                var leg = At("Leg" + side, body, 0f, 0.664f, s * 0.1f);
                var knee = At("Knee" + side, leg, 0.005f, 0.376f, s * 0.136f);
                bones[10 + i] = At("Ankle" + side, knee, 0f, 0.12f, s * 0.152f);
                bones[2 + i * 2] = arm; bones[3 + i * 2] = fore; bones[6 + i * 2] = leg; bones[7 + i * 2] = knee;
            }
            var skinGo = new GameObject("Skin"); skinGo.transform.SetParent(visual, false);
            var bind = Array.ConvertAll(bones, b => b.worldToLocalMatrix * skinGo.transform.localToWorldMatrix);
            var skin = skinGo.AddComponent<SkinnedMeshRenderer>();
            LoadMesh("sheru_hi", "Sheru_Hi", bind);
            skin.sharedMesh = LoadMesh("sheru_lo", "Sheru_Lo", bind);
            skin.bones = bones;
            skin.rootBone = visual;
            skin.quality = SkinQuality.Bone4;
            skin.localBounds = new Bounds(new Vector3(0f, 0.9f, 0f), new Vector3(2.4f, 2.6f, 2.2f));
            skin.sharedMaterials = new[] { RealMaterial(), EnvironmentBuilder.ToonMat("Sheru_Gold", Shader.Find("CanyonRexDash/ToonLit"), Color.white, null, true, 0.6f, 1f) };

            var trailAnchor = ContentBuilder.Pivot("TrailAnchor", body, new Vector3(-0.14f, 0.1f, 0f));
            var blob = BuildShadow(root.transform);

            var palette = AssetDatabase.LoadAssetAtPath<Palette>(ContentBuilder.PalettePath);
            var fxRoot = ContentBuilder.Pivot("Fx", root.transform, Vector3.zero);
            var fx = root.AddComponent<RexDustFx>();
            fx.dust = ContentBuilder.MakeEmitter("Dust", fxRoot, LoadMat("Fx_Dust"), 96, 0.35f, true);
            fx.trail = ContentBuilder.MakeEmitter("AirTrail", fxRoot, LoadMat("Fx_Trail"), 64, 0f, false);
            fx.trailRate = 0f; fx.rainbowTrail = false; // no sparkle around him
            fx.trailAnchor = trailAnchor;
            var dustColor = palette.dust * 0.8f; dustColor.a = 0.3f; // a faint puff, never a glow
            fx.dustColor = dustColor;

            var squash = visual.gameObject.AddComponent<RexSquash>();
            squash.amount = 0.06f; // a grown man in a suit barely squashes
            var flash = visual.gameObject.AddComponent<RexFlash>();
            flash.renderers = new Renderer[] { skin };
            flash.flashColor = new Color(3f, 3f, 3f);

            var anim = root.AddComponent<HumanRunAnimator>();
            anim.visualRoot = visual; anim.body = body; anim.chest = chest; anim.neck = neck;
            anim.armL = bones[2]; anim.elbowL = bones[3]; anim.armR = bones[4]; anim.elbowR = bones[5];
            anim.legL = bones[6]; anim.kneeL = bones[7]; anim.legR = bones[8]; anim.kneeR = bones[9];
            anim.ankleL = bones[10]; anim.ankleR = bones[11];

            // Stars round his head after a fall; switched off until then.
            var stars = root.AddComponent<DizzyStars>(); stars.human = anim; stars.head = neck;
            stars.ring = ContentBuilder.Pivot("DizzyStars", root.transform, Vector3.zero); stars.stars = new Transform[6];
            var starKit = new MeshKit(); SheruJewels.Star(starKit, 0.085f); var starMesh = EnvironmentBuilder.SaveMesh(starKit.Build("Fx_Star3D"), "Fx_Star3D");
            for (int i = 0; i < stars.stars.Length; i++)
            {
                var s = ContentBuilder.Pivot("Star" + i, stars.ring, Vector3.zero); stars.stars[i] = s;
                s.gameObject.AddComponent<MeshFilter>().sharedMesh = starMesh;
                var sr = s.gameObject.AddComponent<MeshRenderer>(); sr.sharedMaterial = skin.sharedMaterials[1]; sr.shadowCastingMode = ShadowCastingMode.Off;
            }
            stars.ring.gameObject.SetActive(false);

            var so = new SerializedObject(root.AddComponent<RexController>());
            so.FindProperty("animatorBehaviour").objectReferenceValue = anim;
            so.FindProperty("squash").objectReferenceValue = squash;
            so.FindProperty("flash").objectReferenceValue = flash;
            so.FindProperty("blobShadow").objectReferenceValue = blob;
            so.FindProperty("dustFx").objectReferenceValue = fx;
            so.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            SheruRig.UpgradeAssets(); // spine, collar bones, wrists and toes
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }

        public static Mesh Detailed => AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Art/Meshes/Sheru_Hi.asset");
        public static Mesh Guard() => LoadMesh("guard", "Sheru_Guard", null);

        /// <summary>Reads an exported sculpt: positions, normals, sRGB colours (alpha = photo weight), UVs, 4 weights per vertex, then optionally how furry each vertex is.</summary>
        static Mesh LoadMesh(string file, string name, Matrix4x4[] bind)
        {
            using var r = new System.IO.BinaryReader(System.IO.File.OpenRead($"{SourceDir}/{file}.bytes"));
            int n = r.ReadInt32(), ni = r.ReadInt32();
            Vector3 V3() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var v = new Vector3[n]; var nn = new Vector3[n]; var c = new Color[n]; var uv = new Vector2[n]; var w = new BoneWeight[n]; var tri = new int[ni];
            for (int i = 0; i < n; i++) v[i] = V3();
            for (int i = 0; i < n; i++) { nn[i] = V3(); nn[i] = nn[i].sqrMagnitude > 0.01f ? nn[i].normalized : Vector3.down; } // the flattened soles come without a normal; zero would render as NaN
            for (int i = 0; i < n; i++) { var k = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()).linear; k.a = r.ReadSingle(); c[i] = k; }
            for (int i = 0; i < n; i++) uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
            for (int i = 0; i < n; i++) { w[i].boneIndex0 = r.ReadInt32(); w[i].boneIndex1 = r.ReadInt32(); w[i].boneIndex2 = r.ReadInt32(); w[i].boneIndex3 = r.ReadInt32(); }
            for (int i = 0; i < n; i++) { w[i].weight0 = r.ReadSingle(); w[i].weight1 = r.ReadSingle(); w[i].weight2 = r.ReadSingle(); w[i].weight3 = r.ReadSingle(); }
            for (int i = 0; i < ni; i++) tri[i] = r.ReadInt32();
            var fur = new Vector2[n]; // UV2.x
            if (r.BaseStream.Length - r.BaseStream.Position >= n * 4L) for (int i = 0; i < n; i++) fur[i].x = r.ReadSingle();
            int[] gold = null; // jewellery, as a second submesh on the same bones
            if (bind != null)
            {
                var lv = new List<Vector3>(v); var ln = new List<Vector3>(nn); var lc = new List<Color>(c); var lu = new List<Vector2>(uv); var lf = new List<Vector2>(fur); var lw = new List<BoneWeight>(w);
                gold = SheruJewels.Append(lv, ln, lc, lu, lf, lw, file == "sheru_hi");
                v = lv.ToArray(); nn = ln.ToArray(); c = lc.ToArray(); uv = lu.ToArray(); fur = lf.ToArray(); w = lw.ToArray(); n = v.Length;
            }
            if (bind != null) for (int i = 0; i < n; i++) w[i] = AddWaistAndAnkles(w[i], v[i].y);
            string path = $"{Root}/Art/Meshes/{name}.asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool fresh = !m;
            if (fresh) m = new Mesh { name = name }; else m.Clear();
            m.indexFormat = n > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.vertices = v; m.normals = nn; m.colors = c; m.uv = uv; m.uv2 = fur; m.triangles = tri;
            if (gold != null) { m.subMeshCount = 2; m.SetTriangles(gold, 1); }
            if (bind != null) { m.boneWeights = w; m.bindposes = bind; }
            m.RecalculateBounds(); m.UploadMeshData(false);
            if (fresh) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The sculpt is weighted to a solid torso and stiff feet; share those out over the waist and ankles.</summary>
        static BoneWeight AddWaistAndAnkles(BoneWeight b, float y)
        {
            var w = new float[13];
            w[b.boneIndex0] += b.weight0; w[b.boneIndex1] += b.weight1; w[b.boneIndex2] += b.weight2; w[b.boneIndex3] += b.weight3;
            float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 0.98f, y)), foot = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.19f, 0.09f, y));
            w[12] = w[0] * up; w[0] -= w[12];
            w[10] = w[7] * foot; w[7] -= w[10];
            w[11] = w[9] * foot; w[9] -= w[11];
            var o = new int[13]; for (int i = 0; i < 13; i++) o[i] = i;
            Array.Sort(o, (p, q) => w[q].CompareTo(w[p]));
            float sum = w[o[0]] + w[o[1]] + w[o[2]] + w[o[3]];
            return new BoneWeight
            {
                boneIndex0 = o[0], boneIndex1 = o[1], boneIndex2 = o[2], boneIndex3 = o[3],
                weight0 = w[o[0]] / sum, weight1 = w[o[1]] / sum, weight2 = w[o[2]] / sum, weight3 = w[o[3]] / sum,
            };
        }

        /// <param name="guard">The bodyguards keep the natural fur tones; Sheru is bright white.</param>
        public static Material RealMaterial(bool guard = false)
        {
            string path = MatDir + (guard ? "/Guard_Real.mat" : "/Sheru_Real.mat");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("CanyonRexDash/SheruReal")) { name = guard ? "Guard_Real" : "Sheru_Real" }; AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", guard ? new Color(0.84f, 0.84f, 0.85f) : Color.white);
            m.SetFloat("_Whiten", guard ? 0f : 1f); m.SetFloat("_MaxOut", guard ? 1f : 1.5f); // bright white on screen after tone mapping, still too low for a real glow
            string photo = SourceDir + (guard ? "/Sheru_Reference.png" : "/Sheru_Young.png");
            if (AssetImporter.GetAtPath(photo) is TextureImporter imp && imp.maxTextureSize != 4096) { imp.maxTextureSize = 4096; imp.SaveAndReimport(); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(photo));
            m.SetFloat("_UseVertexColor", 1f); m.SetFloat("_RimStrength", 0.35f); m.SetFloat("_Gloss", 0.07f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static BlobShadow BuildShadow(Transform root)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "BlobShadow";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(1.15f, 1f, 1f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = LoadMat("BlobShadow");
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var blob = go.AddComponent<BlobShadow>();
            blob.shadowRenderer = r;
            return blob;
        }

        static Material LoadMat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat");
    }
}
