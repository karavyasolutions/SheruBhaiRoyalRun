using System.Collections.Generic;
using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Height of the running road as a function of run distance: flat plateaus joined by
    /// smooth (smoothstep) ramps. Planned by <see cref="TrackPlanner"/> so every obstacle group
    /// and its whole jump sit on a plateau — hills only happen in open ground.
    /// </summary>
    public sealed class TerrainProfile
    {
        readonly List<Vector2> _knots = new List<Vector2>(128); // (distance, height), strictly increasing distance

        public int KnotCount => _knots.Count;
        public float LastDistance => _knots[_knots.Count - 1].x;
        public float LastHeight => _knots[_knots.Count - 1].y;

        public TerrainProfile() => Reset(0f, 0f);

        public void Reset(float startDistance, float flatRunway)
        {
            _knots.Clear();
            _knots.Add(new Vector2(startDistance - 10000f, 0f));
            _knots.Add(new Vector2(startDistance + flatRunway, 0f));
        }

        /// <summary>Appends a knot; the road blends smoothly from the previous knot to this one.</summary>
        public void Add(float distance, float height)
        {
            if (distance <= LastDistance + 1e-3f)
            {
                // Never go backwards: extend the current plateau instead.
                return;
            }
            _knots.Add(new Vector2(distance, height));
        }

        public float HeightAt(float d)
        {
            int n = _knots.Count;
            if (d <= _knots[0].x) return _knots[0].y;
            if (d >= _knots[n - 1].x) return _knots[n - 1].y;
            int lo = 0, hi = n - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (_knots[mid].x <= d) lo = mid; else hi = mid;
            }
            var a = _knots[lo];
            var b = _knots[hi];
            if (Mathf.Approximately(a.y, b.y)) return a.y;
            float t = (d - a.x) / (b.x - a.x);
            return Mathf.Lerp(a.y, b.y, t * t * (3f - 2f * t));
        }

        /// <summary>dHeight/dDistance (rise over run).</summary>
        public float SlopeAt(float d) => (HeightAt(d + 0.3f) - HeightAt(d - 0.3f)) / 0.6f;

        /// <summary>Drops knots that are entirely behind <paramref name="distance"/>.</summary>
        public void Prune(float distance)
        {
            int remove = 0;
            while (remove + 2 < _knots.Count && _knots[remove + 1].x < distance) remove++;
            if (remove > 0) _knots.RemoveRange(0, remove);
        }
    }
}
