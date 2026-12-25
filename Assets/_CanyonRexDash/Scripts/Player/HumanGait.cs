using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Joint curves of a person walking and running, over one full cycle of a leg (0 = foot strike),
    /// plus the sums that keep the soles on the ground. Angles in degrees: hip + = forward,
    /// knee + = bent, ankle + = toes up.
    /// </summary>
    public static class HumanGait
    {
        static readonly float[] RunHip = Waves(34, 27, 9, -13, -26, -17, 14, 46, 60, 51);
        static readonly float[] RunKnee = Waves(18, 35, 33, 20, 15, 62, 112, 114, 76, 32);
        static readonly float[] RunAnkle = Waves(2, 13, 13, -9, -30, -20, -5, 4, 7, 5);
        static readonly float[] WalkHip = Waves(26, 22, 13, 3, -7, -13, -3, 16, 28, 29);
        static readonly float[] WalkKnee = Waves(4, 16, 14, 7, 5, 12, 42, 60, 40, 10);
        static readonly float[] WalkAnkle = Waves(1, -4, 2, 6, 9, 5, -14, -4, 1, 3);

        // Sheru's proportions, metres.
        const float HipHeight = 0.664f, Thigh = 0.288f, Shin = 0.256f, SoleDrop = 0.115f, Heel = -0.055f, Toe = 0.15f, Seat = 0.13f;

        public struct Leg { public float hip, knee, ankle; }

        public static Leg Run(float cycle) => new Leg { hip = Sample(RunHip, cycle), knee = Sample(RunKnee, cycle), ankle = Sample(RunAnkle, cycle) };
        public static Leg Walk(float cycle) => new Leg { hip = Sample(WalkHip, cycle), knee = Sample(WalkKnee, cycle), ankle = Sample(WalkAnkle, cycle) };

        public static Leg Lerp(in Leg a, in Leg b, float t) => new Leg
        {
            hip = Mathf.LerpUnclamped(a.hip, b.hip, t), knee = Mathf.LerpUnclamped(a.knee, b.knee, t), ankle = Mathf.LerpUnclamped(a.ankle, b.ankle, t),
        };

        /// <summary>The short moment in each running step when both feet are off the ground (0–1).</summary>
        public static float Flight(float cycle)
        {
            float k = 0.5f - 0.5f * Mathf.Cos((cycle - 0.2f) * Mathf.PI * 4f);
            return k * k * k;
        }

        /// <summary>How far to move the body so the lowest part of the feet (or seat) just touches the ground.</summary>
        public static float Ground(in Leg l, in Leg r, float bodyPitch, float toe = Toe)
        {
            const float soft = 70f; // rounds the hand-over from one foot to the other
            float sum = 0f;
            void Add(float y) => sum += Mathf.Exp(-soft * y);
            void Foot(in Leg leg)
            {
                float a = (bodyPitch + leg.hip) * Mathf.Deg2Rad, b = a - leg.knee * Mathf.Deg2Rad, c = b + leg.ankle * Mathf.Deg2Rad;
                float ankle = HipHeight - Thigh * Mathf.Cos(a) - Shin * Mathf.Cos(b), drop = SoleDrop * Mathf.Cos(c), s = Mathf.Sin(c);
                Add(ankle - drop + Heel * s);
                Add(ankle - drop + toe * s);
            }
            Foot(l); Foot(r); Add(HipHeight - Seat);
            return Mathf.Log(sum) / soft - 0.0099f; // minus what two level soles add
        }

        /// <summary>Where the toes bend: with a toe joint the ball of the foot stays down while the heel comes up.</summary>
        public const float Ball = 0.095f;

        /// <summary>How far the toes bend up, degrees: they stay flat on the road while the foot rolls over them.</summary>
        public static float ToeBend(in Leg leg, float bodyPitch, float lift)
        {
            float a = (bodyPitch + leg.hip) * Mathf.Deg2Rad, b = a - leg.knee * Mathf.Deg2Rad, c = b + leg.ankle * Mathf.Deg2Rad;
            float height = HipHeight - Thigh * Mathf.Cos(a) - Shin * Mathf.Cos(b) - SoleDrop * Mathf.Cos(c) + Ball * Mathf.Sin(c) + lift;
            return Mathf.Clamp(-c * Mathf.Rad2Deg, 0f, 42f) * (1f - Mathf.SmoothStep(0f, 1f, height / 0.12f));
        }

        const int Fine = 512;

        /// <summary>
        /// The keys as a sum of a few pure waves, tabulated. Unlike a curve pieced together between keys its speed
        /// and acceleration never jump, which is what makes a limb look as if it had weight.
        /// </summary>
        static float[] Waves(params float[] keys)
        {
            int n = keys.Length;
            var table = new float[Fine + 1];
            for (int h = 0; h <= 4; h++)
            {
                float a = 0f, b = 0f;
                for (int i = 0; i < n; i++) { float w = 2f * Mathf.PI * h * i / n; a += keys[i] * Mathf.Cos(w); b += keys[i] * Mathf.Sin(w); }
                float scale = (h == 0 ? 1f : 2f) / n * (h == 4 ? 0.6f : 1f); // the fastest wave is only the corners of the keys
                for (int i = 0; i <= Fine; i++) { float w = 2f * Mathf.PI * h * i / Fine; table[i] += scale * (a * Mathf.Cos(w) + b * Mathf.Sin(w)); }
            }
            return table;
        }

        static float Sample(float[] table, float cycle)
        {
            float x = Mathf.Repeat(cycle, 1f) * Fine;
            int i = Mathf.Min((int)x, Fine - 1);
            return Mathf.LerpUnclamped(table[i], table[i + 1], x - i);
        }
    }
}
