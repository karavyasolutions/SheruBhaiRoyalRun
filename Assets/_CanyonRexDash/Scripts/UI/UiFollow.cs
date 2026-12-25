using UnityEngine;

namespace CanyonRexDash.UI
{
    /// <summary>Keeps a sibling decoration (selection frame) on its target while the target is pressed / punched.</summary>
    public sealed class UiFollow : MonoBehaviour
    {
        public RectTransform target;
        Vector2 _offset;
        RectTransform _rt;

        void Awake()
        {
            _rt = (RectTransform)transform;
        }

        void Start()
        {
            if (target) _offset = _rt.anchoredPosition - target.anchoredPosition;
        }

        void LateUpdate()
        {
            if (!target) return;
            _rt.anchoredPosition = target.anchoredPosition + _offset;
            _rt.localScale = target.localScale;
        }
    }
}
