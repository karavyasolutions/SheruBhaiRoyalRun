using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Code-driven motion for a person-shaped character facing +X. A real running cycle drives the
    /// legs; hips and chest twist against each other, the arms follow and the head stays level.
    /// Jumps are posed from the vertical speed. Every change passes through springs or eased
    /// weights, so nothing snaps, and the body height always follows the lowest foot.
    /// </summary>
    public sealed class HumanRunAnimator : MonoBehaviour, IRexAnimator
    {
        [Header("Rig (filled by SheruBuilder)")]
        public Transform visualRoot;
        public Transform body, chest, neck;
        public Transform armL, armR, elbowL, elbowR;
        public Transform legL, legR, kneeL, kneeR, ankleL, ankleR;
        [Tooltip("The finer joints, added by SheruRig.")]
        public Transform spine, shoulderL, shoulderR, handL, handR, toeL, toeR;

        [Header("Run")]
        [Tooltip("Steps per second at a standstill-to-jog and at top speed.")]
        public float slowStepHz = 3.55f;
        public float fastStepHz = 4.45f;
        [Tooltip("Height of the airborne moment in each step, metres.")]
        public float flight = 0.06f;

        const float JumpSpeed = 15f; // vertical speed that counts as a full push-off

        struct Upper
        {
            public float pitch, chestPitch, chestYaw, head;
            public float armL, armR, outL, outR, elbowL, elbowR; // out = away from the body
            public float roll, chestRoll; // hips and ribs tipping sideways

            public static Upper Lerp(in Upper a, in Upper b, float t) => new Upper
            {
                pitch = Mathf.Lerp(a.pitch, b.pitch, t), chestPitch = Mathf.Lerp(a.chestPitch, b.chestPitch, t),
                chestYaw = Mathf.Lerp(a.chestYaw, b.chestYaw, t), head = Mathf.Lerp(a.head, b.head, t),
                armL = Mathf.Lerp(a.armL, b.armL, t), armR = Mathf.Lerp(a.armR, b.armR, t),
                outL = Mathf.Lerp(a.outL, b.outL, t), outR = Mathf.Lerp(a.outR, b.outR, t),
                elbowL = Mathf.Lerp(a.elbowL, b.elbowL, t), elbowR = Mathf.Lerp(a.elbowR, b.elbowR, t),
                roll = Mathf.Lerp(a.roll, b.roll, t), chestRoll = Mathf.Lerp(a.chestRoll, b.chestRoll, t),
            };

            /// <summary>Through three poses one after another: gather, turn, open up again.</summary>
            public static Upper Through(in Upper a, in Upper b, in Upper c, float p) => Lerp(Lerp(a, b, Ease(0.1f, 0.36f, p)), c, Ease(0.58f, 0.84f, p));
        }

        static HumanGait.Leg Through(in HumanGait.Leg a, in HumanGait.Leg b, in HumanGait.Leg c, float p) =>
            HumanGait.Lerp(HumanGait.Lerp(a, b, Ease(0.1f, 0.36f, p)), c, Ease(0.58f, 0.84f, p));
        static float Ease(float from, float to, float x) => Mathf.SmoothStep(0f, 1f, (x - from) / (to - from));
        static HumanGait.Leg Bend(float hip, float knee, float ankle) => new HumanGait.Leg { hip = hip, knee = knee, ankle = ankle };

        /// <summary>Rises quickly to 1 at <paramref name="peak"/> seconds, then melts away.</summary>
        static float Swell(float t, float peak) { float x = t / peak; return x * Mathf.Exp(1f - x); }

        /// <summary>Critically damped follow: eases in as well as out.</summary>
        struct Spring
        {
            public float x, v;
            public float To(float target, float omega, float dt)
            {
                float e = Mathf.Exp(-omega * dt), d = x - target, k = (v + omega * d) * dt;
                v = (v - omega * k) * e;
                return x = target + (d + k) * e;
            }
        }

        /// <summary>Soft follow-through: gives way to a push, swings a little past and settles.</summary>
        struct Wobble
        {
            public float x, v;
            public float Settle(float stiffness, float damping, float dt)
            {
                v += (-stiffness * x - damping * v) * dt;
                return x += v * dt;
            }
        }

        // ---- the parts of the body that react to what the rest does
        Wobble _give, _shrug, _nod;       // waist folding, shoulders up and down, head
        Spring _chestLag, _wristL, _wristR, _kick; // the ribs follow the waist, the hands follow the forearms
        float _airTime = 10f, _grab = 1f, _grabHeight;
        bool _grabFar;
        float _lastRoll, _lastChestRoll, _lastChestYaw;

        /// <summary>Picked something up. A coin is felt as a small lift of head and shoulders; for a big prize a free hand reaches out and pulls it in.</summary>
        /// <param name="height">0 = at his waist, 1 = above his head.</param>
        public void Collect(bool big, float height)
        {
            if (_fall >= 0f) return;
            if (!big)
            {
                if (Mathf.Abs(_shrug.v) > 45f || Mathf.Abs(_shrug.x) > 2.5f) return; // a row of coins is one movement, not a shiver
                _nod.v += 48f; _shrug.v += 62f; _give.v += 36f;
                return;
            }
            _grabFar = _aim.x > 0.3f || _aimWant > 0f || _holdNearWant > 0f;
            _grab = 0f; _grabHeight = Mathf.Clamp01(height);
            _nod.v += 70f; _shrug.v += 60f;
        }

        Spring _run, _air, _rise, _lead, _cheer, _crouch, _speed;
        float _cycle, _time, _side = 1f, _lastVertical;
        bool _airborne;
        readonly float[] _pose = new float[HumanFall.Channels], _from = new float[HumanFall.Channels];
        float _fall = -1f, _fallLift, _lift, _headTurn;

        // ---- when one movement takes over from another at once, what he was doing fades out instead of being cut off
        const int Eased = 19;
        readonly Spring[] _carry = new Spring[Eased];
        readonly float[] _now = new float[Eased], _shown = new float[Eased], _pace = new float[Eased];
        bool _takeover, _takeoverNext, _hasShown; // Next: the change shows from the next frame on

        // ---- jump styles
        JumpStyle _stunt;
        float _stuntP;       // 0 take-off … 1 upright again
        // ---- aiming
        Spring _aim, _aimPitch;
        float _aimWant, _pitchWant, _recoil;

        // ---- hoverboard
        const float BoardTop = 0.17f; // how high the deck floats, in his own size
        Spring _ride;
        float _rideWant, _hop = 1f;
        Spring _reach;                                  // about to touch down: tail low, legs long
        float _landed = 10f, _landing, _carveSide = 1f; // seconds since he landed on the board, how hard, which way it swivels
        float _dip, _dipV;                              // the board sinks under him and springs back
        /// <summary>The board under his feet, in the space of his visual root.</summary>
        public Vector3 BoardPosition { get; private set; }
        public Quaternion BoardRotation { get; private set; } = Quaternion.identity;

        /// <summary>1 = standing on the hoverboard, 0 = running.</summary>
        public void Ride(float weight) => _rideWant = weight;

        /// <summary>The board is gone from under him: a short hop, then he runs on.</summary>
        public void HopOff() { _rideWant = 0f; _hop = 0f; _crouch.v += 5f; }

        /// <summary>The board hit something: he is thrown over it in one fast tucked flip and comes down running.</summary>
        public void Vault()
        {
            _rideWant = 0f; _vault = 0f; _hop = 1f; _jolt = 1f;
            _vaultSpins = _stunt == JumpStyle.Normal; // already turning over: that flip carries on
        }
        /// <summary>Length of the flip, seconds.</summary>
        public const float VaultSeconds = 0.56f;
        float _vault = 1f, _jolt; // _jolt: slammed forward against it, 1 at the moment of contact
        bool _vaultSpins;

        public bool StuntActive => _stunt != JumpStyle.Normal;

        /// <summary>Dresses up the jump that has just started. The turn is paced by the time left in the air, so he always lands upright.</summary>
        public void BeginStunt(JumpStyle style) { if (_vault < 1f && _vaultSpins) return; _stunt = style; _stuntP = 0f; }

        /// <param name="weight">1 = near arm raised, pointing the gun down the road; 0 = normal run.</param>
        /// <param name="pitch">Up or down towards the target, degrees.</param>
        public void Aim(float weight, float pitch) { _aimWant = weight; _pitchWant = pitch; }

        /// <summary>Holds something out in front of him: 1 = that arm raised. The far arm goes higher, so it is seen past his head.</summary>
        public void Hold(float near, float far) { _holdNearWant = near; _holdFarWant = far; }
        Spring _holdNear, _holdFar;
        float _holdNearWant, _holdFarWant;

        /// <summary>The gun kicks.</summary>
        public void Recoil() { _recoil = 1f; _give.v += 55f; _shrug.v += 60f; _nod.v += 30f; }

        /// <summary>After a crash: the moment he lands on the road.</summary>
        public event System.Action SeatHit;
        /// <summary>Seconds since the crash; negative while he is on his feet.</summary>
        public float FallTime => _fall;

        public void ResetPose()
        {
            _run = _air = _rise = _lead = _cheer = _crouch = _speed = default;
            _side = 1f; _lead.x = 1f;
            _cycle = 0f; _lastVertical = 0f; _airborne = false; _fall = -1f; _headTurn = 0f;
            _stunt = JumpStyle.Normal; _stuntP = 0f; _aim = _aimPitch = default; _aimWant = _pitchWant = _recoil = 0f;
            _takeover = _takeoverNext = _hasShown = false;
            _give = _shrug = _nod = default; _chestLag = _wristL = _wristR = _kick = default; _airTime = 10f; _grab = 1f; _settled = false; _lastRoll = _lastChestRoll = _lastChestYaw = 0f;
            _landed = 10f; _dip = _dipV = 0f; _reach = default;
            _holdNear = _holdFar = default; _holdNearWant = _holdFarWant = 0f;
            _ride = default; _rideWant = 0f; _hop = _vault = 1f; _jolt = 0f;
            Tick(new RexAnimContext(RexState.Idle, 0f, 0f, 0f, 0f, 0f));
        }

        public void OnStateChanged(RexState from, RexState to) { }

        public void Tick(in RexAnimContext c)
        {
            float dt = Mathf.Min(c.DeltaTime, 0.05f);
            _time += dt;
            if (_takeoverNext) { _takeoverNext = false; _takeover = true; }
            bool down = c.State == RexState.Hit || c.State == RexState.GameOver;
            bool airborne = c.Height > 0.001f && !down;

            if (airborne && !_airborne)
                _side = Mathf.Repeat(_cycle, 1f) < 0.5f ? -1f : 1f; // push off the standing leg, drive the other knee
            else if (airborne && c.VerticalVelocity > _lastVertical + 3f)
                _side = -_side; // second jump: the legs scissor
            if (airborne && (!_airborne || c.VerticalVelocity > _lastVertical + 3f)) { _airTime = 0f; _give.v -= 95f; _shrug.v += 120f; } // dips into the push, shoulders drive up
            _airTime += dt;
            if (!airborne && _airborne)
            {
                float hard = Mathf.Clamp01(-_lastVertical / 20f);
                _crouch.v += Mathf.Lerp(4.5f, 9.5f, hard); // the knees soak up the landing
                _give.v -= Mathf.Lerp(80f, 190f, hard); _shrug.v -= Mathf.Lerp(70f, 170f, hard); _nod.v -= Mathf.Lerp(30f, 90f, hard); // then waist, shoulders and head, each a little later
                _cycle = _side > 0f ? 0f : 0.5f; // the leading foot lands first
                _takeover = true;
                if (_rideWant > 0f)
                {
                    _landing = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(-_lastVertical / 18f));
                    _landed = 0f; _carveSide = -_carveSide; _dipV -= 2.9f * _landing;
                }
            }
            _airborne = airborne;
            _lastVertical = c.VerticalVelocity;

            float speed = _speed.To(c.RunSpeed01, 6f, dt);
            float run = Mathf.Clamp01(_run.To(!down && c.State != RexState.Idle && c.RunSpeed01 > 0.01f ? 1f : 0f, 9f, dt));
            float air = Mathf.Clamp01(_air.To(airborne ? 1f : 0f, airborne ? 22f : 30f, dt));
            float rise = _rise.To(airborne ? Mathf.Clamp(c.VerticalVelocity / JumpSpeed, -1f, 1f) : 0f, 20f, dt);
            float lead = _lead.To(_side, 13f, dt);
            float cheer = Mathf.Clamp01(_cheer.To(c.State == RexState.Victory && c.TimeInState < 0.9f ? 1f : 0f, 11f, dt));
            float crouch = Mathf.Max(0f, _crouch.To(0f, 15f, dt));

            _cycle = Mathf.Repeat(_cycle + dt * 0.5f * Mathf.Lerp(slowStepHz, fastStepHz, speed) * Mathf.Lerp(1f, 0.25f, air), 1f);

            // ---- standing
            float breathe = Mathf.Sin(_time * 1.7f);
            HumanGait.Leg l = new HumanGait.Leg { hip = 2f, knee = 4f, ankle = 2f }, r = new HumanGait.Leg { hip = 0f, knee = 3f, ankle = 3f };
            var up = new Upper { chestPitch = breathe * 0.8f, head = breathe * 0.6f, armL = 3f + breathe, armR = 4f - breathe * 0.6f, outL = 2f, outR = 2f, elbowL = 13f, elbowR = 16f };

            // ---- running
            float effort = Mathf.Lerp(0.96f, 1.08f, speed) * (1f + (Mathf.PerlinNoise(_time * 0.8f, 3f) - 0.5f) * 0.1f); // no two strides quite alike
            var runL = HumanGait.Run(_cycle); var runR = HumanGait.Run(_cycle + 0.5f);
            runL.hip *= effort; runR.hip *= effort;
            float w = _cycle * Mathf.PI * 2f, swing = Mathf.Cos(w + 0.75f); // +1 = left leg forward
            float late = Mathf.Cos(w + 0.3f);                                 // shoulders trail the hips
            float bounce = Mathf.Sin(w * 2f + 0.6f);
            var ru = new Upper
            {
                pitch = -8.5f - 3.5f * speed, chestPitch = -8.5f + bounce * 2.8f, chestYaw = 0f, head = -bounce * 1.1f,
                armL = -4f - late * 50f * effort, armR = -4f + late * 50f * effort,
                outL = 10f + late * 5f, outR = 10f - late * 5f, // in front of the body on the way forward, clear of it on the way back
                elbowL = 88f - Mathf.Cos(w - 0.15f) * 25f, elbowR = 88f + Mathf.Cos(w - 0.15f) * 25f,
            };
            float hipYaw = -10f * swing * run, chestYaw = 21f * late * run, sway = Mathf.Sin(w + 0.9f) * run;
            l = HumanGait.Lerp(l, runL, run); r = HumanGait.Lerp(r, runR, run);
            up = Upper.Lerp(up, ru, run);

            // ---- in the air: push off, tuck, reach for the ground
            float tuck = 1f - Mathf.Abs(rise);
            var front = new HumanGait.Leg { hip = 46f + rise * 16f + tuck * 8f, knee = 58f + rise * 36f + tuck * 12f, ankle = -4f };
            var back = new HumanGait.Leg { hip = -4f - rise * 21f, knee = 40f - rise * 22f + tuck * 30f, ankle = -20f - rise * 15f };
            float k = lead * 0.5f + 0.5f;
            l = HumanGait.Lerp(l, HumanGait.Lerp(back, front, k), air);
            r = HumanGait.Lerp(r, HumanGait.Lerp(front, back, k), air);
            float reach = Mathf.Max(0f, -rise), drive = Mathf.Max(0f, rise);
            var au = new Upper
            {
                pitch = -5f - drive * 10f - reach * 6f, chestPitch = 2f + drive * 10f - tuck * 9f - reach * 7f, head = rise * 4f, // leans into the leap, folds at the top, looks for the ground
                armL = 12f + drive * 16f - lead * (36f + rise * 18f), armR = 12f + drive * 16f + lead * (36f + rise * 18f),
                outL = 14f + tuck * 14f + reach * 22f, outR = 14f + tuck * 14f + reach * 22f,
                elbowL = 66f - lead * 12f - reach * 20f, elbowR = 66f + lead * 12f - reach * 20f,
                roll = lead * 3f * tuck, chestRoll = -lead * 5f * tuck,
            };
            up = Upper.Lerp(up, au, air);
            float calm = 1f - air;
            hipYaw = hipYaw * calm - 9f * lead * air; chestYaw = chestYaw * calm + 19f * lead * air; sway *= calm;

            // ---- landing gives at the knees and waist
            l.hip += crouch * 60f; r.hip += crouch * 60f; l.knee += crouch * 110f; r.knee += crouch * 110f; l.ankle += crouch * 45f; r.ankle += crouch * 45f;
            up.chestPitch -= crouch * 40f; up.head += crouch * 20f; up.outL += crouch * 30f; up.outR += crouch * 30f;

            // ---- milestone: one fist in the air
            up.armR = Mathf.Lerp(up.armR, 70f + Mathf.Sin(c.TimeInState * 13f) * 9f, cheer);
            up.elbowR = Mathf.Lerp(up.elbowR, 95f, cheer);

            // ---- jump styles: a full turn around the hips, tucked in the middle
            var turn = Quaternion.identity;
            float trick = 0f; // 1 = in the middle of a flip or roll
            float raise = 0f; // hips a little higher while he is upside down, so that his head clears what he jumps
            if (_stunt != JumpStyle.Normal)
            {
                if (down) _stuntP = Mathf.MoveTowards(_stuntP, _stuntP < 0.5f ? 0f : 1f, dt / 0.14f); // crashed: the shortest way upright
                else _stuntP += (1f - _stuntP) * Mathf.Clamp01(dt / Mathf.Max(airborne ? c.TimeToLand * 0.94f - 0.015f : 0.04f, 1e-4f));
                float p = Mathf.Clamp01(_stuntP), over = Mathf.Sin(p * Mathf.PI), ripple = Mathf.Sin(p * Mathf.PI * 2f);
                float tucked = Ease(0f, 0.24f, p) * (1f - Ease(0.84f, 1f, p)), twist = 0f;
                trick = tucked;
                float degrees = 360f * Mathf.Lerp(_stuntP, Mathf.SmoothStep(0f, 1f, _stuntP), 0.55f);
                raise = 0.13f * (1f - Mathf.Cos(degrees * Mathf.Deg2Rad));
                HumanGait.Leg tl, tr; Upper tu;
                switch (_stunt)
                {
                    case JumpStyle.SideRoll: // winds up, wraps the arms in to spin, throws them out to stop; ribs lead, hips and legs follow
                        tl = Through(Bend(36f, 58f, -16f), Bend(30f + ripple * 13f, 52f + ripple * 16f, -18f), Bend(42f, 44f, 0f), p);
                        tr = Through(Bend(-6f, 38f, -24f), Bend(14f - ripple * 13f, 42f - ripple * 12f, -22f), Bend(12f, 50f, -14f), p);
                        tu = Upper.Through(
                            new Upper { pitch = -8f, chestPitch = 4f, armL = 70f, armR = 36f, outL = 44f, outR = 30f, elbowL = 58f, elbowR = 64f },
                            new Upper { pitch = -5f, chestPitch = -11f, head = -5f, armL = 46f, armR = 52f, outL = 1f, outR = 1f, elbowL = 112f, elbowR = 116f },
                            new Upper { pitch = -6f, chestPitch = -3f, head = 3f, armL = 30f, armR = 8f, outL = 58f, outR = 52f, elbowL = 38f, elbowR = 44f }, p);
                        tu.chestRoll = 24f * over; tu.roll = -9f * over;
                        turn = Quaternion.Euler(degrees, 12f * over, -9f * over);
                        break;
                    case JumpStyle.CinematicFlip: // open and proud: arches back, one leg long, arms sweep wide
                        tl = Through(Bend(62f, 82f, -14f), Bend(78f, 92f, -16f), Bend(58f, 40f, 6f), p);
                        tr = Through(Bend(-20f, 24f, -32f), Bend(24f, 34f, -28f), Bend(6f, 40f, -16f), p);
                        tu = Upper.Through(
                            new Upper { pitch = -4f, chestPitch = 14f, head = 6f, armL = 138f, armR = 118f, outL = 30f, outR = 34f, elbowL = 22f, elbowR = 26f },
                            new Upper { pitch = -6f, chestPitch = -14f, head = -6f, armL = 24f, armR = -14f, outL = 62f, outR = 66f, elbowL = 28f, elbowR = 24f },
                            new Upper { pitch = -6f, chestPitch = 8f, head = 8f, armL = 66f, armR = 44f, outL = 62f, outR = 58f, elbowL = 24f, elbowR = 30f }, p);
                        tu.chestRoll = 7f * ripple; twist = 12f * ripple;
                        turn = Quaternion.Euler(5f * over, 13f * over, -degrees);
                        break;
                    default: // arms throw him over, a tight ball with a round back, then he opens to spot the ground
                        tl = Through(Bend(-14f, 30f, -30f), Bend(100f, 122f, -8f), Bend(54f, 40f, 6f), p);
                        tr = Through(Bend(10f, 46f, -24f), Bend(90f, 114f, -12f), Bend(26f, 48f, -8f), p);
                        tu = Upper.Through(
                            new Upper { pitch = -4f, chestPitch = 12f, head = 5f, armL = 126f, armR = 112f, outL = 14f, outR = 18f, elbowL = 38f, elbowR = 42f },
                            new Upper { pitch = -10f, chestPitch = -36f, head = -18f, armL = 60f, armR = 66f, outL = 12f, outR = 12f, elbowL = 82f, elbowR = 86f },
                            new Upper { pitch = -6f, chestPitch = 1f, head = 9f, armL = 34f, armR = -4f, outL = 46f, outR = 52f, elbowL = 36f, elbowR = 40f }, p);
                        tu.chestRoll = 5f * ripple; twist = 8f * ripple;
                        turn = Quaternion.Euler(3f * over, 7f * over, -degrees);
                        break;
                }
                if (!down)
                {
                    l = HumanGait.Lerp(l, tl, tucked); r = HumanGait.Lerp(r, tr, tucked); up = Upper.Lerp(up, tu, tucked);
                    hipYaw *= 1f - tucked; chestYaw = Mathf.Lerp(chestYaw, twist, tucked);
                }
                if (_stuntP >= 0.998f) _takeoverNext = true;
                if (_stuntP >= 0.998f || (down && _stuntP <= 0f)) { _stunt = JumpStyle.Normal; _stuntP = 0f; turn = Quaternion.identity; }
            }

            // ---- hoverboard: sideways on, knees soft, arms out for balance; legs stay on the deck in every trick
            float ride = Mathf.Clamp01(_ride.To(down ? 0f : _rideWant, 14f, dt));
            if (ride > 0.001f && !down)
            {
                // Landing: tail first, a deep surfer's crouch while the board gives, then up again with a swivel.
                float reaching = Mathf.Clamp01(_reach.To(airborne && c.VerticalVelocity < 0f ? 1f - Mathf.Clamp01(c.TimeToLand / 0.24f) : 0f, 20f, dt)) * (1f - trick);
                _landed += dt;
                float soak = Swell(_landed, 0.13f) * _landing * (1f - air), swivel = Swell(_landed, 0.2f) * _landing * (1f - air) * (1f - Mathf.Clamp01(_aim.x));
                _dipV += (-300f * _dip - 13f * _dipV) * dt; _dip = Mathf.Clamp(_dip + _dipV * dt, -0.13f, 0.07f);
                float carve = Mathf.Sin(_time * 2.3f), squat = crouch * 30f + tuck * air * 10f + soak * 30f - reaching * 9f;
                var fr = new HumanGait.Leg { hip = 50f + squat, knee = 58f + squat * 1.7f, ankle = 8f + squat * 0.7f };
                var bk = new HumanGait.Leg { hip = -4f + squat, knee = 50f + squat * 1.7f, ankle = 54f + squat * 0.7f };
                l = HumanGait.Lerp(l, fr, ride); r = HumanGait.Lerp(r, bk, ride);
                up.pitch = Mathf.Lerp(up.pitch, 0f, ride);
                up = Upper.Lerp(up, new Upper
                {
                    pitch = 0f, chestPitch = -9f + carve * 2f - soak * 24f + reaching * 5f, head = soak * 8f,
                    armL = 22f + carve * 5f + rise * 14f + soak * 34f, armR = -26f - carve * 5f - rise * 10f - soak * 30f,
                    outL = 58f + air * 18f - soak * 22f, outR = 62f + air * 16f + soak * 16f, elbowL = 34f - soak * 14f, elbowR = 30f - soak * 10f,
                }, ride * (1f - trick));
                float nose = rise * 13f * (1f - reaching) + reaching * 11f + carve * 1.2f + _dip * 45f;
                turn *= Quaternion.Euler((carve * 2.5f + swivel * 7f * _carveSide) * ride * (1f - trick), swivel * 24f * _carveSide * ride, nose * ride * (1f - trick));
                hipYaw = Mathf.Lerp(hipYaw, 34f, ride); chestYaw = Mathf.Lerp(chestYaw, 8f, ride); sway *= 1f - ride;
                raise += ride * (BoardTop + _dip + Mathf.Sin(_time * 3.4f) * 0.012f);
            }
            else { _landed = 10f; _dip = _dipV = 0f; _reach = default; }
            if (_hop < 1f && !down) { _hop = Mathf.Min(1f, _hop + dt / 0.42f); raise += Mathf.Sin(_hop * Mathf.PI) * 0.2f; }

            // ---- thrown over the obstacle: jolt, ball, open up, stomp
            float ball = 0f;
            _jolt = down ? 0f : Mathf.MoveTowards(_jolt, 0f, dt / 0.17f);
            if (down) _vault = 1f;
            else if (_vault < 1f)
            {
                _vault = Mathf.Min(1f, _vault + dt / VaultSeconds);
                float v = _vault;
                ball = Mathf.SmoothStep(0f, 1f, v / 0.2f) * Mathf.SmoothStep(0f, 1f, (1f - v) / 0.34f);
                var ballL = new HumanGait.Leg { hip = 104f, knee = 124f, ankle = -10f }; var ballR = new HumanGait.Leg { hip = 90f, knee = 112f, ankle = -14f };
                l = HumanGait.Lerp(l, ballL, ball); r = HumanGait.Lerp(r, ballR, ball);
                up = Upper.Lerp(up, new Upper { pitch = -8f, chestPitch = -28f, head = -14f, armL = 62f, armR = 70f, outL = 12f, outR = 12f, elbowL = 78f, elbowR = 84f }, ball);
                hipYaw *= 1f - ball; chestYaw *= 1f - ball;
                raise += 4f * v * (1f - v) * 1.05f;
                if (_vaultSpins) turn *= Quaternion.Euler(0f, 0f, -360f * Mathf.Lerp(v, Mathf.SmoothStep(0f, 1f, v), 0.6f)); // quick through the middle, soft at both ends
                up.pitch -= 24f * _jolt; up.chestPitch -= 26f * _jolt; up.head += 26f * _jolt; // the body goes on, the head whips back
                up.armL = Mathf.Lerp(up.armL, 118f, _jolt); up.armR = Mathf.Lerp(up.armR, 104f, _jolt); up.elbowL = Mathf.Lerp(up.elbowL, 24f, _jolt); up.elbowR = Mathf.Lerp(up.elbowR, 30f, _jolt);
                if (_vault >= 1f) { _crouch.v += 6.5f; _cycle = 0f; _takeoverNext = true; }
            }

            // ---- gun: the near arm points down the road while the rest of him keeps running
            float aim = Mathf.Clamp01(_aim.To(down ? 0f : _aimWant, 20f, dt)) * (1f - ball), aimPitch = _aimPitch.To(_pitchWant, 22f, dt);
            _recoil = Mathf.MoveTowards(_recoil, 0f, dt / 0.16f);
            if (aim > 0.001f && !down)
            {
                // The ribs square up behind the gun but keep a little of the running twist; HoldGun places the arms exactly.
                chestYaw = Mathf.Lerp(chestYaw, -hipYaw + 6f + chestYaw * 0.18f, aim);
                up.chestPitch = Mathf.Lerp(up.chestPitch, up.chestPitch * 0.8f - 1f + aimPitch * 0.12f, aim); up.head = Mathf.Lerp(up.head, up.head * 0.5f + aimPitch * 0.25f, aim);
                up.armL = Mathf.Lerp(up.armL, 58f, aim); up.outL = Mathf.Lerp(up.outL, 8f, aim); up.elbowL = Mathf.Lerp(up.elbowL, 48f, aim);
            }

            // ---- magnet: held out in front, with a little life in the arm
            float near = Mathf.Clamp01(_holdNear.To(down ? 0f : _holdNearWant, 16f, dt)) * (1f - ball), far = Mathf.Clamp01(_holdFar.To(down ? 0f : _holdFarWant, 16f, dt)) * (1f - ball);
            if (!down && near + far > 0.001f)
            {
                float bob = Mathf.Sin(_time * 5f) * 2.5f, lean = up.pitch + up.chestPitch;
                chestYaw = Mathf.Lerp(chestYaw, -hipYaw, Mathf.Max(near, far) * 0.8f);
                up.armL = Mathf.Lerp(up.armL, 66f + bob - lean, near); up.outL = Mathf.Lerp(up.outL, 6f, near); up.elbowL = Mathf.Lerp(up.elbowL, 32f, near);
                up.armR = Mathf.Lerp(up.armR, 110f + bob - lean, far); up.outR = Mathf.Lerp(up.outR, 6f, far); up.elbowR = Mathf.Lerp(up.elbowR, 24f, far);
            }

            // ---- a prize: reach out for it, close the hand, pull it in; the whole trunk goes along
            float clench = 0f;
            if (_grab < 1f && !down)
            {
                _grab = Mathf.Min(1f, _grab + dt / 0.58f);
                float busy = _grabFar ? far : Mathf.Max(near, aim);
                float g = Ease(0f, 0.3f, _grab) * (1f - Ease(0.62f, 1f, _grab)) * (1f - trick) * (1f - ball) * (1f - busy), pull = Ease(0.32f, 0.6f, _grab);
                float arm = Mathf.Lerp(68f + 52f * _grabHeight - (up.pitch + up.chestPitch) * 0.6f, 34f, pull), elbow = Mathf.Lerp(24f, 112f, pull), turnIn = Mathf.Lerp(17f, -7f, pull) * g;
                clench = 26f * pull * g;
                if (_grabFar) { up.armR = Mathf.Lerp(up.armR, arm, g); up.elbowR = Mathf.Lerp(up.elbowR, elbow, g); up.outR = Mathf.Lerp(up.outR, 6f, g); chestYaw += turnIn; }
                else { up.armL = Mathf.Lerp(up.armL, arm, g); up.elbowL = Mathf.Lerp(up.elbowL, elbow, g); up.outL = Mathf.Lerp(up.outL, 6f, g); chestYaw -= turnIn; }
                up.head += Mathf.Lerp(9f * _grabHeight, 2f, pull) * g; up.chestPitch += Mathf.Lerp(-5f + 9f * _grabHeight, 3f, pull) * g;
            }

            // ---- carry the last pose, and the speed it was moving at, over into the new movement
            if (down) { _takeover = false; _hasShown = false; }
            else
            {
                _now[0] = up.pitch; _now[1] = up.chestPitch; _now[2] = up.head; _now[3] = up.armL; _now[4] = up.armR; _now[5] = up.outL; _now[6] = up.outR; _now[7] = up.elbowL; _now[8] = up.elbowR;
                _now[9] = l.hip; _now[10] = l.knee; _now[11] = l.ankle; _now[12] = r.hip; _now[13] = r.knee; _now[14] = r.ankle; _now[15] = hipYaw; _now[16] = chestYaw; _now[17] = up.roll; _now[18] = up.chestRoll;
                for (int i = 0; i < Eased; i++)
                {
                    if (!_hasShown) _carry[i] = default;
                    else if (_takeover) { _carry[i].x = _shown[i] + _pace[i] * dt - _now[i]; _carry[i].v = _pace[i] * 0.85f; }
                    float value = _now[i] + (_takeover ? _carry[i].x : _carry[i].To(0f, 17f, dt));
                    if (dt > 1e-5f) { _pace[i] = _hasShown ? (value - _shown[i]) / dt : 0f; _shown[i] = value; }
                    _now[i] = value;
                }
                if (dt > 1e-5f) { _hasShown = true; _takeover = false; }
                up.pitch = _now[0]; up.chestPitch = _now[1]; up.head = _now[2]; up.armL = _now[3]; up.armR = _now[4]; up.outL = _now[5]; up.outR = _now[6]; up.elbowL = _now[7]; up.elbowR = _now[8];
                l.hip = _now[9]; l.knee = Mathf.Max(0f, _now[10]); l.ankle = _now[11]; r.hip = _now[12]; r.knee = Mathf.Max(0f, _now[13]); r.ankle = _now[14]; hipYaw = _now[15]; chestYaw = _now[16]; up.roll = _now[17]; up.chestRoll = _now[18];
            }

            // ---- crashed: one continuous fall that ends with him propped up on the road
            float fallen = 0f;
            if (down)
            {
                if (_fall < 0f) { _fall = 0f; _fallLift = _lift; for (int i = 0; i < _pose.Length; i++) _from[i] = _pose[i]; }
                float before = _fall;
                _fall += dt;
                if (c.Height > 0.05f) _fall = Mathf.Min(_fall, Mathf.Max(before, HumanFall.AirborneUntil));
                HumanFall.Sample(_fall, _from, _pose);
                fallen = Mathf.SmoothStep(0f, 1f, _fall / HumanFall.SettledTime);
                float calmDown = Mathf.SmoothStep(0f, 1f, (_fall - 1f) / 0.6f); // breathing, and a slow shake of the head
                float shake = Mathf.Sin((_fall - 1f) * 9f) * 13f * Mathf.Clamp01((_fall - 1f) * 4f) * Mathf.Exp(-Mathf.Max(0f, _fall - 1f) * 1.7f);
                up = new Upper
                {
                    pitch = _pose[0] + breathe * 0.6f * calmDown, chestPitch = _pose[1] + breathe * 1.2f * calmDown, head = _pose[2] - breathe * calmDown,
                    armL = _pose[3] - breathe * 1.4f * calmDown, armR = _pose[4], outL = _pose[5], outR = _pose[6], elbowL = _pose[7], elbowR = _pose[8],
                };
                l = new HumanGait.Leg { hip = _pose[9], knee = _pose[10], ankle = _pose[11] + Mathf.Sin(_time * 2.6f) * 7f * calmDown }; // the free foot taps the air
                r = new HumanGait.Leg { hip = _pose[12], knee = _pose[13], ankle = _pose[14] };
                hipYaw = _pose[15]; sway = 0f;
                float left = 1f - Mathf.SmoothStep(0f, 1f, _fall / 0.2f); // of the twist he was in
                chestYaw = _lastChestYaw * left; up.roll = _lastRoll * left; up.chestRoll = _lastChestRoll * left;
                _headTurn = _pose[16] + shake;
                if (before < HumanFall.SeatTime && _fall >= HumanFall.SeatTime) SeatHit?.Invoke();
            }
            else
            {
                _fall = -1f; _headTurn = 0f;
                _pose[0] = up.pitch; _pose[1] = up.chestPitch; _pose[2] = up.head; _pose[3] = up.armL; _pose[4] = up.armR; _pose[5] = up.outL; _pose[6] = up.outR;
                _pose[7] = up.elbowL; _pose[8] = up.elbowR; _pose[9] = l.hip; _pose[10] = l.knee; _pose[11] = l.ankle; _pose[12] = r.hip; _pose[13] = r.knee; _pose[14] = r.ankle;
                _pose[15] = hipYaw; _pose[16] = 0f;
                _lastChestYaw = chestYaw; _lastRoll = up.roll + sway * 3.6f; _lastChestRoll = up.chestRoll - sway * 5f;
            }

            // ---- apply
            float foot = toeL ? HumanGait.Ball : 0.15f;
            float lift = HumanGait.Ground(l, r, up.pitch, foot) * Mathf.Max(1f - air, ride) + HumanGait.Flight(_cycle) * flight * run * (1f - air) * (1f - ride);
            if (down) lift = Mathf.Max(HumanGait.Ground(l, r, up.pitch), HumanFall.Lift(_fall, _fallLift)); else _lift = lift;
            if (visualRoot) visualRoot.localPosition = new Vector3(-0.22f * fallen + 0.26f * _jolt, 0f, 0f);
            // ---- follow-through: the trunk, shoulders, head and hands are pushed around by the movement and settle after it
            float soft = Mathf.Min(dt, 1f / 40f), loose = down ? 0f : 1f;
            if (down) _give = _shrug = _nod = default;
            float give = Mathf.Clamp(_give.Settle(230f, 14f, soft), -13f, 9f), shrug = Mathf.Clamp(_shrug.Settle(260f, 15f, soft), -9f, 10f), nod = Mathf.Clamp(_nod.Settle(170f, 13f, soft), -9f, 9f);
            float bend = up.chestPitch + give;
            if (!_settled || down) _chestLag = new Spring { x = bend };
            float ribs = _chestLag.To(bend, 30f, dt);
            float foreL = up.armL + up.elbowL, foreR = up.armR + up.elbowR;
            if (!_settled) { _wristL = new Spring { x = foreL }; _wristR = new Spring { x = foreR }; }
            float flexL = Mathf.Clamp((_wristL.To(foreL, 17f, dt) - foreL) * 0.3f, -24f, 28f) * loose, flexR = Mathf.Clamp((_wristR.To(foreR, 17f, dt) - foreR) * 0.3f, -24f, 28f) * loose;
            flexL += 7f + (_grabFar ? 0f : clench) - near * 5f; flexR += 7f + (_grabFar ? clench : 0f) - far * 5f;
            _settled = true;

            body.localPosition = new Vector3(0f, 0.68f + lift + raise, sway * 0.018f);
            body.localRotation = turn * Quaternion.Euler(sway * 3.6f + up.roll, hipYaw, up.pitch);
            BoardRotation = turn;
            BoardPosition = body.localPosition - turn * new Vector3(0f, 0.68f + lift, 0f);
            // The back bends along its length: waist first, ribs a moment later.
            float side = up.chestRoll - sway * 5f;
            if (spine)
            {
                spine.localRotation = Quaternion.Euler(side * 0.45f, chestYaw * 0.4f, bend * 0.5f);
                chest.localRotation = Quaternion.Euler(side * 0.55f, chestYaw * 0.6f, ribs * 0.5f);
            }
            else chest.localRotation = Quaternion.Euler(side, chestYaw, bend);
            float headYaw = -(hipYaw + chestYaw) * 0.92f;
            neck.localRotation = Quaternion.Euler(sway * 0.8f - up.chestRoll * 0.35f, headYaw + _headTurn, up.head + nod - (up.pitch + bend) * Mathf.Lerp(0.65f, 0.8f, run));
            PoseArm(shoulderL, armL, elbowL, handL, up.armL, up.outL, up.elbowL, flexL, shrug, 1f);
            PoseArm(shoulderR, armR, elbowR, handR, up.armR, up.outR, up.elbowR, flexR, shrug, -1f);
            PoseLeg(legL, kneeL, ankleL, l, -hipYaw);
            PoseLeg(legR, kneeR, ankleR, r, -hipYaw);
            if (toeL)
            {
                float clear = down ? Mathf.Clamp01(1f - _fall * 6f) : 1f - ride;
                toeL.localRotation = Quaternion.Euler(0f, 0f, HumanGait.ToeBend(l, up.pitch, lift + c.Height) * clear);
                toeR.localRotation = Quaternion.Euler(0f, 0f, HumanGait.ToeBend(r, up.pitch, lift + c.Height) * clear);
            }
            float kick = _kick.To(_recoil * _recoil, 48f, dt) * 1.5f; // sharp, but still a movement and not a jump
            if (aim > 0.001f && !down && handL) HoldGun(turn, aim * (1f - trick), 1f - far, aimPitch, kick, bounce * run * (1f - air));
        }
        bool _settled;

        /// <summary>
        /// Both hands on the gun, whatever the rest of him does: it points down the road, the elbows find their own bend
        /// and the shoulders move with it.
        /// </summary>
        /// <param name="support">1 = the far hand steadies the grip, 0 = it is busy with something else.</param>
        void HoldGun(Quaternion turn, float weight, float support, float pitch, float kick, float bounce)
        {
            var ahead = visualRoot.rotation * turn;
            float size = visualRoot.lossyScale.y;
            var level = ahead * Quaternion.Euler(0f, 0f, pitch + kick * 11f);
            // Held in front of the breastbone with two hands, a little to the side and further out with one.
            var fist = chest.TransformPoint(new Vector3(0f, 0.15f, 0f))
                     + level * new Vector3(Mathf.Lerp(0.5f, 0.43f, support) - kick * 0.06f, -0.01f + bounce * 0.012f + kick * 0.015f, Mathf.Lerp(-0.17f, -0.1f, support)) * size;
            var near = level * Quaternion.Euler(0f, 0f, 90f); // the hand in line with the barrel
            Reach(armL, elbowL, handL, fist - near * new Vector3(-0.01f, -0.1f, 0.05f) * size, near, ahead * new Vector3(-0.25f, -1f, -0.4f), weight);
            if (support * weight < 0.001f) return;
            var far = level * Quaternion.Euler(0f, 24f, 0f) * Quaternion.Euler(0f, 0f, 82f);
            Reach(armR, elbowR, handR, fist + level * new Vector3(-0.012f, -0.04f, 0.045f) * size - far * new Vector3(-0.01f, -0.1f, -0.05f) * size, far, ahead * new Vector3(-0.2f, -1f, 0.5f), weight * support);
        }

        /// <summary>Two-bone reach: puts the wrist on a point, with the elbow bending towards <paramref name="pole"/>.</summary>
        static void Reach(Transform arm, Transform elbow, Transform hand, Vector3 wrist, Quaternion turn, Vector3 pole, float weight)
        {
            Quaternion arm0 = arm.rotation, elbow0 = elbow.localRotation, hand0 = hand.localRotation;
            Vector3 from = arm.position, upper = elbow.position - from, to = wrist - from;
            float a = upper.magnitude, b = (hand.position - elbow.position).magnitude, d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.001f, (a + b) * 0.995f);
            var dir = to.normalized; var bow = Vector3.ProjectOnPlane(pole, dir).normalized;
            float cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            var joint = dir * (a * cos) + bow * (a * Mathf.Sqrt(1f - cos * cos));
            arm.rotation = Quaternion.FromToRotation(upper, joint) * arm0;
            elbow.rotation = Quaternion.FromToRotation(hand.position - elbow.position, from + dir * d - elbow.position) * elbow.rotation;
            hand.rotation = turn;
            if (weight >= 0.999f) return;
            Quaternion elbow1 = elbow.localRotation, hand1 = hand.localRotation;
            arm.rotation = Quaternion.Slerp(arm0, arm.rotation, weight);
            elbow.localRotation = Quaternion.Slerp(elbow0, elbow1, weight);
            hand.localRotation = Quaternion.Slerp(hand0, hand1, weight);
        }

        static void PoseArm(Transform shoulder, Transform arm, Transform elbow, Transform hand, float swing, float outward, float bend, float flex, float shrug, float side)
        {
            var aim = Quaternion.Euler(outward * side, 0f, swing);
            if (shoulder)
            {
                // The collar bone carries the arm: up when it is raised, forward and back with the swing.
                float raised = Mathf.SmoothStep(0f, 1f, (Mathf.Max(swing, outward) - 40f) / 100f);
                shoulder.localRotation = Quaternion.Euler((shrug + raised * 22f) * side, -side * Mathf.Clamp(swing * 0.17f, -10f, 13f), 0f);
                aim = Quaternion.Inverse(shoulder.localRotation) * aim;
            }
            arm.localRotation = aim;
            // The hand comes in towards the chest as it swings forward.
            elbow.localRotation = Quaternion.Euler(0f, -side * Mathf.Clamp(10f + swing * 0.35f, 0f, 26f) * Mathf.Clamp01(bend / 60f), bend);
            if (hand) hand.localRotation = Quaternion.Euler(0f, 0f, flex);
        }

        static void PoseLeg(Transform hip, Transform knee, Transform ankle, in HumanGait.Leg leg, float straighten)
        {
            hip.localRotation = Quaternion.Euler(0f, straighten, leg.hip); // knees keep pointing down the road
            knee.localRotation = Quaternion.Euler(0f, 0f, -leg.knee);
            ankle.localRotation = Quaternion.Euler(0f, 0f, leg.ankle);
        }
    }
}
