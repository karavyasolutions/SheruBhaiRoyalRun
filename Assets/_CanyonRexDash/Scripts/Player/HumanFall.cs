using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// What happens after a crash, as one continuous movement: the jolt, arms flying up, the drop on
    /// to his seat, a roll back with the feet in the air, then he settles propped on one hand with an
    /// arm over his knee. Pure curves over the time since the hit; starts from whatever pose he was in.
    /// </summary>
    public static class HumanFall
    {
        /// <summary>The seat meets the road at this time.</summary>
        public const float SeatTime = 0.46f;
        /// <summary>While he is still high above the road the movement waits here, arms and legs flailing.</summary>
        public const float AirborneUntil = 0.36f;
        public const float SettledTime = 1.25f;
        public const int Channels = 17;
        const float SeatedLift = -0.534f, Gravity = 12f, BounceSpeed = 0.85f;

        // Channels: body pitch (+ = back), chest pitch, head, arm L/R (+ = forward), arm out L/R,
        // elbow L/R, hip/knee/ankle L, hip/knee/ankle R, body turn, head turn (+ = to the camera).
        static readonly float[] Times = { 0f, 0.1f, 0.26f, 0.46f, 0.66f, 0.95f, SettledTime };
        static readonly float[][] Keys =
        {
            null, // the pose at the moment of the hit
            new[] {  2f, -20f, -14f,  46f, 30f, 18f, 22f, 52f, 60f, 34f, 46f,  0f, -4f, 36f, -6f,  0f,  0f },
            new[] { 22f,   6f, -10f, 104f, 80f, 40f, 44f, 30f, 38f, 66f, 58f,  4f, 46f, 40f,  6f,  4f,  4f },
            new[] { 30f, -10f, -14f, -48f, 58f, 30f, 38f, 26f, 34f, 66f, 26f,  0f, 62f, 24f,  0f,  8f,  6f },
            new[] { 40f,   2f,   4f, -106f, 60f, 18f, 30f, 12f, 24f, 74f, 26f, -8f, 80f, 46f, -4f, 12f,  8f },
            new[] { 26f,   2f,   6f, -70f, 50f, 13f, 14f, 10f, 12f, 63f,  6f, -4f, 104f, 92f, -34f, 14f, 18f },
            new[] { 26f,   2f,   8f, -66f, 45f, 12f,  8f, 10f,  8f, 62f,  5f, -2f, 106f, 97f, -36f, 14f, 30f },
        };

        /// <summary>Fills <paramref name="pose"/> for a time since the hit, starting smoothly from <paramref name="from"/>.</summary>
        public static void Sample(float t, float[] from, float[] pose)
        {
            int last = Times.Length - 1, i = 0;
            t = Mathf.Clamp(t, 0f, Times[last]);
            while (i < last - 1 && t > Times[i + 1]) i++;
            float span = Times[i + 1] - Times[i], u = (t - Times[i]) / span;
            float u2 = u * u, u3 = u2 * u;
            for (int c = 0; c < Channels; c++)
            {
                float a = Key(i, c, from), b = Key(i + 1, c, from);
                pose[c] = (2f * u3 - 3f * u2 + 1f) * a + (u3 - 2f * u2 + u) * span * Slope(i, c, from)
                        + (3f * u2 - 2f * u3) * b + (u3 - u2) * span * Slope(i + 1, c, from);
            }
        }

        static float Key(int i, int c, float[] from) => i == 0 ? from[c] : Keys[i][c];

        /// <summary>Speed through a key: none at the ends and at turning points, so nothing overshoots.</summary>
        static float Slope(int i, int c, float[] from)
        {
            if (i == 0 || i == Times.Length - 1) return 0f;
            float a = (Key(i, c, from) - Key(i - 1, c, from)) / (Times[i] - Times[i - 1]), b = (Key(i + 1, c, from) - Key(i, c, from)) / (Times[i + 1] - Times[i]);
            return a * b <= 0f ? 0f : 2f * a * b / (a + b);
        }

        /// <summary>Height of the hips: a small hop off the obstacle, the drop, one soft bounce.</summary>
        public static float Lift(float t, float startLift)
        {
            float h0 = startLift - SeatedLift;
            if (t < SeatTime)
            {
                float v = (0.5f * Gravity * SeatTime * SeatTime - h0) / SeatTime;
                return SeatedLift + h0 + v * t - 0.5f * Gravity * t * t;
            }
            t -= SeatTime;
            return SeatedLift + Mathf.Max(0f, BounceSpeed * t - 0.5f * Gravity * t * t);
        }
    }
}
