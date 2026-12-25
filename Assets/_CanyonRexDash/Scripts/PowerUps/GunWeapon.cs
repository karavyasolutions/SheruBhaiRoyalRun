using System;
using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// The gun power-up: shows the gun in his hand, raises the arm and fires when the player
    /// presses the shoot button (hold it to keep firing). It aims at the next obstacle by itself. One bullet breaks any
    /// obstacle and never touches coins or pickups. While the gun is out there are more obstacles to shoot.
    /// Bullets, flash and debris are pooled.
    /// </summary>
    [DefaultExecutionOrder(20)] // after the track has moved
    public sealed class GunWeapon : MonoBehaviour
    {
        public GameManager game;
        public PowerUpController powerUps;
        [Tooltip("Ready-made tracers, hidden until fired.")]
        public Transform[] bullets;
        [Tooltip("Follows the muzzle, visible for a moment per shot.")]
        public Transform flash;
        [Tooltip("Seconds between shots: button held down, and button tapped quickly.")]
        [Min(0.05f)] public float holdInterval = 0.2f;
        [Min(0.05f)] public float tapInterval = 0.1f;
        [Tooltip("Aims at obstacles this close, metres (up to the edge of the screen).")]
        [Min(2f)] public float reach = 14f;
        [Min(5f)] public float bulletSpeed = 48f;

        public event Action Fired;
        public event Action<TrackObject> Destroyed;

        struct Shot { public TrackObject target; public Vector3 dir; public float life; public bool live; }
        Shot[] _shots;
        SheruOutfit _outfit;
        HumanRunAnimator _human;
        bool _held;
        float _since, _queued, _flash, _show, _raised, _kick;

        void Start()
        {
            _shots = new Shot[bullets.Length];
            foreach (var b in bullets) b.gameObject.SetActive(false);
            flash.gameObject.SetActive(false);
            _outfit = game.rex.GetComponent<SheruOutfit>();
            _human = game.rex.GetComponent<HumanRunAnimator>();
            if (_outfit && _outfit.gun) _outfit.gun.gameObject.SetActive(false);
        }

        void OnEnable() { if (game) game.StateChanged += OnState; if (powerUps) powerUps.Expired += OnExpired; }
        void OnDisable() { if (game) game.StateChanged -= OnState; if (powerUps) powerUps.Expired -= OnExpired; }

        /// <summary>The shoot button went down or up.</summary>
        public void Trigger(bool down)
        {
            _held = down && powerUps.IsActive(PowerUpId.Gun) && game.State == GameState.Playing;
            if (_held) _queued = 0.35f; // a tap is not lost if he cannot shoot at this very moment
        }

        /// <summary>What was only there for the gun goes with it.</summary>
        void OnExpired(PowerUpDefinition d)
        {
            if (d.id != PowerUpId.Gun) return;
            for (var o = game.spawner.NextExtra(); o; o = game.spawner.NextExtra()) Break(o);
        }

        void OnState(GameState s)
        {
            _held = false; _queued = 0f;
            if (s != GameState.Home && s != GameState.GameOver || _shots == null) return;
            for (int i = 0; i < _shots.Length; i++) Stop(i);
        }

        void Update()
        {
            if (!_outfit || !_outfit.gun || !_human) return;
            float dt = FrameStep.Delta;
            bool on = powerUps.IsActive(PowerUpId.Gun) && !game.rex.IsDefeated;

            // The gun pops into his hand and out again.
            _show = Mathf.MoveTowards(_show, on ? 1f : 0f, (dt > 0f ? dt : 0f) / 0.18f);
            var gun = _outfit.gun;
            if (gun.gameObject.activeSelf != _show > 0f) gun.gameObject.SetActive(_show > 0f);
            if (_show > 0f) gun.localScale = Vector3.one * (_show * (1f + 0.35f * Mathf.Sin(_show * Mathf.PI)));
            _raised = Mathf.MoveTowards(_raised, on ? 1f : 0f, dt / 0.16f);

            _kick = Mathf.MoveTowards(_kick, 0f, dt / 0.13f);
            if (_outfit.slide) _outfit.slide.localPosition = new Vector3(-0.055f * Mathf.Sin(_kick * Mathf.PI * 0.5f), 0f, 0f);

            _since += dt;
            if (!on) { _held = false; _queued = 0f; }
            game.spawner.ExtraUntil = on ? game.scroller.Distance + game.scroller.Speed * Mathf.Max(0f, powerUps.Remaining(PowerUpId.Gun) - 0.8f) : 0f;
            TrackObject target = null;
            float pitch = 0f;
            if (on && game.State == GameState.Playing)
            {
                target = game.spawner.NextTarget(0.5f, reach);
                if (target)
                {
                    var to = Centre(target) - _outfit.muzzle.position;
                    pitch = Mathf.Clamp(Mathf.Atan2(to.y, Mathf.Max(0.5f, to.x)) * Mathf.Rad2Deg, -40f, 40f);
                }
                // Holds fire while he is upside down in a flip; the tap waits.
                if (_raised >= 1f && !_human.StuntActive)
                {
                    if (_queued > 0f ? _since >= tapInterval : _held && _since >= holdInterval) Fire(target);
                    _queued -= dt;
                }
            }
            _human.Aim(on ? 1f : 0f, pitch);

            MoveBullets(dt);
            _flash -= dt;
            if (flash.gameObject.activeSelf)
            {
                if (_flash <= 0f) flash.gameObject.SetActive(false);
                else flash.position = _outfit.muzzle.position;
            }
        }

        static Vector3 Centre(TrackObject o) => o.transform.position + (Vector3)o.Spec.Hitbox.center;

        void Fire(TrackObject target)
        {
            int i = 0;
            while (i < _shots.Length && _shots[i].live) i++;
            if (i == _shots.Length) return;
            _since = _queued = 0f;
            var from = _outfit.muzzle.position;
            from.z = game.scroller.trackZ - 0.25f; // the near hand; the bullet closes in on the track as it flies
            if (target) target.targeted = true;
            _shots[i] = new Shot { target = target, dir = target ? (Centre(target) - from).normalized : Vector3.right, life = 0.6f, live = true };
            bullets[i].SetPositionAndRotation(from, Quaternion.FromToRotation(Vector3.right, _shots[i].dir));
            bullets[i].gameObject.SetActive(true);
            _flash = 0.05f;
            flash.SetPositionAndRotation(_outfit.muzzle.position, Quaternion.Euler(UnityEngine.Random.Range(0f, 360f), 0f, 0f));
            flash.localScale = Vector3.one * UnityEngine.Random.Range(0.85f, 1.2f);
            flash.gameObject.SetActive(true);
            _human.Recoil();
            _kick = 1f;
            if (game.fx) game.fx.Casing(_outfit.slide ? _outfit.slide.position : from, game.scroller.Speed);
            Fired?.Invoke();
        }

        void MoveBullets(float dt)
        {
            if (dt <= 0f) return;
            for (int i = 0; i < _shots.Length; i++)
            {
                if (!_shots[i].live) continue;
                var s = _shots[i];
                s.life -= dt;
                var from = bullets[i].position;
                // The target keeps rolling towards him: follow it. If it is gone, fly straight on.
                if (s.target && (!s.target.targeted || s.target.consumed || !s.target.isActiveAndEnabled)) s.target = null;
                if (!s.target)
                {
                    float ahead = from.x - game.rex.transform.position.x + 0.3f;
                    s.target = ahead < reach ? game.spawner.NextTarget(ahead, reach) : null; // one that has just come into view
                    if (s.target) s.target.targeted = true;
                }
                if (s.target) { var to = Centre(s.target) - from; if (to.x > 0.05f) s.dir = to.normalized; }
                var at = from + s.dir * (bulletSpeed * dt);
                _shots[i] = s;

                var hit = game.spawner.ObstacleBetween(from, at);
                if (!hit && s.target && at.x >= Centre(s.target).x - 0.1f) hit = s.target; // what he aims at, he hits
                if (hit)
                {
                    Stop(i);
                    Break(hit);
                    continue;
                }
                if (s.life <= 0f || at.y < game.rex.groundY - 1f) { Stop(i); continue; }
                bullets[i].SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.right, s.dir));
            }
        }

        void Break(TrackObject o)
        {
            var box = o.Spec.Hitbox;
            if (game.fx) game.fx.Shatter(Centre(o), new Vector2(box.MaxX - box.MinX, box.Top - box.Bottom), o.fxColor, game.scroller.Speed);
            if (game.cameraRig) game.cameraRig.Shake(0.12f, 0.05f);
            Destroyed?.Invoke(o);
            game.spawner.Remove(o);
        }

        void Stop(int i)
        {
            if (_shots[i].target) _shots[i].target.targeted = false; // missed: it can be shot at again
            _shots[i] = default;
            bullets[i].gameObject.SetActive(false);
        }
    }
}
