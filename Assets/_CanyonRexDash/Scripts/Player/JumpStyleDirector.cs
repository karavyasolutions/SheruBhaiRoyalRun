using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Picks the style of every jump from the obstacle it clears. Looks only: height, timing and hitbox of the
    /// jump never change. While he holds the gun he jumps straight, so that he can keep aiming.
    /// </summary>
    public sealed class JumpStyleDirector : MonoBehaviour
    {
        public GameManager game;
        public PowerUpController powerUps;
        public JumpStyleSettings settings;

        HumanRunAnimator _human;
        float _nextCinematic;
        int _run = -1;

        void OnEnable()
        {
            _human = game.rex.GetComponent<HumanRunAnimator>();
            game.rex.Jumped += OnJumped;
            game.ItemCollected += OnItem;
        }

        void OnDisable()
        {
            if (game && game.rex) game.rex.Jumped -= OnJumped;
            if (game) game.ItemCollected -= OnItem;
        }

        /// <summary>His body notices what he picks up.</summary>
        void OnItem(TrackObject o)
        {
            if (!_human) return;
            float height = (o.transform.position.y + o.Spec.Hitbox.center.y - game.rex.transform.position.y - 1f) / 1.6f;
            _human.Collect(TrackCatalog.CoinWorth(o.kind) == 0, height);
        }

        void OnJumped()
        {
            if (!_human || !settings || game.State != GameState.Playing) return;
            if (_run != game.RunCount) { _run = game.RunCount; _nextCinematic = Time.time + settings.cinematicEvery * 0.5f; }
            if (game.rex.JustAirJumped && TallAhead())
            {
                // The big moment: over the arrow obstacle in slow motion.
                _human.BeginStunt(JumpStyle.CinematicFlip);
                game.SlowMotion(settings.tallSpeed, settings.tallSeconds);
                _nextCinematic = Time.time + settings.cinematicEvery;
                return;
            }
            if (powerUps && powerUps.IsActive(PowerUpId.Gun)) return;
            if (game.rex.JustAirJumped)
            {
                if (!_human.StuntActive) _human.BeginStunt(JumpStyle.FrontFlip); // the second jump always goes high
                return;
            }

            var style = StyleForNextObstacle();
            if (style != JumpStyle.Normal && Time.time >= _nextCinematic && Random.value < settings.cinematicChance)
            {
                style = JumpStyle.CinematicFlip;
                _nextCinematic = Time.time + settings.cinematicEvery;
                game.SlowMotion(settings.cinematicSpeed, settings.cinematicSeconds);
            }
            _human.BeginStunt(style);
        }

        bool TallAhead()
        {
            var o = game.spawner.NextObstacle(-0.6f, Mathf.Max(4f, game.scroller.Speed * settings.lookAhead));
            return o && o.kind == TrackItemKind.Tower;
        }

        JumpStyle StyleForNextObstacle()
        {
            float reach = Mathf.Max(3f, game.scroller.Speed * settings.lookAhead);
            var first = game.spawner.NextObstacle(0f, reach);
            if (!first || first.kind == TrackItemKind.Tower) return JumpStyle.Normal; // the flip comes with the second jump
            var style = settings.StyleFor(first.kind);
            if (style != JumpStyle.Normal) return style;
            float x = first.transform.position.x - game.rex.transform.position.x;
            return game.spawner.NextObstacle(x + 0.2f, Mathf.Min(reach, x + 3.4f)) ? JumpStyle.FrontFlip : JumpStyle.Normal;
        }
    }
}
