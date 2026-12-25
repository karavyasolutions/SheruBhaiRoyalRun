using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Holds the game and the phone's screen at the same steady rate: the highest of 120, 90 and 60 that the phone
    /// both offers and keeps up with. A rate that is not reached on every frame mixes short and long frames, and then
    /// everything that scrolls trembles, so during runs late frames are counted and one step down is taken if there
    /// are too many. The phone's answer is remembered.
    /// </summary>
    public sealed class FramePacer : MonoBehaviour
    {
        const string Key = "crd.frameRate";
        const float LateShare = 0.05f; // more late frames than this in a stretch of a run: too fast for this phone
        const int Stretch = 360;       // frames
        static readonly int[] Rates = { 120, 90, 60 };

        static int _rate = 60;
        int _frames, _late, _bad;

        public static void Begin()
        {
            _rate = 60;
#if UNITY_ANDROID && !UNITY_EDITOR
            int best = PlayerPrefs.GetInt(Key, Rates[0]);
            foreach (int r in Rates) if (r <= best && Offers(r)) { _rate = r; break; }
#endif
            Apply();
        }

        static bool Offers(int rate)
        {
            if (rate <= 60) return true;
            foreach (var r in Screen.resolutions) if (Mathf.Abs((float)r.refreshRateRatio.value - rate) < 1.5f) return true;
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Watch()
        {
            if (Application.isEditor || _rate <= 60) return;
            var go = new GameObject("FramePacer") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            go.AddComponent<FramePacer>();
        }

        void Update()
        {
            if (!FrameWatch.Recording || Time.timeScale <= 0f) return;
            _frames++;
            if (Time.unscaledDeltaTime > 1.5f / _rate) _late++;
            if (_frames < Stretch) return;
            _bad = _late > Stretch * LateShare ? _bad + 1 : 0;
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "FRAMEPACER {0} per second, late {1} of {2}", _rate, _late, _frames);
            _frames = _late = 0;
            if (_bad < 2) return; // one bad stretch may be a message arriving
            _bad = 0;
            foreach (int r in Rates) if (r < _rate && Offers(r)) { _rate = r; break; }
            PlayerPrefs.SetInt(Key, _rate);
            Apply();
            if (_rate <= 60) Destroy(gameObject);
        }

        static void Apply()
        {
            Application.targetFrameRate = _rate;
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "FRAMEPACER set to {0}", _rate);
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                float rate = _rate;
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    using var window = activity.Call<AndroidJavaObject>("getWindow");
                    using var attributes = window.Call<AndroidJavaObject>("getAttributes");
                    attributes.Set("preferredRefreshRate", rate);
                    window.Call("setAttributes", attributes);
                }));
            }
            catch (AndroidJavaException) { } // the screen keeps its own rate
#endif
        }
    }
}
