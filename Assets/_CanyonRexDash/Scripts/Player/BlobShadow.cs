using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Soft contact shadow pinned to the ground under the character. Shrinks and fades as the
    /// character rises so jump height reads clearly.
    /// </summary>
    public sealed class BlobShadow : MonoBehaviour
    {
        public Renderer shadowRenderer;
        [Tooltip("Offset above the road surface.")]
        public float groundY = 0.02f;
        [Tooltip("Height at which the shadow reaches its smallest/faintest.")]
        [Min(0.1f)] public float fadeHeight = 2.6f;
        public float groundedScale = 1f;
        public float airScale = 0.45f;
        [Range(0f, 1f)] public float groundedAlpha = 0.55f;
        [Range(0f, 1f)] public float airAlpha = 0.18f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock _block;
        Color _baseColor = Color.black;
        Vector3 _baseScale;

        void Awake()
        {
            if (!shadowRenderer) shadowRenderer = GetComponent<Renderer>();
            _block = new MaterialPropertyBlock();
            _baseScale = transform.localScale;
            var mat = shadowRenderer ? shadowRenderer.sharedMaterial : null;
            if (mat && mat.HasProperty(BaseColorId)) _baseColor = mat.GetColor(BaseColorId);
        }

        /// <param name="height">Character height above the ground, metres.</param>
        public void SetHeight(float height)
        {
            float t = Mathf.Clamp01(height / fadeHeight);
            t = t * (2f - t); // ease-out: shrinks quickly at takeoff
            // Pinned to the road under the rex (the rex root sits at road height + jump height).
            var p = transform.localPosition;
            transform.localPosition = new Vector3(p.x, groundY - height, p.z);
            transform.localScale = _baseScale * Mathf.Lerp(groundedScale, airScale, t);

            if (!shadowRenderer) return;
            shadowRenderer.GetPropertyBlock(_block);
            var c = _baseColor;
            c.a = Mathf.Lerp(groundedAlpha, airAlpha, t);
            _block.SetColor(BaseColorId, c);
            shadowRenderer.SetPropertyBlock(_block);
        }
    }
}
