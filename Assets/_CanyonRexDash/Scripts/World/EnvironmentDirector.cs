using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Drives sky, sun, fog, toon shadow/ambient/rim globals, light shafts and dust motes from
    /// the time-of-day palettes. The cycle advances by distance travelled (morning → sunset →
    /// night → morning…), blending over <see cref="blendDistance"/> metres.
    ///
    /// In Edit mode only the global shader properties are set (so toon materials preview
    /// correctly without dirtying the scene); Play mode also drives the light, fog and sky.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(-50)]
    public sealed class EnvironmentDirector : MonoBehaviour
    {
        public WorldScroller scroller;
        [Tooltip("Time-of-day palettes in cycle order (Morning, Sunset, Night).")]
        public Palette[] cycle;
        [Min(50f)] public float cycleDistance = 1500f;
        [Min(1f)] public float blendDistance = 220f;

        [Header("Scene hooks")]
        public Light sun;
        [Tooltip("Skybox material asset (GradientSky). A runtime copy is used in Play mode.")]
        public Material skyMaterial;
        public Renderer[] lightShafts;
        public ParticleSystem dustMotes;
        [Tooltip("Dust motes drift backwards at this fraction of the world speed.")]
        public float dustMoteSpeedFactor = 0.35f;
        [Tooltip("Palettes are authored for the side view (0). A camera looking along +X would need 90.")]
        public float sunYawOffset = 0f;
        [Tooltip("Scales the palettes' fog distances (chase view sees much further down the road).")]
        [Min(0.1f)] public float fogScale = 1f;

        [Header("Editor preview")]
        [Tooltip("Edit mode only: 0 = first palette, 1 = second, fractions blend.")]
        [Range(0f, 2.99f)] public float editorPreview;

        static readonly int ShadowColorId = Shader.PropertyToID("_CRD_ShadowColor");
        static readonly int AmbientSkyId = Shader.PropertyToID("_CRD_AmbientSky");
        static readonly int AmbientGroundId = Shader.PropertyToID("_CRD_AmbientGround");
        static readonly int RimColorId = Shader.PropertyToID("_CRD_RimColor");
        static readonly int TopId = Shader.PropertyToID("_TopColor");
        static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        static readonly int BottomId = Shader.PropertyToID("_BottomColor");
        static readonly int SunDirId = Shader.PropertyToID("_SunDirection");
        static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        static readonly int SunSizeId = Shader.PropertyToID("_SunSize");
        static readonly int StarsId = Shader.PropertyToID("_StarIntensity");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        struct Look
        {
            public Color skyTop, skyHorizon, ground, sunColor, shadow, ambSky, ambGround, rim, fog, disc, dust;
            public Vector2 sunAngles, fogRange;
            public Vector3 discDir;
            public float sunIntensity, discSize, stars, shafts;

            public static Look From(Palette p) => new Look
            {
                skyTop = p.skyTop, skyHorizon = p.skyHorizon, ground = p.groundSand,
                sunColor = p.sunLight, shadow = p.shadowMultiply, ambSky = p.ambientSky,
                ambGround = p.ambientGround, rim = p.rimColor, fog = p.fogColor, disc = p.skyDiscColor,
                dust = p.dustMoteColor, sunAngles = p.sunAngles, fogRange = p.fogRange,
                discDir = p.skyDiscDirection, sunIntensity = p.sunIntensity, discSize = p.skyDiscSize,
                stars = p.starIntensity, shafts = p.lightShaftAlpha,
            };

            public static Look Lerp(in Look a, in Look b, float t) => new Look
            {
                skyTop = Color.Lerp(a.skyTop, b.skyTop, t),
                skyHorizon = Color.Lerp(a.skyHorizon, b.skyHorizon, t),
                ground = Color.Lerp(a.ground, b.ground, t),
                sunColor = Color.Lerp(a.sunColor, b.sunColor, t),
                shadow = Color.Lerp(a.shadow, b.shadow, t),
                ambSky = Color.Lerp(a.ambSky, b.ambSky, t),
                ambGround = Color.Lerp(a.ambGround, b.ambGround, t),
                rim = Color.Lerp(a.rim, b.rim, t),
                fog = Color.Lerp(a.fog, b.fog, t),
                disc = Color.Lerp(a.disc, b.disc, t),
                dust = Color.Lerp(a.dust, b.dust, t),
                sunAngles = Vector2.Lerp(a.sunAngles, b.sunAngles, t),
                fogRange = Vector2.Lerp(a.fogRange, b.fogRange, t),
                discDir = Vector3.Slerp(a.discDir.normalized, b.discDir.normalized, t),
                sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
                discSize = Mathf.Lerp(a.discSize, b.discSize, t),
                stars = Mathf.Lerp(a.stars, b.stars, t),
                shafts = Mathf.Lerp(a.shafts, b.shafts, t),
            };
        }

        Material _skyInstance;
        MaterialPropertyBlock _block;
        Color[] _shaftBase;

        /// <summary>Index of the palette currently dominant (for HUD/debug).</summary>
        public int CurrentIndex { get; private set; }

        void OnEnable()
        {
            _block ??= new MaterialPropertyBlock();
            if (Application.isPlaying && skyMaterial)
            {
                _skyInstance = new Material(skyMaterial) { name = skyMaterial.name + " (Runtime)" };
                RenderSettings.skybox = _skyInstance;
            }
            CacheShaftColors();
            Evaluate();
        }

        void OnDisable()
        {
            if (_skyInstance)
            {
                if (RenderSettings.skybox == _skyInstance) RenderSettings.skybox = skyMaterial;
                if (Application.isPlaying) Destroy(_skyInstance); else DestroyImmediate(_skyInstance);
                _skyInstance = null;
            }
        }

        void OnValidate()
        {
            if (isActiveAndEnabled) Evaluate();
        }

        void LateUpdate() => Evaluate();

        /// <summary>Switch to another stage's scenery and palette cycle (enables its root, disables the others).</summary>
        public void SetStage(StageEnvironment env, Palette[] palettes)
        {
            if (!env) return;
            foreach (var other in FindObjectsByType<StageEnvironment>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                other.gameObject.SetActive(other == env);
            cycle = palettes;
            lightShafts = env.lightShafts;
            dustMotes = env.ambientParticles;
            CacheShaftColors();
            Evaluate();
        }

        void CacheShaftColors()
        {
            if (lightShafts == null) return;
            _shaftBase = new Color[lightShafts.Length];
            for (int i = 0; i < lightShafts.Length; i++)
            {
                var m = lightShafts[i] ? lightShafts[i].sharedMaterial : null;
                _shaftBase[i] = m && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white;
            }
        }

        void Evaluate()
        {
            if (cycle == null || cycle.Length == 0 || !cycle[0]) return;
            int n = cycle.Length;

            int index;
            float blend;
            if (Application.isPlaying && scroller)
            {
                float d = Mathf.Max(0f, scroller.Distance);
                int period = Mathf.FloorToInt(d / cycleDistance);
                float within = d - period * cycleDistance;
                index = period % n;
                blend = Mathf.SmoothStep(0f, 1f, (within - (cycleDistance - blendDistance)) / blendDistance);
            }
            else
            {
                index = Mathf.FloorToInt(editorPreview) % n;
                blend = editorPreview - Mathf.Floor(editorPreview);
            }

            var a = cycle[index];
            var b = cycle[(index + 1) % n];
            if (!b) b = a;
            var look = Look.Lerp(Look.From(a), Look.From(b), blend);
            CurrentIndex = blend < 0.5f ? index : (index + 1) % n;
            Apply(look);
        }

        /// <summary>Editor capture helper: applies a palette fully (sun, fog, sky) outside play mode.</summary>
        public void PreviewPalette(Palette p, Material sky)
        {
            if (p) Apply(Look.From(p), true, sky);
        }

        void Apply(in Look l, bool full = false, Material sky = null)
        {
            Shader.SetGlobalColor(ShadowColorId, l.shadow);
            Shader.SetGlobalColor(AmbientSkyId, l.ambSky);
            Shader.SetGlobalColor(AmbientGroundId, l.ambGround);
            Shader.SetGlobalColor(RimColorId, l.rim);

            if (!Application.isPlaying && !full) return; // edit mode: globals only

            if (sun)
            {
                sun.color = l.sunColor;
                sun.intensity = l.sunIntensity;
                sun.transform.rotation = Quaternion.Euler(l.sunAngles.x, l.sunAngles.y + sunYawOffset, 0f);
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = l.fog;
            RenderSettings.fogStartDistance = l.fogRange.x * fogScale;
            RenderSettings.fogEndDistance = l.fogRange.y * fogScale;
            RenderSettings.ambientSkyColor = l.ambSky;
            RenderSettings.ambientEquatorColor = l.skyHorizon;
            RenderSettings.ambientGroundColor = l.ambGround;

            var skyMat = sky ? sky : _skyInstance;
            if (skyMat)
            {
                skyMat.SetColor(TopId, l.skyTop);
                skyMat.SetColor(HorizonId, l.skyHorizon);
                skyMat.SetColor(BottomId, l.fog);
                skyMat.SetVector(SunDirId, Quaternion.Euler(0f, sunYawOffset, 0f) * l.discDir);
                skyMat.SetColor(SunColorId, l.disc);
                skyMat.SetFloat(SunSizeId, l.discSize);
                skyMat.SetFloat(StarsId, l.stars);
            }

            if (lightShafts != null && _shaftBase != null)
            {
                for (int i = 0; i < lightShafts.Length; i++)
                {
                    var r = lightShafts[i];
                    if (!r) continue;
                    var c = _shaftBase[i];
                    c.a *= l.shafts;
                    r.GetPropertyBlock(_block);
                    _block.SetColor(BaseColorId, c);
                    r.SetPropertyBlock(_block);
                    r.enabled = l.shafts > 0.005f;
                }
            }

            if (dustMotes)
            {
                var main = dustMotes.main;
                main.startColor = l.dust;
                var vel = dustMotes.velocityOverLifetime;
                float speed = scroller ? scroller.Speed : 0f;
                float vx = -speed * dustMoteSpeedFactor - 0.25f;
                vel.x = vel.y.mode == ParticleSystemCurveMode.TwoConstants ? new ParticleSystem.MinMaxCurve(vx, vx) : new ParticleSystem.MinMaxCurve(vx);
            }
        }
    }
}
