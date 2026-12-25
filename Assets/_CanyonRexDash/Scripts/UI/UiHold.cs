using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CanyonRexDash.UI
{
    /// <summary>A button that acts the moment it is touched and knows how long it is held (UI buttons act on release).</summary>
    public sealed class UiHold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public Action<bool> onChange;
        bool _down;

        public void OnPointerDown(PointerEventData e) => Set(true);
        public void OnPointerUp(PointerEventData e) => Set(false);
        void OnDisable() => Set(false);

        void Set(bool down)
        {
            if (_down == down) return;
            _down = down;
            onChange?.Invoke(down);
        }
    }
}
