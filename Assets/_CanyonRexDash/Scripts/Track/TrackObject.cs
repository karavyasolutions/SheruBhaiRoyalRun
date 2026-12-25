using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// A pooled obstacle or pickup on the track. Has no Update of its own: the
    /// <see cref="TrackSpawner"/> positions and animates every active object in one loop.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrackObject : MonoBehaviour
    {
        public TrackItemKind kind;

        [Header("Optional animated parts")]
        [Tooltip("Spins around Y (coins, gems).")]
        public Transform spinner;
        [Tooltip("Rolls around Z as it travels (boulder).")]
        public Transform roller;
        [Tooltip("Flapping wings (glider): rotate around the body's X axis.")]
        public Transform wingNear, wingFar;
        [Tooltip("Spinning blades (helicopter).")]
        public Transform rotor;
        [Tooltip("Body bob for flyers/pickups.")]
        public Transform bobber;
        [Tooltip("Colour of the burst when hit or collected.")]
        public Color fxColor = Color.white;

        [System.NonSerialized] public float arrival;
        [System.NonSerialized] public float baseY;
        [System.NonSerialized] public bool consumed;
        /// <summary>Sheru ran through it while invincible: it stays on the road but can no longer hurt him.</summary>
        [System.NonSerialized] public bool phased;
        /// <summary>Only on the road because the gun is out.</summary>
        [System.NonSerialized] public bool extra;
        /// <summary>A bullet is on its way to it.</summary>
        [System.NonSerialized] public bool targeted;

        /// <summary>Flying to him, drawn by the magnet: 0 = still on the road, 1 = there.</summary>
        [System.NonSerialized] public float pull;

        public TrackItemSpec Spec => TrackCatalog.Get(kind);

        /// <summary>Smallest vertical gap while the character was above it (near-miss check).</summary>
        [System.NonSerialized] public float closestGap;
        [System.NonSerialized] public bool passed;
        /// <summary>The "double tap" cue for this obstacle has been given.</summary>
        [System.NonSerialized] public bool announced;
        /// <summary>Extra movement on top of the track position (knocked away after a crash).</summary>
        public Vector3 Offset { get; private set; }

        float _phase;
        float _roll;
        bool _knocked;
        Vector3 _knockVelocity;
        Vector3 _knockPos;
        float _knockSpin, _knockAngle;
        Transform _shadow;
        float _bounce = -1f;

        void Awake() => _shadow = transform.Find("GroundShadow");

        public void OnSpawn(in PlannedItem item)
        {
            if (_shadow) _shadow.gameObject.SetActive(true);
            arrival = item.arrival;
            baseY = item.y;
            extra = item.extra;
            consumed = phased = targeted = false;
            _phase = (item.arrival * 1.37f) % 6.283f;
            _roll = pull = 0f;
            _knocked = passed = announced = false;
            _bounce = -1f;
            closestGap = float.MaxValue;
            Offset = Vector3.zero;
            if (spinner) spinner.localRotation = Quaternion.Euler(0f, kind == TrackItemKind.Coin ? 0f : _phase * 57.3f, 0f);
            if (bobber) bobber.localPosition = Vector3.zero;
        }

        /// <summary>Crash: the obstacle is flung up and away, tumbling, and bounces on the road.</summary>
        /// <param name="aside">Speed away from the camera, to clear the road in front of him.</param>
        public void Knock(float speed, float aside = 0.9f)
        {
            _knocked = true;
            _knockVelocity = new Vector3(3.2f + speed * 0.3f, 4.6f, aside);
            _knockSpin = -330f;
            _knockAngle = 0f;
            _knockPos = Vector3.zero;
            if (_shadow) _shadow.gameObject.SetActive(false);
        }

        /// <summary>A playful squash and hop after the character has jumped over it.</summary>
        public void Bounce() { if (!_knocked) _bounce = 0f; }

        void AnimateReactions(float dt)
        {
            if (_knocked)
            {
                _knockVelocity.y -= 17f * dt;
                Vector3 centre = Spec.Hitbox.center;
                float floor = 0.3f - centre.y;
                _knockPos += _knockVelocity * dt;
                if (_knockPos.y < floor && _knockVelocity.y < 0f)
                {
                    _knockPos.y = floor;
                    _knockVelocity = new Vector3(_knockVelocity.x * 0.55f, -_knockVelocity.y * 0.4f, _knockVelocity.z * 0.5f);
                    _knockSpin *= 0.4f;
                    if (_knockVelocity.y < 0.6f) { _knockVelocity = Vector3.zero; _knockSpin = 0f; }
                }
                _knockAngle += _knockSpin * dt;
                var spin = Quaternion.Euler(0f, 0f, _knockAngle);
                transform.localRotation = spin;
                Offset = _knockPos + centre - spin * centre; // tumble around the middle
            }
            else if (_bounce >= 0f)
            {
                _bounce += dt / 0.45f;
                if (_bounce >= 1f) { _bounce = -1f; transform.localScale = Vector3.one; return; }
                float s = 1f + Mathf.Sin(_bounce * Mathf.PI * 3f) * 0.16f * (1f - _bounce);
                transform.localScale = new Vector3(2f - s, s, 2f - s);
            }
        }

        /// <param name="dt">Delta time.</param>
        /// <param name="travelled">Metres this object moved towards the rex this frame.</param>
        public void Animate(float dt, float travelled)
        {
            _phase += dt;
            AnimateReactions(dt);
            switch (kind)
            {
                case TrackItemKind.Coin: break; // money bags only glide past: there are many, and any motion of their own tires the eyes

                case TrackItemKind.Gem:
                case TrackItemKind.Cash:
                case TrackItemKind.GoldBar:
                case TrackItemKind.Crown:
                case TrackItemKind.Star:
                case TrackItemKind.Gun:
                case TrackItemKind.Magnet:
                case TrackItemKind.Hoverboard:
                    if (spinner) spinner.localRotation = Quaternion.Euler(0f, _phase * 60f, 0f);
                    if (bobber) bobber.localPosition = new Vector3(0f, Mathf.Sin(_phase * 1.8f) * 0.03f, 0f);
                    break;

                case TrackItemKind.Boulder:
                    if (roller)
                    {
                        // Rolling left: counter-clockwise as seen from the camera (+Z rotation).
                        _roll += travelled / TrackCatalog.BoulderR * Mathf.Rad2Deg;
                        roller.localRotation = Quaternion.Euler(0f, 0f, _roll);
                    }
                    break;

                case TrackItemKind.GliderLow:
                case TrackItemKind.GliderHigh:
                    if (rotor) rotor.localRotation = Quaternion.Euler(0f, _phase * 1500f, 0f);
                    if (!wingNear)
                    {
                        // Drones, helicopters and paper planes sway instead of flapping.
                        if (bobber)
                        {
                            bobber.localPosition = new Vector3(0f, Mathf.Sin(_phase * 5f) * 0.05f, 0f);
                            bobber.localRotation = Quaternion.Euler(Mathf.Sin(_phase * 3.1f) * 9f, 0f, Mathf.Cos(_phase * 5f) * 4f);
                        }
                        break;
                    }
                    float flap = Mathf.Sin(_phase * 11f);
                    if (wingNear) wingNear.localRotation = Quaternion.Euler(-flap * 38f, 0f, 0f);
                    if (wingFar) wingFar.localRotation = Quaternion.Euler(flap * 38f, 0f, 0f);
                    if (bobber) bobber.localPosition = new Vector3(0f, -flap * 0.05f, 0f);
                    break;
            }
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            var s = Spec.Hitbox;
            var p = transform.position;
            Gizmos.color = Spec.IsObstacle ? Color.red : Color.yellow;
            if (s.type == ShapeType.Box)
                Gizmos.DrawWireCube(p + (Vector3)s.center, new Vector3(s.halfSize.x * 2f, s.halfSize.y * 2f, 0.6f));
            else
                Gizmos.DrawWireSphere(p + (Vector3)s.center, s.radius);
        }
#endif
    }
}
