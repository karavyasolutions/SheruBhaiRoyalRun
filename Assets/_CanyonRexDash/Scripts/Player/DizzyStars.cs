using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>Gold stars that circle above his head, like a halo, after a fall. They pop in one by one as he lands and stay until the next run.</summary>
    [DefaultExecutionOrder(20)] // after the pose of this frame
    public sealed class DizzyStars : MonoBehaviour
    {
        public HumanRunAnimator human;
        public Transform head;
        public Transform ring;
        public Transform[] stars;
        public float radius = 0.34f;
        [Tooltip("From the neck joint to the middle of the head.")]
        public float headCentre = 0.3f;
        [Tooltip("How far above the middle of the head the ring floats, straight up.")]
        public float height = 0.47f;
        public float degreesPerSecond = 210f;
        [Tooltip("Seconds after the hit.")]
        public float startAt = 0.5f;

        float _angle;

        void LateUpdate() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            float t = human.FallTime - startAt;
            if (t <= 0f) { if (ring.gameObject.activeSelf) ring.gameObject.SetActive(false); return; }
            if (!ring.gameObject.activeSelf) { ring.gameObject.SetActive(true); _angle = 0f; }
            // Fast at first, then an easy swirl.
            _angle += degreesPerSecond * (1f + 0.8f * Mathf.Exp(-t * 2.2f)) * dt;
            // The ring wobbles like a spinning coin and always floats level above him, however the head lies.
            var tilt = Quaternion.Euler(-13f + Mathf.Sin(t * 2.3f) * 6f, 0f, Mathf.Cos(t * 2.3f) * 6f);
            ring.SetPositionAndRotation(head.position + head.up * headCentre + Vector3.up * height, tilt);
            for (int i = 0; i < stars.Length; i++)
            {
                float a = (_angle + i * 360f / stars.Length) * Mathf.Deg2Rad, k = Mathf.Clamp01((t - i * 0.05f) / 0.3f);
                float pop = k <= 0f ? 0f : 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f); // grows past full size, then settles
                stars[i].localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a * 2f + t * 3f) * 0.07f, Mathf.Sin(a)) * radius * Mathf.Lerp(0.5f, 1f, k);
                stars[i].localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 4f + i) * 40f, t * 120f * (i % 2 == 0 ? 1f : -1f));
                stars[i].localScale = Vector3.one * Mathf.Max(0f, pop) * (i % 2 == 0 ? 1f : 0.72f);
            }
        }
    }
}
