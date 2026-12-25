using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Brief white flash on the character only (never full-screen). Uses a
    /// MaterialPropertyBlock on _BaseColor so shared materials are not modified.
    /// </summary>
    public sealed class RexFlash : MonoBehaviour
    {
        public Renderer[] renderers;
        public Color flashColor = Color.white;
        [Min(0.01f)] public float duration = 0.1f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock _block;
        Color[] _original;
        float _timer;

        void Awake()
        {
            if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<Renderer>();
            _block = new MaterialPropertyBlock();
            _original = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                var mat = renderers[i].sharedMaterial;
                _original[i] = mat && mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : Color.white;
            }
        }

        public void Flash() => _timer = duration;

        void LateUpdate()
        {
            if (_timer <= 0f) return;
            _timer -= Time.deltaTime;
            float k = Mathf.Clamp01(_timer / duration);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (k <= 0f) { r.SetPropertyBlock(null); continue; }
                r.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, Color.Lerp(_original[i], flashColor, k));
                r.SetPropertyBlock(_block);
            }
        }
    }
}
