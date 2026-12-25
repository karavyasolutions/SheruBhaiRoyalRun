using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Gameplay particle effects (Docs/VisualPlan.md §7). Each effect is a single pre-built,
    /// world-space ParticleSystem driven with Emit(), so a burst costs no allocations and no
    /// GameObjects. Velocities include the world scroll so bursts travel with the scenery.
    /// The camera chases along +X, so bursts spread in y-z (the screen plane).
    /// </summary>
    public sealed class GameFx : MonoBehaviour
    {
        [Tooltip("Rainbow stars for pickups and hits.")]
        public ParticleSystem sparkle;
        [Tooltip("Additive expanding ring for pickups (one particle per pickup).")]
        public ParticleSystem ring;
        [Tooltip("Small tumbling chunks for impacts.")]
        public ParticleSystem chips;
        [Tooltip("Gold coins that fly out of his pockets in a crash.")]
        public ParticleSystem coins;
        [Tooltip("Tumbling paper quads for milestones and records.")]
        public ParticleSystem confetti;
        public Color[] confettiColors = { Color.yellow, Color.cyan, Color.magenta, Color.white };
        [Tooltip("Mix of item colour and random rainbow hues for sparkles.")]
        [Range(0f, 1f)] public float rainbow = 0.6f;

        static Color Rainbow(float s = 0.6f) => Color.HSVToRGB(Random.value, s, 1f);

        ParticleSystem _puffs; // soft round clouds for fire and smoke

        void Awake()
        {
            // The dust under his feet has the soft round picture that fire and smoke need.
            var feet = FindAnyObjectByType<RexDustFx>(FindObjectsInactive.Include);
            if (sparkle && feet && feet.dust)
            {
                _puffs = Instantiate(sparkle, transform);
                _puffs.name = "Puffs";
                _puffs.GetComponent<ParticleSystemRenderer>().sharedMaterial = feet.dust.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            }
            if (chips) { var main = chips.main; main.maxParticles = Mathf.Max(main.maxParticles, 160); } // many things can break at once
        }

        void Puff(Vector3 position, Vector3 velocity, float size, float seconds, Color color)
        {
            _p = default;
            _p.position = position;
            _p.velocity = velocity;
            _p.startSize = size;
            _p.startLifetime = seconds;
            _p.rotation = Random.Range(0f, 360f);
            _p.startColor = color;
            _puffs.Emit(_p, 1);
        }

        ParticleSystem.EmitParams _p;

        /// <summary>A few small sparks in the item's own colour, for things collected many times a second.</summary>
        public void SoftPickup(Vector3 position, Color color, float worldSpeed)
        {
            if (!sparkle) return;
            for (int i = 0; i < 3; i++)
            {
                _p = default;
                _p.position = position;
                _p.velocity = new Vector3(-worldSpeed * 0.6f + (i - 1) * 0.7f, 1.1f + (i == 1 ? 0.5f : 0f), 0f);
                _p.startSize = 0.14f;
                _p.startLifetime = 0.35f;
                _p.startColor = color;
                sparkle.Emit(_p, 1);
            }
        }

        /// <param name="worldSpeed">Current scroll speed; the burst drifts left with the ground.</param>
        public void Pickup(Vector3 position, Color color, float worldSpeed, bool big)
        {
            if (sparkle)
            {
                int n = big ? 16 : 9;
                for (int i = 0; i < n; i++)
                {
                    var dir = Random.onUnitSphere;
                    dir.x *= 0.35f;
                    _p = default;
                    _p.position = position + dir * 0.1f;
                    _p.velocity = dir * Random.Range(1.8f, big ? 4.2f : 3.2f) + new Vector3(-worldSpeed, 0.8f, 0f);
                    _p.startSize = Random.Range(0.16f, big ? 0.38f : 0.28f);
                    _p.startLifetime = Random.Range(0.35f, 0.55f);
                    _p.rotation = Random.Range(0f, 360f);
                    _p.angularVelocity = Random.Range(-360f, 360f);
                    _p.startColor = Color.Lerp(color, Rainbow(), rainbow * Random.value + 0.2f);
                    sparkle.Emit(_p, 1);
                }
            }
            if (ring)
            {
                _p = default;
                _p.position = position;
                _p.velocity = new Vector3(-worldSpeed, 0f, 0f);
                _p.startSize = big ? 1.5f : 1.1f;
                _p.startLifetime = 0.28f;
                _p.startColor = color;
                ring.Emit(_p, 1);
            }
        }

        /// <summary>One wide ring: a power-up starts or ends.</summary>
        public void Shockwave(Vector3 position, Color color, float size)
        {
            if (!ring) return;
            _p = default;
            _p.position = position;
            _p.startSize = size;
            _p.startLifetime = 0.38f;
            _p.startColor = color;
            ring.Emit(_p, 1);
        }

        /// <summary>A small star that is left behind.</summary>
        public void Trail(Vector3 position, Color color, float worldSpeed)
        {
            if (!sparkle) return;
            _p = default;
            _p.position = position;
            _p.velocity = new Vector3(-worldSpeed * 0.7f, 0.3f, 0f);
            _p.startSize = Random.Range(0.14f, 0.24f);
            _p.startLifetime = 0.45f;
            _p.rotation = Random.Range(0f, 360f);
            _p.startColor = color;
            sparkle.Emit(_p, 1);
        }

        /// <summary>A handful of sparks flying out in the screen plane.</summary>
        public void Spark(Vector3 position, Color color, float worldSpeed, int count = 5)
        {
            if (!sparkle) return;
            for (int i = 0; i < count; i++)
            {
                float a = (i + Random.value) / count * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), Random.Range(-0.2f, 0.2f));
                _p = default;
                _p.position = position + dir * 0.1f;
                _p.velocity = dir * Random.Range(2.5f, 4.5f) - new Vector3(worldSpeed * 0.5f, 0f, 0f);
                _p.startSize = Random.Range(0.14f, 0.26f);
                _p.startLifetime = Random.Range(0.22f, 0.4f);
                _p.rotation = Random.Range(0f, 360f);
                _p.startColor = Color.Lerp(color, Color.white, Random.value * 0.5f);
                sparkle.Emit(_p, 1);
            }
        }

        /// <summary>An obstacle breaks into pieces of its own colour, all over its size.</summary>
        public void Shatter(Vector3 centre, Vector2 size, Color color, float worldSpeed)
        {
            Shockwave(centre, Color.Lerp(color, Color.white, 0.5f), Mathf.Max(size.x, size.y) * 1.8f);
            Spark(centre, Color.Lerp(color, Color.white, 0.4f), worldSpeed, 6);
            if (!chips) return;
            for (int i = 0; i < 16; i++)
            {
                var at = new Vector3(Random.Range(-0.5f, 0.5f) * size.x, Random.Range(-0.5f, 0.5f) * size.y, Random.Range(-0.3f, 0.3f));
                _p = default;
                _p.position = centre + at;
                _p.velocity = new Vector3(at.x * 3f + Random.Range(1f, 4f) - worldSpeed * 0.6f, at.y * 3f + Random.Range(2f, 5.5f), at.z * 6f);
                _p.startSize = Random.Range(0.1f, 0.26f);
                _p.startLifetime = Random.Range(0.45f, 0.75f);
                _p.rotation3D = Random.insideUnitSphere * 180f;
                _p.angularVelocity3D = Random.insideUnitSphere * 720f;
                _p.startColor = Color.Lerp(color, Random.value < 0.5f ? Color.white : Color.black, Random.Range(0f, 0.3f));
                chips.Emit(_p, 1);
            }
        }

        /// <summary>He runs through an obstacle with the star on: a flash, a fire ring and its pieces flying ahead of him.</summary>
        public void Blast(Vector3 centre, Vector2 size, Color color, float worldSpeed)
        {
            var fire = new Color(1f, 0.55f, 0.16f); var gold = new Color(1f, 0.86f, 0.42f);
            float big = Mathf.Max(size.x, size.y);
            if (_puffs)
            {
                var drift = new Vector3(-worldSpeed * 0.35f, 0f, 0f);
                for (int i = 0; i < 7; i++) // smoke, left behind
                {
                    var dir = Random.insideUnitSphere;
                    Puff(centre + new Vector3(dir.x * size.x, dir.y * size.y, 0.3f) * 0.6f, dir * 1.6f + drift + Vector3.up * 1.4f, Random.Range(1.1f, 1.9f), Random.Range(0.5f, 0.8f), new Color(0.24f, 0.21f, 0.22f, 0.5f));
                }
                for (int i = 0; i < 14; i++) // the fireball
                {
                    float a = (i + Random.value) / 14f * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), Random.Range(-0.3f, 0.1f));
                    var c = Color.Lerp(new Color(1f, 0.3f, 0.06f), gold, Random.value); c.a = 0.95f;
                    Puff(centre + dir * (0.3f * big), dir * Random.Range(2.5f, 5.5f) + drift, Random.Range(0.8f, 1.5f), Random.Range(0.24f, 0.42f), c);
                }
                Puff(centre + new Vector3(0f, 0f, -0.6f), drift, 2.4f + big, 0.16f, new Color(1f, 0.93f, 0.7f, 1f)); // flash
            }
            Shockwave(centre, fire, 3f + big * 1.6f);
            Shockwave(centre, gold, 2f + big);
            Spark(centre, fire, worldSpeed * 0.3f, 12);
            if (!chips) return;
            for (int i = 0; i < 26; i++)
            {
                var at = new Vector3(Random.Range(-0.5f, 0.5f) * size.x, Random.Range(-0.5f, 0.5f) * size.y, Random.Range(-0.3f, 0.3f));
                float angle = Random.Range(-0.1f, 0.85f) * Mathf.PI, force = Random.Range(4f, 9.5f);
                _p = default;
                _p.position = centre + at;
                _p.velocity = new Vector3(Mathf.Cos(angle) * force + 2f, Mathf.Sin(angle) * force + 1.5f, Random.Range(-3f, 3f));
                _p.startSize = Random.Range(0.12f, 0.38f);
                _p.startLifetime = Random.Range(0.45f, 0.85f);
                _p.rotation3D = Random.insideUnitSphere * 180f;
                _p.angularVelocity3D = Random.insideUnitSphere * 900f;
                _p.startColor = i % 5 == 0 ? fire : i % 7 == 0 ? gold : Color.Lerp(color, i % 2 == 0 ? Color.white : Color.black, Random.Range(0f, 0.3f));
                chips.Emit(_p, 1);
            }
        }

        /// <summary>An empty brass case jumps out of the gun.</summary>
        public void Casing(Vector3 position, float worldSpeed)
        {
            if (!chips) return;
            _p = default;
            _p.position = position;
            _p.velocity = new Vector3(Random.Range(-1.6f, -0.6f) - worldSpeed * 0.15f, Random.Range(2.6f, 3.6f), Random.Range(-1.2f, -0.4f));
            _p.startSize = 0.07f;
            _p.startLifetime = 0.5f;
            _p.rotation3D = Random.insideUnitSphere * 180f;
            _p.angularVelocity3D = Random.insideUnitSphere * 900f;
            _p.startColor = new Color(0.86f, 0.66f, 0.3f);
            chips.Emit(_p, 1);
        }

        /// <summary>A heavy blow: a white flash, two rings and big chunks flying everywhere.</summary>
        public void Smash(Vector3 position, Color a, Color b)
        {
            if (sparkle)
                for (int i = 0; i < 2; i++)
                {
                    _p = default;
                    _p.position = position + new Vector3(0f, 0f, -0.6f);
                    _p.startSize = i == 0 ? 4.6f : 3f;
                    _p.startLifetime = 0.09f + i * 0.05f;
                    _p.rotation = i * 45f + Random.Range(-10f, 10f);
                    _p.startColor = i == 0 ? Color.white : new Color(1f, 0.9f, 0.55f);
                    sparkle.Emit(_p, 1);
                }
            Shockwave(position, Color.white, 5.2f);
            Shockwave(position, a, 3.4f);
            Spark(position, new Color(1f, 0.85f, 0.4f), 0f, 18);
            if (!chips) return;
            for (int i = 0; i < 26; i++)
            {
                float angle = Random.Range(-0.35f, 1.15f) * Mathf.PI, force = Random.Range(4f, 10f);
                _p = default;
                _p.position = position + Random.insideUnitSphere * 0.35f;
                _p.velocity = new Vector3(Mathf.Cos(angle) * force, Mathf.Abs(Mathf.Sin(angle)) * force + 1f, Random.Range(-3f, 3f));
                _p.startSize = Random.Range(0.12f, 0.36f);
                _p.startLifetime = Random.Range(0.5f, 0.9f);
                _p.rotation3D = Random.insideUnitSphere * 180f;
                _p.angularVelocity3D = Random.insideUnitSphere * 900f;
                _p.startColor = Color.Lerp(i % 2 == 0 ? a : b, i % 3 == 0 ? Color.white : Color.black, Random.Range(0f, 0.25f));
                chips.Emit(_p, 1);
            }
        }

        public void Impact(Vector3 position, Color color, float worldSpeed)
        {
            // Cartoon "pow": a ring of big rainbow stars flying out in the screen plane.
            if (sparkle)
            {
                const int stars = 12;
                for (int i = 0; i < stars; i++)
                {
                    float a = (i + Random.Range(-0.2f, 0.2f)) / stars * Mathf.PI * 2f;
                    var dir = new Vector3(Random.Range(-0.3f, 0.1f), Mathf.Sin(a), Mathf.Cos(a));
                    _p = default;
                    _p.position = position + dir * 0.15f;
                    _p.velocity = dir * Random.Range(3f, 5f) - new Vector3(worldSpeed, 0f, 0f);
                    _p.startSize = Random.Range(0.35f, 0.6f);
                    _p.startLifetime = Random.Range(0.45f, 0.65f);
                    _p.rotation = Random.Range(0f, 360f);
                    _p.angularVelocity = Random.Range(-400f, 400f);
                    _p.startColor = Color.HSVToRGB((float)i / stars, 0.7f, 1f);
                    sparkle.Emit(_p, 1);
                }
            }
            if (ring)
            {
                _p = default;
                _p.position = position;
                _p.startSize = 2.2f;
                _p.startLifetime = 0.3f;
                _p.startColor = Color.white;
                ring.Emit(_p, 1);
            }
            if (!chips) return;
            for (int i = 0; i < 12; i++)
            {
                _p = default;
                _p.position = position + Random.insideUnitSphere * 0.2f;
                _p.velocity = new Vector3(Random.Range(-2f, 1f) - worldSpeed * 0.2f, Random.Range(2.5f, 6f), Random.Range(-3f, 3f));
                _p.startSize = Random.Range(0.07f, 0.16f);
                _p.startLifetime = Random.Range(0.5f, 0.8f);
                _p.rotation3D = Random.insideUnitSphere * 180f;
                _p.angularVelocity3D = Random.insideUnitSphere * 720f;
                _p.startColor = Color.Lerp(color, Color.white, Random.Range(0f, 0.25f));
                chips.Emit(_p, 1);
            }
        }

        /// <summary>Gold coins burst up in an arc and rain down around him.</summary>
        public void CoinSpill(Vector3 position, int count)
        {
            if (!coins) return;
            for (int i = 0; i < count; i++)
            {
                _p = default;
                _p.position = position + Random.insideUnitSphere * 0.25f;
                _p.velocity = new Vector3(Random.Range(-3.2f, 3.2f), Random.Range(4.5f, 8f), Random.Range(-1.6f, 1.2f));
                _p.startSize = Random.Range(0.42f, 0.62f);
                _p.startLifetime = Random.Range(0.75f, 1.05f);
                _p.rotation3D = Random.insideUnitSphere * 180f;
                _p.angularVelocity3D = Random.insideUnitSphere * 620f;
                _p.startColor = Color.white;
                coins.Emit(_p, 1);
            }
        }

        public void Confetti(Vector3 position, int count, float worldSpeed)
        {
            if (!confetti || confettiColors == null || confettiColors.Length == 0) return;
            for (int i = 0; i < count; i++)
            {
                _p = default;
                // Burst up and out to both sides of the screen, then flutter down.
                _p.position = position + new Vector3(Random.Range(-0.3f, 0.8f), Random.Range(0f, 0.5f), Random.Range(-0.5f, 0.5f));
                _p.velocity = new Vector3(Random.Range(-1f, 2f) - worldSpeed * 0.6f, Random.Range(3.5f, 7f), Random.Range(-3.5f, 3.5f));
                _p.startSize = Random.Range(0.18f, 0.3f);
                _p.startLifetime = Random.Range(1.2f, 1.8f);
                _p.rotation3D = Random.insideUnitSphere * 180f;
                _p.angularVelocity3D = Random.insideUnitSphere * 540f;
                _p.startColor = confettiColors[Random.Range(0, confettiColors.Length)];
                confetti.Emit(_p, 1);
            }
        }
    }
}
