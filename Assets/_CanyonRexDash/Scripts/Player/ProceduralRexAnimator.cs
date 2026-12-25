using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Code-driven animation for the segmented placeholder rex (no skeleton required).
    /// Side view: the rex faces +X; positive Z rotation swings a limb forward / tilts the nose up.
    ///
    /// Final pose = Lerp(smoothed static pose for the state, live gait pose, gait weight)
    ///            + additive layers (breathing, blink, victory wave, dizzy eyes).
    /// Static poses are smoothed, so state changes never snap; the gait is never smoothed,
    /// so the run cycle keeps its full amplitude.
    /// </summary>
    public sealed class ProceduralRexAnimator : MonoBehaviour, IRexAnimator
    {
        [Header("Rig (filled by the placeholder builder)")]
        public Transform visualRoot;
        public Transform body;
        public Transform torso;
        public Transform neck;
        public Transform legL, legR;
        public Transform armL, armR;
        [Tooltip("Optional: lower-leg pivots. Leave empty for one-piece legs.")]
        public Transform kneeL, kneeR;
        [Tooltip("Optional: forearm pivots.")]
        public Transform elbowL, elbowR;
        public Transform eyeL, eyeR;
        public Transform pupilL, pupilR;
        public SpringChain tailChain;
        public SpringChain scarfChain;

        [Header("Gait")]
        [Tooltip("Hip-to-sole length. Used to keep the planted foot on the ground during the stride.")]
        public float legLength = 0.48f;
        public float walkStepHz = 2.6f;
        public float sprintStepHz = 4.4f;
        public float strideDegrees = 38f;
        public float armSwingDegrees = 18f;
        [Tooltip("Knee flex of the leg swinging forward (only used when knees are assigned).")]
        public float kneeBendDegrees = 70f;

        [Header("Blending")]
        public float poseSharpness = 16f;
        public float gaitSharpness = 12f;
        public float toppleSharpness = 6f;

        struct Pose
        {
            public float bodyY, bodyPitch, legL, legR, armL, armR, neck, tail, visualX, visualY, visualRoll, kneeL, kneeR, elbowL, elbowR;

            public static Pose Lerp(in Pose a, in Pose b, float t)
            {
                Pose p;
                p.bodyY = Mathf.Lerp(a.bodyY, b.bodyY, t);
                p.bodyPitch = Mathf.Lerp(a.bodyPitch, b.bodyPitch, t);
                p.legL = Mathf.Lerp(a.legL, b.legL, t);
                p.legR = Mathf.Lerp(a.legR, b.legR, t);
                p.armL = Mathf.Lerp(a.armL, b.armL, t);
                p.armR = Mathf.Lerp(a.armR, b.armR, t);
                p.neck = Mathf.Lerp(a.neck, b.neck, t);
                p.tail = Mathf.Lerp(a.tail, b.tail, t);
                p.visualX = Mathf.Lerp(a.visualX, b.visualX, t);
                p.visualY = Mathf.Lerp(a.visualY, b.visualY, t);
                p.visualRoll = Mathf.Lerp(a.visualRoll, b.visualRoll, t);
                p.kneeL = Mathf.Lerp(a.kneeL, b.kneeL, t);
                p.kneeR = Mathf.Lerp(a.kneeR, b.kneeR, t);
                p.elbowL = Mathf.Lerp(a.elbowL, b.elbowL, t);
                p.elbowR = Mathf.Lerp(a.elbowR, b.elbowR, t);
                return p;
            }
        }

        Pose _static;
        float _gaitWeight;
        float _gaitPhase;
        float _time;
        float _blinkTimer;
        float _nextBlink = 2f;

        // Rest pose captured on Awake.
        Quaternion _bodyRest, _neckRest, _legLRest, _legRRest, _armLRest, _armRRest, _kneeLRest, _kneeRRest, _elbowLRest, _elbowRRest;
        Vector3 _bodyPosRest, _torsoScaleRest, _eyeScaleRest, _pupilLRest, _pupilRRest;
        bool _captured;

        void Awake() => Capture();

        void Capture()
        {
            if (_captured || !body) return;
            _bodyRest = body.localRotation;
            _bodyPosRest = body.localPosition;
            _neckRest = neck.localRotation;
            _legLRest = legL.localRotation;
            _legRRest = legR.localRotation;
            _armLRest = armL.localRotation;
            _armRRest = armR.localRotation;
            if (kneeL) _kneeLRest = kneeL.localRotation;
            if (kneeR) _kneeRRest = kneeR.localRotation;
            if (elbowL) _elbowLRest = elbowL.localRotation;
            if (elbowR) _elbowRRest = elbowR.localRotation;
            _torsoScaleRest = torso.localScale;
            _eyeScaleRest = eyeL.localScale;
            _pupilLRest = pupilL.localPosition;
            _pupilRRest = pupilR.localPosition;
            _captured = true;
        }

        public void ResetPose()
        {
            Capture();
            _static = default;
            _gaitWeight = 0f;
            _gaitPhase = 0f;
            Apply(default, 0f, 0f);
            if (tailChain) tailChain.Snap();
            if (scarfChain) scarfChain.Snap();
        }

        public void OnStateChanged(RexState from, RexState to)
        {
            if (to == RexState.Jump) _gaitPhase = 0f; // land on a fresh stride
        }

        public void Tick(in RexAnimContext c)
        {
            if (!_captured) Capture();
            float dt = c.DeltaTime;
            _time += dt;

            // 1) Static pose for the current state, smoothed.
            var target = StaticPose(c);
            float poseK = 1f - Mathf.Exp(-poseSharpness * dt);
            float rollK = 1f - Mathf.Exp(-toppleSharpness * dt);
            float roll = _static.visualRoll;
            _static = Pose.Lerp(_static, target, poseK);
            _static.visualRoll = Mathf.Lerp(roll, target.visualRoll, rollK);

            // 2) Gait layer.
            float gaitTarget = c.State switch
            {
                RexState.Run => 1f,
                RexState.Victory => 1f,
                RexState.Land => 0.35f,
                _ => 0f,
            };
            if (c.RunSpeed01 <= 0.01f) gaitTarget = 0f;
            _gaitWeight = Mathf.Lerp(_gaitWeight, gaitTarget, 1f - Mathf.Exp(-gaitSharpness * dt));

            float stepHz = Mathf.Lerp(walkStepHz, sprintStepHz, c.RunSpeed01);
            _gaitPhase += dt * stepHz * Mathf.PI; // one full sine cycle = two steps
            var gait = GaitPose(_gaitPhase);

            var pose = Pose.Lerp(_static, gait, _gaitWeight);

            // 3) Additive layers.
            if (c.State == RexState.Victory)
            {
                float t = c.TimeInState;
                float w = Mathf.Clamp01(t * 6f) * Mathf.Clamp01((1.2f - t) * 4f);
                pose.armL = Mathf.Lerp(pose.armL, 130f + Mathf.Sin(t * 20f) * 25f, w);
                pose.armR = Mathf.Lerp(pose.armR, 130f + Mathf.Sin(t * 20f + 1.6f) * 25f, w);
                pose.visualY += Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2.5f)) * 0.3f * w;
                pose.neck += 10f * w;
            }

            Apply(pose, c.RunSpeed01, c.VerticalVelocity);
            AnimateFace(c, dt);
        }

        Pose StaticPose(in RexAnimContext c)
        {
            Pose p = default;
            switch (c.State)
            {
                case RexState.Idle:
                    p.armL = p.armR = 4f; p.elbowL = p.elbowR = 14f;
                    p.tail = Mathf.Sin(_time * 0.45f * Mathf.PI * 2f) * 8f;
                    p.neck = Mathf.Sin(_time * 0.3f * Mathf.PI * 2f) * 3f;
                    break;
                case RexState.Run:
                case RexState.Victory:
                    p.bodyPitch = -8f;
                    break;
                case RexState.Jump:
                    p.legL = 50f; p.legR = -30f;
                    p.kneeL = -75f; p.kneeR = -40f;
                    p.armL = 70f; p.armR = -25f; p.elbowL = 60f; p.elbowR = 55f;
                    p.neck = 8f; p.bodyPitch = 6f;
                    p.tail = 14f;
                    break;
                case RexState.Fall:
                    p.legL = 22f; p.legR = -4f;
                    p.kneeL = -30f; p.kneeR = -18f;
                    p.armL = 45f; p.armR = 10f; p.elbowL = 50f; p.elbowR = 50f;
                    p.neck = -6f; p.bodyPitch = -10f;
                    p.tail = -16f;
                    break;
                case RexState.Land:
                    p.legL = 12f; p.legR = -12f;
                    p.bodyY = -0.08f; p.bodyPitch = -14f;
                    p.neck = -10f; p.tail = -8f;
                    p.armL = p.armR = 20f; p.elbowL = p.elbowR = 45f;
                    break;
                case RexState.Hit:
                    p.neck = 35f; p.bodyPitch = 18f;
                    p.armL = 70f; p.armR = 50f; p.elbowL = p.elbowR = 50f;
                    p.legL = 12f; p.legR = -12f;
                    p.tail = 12f;
                    p.visualX = -0.18f;
                    break;
                case RexState.GameOver:
                    // Dizzy sit-down: plops onto its bottom, legs splayed forward, head wobbling.
                    p.bodyY = -0.3f; p.bodyPitch = 16f;
                    p.visualRoll = 6f; p.visualX = -0.12f;
                    p.legL = 82f; p.legR = 70f;
                    p.kneeL = -8f; p.kneeR = -14f;
                    p.armL = 40f; p.armR = 55f; p.elbowL = p.elbowR = 30f;
                    p.neck = 6f + Mathf.Sin(_time * 4.5f) * 9f;
                    p.tail = 20f;
                    break;
            }
            return p;
        }

        Pose GaitPose(float phase)
        {
            Pose p = default;
            float s = Mathf.Sin(phase);
            p.legL = s * strideDegrees;
            p.legR = -s * strideDegrees;
            // Keep the planted foot on the ground: the hip drops by L(1 - cos θ) as the leg angles.
            float theta = Mathf.Abs(p.legL) * Mathf.Deg2Rad;
            p.bodyY = legLength * (Mathf.Cos(theta) - 1f) + 0.02f;
            p.bodyPitch = -8f + Mathf.Sin(phase * 2f) * 2f;
            p.armL = 2f - s * armSwingDegrees;
            p.armR = 2f + s * armSwingDegrees;
            p.elbowL = 78f - s * 16f; // bent like a sprinter
            p.elbowR = 78f + s * 16f;
            float swing = Mathf.Cos(phase); // > 0 while the left leg travels forward
            p.kneeL = -Mathf.Max(0f, swing) * kneeBendDegrees;
            p.kneeR = -Mathf.Max(0f, -swing) * kneeBendDegrees;
            p.neck = -Mathf.Sin(phase * 2f + 0.6f) * 5f;   // head counters the bob
            p.tail = Mathf.Sin(phase * 2f + 1.2f) * 7f - 4f;
            return p;
        }

        void Apply(in Pose p, float speed01, float verticalVelocity)
        {
            if (!_captured) return;
            visualRoot.localPosition = new Vector3(p.visualX, p.visualY, 0f);
            visualRoot.localRotation = Quaternion.Euler(0f, 0f, p.visualRoll);

            body.localPosition = _bodyPosRest + new Vector3(0f, p.bodyY, 0f);
            body.localRotation = _bodyRest * Quaternion.Euler(0f, 0f, p.bodyPitch);
            neck.localRotation = _neckRest * Quaternion.Euler(0f, 0f, p.neck);
            legL.localRotation = _legLRest * Quaternion.Euler(0f, 0f, p.legL);
            legR.localRotation = _legRRest * Quaternion.Euler(0f, 0f, p.legR);
            if (kneeL) kneeL.localRotation = _kneeLRest * Quaternion.Euler(0f, 0f, p.kneeL);
            if (kneeR) kneeR.localRotation = _kneeRRest * Quaternion.Euler(0f, 0f, p.kneeR);
            armL.localRotation = _armLRest * Quaternion.Euler(0f, 0f, p.armL);
            armR.localRotation = _armRRest * Quaternion.Euler(0f, 0f, p.armR);

            if (elbowL) elbowL.localRotation = _elbowLRest * Quaternion.Euler(0f, 0f, p.elbowL);
            if (elbowR) elbowR.localRotation = _elbowRRest * Quaternion.Euler(0f, 0f, p.elbowR);

            // Breathing on the torso only (squash/stretch owns the visual root's scale).
            float breathe = 1f + Mathf.Sin(_time * Mathf.PI * 2f * 0.55f) * 0.01f;
            torso.localScale = new Vector3(_torsoScaleRest.x * (2f - breathe), _torsoScaleRest.y * breathe, _torsoScaleRest.z);

            if (tailChain) tailChain.bendDegrees = p.tail;
            if (scarfChain)
            {
                // Scarf streams back with speed, flips with vertical motion, and flutters.
                float stream = -Mathf.Lerp(0f, 28f, speed01 * _gaitWeight);
                scarfChain.bendDegrees = stream + verticalVelocity * 2.2f + Mathf.Sin(_time * 15f) * 6f * (0.3f + speed01);
            }
        }

        void AnimateFace(in RexAnimContext c, float dt)
        {
            // Dizzy eyes on game over; otherwise blink every few seconds.
            if (c.State == RexState.GameOver)
            {
                float a = _time * 9f;
                var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.035f;
                pupilL.localPosition = _pupilLRest + o;
                pupilR.localPosition = _pupilRRest - o;
                eyeL.localScale = eyeR.localScale = _eyeScaleRest;
                return;
            }

            pupilL.localPosition = _pupilLRest;
            pupilR.localPosition = _pupilRRest;

            float blink = 1f;
            if (c.State == RexState.Hit)
            {
                blink = 0.15f; // squeezed shut on impact
            }
            else
            {
                _nextBlink -= dt;
                if (_nextBlink <= 0f) { _blinkTimer = 0.14f; _nextBlink = Random.Range(2.2f, 4.5f); }
                if (_blinkTimer > 0f)
                {
                    _blinkTimer -= dt;
                    float k = Mathf.Abs(_blinkTimer / 0.14f * 2f - 1f); // 1 → 0 → 1
                    blink = Mathf.Lerp(0.1f, 1f, k);
                }
            }
            var s = _eyeScaleRest;
            eyeL.localScale = eyeR.localScale = new Vector3(s.x, s.y * blink, s.z);
        }
    }
}
