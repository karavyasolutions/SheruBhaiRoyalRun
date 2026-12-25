using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Takeoff dust, landing dust and a light airborne trail. All bursts are emitted from
    /// pre-built world-space ParticleSystems via Emit(), so nothing is instantiated at runtime.
    /// Particles drift backwards at a fraction of the world speed so they read as left behind.
    /// </summary>
    public sealed class RexDustFx : MonoBehaviour
    {
        public ParticleSystem dust;
        public ParticleSystem trail;
        public Transform trailAnchor;
        [Tooltip("Airborne trail particles per second.")]
        public float trailRate = 28f;
        public Color dustColor = new Color(0.97f, 0.87f, 0.69f, 0.9f);
        public Color trailColor = new Color(1f, 1f, 1f, 0.55f);
        [Tooltip("Airborne trail cycles through the rainbow instead of using trailColor.")]
        public bool rainbowTrail = true;

        ParticleSystem.EmitParams _p;
        float _trailAccumulator;

        public void EmitTakeoff(Vector3 feet, float worldSpeed)
        {
            Burst(feet, 8, worldSpeed, 0.6f, 1.6f, 0.32f, 0.55f);
        }

        /// <param name="impact01">0 = soft, 1 = hard landing.</param>
        public void EmitLanding(Vector3 feet, float worldSpeed, float impact01)
        {
            int count = Mathf.RoundToInt(Mathf.Lerp(6f, 12f, impact01));
            Burst(feet, count, worldSpeed, 1.2f, 2.8f, 0.38f, Mathf.Lerp(0.55f, 0.8f, impact01));
        }

        /// <summary>Call every frame while airborne.</summary>
        public void TickTrail(float dt, float worldSpeed)
        {
            if (!trail || !trailAnchor) return;
            _trailAccumulator += trailRate * dt;
            while (_trailAccumulator >= 1f)
            {
                _trailAccumulator -= 1f;
                _p = default;
                _p.position = trailAnchor.position + new Vector3(0f, Random.Range(-0.08f, 0.08f), Random.Range(-0.08f, 0.08f));
                _p.velocity = new Vector3(-worldSpeed * 0.9f, Random.Range(-0.2f, 0.2f), Random.Range(-0.2f, 0.2f));
                if (rainbowTrail)
                {
                    _p.startSize = Random.Range(0.16f, 0.26f);
                    _p.startLifetime = Random.Range(0.32f, 0.42f);
                    var c = Color.HSVToRGB(Mathf.Repeat(Time.time * 1.6f, 1f), 0.65f, 1f);
                    c.a = 0.9f;
                    _p.startColor = c;
                }
                else
                {
                    _p.startSize = Random.Range(0.08f, 0.16f);
                    _p.startLifetime = Random.Range(0.22f, 0.32f);
                    _p.startColor = trailColor;
                }
                trail.Emit(_p, 1);
            }
        }

        public void ResetTrail() => _trailAccumulator = 0f;

        void Burst(Vector3 origin, int count, float worldSpeed, float minSpeed, float maxSpeed,
            float minSize, float maxSize)
        {
            if (!dust) return;
            for (int i = 0; i < count; i++)
            {
                // Fan out sideways across the road (z is screen-horizontal in the chase view).
                float side = Random.value < 0.5f ? -1f : 1f;
                float speed = Random.Range(minSpeed, maxSpeed);
                _p = default;
                _p.position = origin + new Vector3(Random.Range(-0.2f, 0.2f), 0.05f, Random.Range(-0.25f, 0.25f));
                _p.velocity = new Vector3(Random.Range(-0.6f, 0.6f) - worldSpeed * 0.35f, Random.Range(0.3f, 1.2f), side * speed);
                _p.startSize = Random.Range(minSize, maxSize);
                _p.startLifetime = Random.Range(0.35f, 0.6f);
                _p.startColor = dustColor;
                _p.rotation = Random.Range(0f, 360f);
                dust.Emit(_p, 1);
            }
        }
    }
}
