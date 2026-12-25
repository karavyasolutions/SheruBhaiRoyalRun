using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// The hoverboard power-up: puts the board under his feet while it runs. When it takes a crash for him
    /// the board snaps in two while he is thrown over in a quick flip and comes down running.
    /// </summary>
    [DefaultExecutionOrder(26)] // after the character has been posed
    public sealed class HoverboardRider : MonoBehaviour
    {
        public GameManager game;
        public PowerUpController powerUps;
        [Tooltip("A second board in the scene: the one that flies away.")]
        public Transform loose;
        [Tooltip("The two halves of a broken board.")]
        public Transform[] halves;
        [Min(0f)] public float sparksPerSecond = 12f;

        SheruOutfit _outfit;
        HumanRunAnimator _human;
        float _show, _spark, _touchdown, _streak, _floor, _size;
        struct Flying { public Transform t; public Vector3 velocity, spin; public float left; }
        readonly Flying[] _flying = new Flying[2];

        void Awake()
        {
            _outfit = game.rex.GetComponent<SheruOutfit>();
            _human = game.rex.GetComponent<HumanRunAnimator>();
            Clear();
            if (_outfit && _outfit.board) _outfit.board.gameObject.SetActive(false);
        }

        void Clear()
        {
            loose.gameObject.SetActive(false);
            foreach (var h in halves) h.gameObject.SetActive(false);
            for (int i = 0; i < _flying.Length; i++) _flying[i].left = 0f;
        }

        void OnEnable()
        {
            powerUps.Activated += OnActivated;
            powerUps.Expired += OnExpired;
            powerUps.BoardBroken += OnBroken;
            game.StateChanged += OnState;
            game.rex.Landed += OnLanded;
        }

        void OnDisable()
        {
            powerUps.Activated -= OnActivated;
            powerUps.Expired -= OnExpired;
            powerUps.BoardBroken -= OnBroken;
            if (game) { game.StateChanged -= OnState; if (game.rex) game.rex.Landed -= OnLanded; }
        }

        void OnState(GameState s)
        {
            if (s != GameState.Home && s != GameState.GameOver) return;
            _show = _touchdown = 0f;
            Clear();
            if (_outfit && _outfit.board) _outfit.board.gameObject.SetActive(false);
        }

        void OnActivated(PowerUpDefinition d)
        {
            if (d.id == PowerUpId.Board && game.fx) game.fx.Shockwave(game.rex.transform.position + Vector3.up * 0.4f, d.color, 3f);
        }

        /// <summary>Touchdown: a ring on the road and sparks off the tail.</summary>
        void OnLanded(float impact)
        {
            if (!powerUps.IsActive(PowerUpId.Board) || !game.fx || game.State != GameState.Playing) return;
            var color = powerUps.Definition(PowerUpId.Board).color;
            var at = game.rex.transform.position;
            game.fx.Shockwave(at + Vector3.up * 0.12f, color, Mathf.Lerp(1.4f, 2.4f, impact));
            for (int i = 0; i < 4; i++) game.fx.Trail(at + new Vector3(-0.45f - i * 0.12f, 0.14f, (i - 1.5f) * 0.12f), color, game.scroller.Speed);
        }

        /// <summary>Time is up: it glides on ahead without him.</summary>
        void OnExpired(PowerUpDefinition d)
        {
            if (d.id != PowerUpId.Board) return;
            _human.HopOff();
            if (Drop()) Throw(0, loose, new Vector3(7f, 2.2f, 0f), new Vector3(0f, 0f, 60f), 0.8f);
        }

        void OnBroken(TrackObject obstacle)
        {
            var at = game.rex.transform.position + new Vector3(0.75f, 0.7f, 0f);
            if (game.fx) game.fx.Smash(at, powerUps.Definition(PowerUpId.Board).color, obstacle.fxColor);
            if (game.cameraRig) { game.cameraRig.Shake(0.42f, 0.55f); game.cameraRig.Kick(0.13f); }
            _human.Vault();
            _touchdown = HumanRunAnimator.VaultSeconds;
            if (Drop())
            {
                Throw(0, halves[0], new Vector3(4.5f, 7.5f, -2f), new Vector3(60f, 120f, -760f), 1.1f);  // the nose, over the obstacle
                Throw(1, halves[1], new Vector3(-6.5f, 5.2f, -1.2f), new Vector3(-80f, 60f, 900f), 1f);  // the tail, back down the road
            }
            game.Punch(0.13f);
        }

        /// <summary>Takes the board from under his feet.</summary>
        bool Drop()
        {
            if (!_outfit || !_outfit.board) return false;
            Follow();
            Clear();
            _size = _outfit.board.lossyScale.x;
            _floor = game.rex.transform.position.y - game.rex.Height + 0.15f;
            _outfit.board.gameObject.SetActive(false);
            _show = 0f;
            return true;
        }

        /// <summary>From where the board was.</summary>
        void Throw(int slot, Transform piece, Vector3 velocity, Vector3 spin, float seconds)
        {
            piece.SetPositionAndRotation(_outfit.board.position, _outfit.board.rotation);
            piece.localScale = Vector3.one * _size;
            piece.gameObject.SetActive(true);
            _flying[slot] = new Flying { t = piece, velocity = velocity, spin = spin, left = seconds };
        }

        void Follow()
        {
            _outfit.board.localPosition = _human.BoardPosition;
            _outfit.board.localRotation = _human.BoardRotation;
        }

        void LateUpdate()
        {
            if (!_outfit || !_outfit.board || !_human) return;
            float dt = FrameStep.Delta;
            bool on = powerUps.IsActive(PowerUpId.Board) && !game.rex.IsDefeated;
            _human.Ride(on ? 1f : 0f);
            _show = on ? Mathf.MoveTowards(_show, 1f, dt / 0.22f) : 0f;
            if (_outfit.board.gameObject.activeSelf != on) _outfit.board.gameObject.SetActive(on);
            if (on)
            {
                Follow();
                float blink = powerUps.IsEnding(PowerUpId.Board) ? 0.94f + 0.06f * Mathf.Cos(powerUps.Remaining(PowerUpId.Board) * 18f) : 1f;
                _outfit.board.localScale = Vector3.one * (_show * (1f + 0.3f * Mathf.Sin(_show * Mathf.PI)) * blink);
                _spark += dt * sparksPerSecond;
                if (_spark >= 1f && game.fx) { _spark = 0f; game.fx.Trail(_outfit.board.TransformPoint(new Vector3(-0.52f, -0.04f, 0f)), powerUps.Definition(PowerUpId.Board).color, game.scroller.Speed); }
            }

            if (_touchdown > 0f && !game.rex.IsDefeated)
            {
                var color = powerUps.Definition(PowerUpId.Board).color;
                var at = game.rex.transform.position;
                _touchdown -= dt;
                _streak += dt * 45f; // light trailing behind the flip
                if (_streak >= 1f && game.fx) { _streak = 0f; game.fx.Trail(at + new Vector3(-0.3f, 1.2f + Mathf.Sin(_touchdown * 40f) * 0.7f, 0f), color, game.scroller.Speed); }
                if (_touchdown <= 0f)
                {
                    if (game.fx) { game.fx.Shockwave(at + Vector3.up * 0.12f, color, 2.6f); game.fx.Spark(at + Vector3.up * 0.15f, color, game.scroller.Speed, 8); }
                    if (game.cameraRig) game.cameraRig.Shake(0.16f, 0.14f);
                }
            }

            for (int i = 0; i < _flying.Length; i++)
            {
                ref var f = ref _flying[i];
                if (f.left <= 0f) continue;
                f.left -= dt;
                if (f.left <= 0f) { f.t.gameObject.SetActive(false); continue; }
                f.velocity.y -= 17f * dt;
                f.t.position += f.velocity * dt;
                if (f.t.position.y < _floor && f.velocity.y < 0f) { f.velocity.y *= -0.45f; f.spin *= 0.6f; } // clatters on the road
                f.t.Rotate(f.spin * dt, Space.World);
                f.t.localScale = Vector3.one * (_size * Mathf.Clamp01(f.left / 0.25f));
            }
        }
    }
}
