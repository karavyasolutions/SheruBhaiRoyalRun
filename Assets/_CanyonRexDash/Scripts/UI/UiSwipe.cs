using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CanyonRexDash.UI
{
    /// <summary>Touch area for the stage carousel: swipe left/right, or tap a side.</summary>
    public sealed class UiSwipe : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        /// <summary>+1 = next stage, -1 = previous, 0 = tapped the middle.</summary>
        public Action<int> onStep;
        [Tooltip("Swipe distance as a fraction of the area's width.")]
        public float threshold = 0.08f;
        Vector2 _from;

        Vector2 Local(PointerEventData e)
        {
            var rt = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var p);
            return new Vector2(p.x / rt.rect.width, p.y / rt.rect.height); // centre = 0
        }

        public void OnPointerDown(PointerEventData e) => _from = Local(e);

        public void OnPointerUp(PointerEventData e)
        {
            var to = Local(e);
            float dx = to.x - _from.x;
            if (Mathf.Abs(dx) > threshold) onStep?.Invoke(dx < 0f ? 1 : -1);
            else onStep?.Invoke(to.x > 0.22f ? 1 : to.x < -0.22f ? -1 : 0);
        }
    }
}
