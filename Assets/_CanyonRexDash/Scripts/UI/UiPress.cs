using UnityEngine;
using UnityEngine.EventSystems;

namespace CanyonRexDash.UI
{
    /// <summary>Squash-on-press feedback for buttons and cards (unscaled time, works while paused).</summary>
    public sealed class UiPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float pressedScale = 0.93f;
        bool _down;
        float _s = 1f;

        public void OnPointerDown(PointerEventData e) => _down = true;
        public void OnPointerUp(PointerEventData e) => _down = false;
        public void OnPointerExit(PointerEventData e) => _down = false;

        void OnDisable()
        {
            _down = false;
            _s = 1f;
            transform.localScale = Vector3.one;
        }

        void Update()
        {
            float target = _down ? pressedScale : 1f;
            if (Mathf.Approximately(_s, target)) return;
            _s = Mathf.MoveTowards(_s, target, Time.unscaledDeltaTime * 2.5f);
            transform.localScale = new Vector3(_s, _s, 1f);
        }
    }
}
