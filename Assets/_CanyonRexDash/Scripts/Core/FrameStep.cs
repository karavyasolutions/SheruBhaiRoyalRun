using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// The frame's time step in whole screen refreshes. The screen shows frames evenly but the phone's
    /// clock readings wobble by a few milliseconds, and moving things by those makes them tremble.
    /// The remainder is carried over, so game time never drifts from real time.
    /// </summary>
    public static class FrameStep
    {
        static int _frame = -1;
        static float _owed, _delta;

        /// <summary>Use in place of Time.deltaTime for everything that moves with the road. Follows Time.timeScale.</summary>
        public static float Delta
        {
            get
            {
                if (Application.isEditor || Application.targetFrameRate <= 0) return Time.deltaTime;
                if (_frame != Time.frameCount)
                {
                    _frame = Time.frameCount;
                    _delta = Next(Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime), 1f / Application.targetFrameRate, ref _owed);
                }
                return _delta * Time.timeScale;
            }
        }

        /// <param name="raw">Measured time since the last frame.</param>
        /// <param name="refresh">Time one picture stays on the screen.</param>
        /// <param name="owed">Real time not yet played out (negative: ahead).</param>
        public static float Next(float raw, float refresh, ref float owed)
        {
            owed += raw;
            float step = Mathf.Max(1, Mathf.RoundToInt(owed / refresh)) * refresh;
            owed -= step;
            // Pay a small remainder back too slowly to be seen.
            float nudge = Mathf.Clamp(owed * 0.02f, -refresh * 0.01f, refresh * 0.01f);
            owed -= nudge;
            return step + nudge;
        }
    }
}
