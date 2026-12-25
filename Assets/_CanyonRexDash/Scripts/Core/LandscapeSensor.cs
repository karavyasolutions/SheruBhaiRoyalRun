#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;

namespace CanyonRexDash
{
    /// <summary>
    /// Turns the picture to whichever landscape side the phone is held, also while the phone's own auto-rotate is
    /// locked: Unity then keeps one fixed side and puts it back when Android is asked directly, so the side is chosen
    /// here from the direction of gravity.
    /// </summary>
    public sealed class LandscapeSensor : MonoBehaviour
    {
        const float Tilt = 0.45f;      // how clearly one long edge must point down, g
        const float HoldSeconds = 0.3f; // and for how long, so that a shake does not flip the picture

        ScreenOrientation _side, _wanted;
        float _since;
        bool _told;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            var go = new GameObject("LandscapeSensor") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            go.AddComponent<LandscapeSensor>();
        }

        void Awake()
        {
            InputSystem.settings.compensateForScreenOrientation = false; // gravity as the phone's body feels it
            _side = _wanted = Screen.orientation;
        }

        void Update()
        {
            var sensor = Accelerometer.current;
            if (sensor == null) return;
            if (!sensor.enabled) { InputSystem.EnableDevice(sensor); sensor.samplingFrequency = 15f; return; }
            var g = sensor.acceleration.ReadValue();
            if (!_told && g.sqrMagnitude > 0.1f) { _told = true; Debug.Log($"[LandscapeSensor] gravity {g}, side {Screen.orientation}"); }
            // Top of the phone to the left: its left edge is down (x = -1). Lying flat or upright: stay as it is.
            var now = Mathf.Abs(g.x) < Tilt || Mathf.Abs(g.x) < Mathf.Abs(g.y) ? _side : g.x < 0f ? ScreenOrientation.LandscapeLeft : ScreenOrientation.LandscapeRight;
            if (now != _wanted) { _wanted = now; _since = Time.unscaledTime; }
            if (_wanted == _side || Time.unscaledTime - _since < HoldSeconds) return;
            _side = _wanted;
            Screen.orientation = _side;
            Debug.Log($"[LandscapeSensor] turned to {_side}");
        }
    }
}
#endif
