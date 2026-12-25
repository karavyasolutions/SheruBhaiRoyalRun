using System;
using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// The one power-up system of the game, the same in every stage: starts a power-up when its pickup is
    /// collected and runs its clock. Each power-up has its own clock, so they can run together.
    /// Picking up one that is already running fills its clock again. Everything else (gun, aura, HUD, sound)
    /// only listens.
    /// </summary>
    [DefaultExecutionOrder(5)] // after the character (0), before the track's collisions (10)
    public sealed class PowerUpController : MonoBehaviour
    {
        public GameManager game;
        public PowerUpDefinition[] definitions;
        [Tooltip("When the star runs out, obstacles this many seconds ahead can no longer hurt him: nobody could react to those.")]
        [Min(0f)] public float mercySeconds = 0.5f;

        /// <summary>Collected (also when it was already running).</summary>
        public event Action<PowerUpDefinition> Activated;
        /// <summary>The clock ran out. Not raised when a run ends or restarts.</summary>
        public event Action<PowerUpDefinition> Expired;

        /// <summary>The hoverboard took a crash and is gone; he runs on.</summary>
        public event Action<TrackObject> BoardBroken;
        [Tooltip("After the hoverboard took a crash nothing can hurt him for this long, seconds.")]
        [Min(0f)] public float boardGrace = 1.3f;

        /// <summary>He ran into an obstacle with the star on and blew it up.</summary>
        public event Action<TrackObject> ObstacleBlasted;

        readonly float[] _left = new float[System.Enum.GetValues(typeof(PowerUpId)).Length];
        float _grace;
        int _run = -1;

        public bool IsActive(PowerUpId id) => _left[(int)id] > 0f;
        /// <summary>Seconds left.</summary>
        public float Remaining(PowerUpId id) => _left[(int)id];
        /// <summary>1 = just collected, 0 = over.</summary>
        public float Remaining01(PowerUpId id)
        {
            var d = Definition(id);
            return d ? Mathf.Clamp01(_left[(int)id] / d.duration) : 0f;
        }
        /// <summary>In its last seconds.</summary>
        public bool IsEnding(PowerUpId id)
        {
            var d = Definition(id);
            return d && IsActive(id) && _left[(int)id] <= d.warning;
        }

        public PowerUpDefinition Definition(PowerUpId id)
        {
            foreach (var d in definitions) if (d && d.id == id) return d;
            return null;
        }

        void OnEnable()
        {
            if (!game) return;
            game.ItemCollected += OnCollected;
            game.StateChanged += OnState;
            game.RexHit += StopAll;
            if (game.spawner) { game.spawner.CrashGuard = OnCrash; game.spawner.ObstaclePhased += OnRunThrough; }
        }

        void OnDisable()
        {
            if (!game) return;
            game.ItemCollected -= OnCollected;
            game.StateChanged -= OnState;
            game.RexHit -= StopAll;
            if (game.spawner) { game.spawner.CrashGuard = null; game.spawner.ObstaclePhased -= OnRunThrough; }
            StopAll();
        }

        void OnCollected(TrackObject item)
        {
            foreach (var d in definitions) if (d && d.pickup == item.kind) { Activate(d.id); return; }
        }

        public void Activate(PowerUpId id)
        {
            var d = Definition(id);
            if (!d) return;
            _left[(int)id] = d.duration;
            Apply();
            Activated?.Invoke(d);
        }

        /// <summary>Everything off at once, without the "it ran out" feedback (crash, new run, menu).</summary>
        public void StopAll()
        {
            for (int i = 0; i < _left.Length; i++) _left[i] = 0f;
            _grace = 0f;
            Apply();
        }

        void Apply()
        {
            if (!game || !game.spawner) return;
            game.spawner.Invincible = IsActive(PowerUpId.Star) || _grace > 0f;
            game.spawner.WideTouch = IsActive(PowerUpId.Star);
            game.spawner.Magnet = IsActive(PowerUpId.Magnet);
        }

        /// <summary>The board breaks instead of him: the obstacle is knocked away and he has a moment to find his feet.</summary>
        bool OnCrash(TrackObject obstacle)
        {
            if (!IsActive(PowerUpId.Board) || game.State != GameState.Playing) return false;
            _left[(int)PowerUpId.Board] = 0f;
            _grace = boardGrace;
            Apply();
            obstacle.Knock(game.scroller.Speed * 2.2f, 4.2f);
            BoardBroken?.Invoke(obstacle);
            game.scroller.Stall(0.1f); // the blow takes his speed; he is safe until it is back
            return true;
        }

        /// <summary>With the star on, an obstacle he meets blows up around him.</summary>
        void OnRunThrough(TrackObject o)
        {
            if (!IsActive(PowerUpId.Star)) return; // just after a hoverboard crash he only slips through
            var box = o.Spec.Hitbox;
            if (game.fx) game.fx.Blast(o.transform.position + (Vector3)box.center, new Vector2(box.MaxX - box.MinX, box.Top - box.Bottom), o.fxColor, game.scroller.Speed);
            if (game.cameraRig) game.cameraRig.Shake(0.22f, 0.13f);
            ObstacleBlasted?.Invoke(o);
            game.spawner.Remove(o);
        }

        void OnState(GameState s)
        {
            if (s == GameState.Home || s == GameState.GameOver) StopAll();
            else if (s == GameState.Playing && _run != game.RunCount) { _run = game.RunCount; StopAll(); } // a new run, not a resume
        }

        void Update()
        {
            if (game.State != GameState.Playing || game.rex.IsDefeated) return;
            float dt = FrameStep.Delta;
            if (_grace > 0f) { _grace -= dt; if (_grace <= 0f) Apply(); }
            for (int i = 0; i < _left.Length; i++)
            {
                if (_left[i] <= 0f) continue;
                _left[i] -= dt;
                if (_left[i] > 0f) continue;
                _left[i] = 0f;
                Apply();
                if (i == (int)PowerUpId.Star) game.spawner.PhaseAhead(game.scroller.Speed * mercySeconds);
                Expired?.Invoke(Definition((PowerUpId)i));
            }
        }
    }
}
