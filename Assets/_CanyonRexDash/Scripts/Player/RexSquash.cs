using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Volume-preserving squash &amp; stretch on the character's visual root (pivot at the feet,
    /// so the feet stay planted). A damped spring on the Y scale, plus a velocity-based stretch
    /// while airborne. Works for both the placeholder and an imported rigged model.
    /// </summary>
    public sealed class RexSquash : MonoBehaviour
    {
        [Min(1f)] public float springStiffness = 320f;
        [Min(0f)] public float springDamping = 16f;
        [Tooltip("Y stretch per m/s of vertical speed while airborne.")]
        public float airStretchPerSpeed = 0.008f;
        public float maxAirStretch = 0.12f;
        [Tooltip("Overall strength: 1 = cartoon, 0 = rigid.")]
        [Range(0f, 1f)] public float amount = 1f;

        float _value = 1f;     // spring state (y scale)
        float _velocity;
        float _airStretch;
        Vector3 _baseScale = Vector3.one;

        void Awake() => _baseScale = transform.localScale;

        /// <summary>Instant squash, then spring overshoot: reads as anticipation → stretch in ~3 frames.</summary>
        public void JumpTakeoff()
        {
            _value = 0.86f;
            _velocity = 9f;
        }

        /// <param name="impact01">0 = soft touchdown, 1 = hardest landing.</param>
        public void Land(float impact01)
        {
            _value = Mathf.Min(_value, 1f);
            _velocity = -Mathf.Lerp(4f, 8f, impact01);
        }

        public void Hit()
        {
            _value = 0.8f;
            _velocity = 6f;
        }

        public void SetAirborneVelocity(float verticalVelocity, bool grounded)
        {
            _airStretch = grounded ? 0f : Mathf.Clamp(verticalVelocity * airStretchPerSpeed, -maxAirStretch * 0.5f, maxAirStretch);
        }

        public void ResetScale()
        {
            _value = 1f;
            _velocity = 0f;
            _airStretch = 0f;
            transform.localScale = _baseScale;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(FrameStep.Delta, 1f / 30f); // stability on frame spikes
            float accel = -springStiffness * (_value - 1f) - springDamping * _velocity;
            _velocity += accel * dt;
            _value += _velocity * dt;

            float y = Mathf.Lerp(1f, Mathf.Clamp(_value + _airStretch, 0.6f, 1.4f), amount);
            float xz = 1f / Mathf.Sqrt(y);
            transform.localScale = new Vector3(_baseScale.x * xz, _baseScale.y * y, _baseScale.z * xz);
        }
    }
}
