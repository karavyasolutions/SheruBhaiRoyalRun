using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CanyonRexDash.EditorTools
{
    /// <summary>
    /// Phase 3: generates the original desert-canyon environment (procedural meshes saved as
    /// assets), the parallax layers, sky, lighting, fog, atmosphere and post-processing.
    /// Called by ContentBuilder while it builds the Game scene.
    /// </summary>
    public static class EnvironmentBuilder
    {
        const string Root = "Assets/_CanyonRexDash";
        internal const string MeshDir = Root + "/Art/Meshes";
        const string MatDir = Root + "/Art/Materials";
        const string TexDir = Root + "/Art/Textures";
        const string SettingsDir = Root + "/Settings";
        const string ShaderDir = Root + "/Art/Shaders";

        public const string SunsetPath = SettingsDir + "/Palette_Sunset.asset";
        public const string NightPath = SettingsDir + "/Palette_Night.asset";
        const string GroundTexPath = TexDir + "/SandRipples.png";
        const string PostProfilePath = SettingsDir + "/PostFX_Profile.asset";

        // Chase camera reference (rex at x = 0): matches CameraRig.chaseOffset.
        public static readonly Vector3 CameraPos = new Vector3(-6.8f, 3.5f, 0f);

        public struct StageEnv
        {
            public StageId id;
            public StageEnvironment env;
            public Palette[] palettes;
        }

        public struct Result
        {
            public WorldScroller scroller;
            public EnvironmentDirector director;
            public StageEnv[] stages;
        }

        public enum Theme { Fern, Canyon, Ember }

        // ================================================================== entry

        public static Result Build(Palette morning, Light sun, Camera cam, Texture2D softDot, Shader toon)
        {
            Ensure(MeshDir);
            var sunset = EnsurePalette(SunsetPath, ConfigureSunset);
            var night = EnsurePalette(NightPath, ConfigureNight);
            ConfigureMorning(morning);
            EditorUtility.SetDirty(morning);
            var fernDay = EnsurePalette(SettingsDir + "/Palette_FernDay.asset", ConfigureFernDay);
            var fernGold = EnsurePalette(SettingsDir + "/Palette_FernGolden.asset", ConfigureFernGolden);
            var emberDusk = EnsurePalette(SettingsDir + "/Palette_EmberDusk.asset", ConfigureEmberDusk);
            var emberNight = EnsurePalette(SettingsDir + "/Palette_EmberNight.asset", ConfigureEmberNight);

            var skyMat = SkyMaterial(morning);

            var scrollerGo = new GameObject("WorldScroller");
            var scroller = scrollerGo.AddComponent<WorldScroller>();
            scroller.trackZ = 0f;

            var stages = new[]
            {
                new StageEnv { id = StageId.FernValley, palettes = new[] { fernDay, fernGold } },
                new StageEnv { id = StageId.RedCanyon, palettes = new[] { morning, sunset, night } },
                new StageEnv { id = StageId.EmberPeaks, palettes = new[] { emberDusk, emberNight } },
            };
            for (int i = 0; i < stages.Length; i++)
            {
                var theme = (Theme)i;
                stages[i].env = BuildStageEnvironment(theme, stages[i].id, stages[i].palettes[0], scroller, softDot, toon);
                stages[i].env.gameObject.SetActive(stages[i].id == StageId.RedCanyon);
            }

            // Lighting & atmosphere defaults (canyon morning); EnvironmentDirector takes over in Play mode.
            sun.color = morning.sunLight;
            sun.intensity = morning.sunIntensity;
            sun.transform.rotation = Quaternion.Euler(morning.sunAngles.x, morning.sunAngles.y + 90f, 0f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1f;
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.4f;
            RenderSettings.skybox = skyMat;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = morning.fogColor;
            RenderSettings.fogStartDistance = morning.fogRange.x;
            RenderSettings.fogEndDistance = morning.fogRange.y;
            cam.clearFlags = CameraClearFlags.Skybox;

            // Post-processing.
            var camData = cam.GetComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.None; // MSAA from the URP asset instead
            var volumeGo = new GameObject("Global Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = PostProfile();

            var directorGo = new GameObject("EnvironmentDirector");
            var director = directorGo.AddComponent<EnvironmentDirector>();
            director.scroller = scroller;
            director.sun = sun;
            director.skyMaterial = skyMat;
            director.sunYawOffset = 0f; // side view
            director.fogScale = 0.85f;
            director.SetStage(stages[1].env, stages[1].palettes);

            ConfigureUrpShadows();
            return new Result { scroller = scroller, director = director, stages = stages };
        }

        /// <summary>Bakes the scenery meshes of one stage again, in place: the scene, its objects and all prefabs stay untouched.</summary>
        internal static void RebakeScenery(Theme theme)
        {
            var look = theme == Theme.Fern ? EnsurePalette(SettingsDir + "/Palette_FernDay.asset", ConfigureFernDay)
                : theme == Theme.Ember ? EnsurePalette(SettingsDir + "/Palette_EmberDusk.asset", ConfigureEmberDusk) : EnsurePalette(ContentBuilder.PalettePath, ConfigureMorning);
            if (theme == Theme.Fern) EnsurePalette(SettingsDir + "/Palette_FernGolden.asset", ConfigureFernGolden);
            if (theme == Theme.Ember) EnsurePalette(SettingsDir + "/Palette_EmberNight.asset", ConfigureEmberNight);
            if (theme == Theme.Canyon)
            {
                EnsurePalette(SettingsDir + "/Palette_Sunset.asset", ConfigureSunset);
                EnsurePalette(SettingsDir + "/Palette_Night.asset", ConfigureNight);
            }
            foreach (var (name, width) in new[] { ("L2_Clouds", 60f), ("L3_Hills", 60f), ("L4_Trees", 30f), ("L5_Ground", 20f) })
                for (int v = 0; v < 3; v++) SaveMesh(BuildSegmentMesh(theme, name, v, width, look), $"{Prefix(theme)}{name}_{v}");
            SaveMesh(FloorRing(GroundColors(theme, look).side), Prefix(theme) + "DesertFloor");
            SaveMesh(BackdropMesh(theme, look), Prefix(theme) + "Backdrop");
        }

        static string Prefix(Theme t) => t == Theme.Canyon ? "" : t + "_";

        // ------------------------------------------------------------------ chase layout
        // The camera rides behind the rex looking down the road (+X). Every scrolling layer
        // runs at world speed (factor 1, clouds slower) and holds scenery on BOTH sides of
        // the road; segments recycle once they are well behind the camera. The curved-world
        // bend (CurvedWorld.cs) sweeps the road left/right and drops it over the horizon.

        public const float RoadHalf = 1.6f;       // painted road half-width
        public const float CurbZ = 1.9f;          // candy-striped curb stones
        public static readonly Vector2 DeformRoadZ = new Vector2(-2.3f, 2.3f);
        public static readonly Vector2 DeformFootZ = new Vector2(-8f, 8f);
        const float GroundHalfZ = 90f;
        /// <summary>World-x range where the static floor has a hole for the scrolling ground strip.</summary>
        public const float FloorHoleMin = -20f, FloorHoleMax = 150f;

        struct LayerSpec
        {
            public string name;
            public float speed, width, behind;
            public int count;
            public bool castShadows, receiveShadows, deform;
        }

        static StageEnvironment BuildStageEnvironment(Theme theme, StageId id, Palette look, WorldScroller scroller,
            Texture2D softDot, Shader toon)
        {
            Material envMat;
            switch (theme)
            {
                case Theme.Fern:
                    envMat = ToonMat("Env_Toon_Fern", toon, Color.white, BuildDetailTexture("GrassDetail", theme), true, 0.18f, 0f);
                    envMat.SetColor("_EmissionColor", Color.black);
                    break;
                case Theme.Ember:
                    envMat = ToonMat("Env_Toon_Ember", toon, Color.white, BuildDetailTexture("BasaltCracks", theme), true, 0.22f, 0f);
                    envMat.SetColor("_EmissionColor", new Color(2.2f, 0.9f, 0.35f, 1f));
                    break;
                default:
                    envMat = ToonMat("Env_Toon", toon, Color.white, BuildSandTexture(), true, 0.18f, 0f);
                    envMat.SetColor("_EmissionColor", Color.black);
                    break;
            }

            var envRoot = new GameObject("Env_" + id).transform;
            var stageEnv = envRoot.gameObject.AddComponent<StageEnvironment>();
            stageEnv.id = id;

            var specs = new[]
            {
                new LayerSpec { name = "L2_Clouds", speed = 0.25f, width = 60f, behind = 120f, count = 6 },
                new LayerSpec { name = "L3_Hills", speed = 1f, width = 60f, behind = 120f, count = 6 },
                new LayerSpec { name = "L4_Trees", speed = 1f, width = 30f, behind = 60f, count = 8, receiveShadows = true },
                new LayerSpec { name = "L5_Ground", speed = 1f, width = 20f, behind = 30f, count = 11, castShadows = true, receiveShadows = true, deform = true },
            };

            foreach (var spec in specs)
            {
                var layerGo = new GameObject(spec.name);
                layerGo.transform.SetParent(envRoot, false);
                var layer = layerGo.AddComponent<ParallaxLayer>();
                layer.scroller = scroller;
                layer.chase = true;
                layer.screenSpeed = spec.speed;
                layer.segmentWidth = spec.width;
                layer.recycleBehind = spec.behind;

                int variants = Mathf.Min(spec.count, 3);
                var meshes = new Mesh[variants];
                for (int v = 0; v < variants; v++)
                    meshes[v] = SaveMesh(BuildSegmentMesh(theme, spec.name, v, spec.width, look), $"{Prefix(theme)}{spec.name}_{v}");

                for (int i = 0; i < spec.count; i++)
                {
                    var seg = new GameObject($"Segment_{i}");
                    seg.transform.SetParent(layerGo.transform, false);
                    seg.transform.localPosition = new Vector3(CameraPos.x - spec.behind + i * spec.width, 0f, 0f);
                    seg.AddComponent<MeshFilter>().sharedMesh = meshes[i % variants];
                    var r = seg.AddComponent<MeshRenderer>();
                    r.sharedMaterial = envMat;
                    r.shadowCastingMode = spec.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    r.receiveShadows = spec.receiveShadows;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }

                if (spec.deform)
                {
                    var deformer = layerGo.AddComponent<GroundDeformer>();
                    deformer.scroller = scroller;
                    deformer.roadZ = DeformRoadZ;
                    deformer.footZ = DeformFootZ;
                    stageEnv.ground = deformer;
                }
            }

            var ground = GroundColors(theme, look);

            // Static floor around (never under) the scrolling ground strip, slightly lower.
            var floor = new GameObject("Floor");
            floor.transform.SetParent(envRoot, false);
            floor.AddComponent<MeshFilter>().sharedMesh = SaveMesh(FloorRing(ground.side), Prefix(theme) + "DesertFloor");
            var floorR = floor.AddComponent<MeshRenderer>();
            floorR.sharedMaterial = envMat;
            floorR.shadowCastingMode = ShadowCastingMode.Off;

            // Static mountain wall far behind the rex: what the home-screen camera (in front of
            // the rex, looking back) sees on the horizon. Faces +X.
            var back = new GameObject("Backdrop");
            back.transform.SetParent(envRoot, false);
            back.transform.SetPositionAndRotation(new Vector3(-175f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f));
            back.AddComponent<MeshFilter>().sharedMesh = SaveMesh(BackdropMesh(theme, look), Prefix(theme) + "Backdrop");
            var backR = back.AddComponent<MeshRenderer>();
            backR.sharedMaterial = envMat;
            backR.shadowCastingMode = ShadowCastingMode.Off;
            backR.receiveShadows = false;

            // The same wall behind the track: the horizon of the side-on running view.
            var side = Object.Instantiate(back, envRoot);
            side.name = "BackdropSide";
            side.transform.SetPositionAndRotation(new Vector3(0f, 0f, 175f), Quaternion.identity);

            stageEnv.lightShafts = new Renderer[0];
            stageEnv.ambientParticles = DustMotes(envRoot, softDot, theme);
            return stageEnv;
        }

        // ================================================================== segment content

        static Mesh BuildSegmentMesh(Theme theme, string layer, int variant, float width, Palette p)
        {
            var k = new MeshKit();
            int seed = StableHash(Prefix(theme) + layer) * 31 + variant * 977;
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float half = width * 0.5f;
            var ground = GroundColors(theme, p);

            switch (layer)
            {
                case "L2_Clouds":
                    for (int i = 0; i < 1; i++)
                    {
                        float s = i == 1 ? -1f : 1f;
                        Cloud(k, new Vector3(-half + (i + 0.5f) * width / 3f + R(-5f, 5f), R(15f, 26f), s * R(14f, 55f)), R(5f, 9f), rng,
                            theme == Theme.Ember ? H("#EBDCCB") : theme == Theme.Canyon ? H("#F1E9EE") : H("#E9F0F5"),
                            theme == Theme.Ember ? H("#E0CCBA") : theme == Theme.Canyon ? H("#DCD0DB") : H("#CCDAE6"));
                    }
                    break;

                case "L3_Hills":
                    CityBuilder.Mid(k, theme, variant, width, rng);
                    break;

                case "L4_Trees":
                    CityBuilder.Near(k, theme, variant, width, rng);
                    break;

                case "L5_Ground":
                    ChaseGround(k, width, rng, ground, theme);
                    CityBuilder.Street(k, theme, variant, width, rng);
                    break;
            }
            return k.Build(Prefix(theme) + layer + "_" + variant);
        }

        /// <summary>Ground strip, ±90 m across the road: bright road band, rolling meadows.
        /// Rows are dense near the road (the GroundDeformer raises it to the terrain height).</summary>
        static void ChaseGround(MeshKit k, float width, System.Random rng, GroundSet set, Theme theme)
        {
            float half = width * 0.5f;
            const int nx = 40;
            var rows = new List<float>();
            for (float z = 0f; z < 8.05f; z += 0.3f) rows.Add(z);
            for (float z = 9f; z <= 16f; z += 1f) rows.Add(z);
            for (float z = 19f; z <= 40f; z += 3f) rows.Add(z);
            for (float z = 50f; z <= GroundHalfZ; z += 10f) rows.Add(z);
            var zs = new List<float>();
            for (int i = rows.Count - 1; i > 0; i--) zs.Add(-rows[i]);
            zs.AddRange(rows);

            var shoulder = Color.Lerp(set.side, Color.white, 0.25f);
            var idx = new int[(nx + 1) * zs.Count];
            for (int iz = 0; iz < zs.Count; iz++)
            for (int ix = 0; ix <= nx; ix++)
            {
                float x = -half + width * ix / nx;
                float z = zs[iz];
                float a = Mathf.Abs(z);
                // Periodic in x over the tile width → seamless when segments abut.
                float u = x / width * Mathf.PI * 2f;

                Color c;
                if (a <= RoadHalf)
                {
                    c = Color.Lerp(set.track, Shade(set.track, 0.94f), 0.5f + 0.5f * Mathf.Sin(2f * u + z * 3f));
                    c.a = 0f;
                }
                else
                {
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CurbZ + 0.4f, 4f, a));
                    // Soft two-tone patches (meadow mowing / sand ripples), periodic in x.
                    float patch = Mathf.Sin(2f * u + z * 0.35f) * Mathf.Sin(u - z * 0.17f);
                    var side = Color.Lerp(set.side, set.sideAlt, 0.5f + 0.5f * patch);
                    // paving slabs / marble tiles
                    side = (ix / 4 + Mathf.FloorToInt((a - CurbZ) / 1.5f)) % 2 == 0 ? set.side : set.sideAlt;
                    c = Color.Lerp(shoulder, side, t);
                    c = Color.Lerp(c, Shade(c, 0.9f), Mathf.InverseLerp(45f, 90f, a));
                    c.a = 0f;
                }
                idx[iz * (nx + 1) + ix] = k.Add(new Vector3(x, 0f, z), c, new Vector2(x / 4f, z / 4f));
            }
            for (int iz = 0; iz < zs.Count - 1; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                int a = idx[iz * (nx + 1) + ix], b = idx[iz * (nx + 1) + ix + 1];
                int c = idx[(iz + 1) * (nx + 1) + ix + 1], d = idx[(iz + 1) * (nx + 1) + ix];
                k.Quad(a, b, c, d, Vector3.up);
            }

            // Candy-striped curb stones on both road edges (one per metre, alternating colours).
            int n = Mathf.RoundToInt(width);
            for (int sideI = 0; sideI < 2; sideI++)
            {
                float s = sideI == 0 ? -1f : 1f;
                for (int i = 0; i < n; i++)
                {
                    var col = NoTex(i % 2 == 0 ? set.curbA : set.curbB);
                    var top = Color.Lerp(col, NoTex(Color.white), 0.18f);
                    k.Blob(new Vector3(-half + 0.5f + i, 0.02f, s * CurbZ), new Vector3(0.47f, 0.13f, 0.2f), Quaternion.identity, 1, 0f, 1f,
                        i, (d, _) => Color.Lerp(col, top, d.y * 0.5f + 0.5f), -0.02f);
                }
            }
        }

        /// <summary>Small cheerful props on the verges (part of the ground mesh, so they ride up
        /// and down with the road embankment).</summary>
        static void RoadsideProps(MeshKit k, float width, System.Random rng, Theme theme, Palette p)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float half = width * 0.5f;
            for (int sideI = 0; sideI < 2; sideI++)
            {
                float s = sideI == 0 ? -1f : 1f;
                for (int i = 0; i < 4; i++)
                {
                    var pos = new Vector3(R(-half + 0.8f, half - 0.8f), 0f, s * R(2.8f, 7.5f));
                    int kind = rng.Next(4);
                    if (theme == Theme.Fern)
                    {
                        if (kind == 0) Mushroom(k, pos, R(0.35f, 0.6f), rng);
                        else if (kind == 1) Bush(k, pos, R(0.4f, 0.7f), rng);
                        else BigFlower(k, pos, R(0.45f, 0.75f), rng);
                    }
                    else if (theme == Theme.Ember)
                    {
                        if (kind == 0) Crystal(k, pos, R(0.4f, 0.8f), rng);
                        else if (kind == 1) Rock(k, pos, R(0.25f, 0.45f), rng, EmberRockColor, false);
                        else Mushroom(k, pos, R(0.35f, 0.55f), rng, true);
                    }
                    else
                    {
                        if (kind == 0) BarrelCactus(k, pos, R(0.3f, 0.45f), rng, p);
                        else if (kind == 1) Rock(k, pos, R(0.2f, 0.4f), rng, r => CanyonRock(p, r), false);
                        else BigFlower(k, pos, R(0.4f, 0.6f), rng);
                    }
                }
                for (int i = 0; i < 4; i++)
                    Tuft(k, new Vector3(R(-half + 0.8f, half - 0.8f), 0f, s * R(2.5f, 7.5f)), R(0.3f, 0.5f), rng, TuftTip(theme), TuftRoot(theme));
            }
        }

        // ------------------------------------------------------------------ cute props

        static void BigFlower(MeshKit k, Vector3 pos, float height, System.Random rng)
        {
            Color[] petals = { H("#FF6FA8"), H("#FFD93D"), H("#FFFFFF"), H("#A78BFA"), H("#FF8A4C"), H("#5EC8FF") };
            var stem = NoTex(H("#3FAE49"));
            var petal = NoTex(petals[rng.Next(petals.Length)]);
            var centre = NoTex(petal.r > 0.95f && petal.g > 0.8f ? H("#FF8A4C") : H("#FFD93D"));
            var head = pos + Vector3.up * height;
            k.Tube(new[] { pos, pos + new Vector3(0.03f, height * 0.5f, 0f), head }, new[] { 0.035f, 0.03f, 0.025f }, 5, _ => stem, false, false);
            k.Blob(pos + new Vector3(0.08f, height * 0.35f, 0f), new Vector3(0.12f, 0.03f, 0.06f), Quaternion.Euler(0f, 0f, 25f), 1, 0f, 1f, 1, (d, _) => stem);
            float r = height * 0.16f + 0.05f;
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                var off = new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)) * r;
                k.Blob(head + off + Vector3.left * 0.02f, new Vector3(0.03f, r * 0.62f, r * 0.62f), Quaternion.identity, 1, 0f, 1f, i, (d, _) => petal);
            }
            k.Blob(head + Vector3.left * 0.05f, new Vector3(0.05f, r * 0.55f, r * 0.55f), Quaternion.identity, 1, 0f, 1f, 7, (d, _) => centre);
        }

        static void Mushroom(MeshKit k, Vector3 pos, float height, System.Random rng, bool glow = false)
        {
            Color[] caps = glow ? new[] { H("#FF7AC8"), H("#7AE0FF"), H("#B48CFF") } : new[] { H("#FF4D4D"), H("#FF8A3D"), H("#C86BFF") };
            var cap = NoTex(caps[rng.Next(caps.Length)]);
            var stem = NoTex(H("#FFF3DC"));
            var dot = NoTex(Color.white);
            k.Lathe(pos, new[] { 0f, height * 0.55f, height * 0.62f }, new[] { height * 0.2f, height * 0.16f, height * 0.18f }, 8, 0.05f, rng.Next(), _ => stem, false);
            if (glow) k.emission = 0.6f;
            var capC = pos + Vector3.up * height * 0.62f;
            k.Blob(capC, new Vector3(height * 0.5f, height * 0.36f, height * 0.5f), Quaternion.identity, 2, 0.03f, 2f, rng.Next(),
                (d, _) => Color.Lerp(Shade(cap, 0.85f), cap, d.y * 0.5f + 0.5f), 0f);
            k.emission = 0f;
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.26f + 0.3f, e = 0.35f + 0.25f * (i % 2);
                var dir = new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(a) * Mathf.Cos(e));
                var at = capC + Vector3.Scale(dir, new Vector3(height * 0.5f, height * 0.36f, height * 0.5f));
                k.Blob(at, Vector3.one * height * 0.07f, Quaternion.identity, 0, 0f, 1f, i, (d, _) => dot);
            }
        }

        static void Crystal(MeshKit k, Vector3 pos, float height, System.Random rng)
        {
            Color[] cols = { H("#7AE0FF"), H("#FF7AC8"), H("#B48CFF"), H("#FFE36E") };
            var c = cols[rng.Next(cols.Length)];
            var dark = NoTex(Shade(c, 0.7f)); var light = NoTex(Color.Lerp(c, Color.white, 0.35f));
            k.emission = 0.35f;
            for (int i = 0; i < 3; i++)
            {
                float h = height * (i == 0 ? 1f : 0.6f);
                var b = pos + new Vector3((i - 1) * height * 0.22f, 0f, (float)rng.NextDouble() * 0.1f);
                k.Lathe(b, new[] { 0f, h * 0.75f, h }, new[] { height * 0.16f, height * 0.14f, 0.01f }, 6, 0f, rng.Next(),
                    y => Color.Lerp(dark, light, y / h), false);
            }
            k.emission = 0f;
        }

        static void Saguaro(MeshKit k, Vector3 basePos, float height, System.Random rng)
        {
            var dark = NoTex(H("#3E9B4A")); var light = NoTex(H("#6CCB5F")); var flower = NoTex(H("#FF6FA8"));
            System.Func<int, Color> rib = i => i % 2 == 0 ? light : dark;
            float r = height * 0.11f;
            k.Tube(new[] { basePos, basePos + Vector3.up * height * 0.5f, basePos + Vector3.up * height }, new[] { r, r, r * 0.92f }, 10, rib, true, true);
            for (int a = 0; a < 2; a++)
            {
                float s = a == 0 ? -1f : 1f;
                float y0 = height * (a == 0 ? 0.42f : 0.55f);
                var from = basePos + Vector3.up * y0;
                var elbow = from + new Vector3(0f, height * 0.04f, s * height * 0.24f);
                var top = elbow + Vector3.up * height * 0.3f;
                k.Tube(new[] { from, elbow, top }, new[] { r * 0.7f, r * 0.7f, r * 0.62f }, 8, rib, true, true);
                k.Blob(top + Vector3.up * r * 0.5f, Vector3.one * r * 0.45f, Quaternion.identity, 1, 0f, 1f, a, (d, _) => flower);
            }
            k.Blob(basePos + Vector3.up * (height + r * 0.6f), Vector3.one * r * 0.5f, Quaternion.identity, 1, 0f, 1f, 3, (d, _) => flower);
        }

        static Mesh BackdropMesh(Theme theme, Palette p)
        {
            var k = new MeshKit();
            var rng = new System.Random(StableHash(Prefix(theme) + "Backdrop"));
            const float width = 420f;
            CityBuilder.Skyline(k, theme, width, rng);
            return k.Build(Prefix(theme) + "Backdrop");
        }

        /// <summary>Flat floor everywhere the scrolling ground strip is not: both outer sides,
        /// plus behind / beyond its recycling range.</summary>
        static Mesh FloorRing(Color ground)
        {
            var k = new MeshKit();
            var c = NoTex(Shade(ground, 0.92f));
            // Below the meadow's lowest dips (bumps reach -0.7 m) so it never pokes through where
            // it overlaps the strip; the strip always covers x in [FloorHoleMin, FloorHoleMax].
            const float y = -0.8f, x0 = -500f, x1 = 700f, zIn = GroundHalfZ - 0.5f, zOut = 600f;
            const float behind = FloorHoleMin, ahead = FloorHoleMax;
            // Tessellated along x: the curved-world bend is applied per vertex (quadratic in x).
            void Rect(float ax, float bx, float az, float bz)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt((bx - ax) / 8f));
                int pa = -1, pd = -1;
                for (int i = 0; i <= n; i++)
                {
                    float x = Mathf.Lerp(ax, bx, i / (float)n);
                    int a = k.Add(new Vector3(x, y, az), c), d = k.Add(new Vector3(x, y, bz), c);
                    if (i > 0) k.Quad(pa, a, d, pd, Vector3.up);
                    pa = a; pd = d;
                }
            }
            Rect(x0, x1, zIn, zOut);
            Rect(x0, x1, -zOut, -zIn);
            Rect(x0, behind, -zIn, zIn);
            Rect(ahead, x1, -zIn, zIn);
            return k.Build("DesertFloor");
        }

        // ------------------------------------------------------------------ theme colours

        struct GroundSet { public Color side, sideAlt, track, stone, curbA, curbB; }

        static GroundSet GroundColors(Theme t, Palette p)
        {
            switch (t)
            {
                case Theme.Fern:
                    return new GroundSet { side = H("#647581"), sideAlt = H("#687985"), track = H("#7E2F3C"), stone = H("#AAB6BC"),
                        curbA = H("#8496A1"), curbB = H("#9FAEB6") };
                case Theme.Ember:
                    return new GroundSet { side = H("#7C7257"), sideAlt = H("#83795D"), track = H("#45474A"), stone = H("#8F8C82"),
                        curbA = H("#B3AC96"), curbB = H("#8D8874") };
                default:
                    return new GroundSet { side = H("#9A8E8B"), sideAlt = H("#9F938F"), track = H("#2A6B5B"), stone = H("#B8ACB2"),
                        curbA = H("#B9ADA7"), curbB = H("#CBC0B8") };
            }
        }

        static readonly Color CanyonBark = H("#8A5A3A");
        static readonly Color CanyonLeafDark = H("#6DB548");
        static readonly Color CanyonLeafLight = H("#B4E070");
        static readonly Color FernBark = H("#8A5A36");
        static readonly Color FernLeafDark = H("#3FB24A");
        static readonly Color FernLeafLight = H("#A6EB62");
        static readonly Color EmberBark = H("#6A3E8A");
        static readonly Color EmberLeafDark = H("#FF6FB8");
        static readonly Color EmberLeafLight = H("#FFC2E4");

        static Color CanyonRock(Palette p, System.Random rng)
        {
            float t = (float)rng.NextDouble();
            return rng.NextDouble() < 0.5
                ? Color.Lerp(p.sandstone, p.sandstoneShadow, 0.1f + 0.3f * t)
                : Color.Lerp(H("#F0B48A"), p.sandstone, 0.3f * t);
        }

        static Color FernRockColor(System.Random rng) => Color.Lerp(H("#B8B6B0"), H("#D6D0C2"), (float)rng.NextDouble());
        static Color EmberRockColor(System.Random rng) => Color.Lerp(H("#B06AC0"), H("#D890D8"), (float)rng.NextDouble());
        static Color TuftTip(Theme t) => t == Theme.Fern ? H("#C6F27A") : t == Theme.Ember ? H("#FFB0E0") : H("#E6E07A");
        static Color TuftRoot(Theme t) => t == Theme.Fern ? H("#4EAA3A") : t == Theme.Ember ? H("#8A5AB0") : H("#8AAA44");

        static int StableHash(string s)
        {
            unchecked { int h = 17; foreach (char ch in s) h = h * 31 + ch; return h; }
        }

        static Color Shade(Color c, float f) => new Color(c.r * f, c.g * f, c.b * f, c.a);
        static Color NoTex(Color c) { c.a = 0f; return c; }

        static void Mountains(MeshKit k, float width, System.Random rng, Palette p)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float half = width * 0.5f;
            const float endH = 3.5f;
            var profile = new List<Vector2> { new Vector2(-half, endH) };
            float x = -half + R(2f, 5f);
            while (x < half - 10f)
            {
                float rise = R(2.5f, 5f), top = R(6f, 16f), plateau = R(4f, 12f), fall = R(2.5f, 5f), gap = R(1f, 6f);
                float baseH = R(3f, 5f);
                profile.Add(new Vector2(x, baseH));
                profile.Add(new Vector2(x + rise * 0.7f, top * 0.85f));
                profile.Add(new Vector2(x + rise, top));
                profile.Add(new Vector2(Mathf.Min(x + rise + plateau, half - 4f), top + R(-0.4f, 0.4f)));
                x = Mathf.Min(x + rise + plateau + fall, half - 3f);
                profile.Add(new Vector2(x, R(3f, 5f)));
                x += gap;
            }
            profile.Add(new Vector2(half, endH));
            var baseCol = NoTex(p.farMountains);
            k.Ridge(new Vector3(0f, 0f, -4f), profile, 10f, (px, h) =>
            {
                int band = Mathf.FloorToInt(h / 2.2f);
                var c = band % 2 == 0 ? baseCol : Shade(baseCol, 0.93f);
                return Color.Lerp(Shade(c, 0.85f), c, Mathf.Clamp01(h / 8f));
            });
        }

        static void Cloud(MeshKit k, Vector3 c, float size, System.Random rng, Color topColor, Color bottomColor)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var top = NoTex(topColor);
            var bottom = NoTex(bottomColor);
            int puffs = 4 + rng.Next(3);
            for (int i = 0; i < puffs; i++)
            {
                float t = puffs == 1 ? 0f : i / (float)(puffs - 1) - 0.5f;
                float r = size * (0.45f + 0.25f * (1f - Mathf.Abs(t) * 2f)) * R(0.85f, 1.1f);
                var pos = c + new Vector3(t * size * 1.6f, r * 0.25f + R(-0.3f, 0.6f), R(-0.8f, 0.8f));
                k.Blob(pos, new Vector3(r, r * 0.7f, r * 0.8f), Quaternion.identity, 2, 0.08f, 1.3f, rng.Next(),
                    (d, _) => Color.Lerp(bottom, top, d.y * 0.5f + 0.5f), -r * 0.25f);
            }
        }

        static System.Func<float, Color> Strata(Palette p, float height, System.Random rng)
        {
            float phase = (float)rng.NextDouble();
            var a = NoTex(p.sandstone);
            var b = NoTex(Color.Lerp(p.sandstone, p.sandstoneShadow, 0.45f));
            var cap = NoTex(Shade(p.sandstoneShadow, 1.05f));
            return h =>
            {
                int band = Mathf.FloorToInt(h / 0.85f + phase);
                var c = band % 3 == 0 ? b : a;
                c = Color.Lerp(NoTex(p.sandstoneShadow), c, 0.55f + 0.45f * Mathf.Clamp01(h / (height * 0.5f)));
                return h > height * 0.93f ? cap : c;
            };
        }

        static void Hoodoo(MeshKit k, Vector3 basePos, float radius, float height, System.Random rng, Palette p)
        {
            var heights = new[] { 0f, height * 0.15f, height * 0.4f, height * 0.62f, height * 0.78f, height * 0.86f, height * 0.94f, height };
            var radii = new[] { radius * 1.35f, radius * 1.05f, radius * 0.8f, radius * 0.9f, radius * 0.7f, radius * 1.15f, radius * 1.2f, radius * 0.9f };
            k.Lathe(basePos, heights, radii, 12, 0.18f, rng.Next(), Strata(p, height, rng), true);
        }

        static void Butte(MeshKit k, Vector3 basePos, float radius, float height, System.Random rng, Palette p)
        {
            var heights = new[] { 0f, height * 0.3f, height * 0.7f, height * 0.92f, height };
            var radii = new[] { radius * 1.25f, radius * 1.05f, radius * 0.95f, radius * 0.92f, radius * 0.85f };
            k.Lathe(basePos, heights, radii, 18, 0.12f, rng.Next(), Strata(p, height, rng), true);
        }

        static void Arch(MeshKit k, Vector3 basePos, float span, System.Random rng, Palette p)
        {
            float h = span * 0.8f;
            var strata = Strata(p, h * 1.3f, rng);
            Hoodoo(k, basePos + new Vector3(-span * 0.5f, 0f, 0f), 1.2f, h, rng, p);
            Hoodoo(k, basePos + new Vector3(span * 0.5f, 0f, 0f), 1.3f, h * 0.95f, rng, p);
            var path = new List<Vector3>();
            var radii = new List<float>();
            for (int i = 0; i <= 12; i++)
            {
                float t = i / 12f;
                float a = Mathf.PI * t;
                path.Add(basePos + new Vector3(-Mathf.Cos(a) * span * 0.5f, h * 0.9f + Mathf.Sin(a) * span * 0.32f, 0f));
                radii.Add(Mathf.Lerp(1.2f, 0.75f, Mathf.Sin(a)));
            }
            k.Tube(path, radii, 10, i => strata(path[i].y - basePos.y), true, true);
        }

        static void Rock(MeshKit k, Vector3 pos, float size, System.Random rng, System.Func<System.Random, Color> colorFn, bool foreground)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var baseCol = colorFn(rng);
            if (foreground) baseCol = Shade(baseCol, 0.85f);
            var top = NoTex(Color.Lerp(baseCol, Color.white, 0.12f));
            var bot = NoTex(Shade(baseCol, 0.82f));
            var radii = new Vector3(size * R(0.9f, 1.4f), size * R(0.55f, 0.85f), size * R(0.8f, 1.1f));
            k.Blob(pos + Vector3.up * radii.y * 0.35f, radii, Quaternion.Euler(0f, R(0f, 360f), R(-8f, 8f)), 1, 0.22f, 1.6f,
                rng.Next(), (d, _) => Color.Lerp(bot, top, d.y * 0.5f + 0.5f), -radii.y * 0.4f);
        }

        static void Tree(MeshKit k, Vector3 basePos, float height, System.Random rng, Color barkColor, Color leafDarkColor, Color leafLightColor)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var bark = NoTex(barkColor);
            var leafDark = NoTex(leafDarkColor);
            var leafLight = NoTex(leafLightColor);
            float lean = R(-0.5f, 0.5f);
            var trunk = new List<Vector3>();
            var tr = new List<float>();
            for (int i = 0; i <= 5; i++)
            {
                float t = i / 5f;
                trunk.Add(basePos + new Vector3(lean * t * t * 1.5f + Mathf.Sin(t * 3f) * 0.15f, t * height * 0.72f, 0f));
                tr.Add(Mathf.Lerp(0.32f, 0.14f, t));
            }
            k.Tube(trunk, tr, 8, _ => bark, false, true);
            var fork = trunk[4];
            var tops = new List<Vector3> { trunk[5] + Vector3.up * 0.3f };
            for (int b = 0; b < 2; b++)
            {
                float side = b == 0 ? -1f : 1f;
                var end = fork + new Vector3(side * R(0.9f, 1.5f), R(0.6f, 1.1f), R(-0.4f, 0.4f));
                k.Tube(new[] { fork, Vector3.Lerp(fork, end, 0.5f) + Vector3.up * 0.15f, end },
                    new[] { 0.14f, 0.1f, 0.07f }, 6, _ => bark, false, true);
                tops.Add(end);
            }
            foreach (var t in tops)
            {
                float r = R(0.9f, 1.35f) * height / 4.2f;
                k.Blob(t + Vector3.up * r * 0.3f, new Vector3(r * 1.3f, r * 0.7f, r * 1.1f), Quaternion.Euler(0f, R(0f, 360f), 0f),
                    2, 0.18f, 1.8f, rng.Next(), (d, _) => Color.Lerp(leafDark, leafLight, d.y * 0.5f + 0.5f));
            }
        }

        static void BarrelCactus(MeshKit k, Vector3 pos, float size, System.Random rng, Palette p)
        {
            var dark = NoTex(Shade(p.cactus, 0.85f));
            var light = NoTex(Color.Lerp(p.cactus, Color.white, 0.12f));
            k.Blob(pos + Vector3.up * size * 0.5f, new Vector3(size * 0.8f, size, size * 0.8f), Quaternion.identity, 2, 0.04f, 3f,
                rng.Next(), (d, _) =>
                {
                    float rib = Mathf.Sin(Mathf.Atan2(d.z, d.x) * 10f);
                    return rib > 0f ? light : dark;
                }, -size * 0.45f);
            var flower = NoTex(p.cactusFlower);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.1f;
                k.Blob(pos + new Vector3(Mathf.Cos(a) * size * 0.2f, size * 1.45f, Mathf.Sin(a) * size * 0.2f),
                    Vector3.one * size * 0.18f, Quaternion.identity, 1, 0f, 1f, i, (d, _) => flower);
            }
        }

        static void Tuft(MeshKit k, Vector3 pos, float height, System.Random rng, Color tipColor, Color rootColor)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var tip = NoTex(tipColor);
            var root = NoTex(rootColor);
            int blades = 6 + rng.Next(4);
            for (int i = 0; i < blades; i++)
            {
                float a = R(0f, Mathf.PI * 2f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var b = pos + dir * R(0f, 0.08f);
                var top = b + dir * R(0.08f, 0.25f) * height + Vector3.up * height * R(0.6f, 1f);
                var side = Vector3.Cross(dir, Vector3.up) * 0.035f;
                int v0 = k.Add(b - side, root), v1 = k.Add(b + side, root), v2 = k.Add(b - dir * 0.03f, root), v3 = k.Add(top, tip);
                k.Tri(v0, v1, v3, -dir);
                k.Tri(v1, v2, v3, dir + side);
                k.Tri(v2, v0, v3, dir - side);
            }
        }

        static ParticleSystem DustMotes(Transform parent, Texture2D softDot, Theme theme)
        {
            var go = new GameObject(theme == Theme.Ember ? "Embers" : theme == Theme.Fern ? "Pollen" : "DustMotes");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(14f, 2.8f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            main.maxParticles = 90;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = theme == Theme.Ember ? 12f : 4f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(40f, 5f, 16f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            // All axes in TwoConstants mode (Unity requires matching modes; the director drives x).
            vel.x = new ParticleSystem.MinMaxCurve(-0.25f, -0.25f);
            vel.y = theme == Theme.Ember ? new ParticleSystem.MinMaxCurve(0.5f, 1.4f) : new ParticleSystem.MinMaxCurve(0.05f, 0.05f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.15f;
            noise.frequency = 0.35f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = theme == Theme.Ember
                ? AdditiveMat("Fx_Ember", softDot, Color.white)
                : AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Fx_Trail.mat");
            if (theme == Theme.Ember)
            {
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
                main.maxParticles = 140;
                emission.rateOverTime = 22f;
                shape.position = new Vector3(0f, -1.5f, 0f);
            }
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        // ================================================================== Fern Valley

        static void MountainsFern(MeshKit k, float width, System.Random rng)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float half = width * 0.5f;
            var profile = new List<Vector2> { new Vector2(-half, 4f) };
            float x = -half + R(3f, 7f);
            while (x < half - 8f)
            {
                float w = R(9f, 16f), top = R(11f, 21f);
                profile.Add(new Vector2(x, R(4f, 6f)));
                profile.Add(new Vector2(x + w * 0.42f, top * 0.86f));
                profile.Add(new Vector2(x + w * 0.5f, top));
                profile.Add(new Vector2(x + w * 0.6f, top * 0.9f));
                x = Mathf.Min(x + w, half - 3f);
                profile.Add(new Vector2(x, R(5f, 8f)));
                x += R(0.5f, 3f);
            }
            profile.Add(new Vector2(half, 4f));
            var low = NoTex(H("#6E9CB8")); var high = NoTex(H("#A9C7DC")); var snow = NoTex(H("#F4F8FB"));
            k.Ridge(new Vector3(0f, 0f, -4f), profile, 10f, (px, h) => h > 15.5f ? snow : Color.Lerp(low, high, Mathf.Clamp01(h / 15f)));
        }

        static void GreenHill(MeshKit k, Vector3 pos, float radius, float height, System.Random rng)
        {
            var dark = NoTex(H("#4FA548")); var light = NoTex(H("#9EDB63"));
            k.Blob(pos, new Vector3(radius, height, radius * 0.6f), Quaternion.identity, 2, 0.06f, 1.2f, rng.Next(),
                (d, _) => Color.Lerp(dark, light, d.y), 0f);
        }

        static void Pine(MeshKit k, Vector3 basePos, float height, System.Random rng)
        {
            var bark = NoTex(H("#6A4630"));
            k.Tube(new[] { basePos, basePos + Vector3.up * height * 0.35f }, new[] { 0.16f, 0.12f }, 6, _ => bark, false, true);
            var dark = NoTex(H("#2F7A46")); var light = NoTex(H("#5BAE5A"));
            for (int i = 0; i < 3; i++)
            {
                float y0 = height * (0.22f + i * 0.22f), r = height * (0.26f - i * 0.06f);
                k.Lathe(basePos + Vector3.up * y0, new[] { 0f, r * 0.35f, height * 0.32f }, new[] { r, r * 0.85f, 0.03f }, 9, 0.08f,
                    rng.Next(), h => Color.Lerp(dark, light, h / (height * 0.32f)), false);
            }
        }

        static void Bush(MeshKit k, Vector3 pos, float size, System.Random rng)
        {
            var dark = NoTex(H("#3F8E3E")); var light = NoTex(H("#7CCB55")); var berry = NoTex(H("#E2455A"));
            for (int i = 0; i < 3; i++)
            {
                var c = pos + new Vector3((i - 1) * size * 0.55f, size * (0.45f + (i == 1 ? 0.15f : 0f)), (float)rng.NextDouble() * 0.2f);
                k.Blob(c, Vector3.one * size * (i == 1 ? 0.62f : 0.48f), Quaternion.identity, 1, 0.12f, 2f, rng.Next(),
                    (d, _) => Color.Lerp(dark, light, d.y * 0.5f + 0.5f), -size * 0.4f);
            }
            if (rng.NextDouble() < 0.6)
                for (int i = 0; i < 3; i++)
                    k.Blob(pos + new Vector3((float)rng.NextDouble() * size - size * 0.5f, size * 0.7f, -size * 0.45f),
                        Vector3.one * 0.06f, Quaternion.identity, 0, 0f, 1f, i, (d, _) => berry);
        }

        static void Flowers(MeshKit k, Vector3 pos, System.Random rng)
        {
            var stem = NoTex(H("#4E9A3A"));
            Color[] petals = { H("#FF8FB1"), H("#FFE066"), H("#FFFFFF"), H("#B48CFF") };
            var petal = NoTex(petals[rng.Next(petals.Length)]);
            int n = 2 + rng.Next(3);
            for (int i = 0; i < n; i++)
            {
                var b = pos + new Vector3((float)rng.NextDouble() * 0.4f - 0.2f, 0f, (float)rng.NextDouble() * 0.4f - 0.2f);
                float h = 0.15f + (float)rng.NextDouble() * 0.15f;
                k.Tube(new[] { b, b + Vector3.up * h }, new[] { 0.012f, 0.01f }, 4, _ => stem, false, false);
                k.Blob(b + Vector3.up * h, new Vector3(0.06f, 0.035f, 0.06f), Quaternion.identity, 1, 0f, 1f, i, (d, _) => petal);
            }
        }

        // ================================================================== Ember Peaks

        static void MountainsEmber(MeshKit k, float width, System.Random rng)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float half = width * 0.5f;
            var profile = new List<Vector2> { new Vector2(-half, 3.5f) };
            float x = -half + R(2f, 5f);
            while (x < half - 6f)
            {
                profile.Add(new Vector2(x, R(3f, 6f)));
                x += R(2f, 4.5f);
                profile.Add(new Vector2(Mathf.Min(x, half - 2f), R(9f, 19f)));
                x += R(2f, 4.5f);
            }
            profile.Add(new Vector2(half, 3.5f));
            var low = NoTex(H("#7A4EA8")); var high = NoTex(H("#C08AD8"));
            k.Ridge(new Vector3(0f, 0f, -4f), profile, 10f, (px, h) => Color.Lerp(low, high, Mathf.Clamp01(h / 16f)));
        }

        static void Volcano(MeshKit k, Vector3 basePos, float radius, float height, System.Random rng, float face = -Mathf.PI * 0.5f)
        {
            var a = NoTex(H("#8A56B0")); var b = NoTex(H("#A870C8")); var lava = NoTex(H("#FF8A1E")); var hot = NoTex(H("#FFD24A"));
            var heights = new[] { 0f, height * 0.25f, height * 0.6f, height * 0.9f, height };
            var radii = new[] { radius, radius * 0.72f, radius * 0.42f, radius * 0.24f, radius * 0.2f };
            k.Lathe(basePos, heights, radii, 16, 0.12f, rng.Next(), h => Mathf.FloorToInt(h / 1.1f) % 2 == 0 ? a : b, false);
            k.emission = 1.2f;
            k.Blob(basePos + Vector3.up * height * 0.98f, new Vector3(radius * 0.2f, 0.35f, radius * 0.2f), Quaternion.identity, 1, 0.1f, 2f,
                rng.Next(), (d, _) => hot);
            // Lava streams down the camera-facing side.
            for (int s = 0; s < 2; s++)
            {
                float ang = face + (s == 0 ? -0.35f : 0.4f);
                var path = new List<Vector3>(); var rs = new List<float>();
                for (int i = 0; i <= 6; i++)
                {
                    float t = i / 6f;
                    float h = Mathf.Lerp(height * 0.96f, 0.2f, t);
                    float r = Mathf.Lerp(radius * 0.21f, radius * 0.95f, Mathf.Pow(t, 0.8f)) + 0.08f;
                    float wob = Mathf.Sin(t * 9f + s) * 0.12f;
                    path.Add(basePos + new Vector3(Mathf.Cos(ang + wob) * r, h, Mathf.Sin(ang + wob) * r));
                    rs.Add(Mathf.Lerp(0.16f, 0.42f, t));
                }
                k.Tube(path, rs, 6, i => i < 2 ? hot : lava, false, true);
            }
            k.emission = 0f;
        }

        static void Spike(MeshKit k, Vector3 basePos, float radius, float height, System.Random rng)
        {
            var dark = NoTex(H("#6A5CFF")); var sheen = NoTex(H("#D8C8FF"));
            k.Lathe(basePos, new[] { 0f, height * 0.5f, height }, new[] { radius, radius * 0.5f, 0.02f }, 5, 0.2f, rng.Next(),
                h => Color.Lerp(dark, sheen, h / height), false);
        }

        static void DeadTree(MeshKit k, Vector3 basePos, float height, System.Random rng)
        {
            var bark = NoTex(H("#2A2224"));
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var trunk = new List<Vector3>(); var tr = new List<float>();
            for (int i = 0; i <= 4; i++)
            {
                float t = i / 4f;
                trunk.Add(basePos + new Vector3(Mathf.Sin(t * 2.5f) * 0.25f, t * height, 0f));
                tr.Add(Mathf.Lerp(0.22f, 0.05f, t));
            }
            k.Tube(trunk, tr, 6, _ => bark, false, true);
            for (int b = 0; b < 4; b++)
            {
                var from = trunk[1 + b % 3];
                float side = b % 2 == 0 ? -1f : 1f;
                var end = from + new Vector3(side * R(0.6f, 1.3f), R(0.4f, 1f), R(-0.3f, 0.3f));
                k.Tube(new[] { from, end }, new[] { 0.07f, 0.02f }, 5, _ => bark, false, true);
            }
            k.emission = 0.9f;
            k.Blob(basePos + Vector3.up * 0.05f, new Vector3(0.3f, 0.06f, 0.3f), Quaternion.identity, 1, 0.2f, 2f, rng.Next(),
                (d, _) => NoTex(H("#FF6A1A")));
            k.emission = 0f;
        }

        static void LavaPool(MeshKit k, Vector3 pos, float size)
        {
            var rim = NoTex(H("#6A3E8A"));
            k.Blob(pos, new Vector3(size * 1.15f, 0.12f, size * 0.85f), Quaternion.identity, 1, 0.15f, 2f, 3, (d, _) => rim, -0.04f);
            k.emission = 1.4f;
            k.Blob(pos + Vector3.up * 0.06f, new Vector3(size, 0.05f, size * 0.72f), Quaternion.identity, 1, 0.1f, 2f, 4,
                (d, _) => NoTex(Color.Lerp(H("#FF7A1A"), H("#FFD040"), d.y * 0.5f + 0.5f)));
            k.emission = 0f;
        }

        /// <summary>Tileable near-white detail texture (grass speckle / basalt with glowing cracks in alpha).</summary>
        static Texture2D BuildDetailTexture(string name, Theme theme)
        {
            string path = $"{TexDir}/{name}.png";
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            var rng = new System.Random(StableHash(name));
            // Voronoi cell centres (tiled) for basalt cracks.
            var cells = new Vector2[24];
            for (int i = 0; i < cells.Length; i++) cells[i] = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble());
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                float val; float alpha = 1f;
                if (theme == Theme.Fern)
                {
                    float n = MeshKit.Noise(new Vector3(u * 16f, v * 16f, 0f), 7) * 0.5f + MeshKit.Noise(new Vector3(u * 48f, v * 48f, 3f), 9) * 0.5f;
                    val = 0.9f + 0.1f * n;
                    if (rng.NextDouble() < 0.03) val += 0.08f;
                }
                else
                {
                    float d1 = 9f, d2 = 9f;
                    foreach (var c in cells)
                        for (int oy = -1; oy <= 1; oy++)
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            float d = Vector2.Distance(new Vector2(u, v), c + new Vector2(ox, oy));
                            if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                        }
                    float edge = d2 - d1; // 0 on crack lines
                    float ek = Mathf.Clamp01(edge / 0.018f);
                    float crack = 1f - ek * ek * (3f - 2f * ek); // GLSL-style smoothstep (Mathf.SmoothStep interpolates)
                    val = 0.88f + 0.1f * MeshKit.Noise(new Vector3(u * 20f, v * 20f, 1f), 5) - 0.35f * crack;
                    alpha = 1f - crack; // 0 = glowing crack (ToonLit _EmissionColor)
                }
                byte b = (byte)(Mathf.Clamp01(val) * 255f);
                px[y * size + x] = new Color32(b, b, b, (byte)(Mathf.Clamp01(alpha) * 255f));
            }
            tex.SetPixels32(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.mipmapEnabled = true;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = false;
            imp.anisoLevel = 4;
            imp.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = 256, format = TextureImporterFormat.ASTC_6x6,
            });
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // Soft daylight through big windows: neutral light, cool haze, no yellow cast.
        static void ConfigureFernDay(Palette p)
        {
            p.skyTop = H("#6FA3CC"); p.skyHorizon = H("#CFDDE6"); p.farMountains = H("#9FB2C0");
            p.sandstone = H("#A9B4BA"); p.sandstoneShadow = H("#7C8A93"); p.groundSand = H("#B4BFC5");
            p.shadowTint = H("#566878"); p.sunLight = H("#FFF9F0"); p.sunIntensity = 1.02f;
            p.sunAngles = new Vector2(48f, 35f); p.shadowMultiply = H("#A9B9C8");
            p.ambientSky = H("#35404A"); p.ambientGround = H("#2A2E33"); p.rimColor = H("#EEF4F8");
            p.fogColor = H("#C6D5DF"); p.fogRange = new Vector2(60f, 260f);
            p.skyDiscDirection = new Vector3(0.45f, 0.35f, 1f); p.skyDiscColor = H("#FFFDF6"); p.skyDiscSize = 0.0016f;
            p.starIntensity = 0f; p.lightShaftAlpha = 0f; p.dustMoteColor = new Color(1f, 1f, 1f, 0.4f);
        }

        static void ConfigureFernGolden(Palette p) // early evening: lavender and rose
        {
            p.skyTop = H("#5F7DB4"); p.skyHorizon = H("#DCC9D2"); p.farMountains = H("#9A9CBC");
            p.sandstone = H("#A8A8B4"); p.sandstoneShadow = H("#777A8C"); p.groundSand = H("#B7B6C0");
            p.shadowTint = H("#565C80"); p.sunLight = H("#FFEDE2"); p.sunIntensity = 1f;
            p.sunAngles = new Vector2(30f, 32f); p.shadowMultiply = H("#A6A9C8");
            p.ambientSky = H("#343C58"); p.ambientGround = H("#2C2A34"); p.rimColor = H("#F6E6E4");
            p.fogColor = H("#CDC8D6"); p.fogRange = new Vector2(50f, 240f);
            p.skyDiscDirection = new Vector3(0.3f, 0.14f, 1f); p.skyDiscColor = H("#FFEDE0"); p.skyDiscSize = 0.0022f;
            p.starIntensity = 0f; p.lightShaftAlpha = 0f; p.dustMoteColor = new Color(1f, 0.96f, 0.96f, 0.4f);
        }

        static void ConfigureEmberDusk(Palette p)
        {
            // Dust and late sun over the camp: warm horizon, quiet blue above.
            p.skyTop = H("#5E7F9C"); p.skyHorizon = H("#E8C49C"); p.farMountains = H("#8E8B92");
            p.sandstone = H("#A89A78"); p.sandstoneShadow = H("#776C54"); p.groundSand = H("#7C7257");
            p.shadowTint = H("#4E4A55"); p.sunLight = H("#FFE9CC"); p.sunIntensity = 1.08f;
            p.sunAngles = new Vector2(38f, 35f); p.shadowMultiply = H("#A79FAE");
            p.ambientSky = H("#3A4048"); p.ambientGround = H("#332C24"); p.rimColor = H("#FFE2B4");
            p.fogColor = H("#D9BC9E"); p.fogRange = new Vector2(45f, 240f);
            p.skyDiscDirection = new Vector3(0.35f, 0.16f, 1f); p.skyDiscColor = H("#FFF1D6"); p.skyDiscSize = 0.0024f;
            p.starIntensity = 0f; p.lightShaftAlpha = 0f; p.dustMoteColor = new Color(1f, 0.86f, 0.66f, 0.4f);
        }

        static void ConfigureEmberNight(Palette p)
        {
            // Moonlight after sunset.
            p.skyTop = H("#1C2E46"); p.skyHorizon = H("#6E7F92"); p.farMountains = H("#46535F");
            p.sandstone = H("#7E8478"); p.sandstoneShadow = H("#525B58"); p.groundSand = H("#5B6058");
            p.shadowTint = H("#26323F"); p.sunLight = H("#D6E4F2"); p.sunIntensity = 0.92f;
            p.sunAngles = new Vector2(42f, 30f); p.shadowMultiply = H("#8595A8");
            p.ambientSky = H("#2E3C4C"); p.ambientGround = H("#24262A"); p.rimColor = H("#FFDDA8");
            p.fogColor = H("#5C6C7C"); p.fogRange = new Vector2(40f, 220f);
            p.skyDiscDirection = new Vector3(-0.3f, 0.38f, 1f); p.skyDiscColor = H("#F4F6FA"); p.skyDiscSize = 0.0014f;
            p.starIntensity = 0.6f; p.lightShaftAlpha = 0f; p.dustMoteColor = new Color(0.85f, 0.9f, 1f, 0.35f);
        }

        // ================================================================== assets

        internal static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = $"{MeshDir}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing)
            {
                // Through the mesh API (not CopySerialized) so an open scene shows the new shape at once.
                existing.Clear();
                existing.indexFormat = mesh.indexFormat;
                existing.vertices = mesh.vertices;
                existing.colors = mesh.colors;
                existing.uv = mesh.uv;
                existing.uv2 = mesh.uv2;
                existing.normals = mesh.normals;
                existing.triangles = mesh.triangles;
                existing.RecalculateBounds();
                existing.UploadMeshData(false);
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(mesh);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        public static Material ToonMat(string name, Shader toon, Color color, Texture tex, bool vertexColor,
            float rim, float gloss)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(toon) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.shader = toon;
            m.SetColor("_BaseColor", color);
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_UseVertexColor", vertexColor ? 1f : 0f);
            m.SetFloat("_RimStrength", rim);
            m.SetFloat("_Gloss", gloss);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static Material AdditiveMat(string name, Texture2D tex, Color color)
        {
            string path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(shader) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f); // additive
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material SkyMaterial(Palette p)
        {
            string path = $"{MatDir}/Sky_Gradient.mat";
            var shader = Shader.Find("CanyonRexDash/GradientSky");
            if (!shader) throw new System.Exception("GradientSky shader missing/failed to compile");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetColor("_TopColor", p.skyTop);
            m.SetColor("_HorizonColor", p.skyHorizon);
            m.SetColor("_BottomColor", p.fogColor);
            m.SetVector("_SunDirection", p.skyDiscDirection);
            m.SetColor("_SunColor", p.skyDiscColor);
            m.SetFloat("_SunSize", p.skyDiscSize);
            m.SetFloat("_StarIntensity", p.starIntensity);
            m.SetFloat("_SunGlow", 0.45f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D BuildSandTexture()
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            var rng = new System.Random(1234);
            const float Tau = Mathf.PI * 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                // All frequencies are integers → tiles seamlessly.
                float warp = 0.35f * Mathf.Sin(Tau * (2f * u + 0.5f * Mathf.Sin(Tau * v)));
                float ripple = Mathf.Sin(Tau * (6f * v + warp + 0.15f * Mathf.Sin(Tau * 3f * u)));
                float val = 0.93f + 0.045f * ripple + 0.02f * Mathf.Sin(Tau * (11f * u + 5f * v));
                if (rng.NextDouble() < 0.025) val -= 0.07f;
                else if (rng.NextDouble() < 0.02) val += 0.05f;
                byte b = (byte)(Mathf.Clamp01(val) * 255f);
                px[y * size + x] = new Color32(b, b, (byte)(b * 0.985f), 255);
            }
            tex.SetPixels32(px);
            File.WriteAllBytes(GroundTexPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(GroundTexPath, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(GroundTexPath);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 4;
            imp.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = 256, format = TextureImporterFormat.ASTC_6x6,
            });
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(GroundTexPath);
        }

        static VolumeProfile PostProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfilePath);
            if (profile) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, PostProfilePath);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.25f);
            bloom.threshold.Override(1.2f);
            bloom.scatter.Override(0.6f);
            bloom.highQualityFiltering.Override(false);
            bloom.downscale.Override(BloomDownscaleMode.Quarter); bloom.maxIterations.Override(4); // a soft glow at a quarter of the cost
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.2f);
            vignette.smoothness.Override(0.45f);
            var adjust = profile.Add<ColorAdjustments>(true);
            adjust.saturation.Override(8f);
            adjust.contrast.Override(5f);

            foreach (var c in profile.components)
            {
                c.name = c.GetType().Name;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);
            return profile;
        }

        static void ConfigureUrpShadows()
        {
            foreach (var path in new[] { "Assets/Settings/Mobile_RPAsset.asset", "Assets/Settings/PC_RPAsset.asset" })
            {
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (!asset) continue;
                var so = new SerializedObject(asset);
                so.FindProperty("m_ShadowDistance").floatValue = 35f; // only what is near the road throws a shadow
                so.FindProperty("m_SoftShadowsSupported").boolValue = true;
                so.FindProperty("m_MSAA").intValue = 4; // without it thin moving edges flicker
                if (path.Contains("Mobile")) so.FindProperty("m_SoftShadowQuality").intValue = 1; // Low
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // ================================================================== palettes

        static Palette EnsurePalette(string path, System.Action<Palette> configure)
        {
            var p = AssetDatabase.LoadAssetAtPath<Palette>(path);
            bool create = !p;
            if (create) p = ScriptableObject.CreateInstance<Palette>();
            configure(p);
            if (create) AssetDatabase.CreateAsset(p, path);
            else EditorUtility.SetDirty(p);
            return p;
        }

        static Color H(string hex) => Palette.Hex(hex);

        // Casino: a light champagne and rose haze. All three times of day stay bright and close together.
        static void ConfigureMorning(Palette p)
        {
            p.skyTop = H("#B4B6D6"); p.skyHorizon = H("#F6ECE4"); p.farMountains = H("#C3B4C2");
            p.sandstone = H("#B5A9AF"); p.sandstoneShadow = H("#8D8189"); p.groundSand = H("#BFB3B8");
            p.shadowTint = H("#6E6377"); p.sunLight = H("#FFF8F0"); p.sunIntensity = 1.04f;
            p.sunAngles = new Vector2(48f, 35f); p.shadowMultiply = H("#BDB2C4");
            p.ambientSky = H("#3E3A46"); p.ambientGround = H("#322D33"); p.rimColor = H("#F8F0F0");
            p.fogColor = H("#EBE0DB"); p.fogRange = new Vector2(60f, 260f);
            p.skyDiscDirection = new Vector3(0.45f, 0.35f, 1f); p.skyDiscColor = H("#FFFAF2"); p.skyDiscSize = 0.0016f;
            p.starIntensity = 0f; p.lightShaftAlpha = 0f; p.dustMoteColor = new Color(1f, 0.98f, 0.97f, 0.3f);
        }

        static void ConfigureSunset(Palette p) // peach and rose
        {
            p.skyTop = H("#AFA0C2"); p.skyHorizon = H("#F0D8CB"); p.farMountains = H("#C4AFB8");
            p.sandstone = H("#B7A6A8"); p.sandstoneShadow = H("#8F7E84"); p.groundSand = H("#C0B0B2");
            p.shadowTint = H("#735F70"); p.sunLight = H("#FFEFE0"); p.sunIntensity = 1.02f;
            p.sunAngles = new Vector2(34f, 32f); p.shadowMultiply = H("#BFAEBE");
            p.ambientSky = H("#423A44"); p.ambientGround = H("#352D30"); p.rimColor = H("#FBEBE2");
            p.fogColor = H("#E5CFCA"); p.fogRange = new Vector2(55f, 250f);
            p.skyDiscDirection = new Vector3(0.3f, 0.16f, 1f); p.skyDiscColor = H("#FFEEDC"); p.skyDiscSize = 0.002f;
            p.starIntensity = 0f; p.lightShaftAlpha = 0f; p.dustMoteColor = new Color(1f, 0.98f, 0.97f, 0.3f);
        }

        static void ConfigureNight(Palette p) // early evening: lilac, never dark
        {
            p.skyTop = H("#8E93C4"); p.skyHorizon = H("#D9D0E2"); p.farMountains = H("#ADA6C2");
            p.sandstone = H("#A9A4B6"); p.sandstoneShadow = H("#807C90"); p.groundSand = H("#B3AEBE");
            p.shadowTint = H("#5F5C7C"); p.sunLight = H("#F4F0FF"); p.sunIntensity = 1f;
            p.sunAngles = new Vector2(46f, 28f); p.shadowMultiply = H("#AFACCA");
            p.ambientSky = H("#3A3B50"); p.ambientGround = H("#2E2C38"); p.rimColor = H("#EEEAF8");
            p.fogColor = H("#CEC6DA"); p.fogRange = new Vector2(55f, 250f);
            p.skyDiscDirection = new Vector3(-0.35f, 0.36f, 1f); p.skyDiscColor = H("#FFFFFF"); p.skyDiscSize = 0.0012f;
            p.starIntensity = 0f; p.lightShaftAlpha = 0f; p.dustMoteColor = new Color(1f, 0.98f, 0.97f, 0.3f);
        }

        internal static void Ensure(string dir)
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
}
