using System.Collections.Generic;
using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>One item scheduled on the track.</summary>
    public struct PlannedItem
    {
        public TrackItemKind kind;
        /// <summary>Run distance at which the item's root passes the rex's x.</summary>
        public float arrival;
        /// <summary>Height of the item's root above the road surface (pickups float; obstacles are 0).</summary>
        public float y;
        /// <summary>Added on top of the plan while the gun is out.</summary>
        public bool extra;
    }

    /// <summary>A fair obstacle group plus the jump that clears it (used by tests, bots and tutorials).</summary>
    public struct PlannedGroup
    {
        public TrackItemKind mainKind;
        public int obstacleCount;
        /// <summary>False for pass-under groups (high gliders): the rex must stay on the ground.</summary>
        public bool requiresJump;
        /// <summary>True if the jump must be a double jump (second tap near the top of the first).</summary>
        public bool requiresDoubleJump;
        /// <summary>Run distance of the ideal take-off (for pass-under groups: be grounded from here).</summary>
        public float takeoff;
        /// <summary>Run distance where the ideal jump lands (for pass-under groups: where the danger ends).</summary>
        public float land;
        /// <summary>Planned world speed at take-off, m/s.</summary>
        public float speed;
        /// <summary>Take-off timing tolerance on each side, seconds.</summary>
        public float slack;
        /// <summary>Road height of the plateau the whole group (and its jump) sits on.</summary>
        public float groundHeight;
        /// <summary>The plateau: flat road from here...</summary>
        public float flatFrom;
        /// <summary>...to here.</summary>
        public float flatTo;
    }

    /// <summary>
    /// Deterministic, allocation-free (after warm-up) generator of fair obstacle groups and
    /// collectibles. Every rule from Docs/VisualPlan.md §6 is enforced analytically against the
    /// real jump arc and hitboxes, then double-checked by simulation in the EditMode tests:
    /// - a full jump always clears a group with at least <c>minTimingSlack</c> seconds of
    ///   take-off error on both sides;
    /// - after landing there is at least <c>reactionTime</c> before the next required take-off;
    /// - high gliders are only ever run under, with the rex grounded throughout;
    /// - low gliders get extra space around them;
    /// - coins follow the real jump trajectory so collecting them teaches the jump.
    /// </summary>
    public sealed class TrackPlanner
    {
        static readonly TrackItemKind[] PowerUps = { TrackItemKind.Star, TrackItemKind.Gun, TrackItemKind.Magnet, TrackItemKind.Hoverboard };
        const float MinPairGap = 0.4f;
        const float MaxPairGap = 1.6f;
        const float CoinSpacing = 1.9f;
        const float MinWave = 9f;       // shortest hump, metres
        const float FlatBefore = 0.35f; // seconds of flat road before the ideal take-off
        const float FlatAfter = 0.3f;   // ...and after the landing

        readonly DifficultySettings _d;
        readonly RexHitbox _rex;
        readonly JumpProfile _jump;
        readonly TerrainProfile _terrain = new TerrainProfile();
        readonly List<(TrackItemKind kind, float weight)> _choices = new List<(TrackItemKind, float)>(10);
        static readonly Comparer<PlannedItem> ByArrival =
            Comparer<PlannedItem>.Create((a, b) => a.arrival.CompareTo(b.arrival));

        System.Random _rng;
        System.Random _powerRng;  // its own stream: power-ups never change the obstacle layout of a seed
        float _nextPowerUp;
        TrackItemKind _lastPowerUp;
        float _cursor;      // earliest allowed next take-off (already includes reaction time)
        float _lastLand;    // where the previous danger ended
        int _sinceTower;    // groups since the last double-jump obstacle
        float _extraAfter;  // extra seconds owed after the previous group (low gliders)

        public TrackPlanner(DifficultySettings difficulty, RexMotorSettings motor, RexHitbox rex, int seed)
        {
            _d = difficulty ?? new DifficultySettings();
            _rex = rex;
            _jump = new JumpProfile(motor ?? new RexMotorSettings());
            Reset(seed);
        }

        public JumpProfile Jump => _jump;
        public RexHitbox Rex => _rex;
        public DifficultySettings Difficulty => _d;
        public TerrainProfile Terrain => _terrain;
        /// <summary>Run distance up to which items have been planned.</summary>
        public float PlannedUntil => _lastLand;

        public void Reset(int seed, float startDistance = 0f)
        {
            _rng = new System.Random(seed);
            _powerRng = new System.Random(seed ^ 0x5A17);
            _nextPowerUp = _d.powerUpFrom < 0f ? float.MaxValue : startDistance + _d.powerUpFrom;
            _lastPowerUp = default;
            _cursor = startDistance + _d.firstObstacleDistance;
            _lastLand = startDistance;
            _extraAfter = 0f;
            _sinceTower = 0;
            _terrain.Reset(startDistance, _d.flatRunway);
        }

        float Rand(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        // ------------------------------------------------------------------ planning

        /// <summary>Appends the next group's items (sorted by arrival) and returns its jump plan.</summary>
        public PlannedGroup PlanNext(List<PlannedItem> output)
        {
            float diff = _d.Difficulty01(_cursor);
            var range = Vector2.Lerp(_d.extraGapEasy, _d.extraGapHard, diff);
            float extra = Rand(range.x, range.y) + _extraAfter;
            _extraAfter = 0f;

            float s0 = _d.Speed(_cursor);
            var kind = ChooseKind(_cursor);
            if (kind == TrackItemKind.GliderLow) { extra += 0.3f; _extraAfter = 0.3f; }
            if (kind == TrackItemKind.Tower) { extra += 0.35f; _extraAfter = 0.2f; _sinceTower = 0; } else _sinceTower++;

            bool hills = _d.terrainMaxHeight > 0f && _d.terrainMaxSlope > 0f;
            if (hills && _rng.NextDouble() < _d.hillChance) extra += _d.hillExtraTime;
            float takeoff = _cursor + s0 * extra;
            float s = _d.Speed(takeoff);
            int firstIndex = output.Count;

            // Coin line in the open ground before this group.
            float lineStart = _lastLand + s * 0.25f;
            float lineEnd = takeoff - s * 0.2f;

            PlannedGroup group;
            if (kind == TrackItemKind.GliderHigh)
                group = PlanPassUnder(output, takeoff, s);
            else if (kind == TrackItemKind.Tower && PlanDoubleJump(output, takeoff, s, out var tall))
                group = tall;
            else
                group = PlanJump(output, kind == TrackItemKind.Tower ? TrackItemKind.Rock : kind, takeoff, s);

            if (lineEnd - lineStart > CoinSpacing * 2f && _rng.NextDouble() < _d.coinLineChance)
            {
                int n = Mathf.Min(5, Mathf.FloorToInt((lineEnd - lineStart) / CoinSpacing));
                float mid = (lineStart + lineEnd) * 0.5f;
                // Now and then the line ends in something better.
                bool treasure = _rng.NextDouble() < _d.treasureChance;
                for (int i = 0; i < n; i++)
                    output.Add(new PlannedItem
                    {
                        kind = treasure && i == n - 1 ? TrackItemKind.GoldBar : TrackItemKind.Coin,
                        arrival = mid + (i - (n - 1) * 0.5f) * CoinSpacing,
                        y = _rex.MidHeight,
                    });
            }

            PlacePowerUp(output, firstIndex, lineStart, lineEnd, s);

            // Road: ramp (in the open ground) to a new plateau that holds the whole group.
            float flatFrom = takeoff - s * FlatBefore;
            float flatTo = group.land + s * FlatAfter;
            float h = _terrain.LastHeight;
            float ramp = flatFrom - _terrain.LastDistance;
            if (hills && ramp > 4f)
            {
                float maxRise = _d.terrainMaxSlope * ramp;
                float target = Mathf.Clamp(h + Rand(-maxRise, maxRise), 0f, _d.terrainMaxHeight);
                // Bias towards using the whole range so the road visibly climbs and dips.
                if (Mathf.Abs(target - h) < maxRise * 0.3f) target = Mathf.Clamp(h + (h < _d.terrainMaxHeight * 0.5f ? maxRise : -maxRise) * 0.6f, 0f, _d.terrainMaxHeight);
                // A long stretch can roll: one or more humps (or dips) on the way to the next level part.
                if (ramp >= MinWave && _rng.NextDouble() < _d.rollChance)
                {
                    int waves = Mathf.Clamp(Mathf.FloorToInt(ramp / MinWave), 1, 3);
                    float from = _terrain.LastDistance, half = ramp / waves * 0.5f, swing = _d.terrainMaxSlope * half;
                    target = Mathf.Clamp(target, h - swing * 0.6f, h + swing * 0.6f);
                    float start = h;
                    for (int w = 0; w < waves; w++)
                    {
                        float a = Mathf.Lerp(start, target, w / (float)waves), b = Mathf.Lerp(start, target, (w + 1f) / waves);
                        bool up = Mathf.Max(a, b) < _d.terrainMaxHeight * 0.5f;
                        float peak = up ? Mathf.Min(a, b) + swing : Mathf.Max(a, b) - swing;
                        _terrain.Add(from + half * (w * 2 + 1), Mathf.Clamp(peak, 0f, _d.terrainMaxHeight));
                        if (w < waves - 1) _terrain.Add(from + half * (w * 2 + 2), b);
                    }
                }
                h = target;
                _terrain.Add(flatFrom, h);
            }
            _terrain.Add(flatTo, h);
            group.groundHeight = _terrain.HeightAt(flatTo);
            group.flatFrom = Mathf.Max(flatFrom, _lastLand);
            group.flatTo = flatTo;

            output.Sort(firstIndex, output.Count - firstIndex, ByArrival);
            _lastLand = group.land;
            _cursor = group.land + s * _d.reactionTime;
            return group;
        }

        /// <summary>
        /// Puts a power-up on the open road before a group, at running height, so it is always
        /// reachable and never inside an obstacle. A coin in its place makes room.
        /// </summary>
        void PlacePowerUp(List<PlannedItem> output, int first, float from, float to, float speed)
        {
            float at = (from + to) * 0.5f;
            if (at < _nextPowerUp || to - from < 2.4f) return;
            for (int i = first; i < output.Count; i++)
                if (TrackCatalog.Get(output[i].kind).IsObstacle && Mathf.Abs(output[i].arrival - at) < 2.2f) return; // tight spot: wait for the next gap
            for (int i = output.Count - 1; i >= first; i--)
                if (Mathf.Abs(output[i].arrival - at) < 0.85f) output.RemoveAt(i);

            var kind = PowerUps[_powerRng.Next(PowerUps.Length)];
            while (kind == _lastPowerUp) kind = PowerUps[_powerRng.Next(PowerUps.Length)]; // never the same twice in a row
            _lastPowerUp = kind;
            output.Add(new PlannedItem { kind = kind, arrival = at, y = _rex.MidHeight });
            _nextPowerUp = at + speed * Mathf.Lerp(_d.powerUpEvery.x, _d.powerUpEvery.y, (float)_powerRng.NextDouble());
        }

        PlannedGroup PlanJump(List<PlannedItem> output, TrackItemKind kind, float takeoff, float s)
        {
            // Compose the group (offsets relative to the group root).
            var a = kind; var b = kind;
            float offsetA = 0f, offsetB = 0f;
            int count = 1;
            if (kind == TrackItemKind.SmallCactus && _cursor >= _d.pairFrom && _rng.NextDouble() < 0.4)
            {
                b = _rng.NextDouble() < 0.6 ? TrackItemKind.SmallCactus : TrackItemKind.Rock;
                var ha = TrackCatalog.Get(a).Hitbox;
                var hb = TrackCatalog.Get(b).Hitbox;
                float budget = MaxClearWidth(Mathf.Max(ha.Top, hb.Top), 1f, s);
                float maxGap = Mathf.Min(MaxPairGap, budget - (ha.MaxX - ha.MinX) - (hb.MaxX - hb.MinX));
                if (maxGap >= MinPairGap)
                {
                    float gap = Rand(MinPairGap, maxGap);
                    // Place A then B, then centre the pair on the root.
                    offsetA = 0f;
                    offsetB = ha.MaxX + gap - hb.MinX;
                    float minX = offsetA + ha.MinX, maxX = offsetB + hb.MaxX;
                    float c = (minX + maxX) * 0.5f;
                    offsetA -= c; offsetB -= c;
                    count = 2;
                }
            }

            var spec = TrackCatalog.Get(a);
            float k = spec.Approach;
            float gMinX = offsetA + spec.Hitbox.MinX, gMaxX = offsetA + spec.Hitbox.MaxX, gTop = spec.Hitbox.Top;
            if (count == 2)
            {
                var hb = TrackCatalog.Get(b).Hitbox;
                gMinX = Mathf.Min(gMinX, offsetB + hb.MinX);
                gMaxX = Mathf.Max(gMaxX, offsetB + hb.MaxX);
                gTop = Mathf.Max(gTop, hb.Top);
            }

            if (!Solve(gMinX, gMaxX, gTop, k, s, out float tc, out float slack))
            {
                // Should not happen with the catalogue sizes; fall back to the easiest obstacle.
                a = TrackItemKind.SmallCactus; count = 1; offsetA = 0f;
                spec = TrackCatalog.Get(a); k = 1f;
                Solve(spec.Hitbox.MinX, spec.Hitbox.MaxX, spec.Hitbox.Top, k, s, out tc, out slack);
            }

            // Group root passes the rex tc seconds after the apex (independent of approach speed,
            // because arrival is measured in run distance).
            float arrival = takeoff + s * (_jump.RiseTime + tc);
            output.Add(new PlannedItem { kind = a, arrival = arrival + offsetA / k });
            if (count == 2) output.Add(new PlannedItem { kind = b, arrival = arrival + offsetB / k });

            float land = takeoff + s * _jump.AirTime;

            if (_rng.NextDouble() < _d.coinArcChance)
            {
                int n = 4 + _rng.Next(2);
                int gemIndex = takeoff >= _d.gemFrom && _rng.NextDouble() < _d.gemChance ? n / 2 : -1;
                var best = TrackItemKind.Gem;
                if (gemIndex < 0 && _rng.NextDouble() < _d.treasureChance) { gemIndex = n / 2; best = Treasure(); }
                for (int i = 0; i < n; i++)
                {
                    float t = _jump.AirTime * (i + 1) / (n + 1);
                    output.Add(new PlannedItem
                    {
                        kind = i == gemIndex ? best : TrackItemKind.Coin,
                        arrival = takeoff + s * t,
                        y = _jump.HeightAt(t) + _rex.MidHeight,
                    });
                }
            }

            return new PlannedGroup
            {
                mainKind = a, obstacleCount = count, requiresJump = true,
                takeoff = takeoff, land = land, speed = s, slack = slack,
            };
        }

        TrackItemKind Treasure()
        {
            double r = _rng.NextDouble();
            return r < 0.85 ? TrackItemKind.GoldBar : TrackItemKind.Crown;
        }

        /// <summary>
        /// One obstacle too tall for a single jump, placed so that a double jump clears it whether the
        /// two taps are short or held. False if the timing would be too tight at this speed.
        /// </summary>
        bool PlanDoubleJump(List<PlannedItem> output, float takeoff, float s, out PlannedGroup group)
        {
            group = default;
            var box = TrackCatalog.Get(TrackItemKind.Tower).Hitbox;
            if (!_jump.DoubleWindow(box.Top - _rex.bottom + _d.clearance, out float from, out float to)) return false;
            float l = (_rex.Front - box.MinX) / s, r = (_rex.Back + box.MaxX) / s;
            float slack = (to - from - l - r) * 0.5f;
            if (slack < _d.minTimingSlack) return false;
            output.Add(new PlannedItem { kind = TrackItemKind.Tower, arrival = takeoff + s * (from + l + slack) });

            // Coins climb the double jump, with a prize at the very top.
            const int n = 5;
            for (int i = 0; i < n; i++)
            {
                float top = _jump.DoubleApexTime; // even steps up to the prize and down again, so nothing overlaps it
                float t = i <= n / 2 ? top * (i + 1) / (n / 2 + 1) : top + (_jump.DoubleAirTime - top) * (i - n / 2) / (n / 2 + 1);
                output.Add(new PlannedItem
                {
                    kind = i != n / 2 ? TrackItemKind.Coin : _rng.NextDouble() < 0.4 ? TrackItemKind.Crown : TrackItemKind.GoldBar,
                    arrival = takeoff + s * t,
                    y = _jump.DoubleHeightAt(t) + _rex.MidHeight,
                });
            }
            group = new PlannedGroup
            {
                mainKind = TrackItemKind.Tower, obstacleCount = 1, requiresJump = true, requiresDoubleJump = true,
                takeoff = takeoff, land = takeoff + s * _jump.DoubleAirTime, speed = s, slack = slack,
            };
            return true;
        }

        PlannedGroup PlanPassUnder(List<PlannedItem> output, float groundedFrom, float s)
        {
            var spec = TrackCatalog.Get(TrackItemKind.GliderHigh);
            float k = spec.Approach;
            float arrival = groundedFrom + s * 0.12f + (_rex.Front - spec.Hitbox.MinX) / k;
            float end = arrival + (_rex.Back + spec.Hitbox.MaxX) / k;
            output.Add(new PlannedItem { kind = TrackItemKind.GliderHigh, arrival = arrival });

            if (_rng.NextDouble() < 0.6)
                for (int i = -1; i <= 1; i++)
                    output.Add(new PlannedItem { kind = TrackItemKind.Coin, arrival = arrival + i * 0.9f, y = _rex.MidHeight });

            return new PlannedGroup
            {
                mainKind = TrackItemKind.GliderHigh, obstacleCount = 1, requiresJump = false,
                takeoff = groundedFrom, land = end, speed = s, slack = 0f,
            };
        }

        /// <summary>
        /// Finds the best time (relative to the apex) for the group root to pass the rex so a
        /// full jump clears hitbox extents [minX, maxX] × [0, top]. Returns false if the timing
        /// tolerance would be below <see cref="DifficultySettings.minTimingSlack"/>.
        /// </summary>
        public bool Solve(float minX, float maxX, float top, float approach, float speed, out float tc, out float slack)
        {
            float ks = Mathf.Max(0.01f, approach * speed);
            float l = (_rex.Front - minX) / ks; // overlap starts this long before the root passes
            float r = (_rex.Back + maxX) / ks;  // ...and ends this long after
            _jump.TimeAbove(top - _rex.bottom + _d.clearance, out float before, out float after);
            tc = (l - before + after - r) * 0.5f;
            slack = (before + after - l - r) * 0.5f;
            return slack >= _d.minTimingSlack;
        }

        /// <summary>Widest hitbox span (metres) of a given height that is still fair at this speed.</summary>
        public float MaxClearWidth(float top, float approach, float speed)
        {
            _jump.TimeAbove(top - _rex.bottom + _d.clearance, out float before, out float after);
            return approach * speed * (before + after - 2f * _d.minTimingSlack) - _rex.Front - _rex.Back;
        }

        TrackItemKind ChooseKind(float at)
        {
            _choices.Clear();
            _choices.Add((TrackItemKind.SmallCactus, 3f));
            _choices.Add((TrackItemKind.Rock, 2f));
            if (at >= _d.tallCactusFrom) _choices.Add((TrackItemKind.TallCactus, 2f));
            if (at >= _d.hurdleFrom) _choices.Add((TrackItemKind.Hurdle, 1.5f));
            if (at >= _d.doubleCactusFrom) _choices.Add((TrackItemKind.DoubleCactus, 1.5f));
            if (at >= _d.boulderFrom) _choices.Add((TrackItemKind.Boulder, 1.2f));
            if (at >= _d.towerFrom && _sinceTower >= 3) _choices.Add((TrackItemKind.Tower, 2.6f));
            if (at >= _d.gliderFrom)
            {
                _choices.Add((TrackItemKind.GliderLow, 1f));
                _choices.Add((TrackItemKind.GliderHigh, 1f));
            }
            if (_d.breakableFrom >= 0f && at >= _d.breakableFrom)
            {
                _choices.Add((TrackItemKind.CrateStack, 2f));
                _choices.Add((TrackItemKind.Barricade, 2f));
            }
            float total = 0f;
            foreach (var c in _choices) total += c.weight;
            float pick = (float)_rng.NextDouble() * total;
            foreach (var c in _choices)
            {
                pick -= c.weight;
                if (pick <= 0f) return c.kind;
            }
            return TrackItemKind.SmallCactus;
        }
    }
}
