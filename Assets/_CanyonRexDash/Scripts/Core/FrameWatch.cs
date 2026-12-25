using System.Text;
using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Writes one summary line to the phone's log at the end of a run: how many frames came late, how long
    /// each part of the late ones took and what the game was doing. Nothing is written during the run.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class FrameWatch : MonoBehaviour
    {
        static readonly StringBuilder Late = new StringBuilder(4096);
        static string _now = "", _before = "";
        static int _frames, _late, _gc;
        static double _main, _render, _gpu;
        static float _mainMax;
        static int _timed;
        readonly FrameTiming[] _timing = new FrameTiming[1];

        /// <summary>Notes what happens in this frame. Pass constant text only.</summary>
        public static void Mark(string what) { if (!Application.isEditor) _now = _now.Length == 0 ? what : _now.Length < 60 ? _now + "+" + what : _now; }

        public static void Report()
        {
            if (Application.isEditor || _frames == 0) return;
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "FRAMEWATCH frames {0} late {1} | average ms main {2:0.0} (max {3:0.0}) render {4:0.0} gpu {5:0.0} | {6}",
                _frames, _late, _main / Mathf.Max(1, _timed), _mainMax, _render / Mathf.Max(1, _timed), _gpu / Mathf.Max(1, _timed), Late);
            Late.Clear(); _frames = _late = _timed = 0; _main = _render = _gpu = 0; _mainMax = 0f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (Application.isEditor) return;
            var go = new GameObject("FrameWatch"); DontDestroyOnLoad(go); go.AddComponent<FrameWatch>();
        }

        public static bool Recording;

        void Update()
        {
            string during = _now; _now = "";
            int gc = System.GC.CollectionCount(0);
            if (gc != _gc) { _gc = gc; during += "+GC"; }
            FrameTimingManager.CaptureFrameTimings();
            if (Recording)
            {
                _frames++;
                float ms = Time.unscaledDeltaTime * 1000f; bool got = FrameTimingManager.GetLatestTimings(1, _timing) > 0;
                if (got)
                {
                    _timed++; _main += _timing[0].cpuMainThreadFrameTime; _render += _timing[0].cpuRenderThreadFrameTime; _gpu += _timing[0].gpuFrameTime;
                    _mainMax = Mathf.Max(_mainMax, (float)_timing[0].cpuMainThreadFrameTime);
                }
                if (ms > 22f)
                {
                    _late++;
                    if (Late.Length < 3000) Late.AppendFormat("[{0:0}ms m{1:0} r{2:0} g{3:0} {4}<{5}] ", ms, _timing[0].cpuMainThreadFrameTime, _timing[0].cpuRenderThreadFrameTime, _timing[0].gpuFrameTime, during, _before);
                }
            }
            _before = during;
        }
    }
}
