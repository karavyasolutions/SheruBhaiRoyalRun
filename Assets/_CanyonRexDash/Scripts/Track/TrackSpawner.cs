using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace CanyonRexDash
{
    /// <summary>
    /// Plans (TrackPlanner), spawns (per-kind pools, prewarmed: zero instantiation during a
    /// run), moves, animates, recycles and collision-tests every obstacle and pickup.
    /// One Update for all objects; positions are a pure function of the run distance, so
    /// nothing drifts and rolling boulders arrive exactly when planned.
    /// </summary>
    [DefaultExecutionOrder(10)] // after WorldScroller (-100) and RexController (0)
    public sealed class TrackSpawner : MonoBehaviour
    {
        public WorldScroller scroller;
        public RexController rex;
        [Tooltip("One prefab per TrackItemKind (matched by the TrackObject.kind field).")]
        public TrackObject[] prefabs;
        [Tooltip("Instances created up front per obstacle kind (no instantiation during a run).")]
        [Min(0)] public int prewarmPerKind = 8; // chase view: items are visible ~95 m ahead
        [Tooltip("Instances created up front for coins (arcs and lines can put many on screen).")]
        [Min(0)] public int prewarmCoins = 72;
        [Tooltip("How far ahead (run distance) groups are planned.")]
        [Min(20f)] public float planAhead = 210f;
        [Tooltip("Spawn this far beyond the right edge of the view, metres.")]
        public float spawnMargin = 2.5f;
        [Tooltip("Recycle this far beyond the left edge of the view, metres.")]
        public float despawnMargin = 3f;
        [Header("Chase camera (camera behind the rex looking along +X)")]
        public bool chaseView = false;
        [Tooltip("Items appear this far ahead of the camera (near the curved horizon).")]
        public float chaseSpawnAhead = 95f;
        [Tooltip("Items are recycled once this far behind the camera.")]
        public float chaseDespawnBehind = 4f;
        [Tooltip("Chase view: items shrink away over this distance once they are behind the rex (so nothing big flies past the lens).")]
        public float chaseShrinkDistance = 2.2f;

        public event Action<TrackObject> ObstacleHit;
        public event Action<TrackObject> Collected;
        /// <summary>Raised once when the character has jumped clear over an obstacle; the float is the smallest gap in metres.</summary>
        public event Action<TrackObject, float> ObstacleCleared;
        /// <summary>Raised once when an obstacle that needs a double jump is close.</summary>
        public event Action<TrackObject> DoubleJumpAhead;
        /// <summary>Raised when the road shape restarts (new run, cleared, skipped).</summary>
        public event Action TerrainReset;
        /// <summary>He ran through an obstacle while invincible.</summary>
        public event Action<TrackObject> ObstaclePhased;

        /// <summary>While set, he runs through obstacles; pickups work as usual.</summary>
        public bool Invincible { get; set; }

        /// <summary>While set (with Invincible), whatever his body touches counts as run through, not only what meets the small crash box.</summary>
        public bool WideTouch { get; set; }

        /// <summary>Up to this run distance the gaps are filled with more obstacles (the gun is out). 0 = off.</summary>
        public float ExtraUntil
        {
            get => _extraUntil;
            set
            {
                if (value <= 0f && _extraUntil > 0f) { _pending.RemoveAll(p => p.extra); _extraNext = 0f; }
                _extraUntil = value;
            }
        }
        const float ExtraSeconds = 0.42f, ExtraMetres = 4.2f; // from one obstacle to the next while the gun is out, at least
        static readonly TrackItemKind[] ExtraKinds =
        {
            TrackItemKind.SmallCactus, TrackItemKind.Rock, TrackItemKind.CrateStack, TrackItemKind.TallCactus,
            TrackItemKind.Barricade, TrackItemKind.Hurdle, TrackItemKind.DoubleCactus,
        };
        float _extraUntil, _extraNext;
        TrackItemKind _extraLast;
        System.Random _extraRng = new System.Random(1);

        /// <summary>While set, money that comes near flies to him.</summary>
        public bool Magnet { get; set; }
        /// <summary>Where the magnet is, from the character's position.</summary>
        public Vector3 MagnetOffset { get; set; } = new Vector3(0.9f, 1.6f, 0f);
        const float MagnetAhead = 10.5f, MagnetBehind = 1.5f, MagnetSeconds = 0.42f;

        /// <summary>Asked before an obstacle ends the run: true = something else (the hoverboard) took the crash.</summary>
        public Func<TrackObject, bool> CrashGuard;

        /// <summary>True while new groups are being planned and spawned.</summary>
        public bool Running { get; private set; }
        public IReadOnlyList<PlannedGroup> Groups => _groups;
        public int ActiveCount => _active.Count;
        public TrackPlanner Planner => _planner;
        public TerrainProfile Terrain => _planner.Terrain;

        /// <summary>Road height at a run distance.</summary>
        public float GroundHeightAt(float distance) => _planner.Terrain.HeightAt(distance);

        TrackPlanner _planner;
        DifficultySettings _difficulty;
        readonly List<PlannedItem> _pending = new List<PlannedItem>(96);
        readonly List<TrackObject> _active = new List<TrackObject>(64);
        readonly List<PlannedGroup> _groups = new List<PlannedGroup>(32);
        ObjectPool<TrackObject>[] _pools;
        Camera _cam;
        Transform _poolRoot;

        public void Configure(DifficultySettings difficulty)
        {
            _difficulty = difficulty;
            _planner = new TrackPlanner(difficulty, rex ? rex.MotorSettings : null,
                rex ? rex.hitbox : RexHitbox.Default, 1);
        }

        void Awake()
        {
            _poolRoot = new GameObject("TrackPool").transform;
            _poolRoot.SetParent(transform, false);
            BuildPools(prefabs);
            if (_planner == null) Configure(_difficulty ?? new DifficultySettings());
        }

        /// <summary>Swap obstacle/pickup skins (stage change). Only call between runs.</summary>
        public void SetPrefabs(TrackObject[] set)
        {
            if (set == null || set.Length == 0 || set == prefabs) return;
            ClearAll();
            if (_pools != null) foreach (var pool in _pools) pool?.Clear();
            prefabs = set;
            BuildPools(set);
        }

        void BuildPools(TrackObject[] set)
        {
            _pools = new ObjectPool<TrackObject>[TrackCatalog.KindCount];
            if (set == null) return;
            foreach (var prefab in set)
            {
                if (!prefab) continue;
                var p = prefab;
                _pools[(int)p.kind] = new ObjectPool<TrackObject>(
                    () => Instantiate(p, _poolRoot),
                    o => o.gameObject.SetActive(true),
                    o => o.gameObject.SetActive(false),
                    o => { if (o) Destroy(o.gameObject); },
                    false, prewarmPerKind, 64);
            }
            // Prewarm so nothing is instantiated mid-run.
            var temp = new List<TrackObject>(prewarmCoins);
            for (int k = 0; k < _pools.Length; k++)
            {
                var pool = _pools[k];
                if (pool == null) continue;
                temp.Clear();
                int n = k == (int)TrackItemKind.Coin ? prewarmCoins : prewarmPerKind;
                for (int i = 0; i < n; i++) temp.Add(pool.Get());
                foreach (var o in temp) pool.Release(o);
            }
        }

        void Start() => _cam = Camera.main;

        // ------------------------------------------------------------------ control

        public void BeginRun(int seed)
        {
            ClearAll();
            _planner.Reset(seed, scroller ? scroller.Distance : 0f);
            Running = true;
            PlanAhead();
            TerrainReset?.Invoke();
        }

        void PlanAhead()
        {
            float d = scroller ? scroller.Distance : 0f;
            while (_planner.PlannedUntil < d + planAhead) _groups.Add(_planner.PlanNext(_pending));
        }

        /// <summary>Debug: restart planning from a new run distance (after a distance jump).</summary>
        public void SkipTo(float distance, int seed)
        {
            ClearAll();
            _planner.Reset(seed, distance);
            Running = true;
            PlanAhead();
            TerrainReset?.Invoke();
        }

        /// <summary>Stop planning new groups (existing objects keep scrolling until off-screen).</summary>
        public void StopSpawning() => Running = false;

        public void ClearAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--) Release(_active[i]);
            _active.Clear();
            _pending.Clear();
            _groups.Clear();
            _extraUntil = _extraNext = 0f;
            Running = false;
            if (_planner != null && _planner.Terrain.KnotCount > 2)
            {
                _planner.Terrain.Reset(0f, 0f);
                TerrainReset?.Invoke();
            }
        }

        // ------------------------------------------------------------------ queries (jump styles, gun, star)

        /// <summary>The nearest obstacle on the road between two distances ahead of him; null if there is none.</summary>
        public TrackObject NextObstacle(float from, float to) => Nearest(from, to, false);

        /// <summary>The nearest obstacle no bullet is flying at yet.</summary>
        public TrackObject NextTarget(float from, float to) => Nearest(from, to, true);

        TrackObject Nearest(float from, float to, bool skipTargeted)
        {
            TrackObject best = null;
            float rexX = rex.transform.position.x, bestX = to;
            foreach (var o in _active)
            {
                if (o.consumed || (skipTargeted && o.targeted) || !o.Spec.IsObstacle) continue;
                float x = o.transform.position.x - rexX;
                if (x < from || x > bestX) continue;
                bestX = x;
                best = o;
            }
            return best;
        }

        /// <summary>An obstacle that was only there for the gun and is still ahead of him; null if there is none.</summary>
        public TrackObject NextExtra()
        {
            foreach (var o in _active) if (o.extra && !o.consumed && !o.phased && o.transform.position.x > rex.transform.position.x) return o;
            return null;
        }

        /// <summary>
        /// Puts more obstacles between the planned ones, beyond the edge of the view. They keep a short distance to
        /// everything else that can hurt him, never cover a power-up, and end before the gun does.
        /// </summary>
        void AddExtras(float d, float maxAhead)
        {
            if (_extraUntil <= 0f) return;
            float speed = scroller.Speed, edge = d + maxAhead + 1f, gap = Mathf.Max(ExtraMetres, speed * ExtraSeconds);
            if (_extraNext < edge) _extraNext = edge + (_extraNext <= 0f ? speed * 0.3f : 0f);
            float end = Mathf.Min(edge + 12f, _extraUntil);
            while (_extraNext <= end)
            {
                float at = _extraNext, clear = at;
                foreach (var p in _pending) clear = Mathf.Max(clear, ClearOf(p.kind, p.arrival, at, gap));
                foreach (var o in _active) if (!o.consumed) clear = Mathf.Max(clear, ClearOf(o.kind, o.arrival, at, gap));
                if (clear > at) { _extraNext = clear + 0.01f; continue; }

                int pick = _extraRng.Next(ExtraKinds.Length);
                while (_pools[(int)ExtraKinds[pick]] == null || ExtraKinds[pick] == _extraLast) pick = (pick + 1) % ExtraKinds.Length;
                _extraLast = ExtraKinds[pick];
                for (int i = _pending.Count - 1; i >= 0; i--) // money inside it makes room
                    if (_pending[i].y < 2.2f && Mathf.Abs(_pending[i].arrival - at) < 1.2f && !TrackCatalog.Get(_pending[i].kind).IsObstacle) _pending.RemoveAt(i);
                var t = _planner.Terrain;
                float sink = Mathf.Min(0f, Mathf.Min(t.HeightAt(at - 0.6f), t.HeightAt(at + 0.6f)) - t.HeightAt(at)); // on a slope it stands in the road, not above it
                int slot = 0;
                while (slot < _pending.Count && _pending[slot].arrival <= at) slot++;
                _pending.Insert(slot, new PlannedItem { kind = _extraLast, arrival = at, y = sink, extra = true });
                _extraNext = at + gap * (1f + 0.35f * (float)_extraRng.NextDouble());
            }
        }

        /// <summary>The first place behind an item where an extra obstacle fits, if it does not fit at "at".</summary>
        static float ClearOf(TrackItemKind kind, float arrival, float at, float gap)
        {
            var spec = TrackCatalog.Get(kind);
            float need = spec.IsObstacle ? spec.Approach > 1f ? Mathf.Max(gap, 5.5f) : gap : TrackCatalog.IsPowerUp(kind) ? 2.4f : 0f;
            return Mathf.Abs(arrival - at) < need ? arrival + need : at;
        }

        /// <summary>The first obstacle a bullet meets on its way from a to b (moving right).</summary>
        public TrackObject ObstacleBetween(Vector3 a, Vector3 b)
        {
            TrackObject best = null;
            float bestX = float.MaxValue;
            foreach (var o in _active)
            {
                if (o.consumed || !o.Spec.IsObstacle) continue;
                var box = o.Spec.Hitbox;
                var p = o.transform.position;
                float left = p.x + box.MinX, right = p.x + box.MaxX;
                if (b.x < left || a.x > right || left >= bestX) continue;
                float y = Mathf.Lerp(a.y, b.y, Mathf.InverseLerp(a.x, b.x, left));
                if (y < p.y + box.Bottom - 0.1f || y > p.y + box.Top + 0.1f) continue;
                bestX = left;
                best = o;
            }
            return best;
        }

        /// <summary>Takes an obstacle off the road (shot to pieces).</summary>
        public void Remove(TrackObject o)
        {
            if (!_active.Remove(o)) return;
            o.consumed = true;
            Release(o);
        }

        /// <summary>Obstacles he is in, or that are at most this far ahead, can no longer hurt him.</summary>
        public void PhaseAhead(float distance)
        {
            float rexX = rex.transform.position.x;
            foreach (var o in _active)
                if (o.Spec.IsObstacle && o.transform.position.x + o.Spec.Hitbox.MinX < rexX + rex.hitbox.Front + distance) o.phased = true;
        }

        // ------------------------------------------------------------------ loop

        void Update()
        {
            if (!scroller || !rex) return;
            float dt = FrameStep.Delta;
            float d = scroller.Distance;

            if (Running)
            {
                PlanAhead();
                while (_groups.Count > 0 && _groups[0].land < d - 40f) _groups.RemoveAt(0);
                _planner.Terrain.Prune(d - 60f);
            }
            var terrain = _planner.Terrain;

            float rexX = rex.transform.position.x;
            float trackZ = scroller.trackZ;
            ViewEdges(trackZ, out float left, out float right);
            float spawnX = right + spawnMargin;
            float despawnX = left - despawnMargin;

            // Activate everything that has reached the spawn line (approach ≥ 1, so the scan can stop early).
            float maxAhead = spawnX - rexX;
            if (Running) AddExtras(d, maxAhead);
            for (int i = 0; i < _pending.Count;)
            {
                var item = _pending[i];
                float ahead = item.arrival - d;
                if (ahead > maxAhead) break;
                float k = TrackCatalog.Get(item.kind).Approach;
                if (k * ahead <= maxAhead)
                {
                    float sx = rexX + k * ahead;
                    Spawn(item, new Vector3(sx, terrain.HeightAt(d + sx - rexX) + item.y, trackZ));
                    _pending.RemoveAt(i);
                }
                else i++;
            }

            // Move, animate, recycle.
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var o = _active[i];
                var spec = o.Spec;
                var t = o.transform;
                float oldX = t.position.x;
                float x = rexX + spec.Approach * (o.arrival - d);
                t.position = new Vector3(x, terrain.HeightAt(d + x - rexX) + o.baseY, trackZ);
                o.Animate(dt, oldX - x);
                if (o.Offset != Vector3.zero) t.position += o.Offset;
                if (!spec.IsObstacle && !rex.IsDefeated) Attract(o, t, x - rexX, dt);
                if (o.kind == TrackItemKind.Tower && !o.announced && Running && x - rexX < scroller.Speed * 1.25f)
                {
                    o.announced = true;
                    DoubleJumpAhead?.Invoke(o);
                }
                float behind = rexX - 0.6f - x;
                if (chaseView && behind > 0f && !(o.consumed && spec.IsObstacle))
                {
                    float k = 1f - behind / chaseShrinkDistance;
                    if (k <= 0f) { Release(o); _active.RemoveAt(i); continue; }
                    t.localScale = Vector3.one * (k * k * (3f - 2f * k));
                }
                if (x < despawnX)
                {
                    Release(o);
                    _active.RemoveAt(i);
                }
            }

            // Collisions.
            if (rex.IsDefeated) return;
            var box = rex.hitbox;
            float rexY = rex.transform.position.y;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var o = _active[i];
                if (o.passed || o.consumed || o.phased || !o.Spec.IsObstacle) continue;
                var shape = o.Spec.Hitbox;
                var p = o.transform.position;
                if (p.x + shape.MinX > rexX + box.Front) continue;
                if (p.x + shape.MaxX >= rexX - box.Back)
                {
                    o.closestGap = Mathf.Min(o.closestGap, rexY + box.bottom - (p.y + shape.Top));
                    continue;
                }
                o.passed = true;
                if (o.closestGap < 0f || o.closestGap > 50f) continue; // ran underneath, or never overlapped
                ObstacleCleared?.Invoke(o, o.closestGap);
            }
            var reach = RexHitbox.Pickup;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var o = _active[i];
                if (o.consumed || o.phased) continue;
                var spec = o.Spec;
                var p = o.transform.position;
                if (o.pull < 1f && !TrackCollision.Overlaps(spec.IsObstacle && !(Invincible && WideTouch) ? box : reach, rexX, rexY, spec.Hitbox, p.x, p.y)) continue;
                if (spec.IsObstacle && Invincible)
                {
                    o.phased = true; // stays on the road, and stays harmless until it is behind him
                    ObstaclePhased?.Invoke(o);
                    continue;
                }
                if (spec.IsObstacle && CrashGuard != null && CrashGuard(o)) { o.phased = true; continue; }
                o.consumed = true;
                if (spec.IsObstacle)
                {
                    ObstacleHit?.Invoke(o);
                    return; // one hit ends the run
                }
                FrameWatch.Mark("collect");
                Collected?.Invoke(o);
                Release(o);
                _active.RemoveAt(i);
            }
        }

        /// <summary>Money near him leaves the road, swings up and flies to the magnet, faster and faster. Once it has started it always arrives.</summary>
        void Attract(TrackObject o, Transform t, float ahead, float dt)
        {
            if (o.pull <= 0f && (!Magnet || ahead > MagnetAhead || ahead < -MagnetBehind || TrackCatalog.CoinWorth(o.kind) == 0)) return;
            o.pull = Mathf.Min(1f, o.pull + dt / MagnetSeconds);
            float k = o.pull * o.pull;
            var p = Vector3.Lerp(t.position, rex.transform.position + MagnetOffset, k);
            float swing = Mathf.Sin(o.pull * Mathf.PI);
            p.y += swing * 0.55f;
            p.z -= swing * 0.7f; // in front of obstacles, never through them
            t.position = p;
            t.localScale = Vector3.one * Mathf.Lerp(1f, 0.7f, k);
        }

        void Spawn(in PlannedItem item, Vector3 position)
        {
            var pool = _pools[(int)item.kind];
            if (pool == null) return;
            FrameWatch.Mark(pool.CountInactive == 0 ? "NEW" : "spawn");
            var o = pool.Get();
            o.transform.SetPositionAndRotation(position, Quaternion.identity);
            o.transform.localScale = Vector3.one;
            o.OnSpawn(item);
            _active.Add(o);
        }

        void Release(TrackObject o)
        {
            var pool = _pools[(int)o.kind];
            if (pool != null) pool.Release(o);
            else o.gameObject.SetActive(false);
        }

        void ViewEdges(float z, out float left, out float right)
        {
            if (!_cam) _cam = Camera.main;
            if (!_cam) { left = -15f; right = 30f; return; }
            var ct = _cam.transform;
            if (chaseView)
            {
                // Margins are added by the caller.
                float camX = Mathf.Min(ct.position.x, rex ? rex.transform.position.x : 0f);
                left = camX - chaseDespawnBehind + despawnMargin;
                right = camX + chaseSpawnAhead - spawnMargin;
                return;
            }
            float dist = Mathf.Max(0.1f, z - ct.position.z);
            float halfW = Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * dist * _cam.aspect;
            left = ct.position.x - halfW;
            right = ct.position.x + halfW;
        }
    }
}
