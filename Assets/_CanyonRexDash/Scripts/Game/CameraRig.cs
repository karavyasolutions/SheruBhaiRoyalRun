using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Landscape side-on camera. While playing it looks across the road (+Z) with the character on
    /// the left, running left to right; the field of view widens a little with speed. At home it swings round in front of the rex so you see its face. Follows the
    /// road height. Shake runs on unscaled time so it still plays during hit-stop.
    /// </summary>
    [DefaultExecutionOrder(-50)] // LateUpdate before ParallaxLayer recycling reads the camera
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        public Transform target;
        public WorldScroller scroller;
        [Tooltip("Optional: follow the road height (non-flat terrain).")]
        public TrackSpawner terrainSource;
        [Tooltip("How far ahead (m) the camera averages the road height, so it rises before a climb.")]
        public float terrainLookAhead = 8f;
        [Min(0.01f)] public float heightSmoothTime = 0.35f;

        [Header("Field of view")]
        [Range(10f, 90f)] public float homeFov = 32f;
        [Range(10f, 90f)] public float playFovMin = 58f;
        [Range(10f, 90f)] public float playFovMax = 64f;
        public float speedAtMinFov = 7f;
        public float speedAtMaxFov = 14f;

        [Header("Side view (playing): the character runs left to right")]
        [Tooltip("X places the camera ahead of the character, leaving most of the screen for what is coming.")]
        public Vector3 chaseOffset = new Vector3(5.2f, 2.9f, -8.3f);
        public Vector3 chaseLookAt = new Vector3(5.2f, 2.2f, 0f);

        [Tooltip("The 3D set shown on the splash and home screens. Without it the camera swings in front of the rex.")]
        public HomeShowcase showcase;

        [Header("Home (in front of the rex)")]
        public Vector3 homeOffset = new Vector3(5.2f, 1.45f, -3.3f);
        [Tooltip("Aimed to the right of the character, so it stands left of the menu card.")]
        public Vector3 homeLookAt = new Vector3(0.83f, 1.35f, 1.31f);

        [Min(0.01f)] public float smoothTime = 0.55f;
        [Tooltip("How much of a jump the camera follows (0 = none).")]
        [Range(0f, 0.5f)] public float jumpFollow = 0.14f;

        /// <summary>0–1: moves in a little for a slow-motion moment.</summary>
        [System.NonSerialized] public float focus;

        Camera _cam;
        bool _playing;
        float _fov, _fovVel, _y, _yVel, _jump, _jumpVel;
        Vector3 _offset, _offsetVel, _look, _lookVel;
        float _shakeTime, _shakeDuration, _shakeAmplitude, _shakeSeed;

        public bool Playing => _playing;
        public float MaxFov => Mathf.Max(homeFov, playFovMax);

        void Awake()
        {
            _cam = GetComponent<Camera>();
            Snap();
        }

        public void SetPlaying(bool playing, bool snap = false)
        {
            bool cut = showcase && playing != _playing; // the set is elsewhere: cut, never fly there
            _playing = playing;
            if (showcase) showcase.gameObject.SetActive(!playing);
            if (snap || cut) Snap();
        }

        public void Shake(float duration, float amplitude)
        {
            _shakeDuration = Mathf.Max(0.01f, duration);
            _shakeTime = _shakeDuration;
            _shakeAmplitude = amplitude;
            _shakeSeed = Random.value * 100f;
        }

        /// <summary>Jumps closer for a blink and eases back.</summary>
        public void Kick(float amount) => _kick = amount;
        float _kick;

        public void Snap()
        {
            if (!_cam) _cam = GetComponent<Camera>();
            _fov = TargetFov();
            _y = TargetGround();
            _offset = _playing ? chaseOffset : homeOffset;
            _look = _playing ? chaseLookAt : homeLookAt;
            _fovVel = _yVel = _jump = _jumpVel = 0f;
            _offsetVel = _lookVel = Vector3.zero;
            if (!ShowHome(0f)) Apply(Vector2.zero);
        }

        bool ShowHome(float dt)
        {
            if (_playing || !showcase) return false;
            showcase.Tick(dt, _cam.aspect);
            showcase.GetCamera(out var pos, out var rot, out _fov);
            transform.SetPositionAndRotation(pos, rot);
            _cam.fieldOfView = _fov;
            return true;
        }

        float TargetFov()
        {
            if (!_playing) return homeFov;
            float speed = scroller ? scroller.Speed : 0f;
            return Mathf.Lerp(playFovMin, playFovMax, Mathf.InverseLerp(speedAtMinFov, speedAtMaxFov, speed));
        }

        float TargetGround()
        {
            if (!terrainSource || !scroller || terrainSource.Planner == null) return 0f;
            float d = scroller.Distance;
            return 0.5f * terrainSource.GroundHeightAt(d) + 0.5f * terrainSource.GroundHeightAt(d + terrainLookAhead);
        }

        void LateUpdate()
        {
            if (ShowHome(Time.unscaledDeltaTime)) return;
            float dt = FrameStep.Delta; // in step with the road and the runner
            _y = Mathf.SmoothDamp(_y, TargetGround(), ref _yVel, heightSmoothTime, Mathf.Infinity, dt);
            _fov = Mathf.SmoothDamp(_fov, TargetFov(), ref _fovVel, smoothTime, Mathf.Infinity, dt);
            float ground = terrainSource && scroller && terrainSource.Planner != null ? terrainSource.GroundHeightAt(scroller.Distance) : 0f;
            float air = _playing && target ? Mathf.Max(0f, target.position.y - ground) : 0f;
            _jump = Mathf.SmoothDamp(_jump, air * jumpFollow, ref _jumpVel, 0.14f, Mathf.Infinity, dt);
            // The home ⇄ chase swing uses unscaled time so it also completes during hit-stop.
            float udt = Time.unscaledDeltaTime;
            _offset = Vector3.SmoothDamp(_offset, _playing ? chaseOffset : homeOffset, ref _offsetVel, smoothTime, Mathf.Infinity, udt);
            _look = Vector3.SmoothDamp(_look, _playing ? chaseLookAt : homeLookAt, ref _lookVel, smoothTime, Mathf.Infinity, udt);

            _kick = Mathf.Lerp(_kick, 0f, 1f - Mathf.Exp(-9f * udt));
            var shake = Vector2.zero;
            if (_shakeTime > 0f)
            {
                _shakeTime -= Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(_shakeTime / _shakeDuration);
                k *= k;
                float t = Time.unscaledTime * 38f;
                shake = new Vector2(Mathf.PerlinNoise(_shakeSeed, t) - 0.5f, Mathf.PerlinNoise(t, _shakeSeed) - 0.5f)
                        * (2f * _shakeAmplitude * k);
            }
            Apply(shake);
        }

        void Apply(Vector2 shake)
        {
            var basePos = new Vector3(target ? target.position.x : 0f, _y + _jump, scroller ? scroller.trackZ : 0f);
            var pos = basePos + _offset;
            var look = basePos + _look;
            var rot = Quaternion.LookRotation(look - pos, Vector3.up);
            pos += rot * new Vector3(shake.x, shake.y, 0f);
            transform.SetPositionAndRotation(pos, rot);
            _cam.fieldOfView = _fov * (1f - 0.07f * focus - _kick);
        }
    }
}
