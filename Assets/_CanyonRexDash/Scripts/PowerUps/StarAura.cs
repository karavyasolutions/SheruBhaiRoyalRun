using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>The star power-up around him: golden light on his edges, a shield bubble, a ring on the road,
    /// a few stars circling and a thin trail of sparks. Blinks before it ends.</summary>
    [DefaultExecutionOrder(25)]
    public sealed class StarAura : MonoBehaviour
    {
        public GameManager game;
        public PowerUpController powerUps;
        [Tooltip("Switched on while the star runs.")]
        public Transform ring;
        public Transform[] stars;
        public Renderer glow;
        [Tooltip("The shield bubble, facing the camera.")]
        public Renderer shell;
        [Tooltip("Lies on the road under him.")]
        public Renderer floor;
        public float centreHeight = 1.35f, radius = 1.15f, degreesPerSecond = 150f, sparksPerSecond = 9f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock _block;
        static readonly int PowerGlowId = Shader.PropertyToID("_PowerGlow");
        SheruOutfit _outfit;
        MaterialPropertyBlock _body;
        float _show, _angle, _spark, _blink, _flare;

        void Awake() { _block = new MaterialPropertyBlock(); _body = new MaterialPropertyBlock(); _outfit = game.rex.GetComponent<SheruOutfit>(); ring.gameObject.SetActive(false); }

        void OnEnable()
        {
            powerUps.Activated += OnActivated;
            powerUps.Expired += OnExpired;
            powerUps.ObstacleBlasted += OnBlast;
        }

        void OnDisable()
        {
            powerUps.Activated -= OnActivated;
            powerUps.Expired -= OnExpired;
            powerUps.ObstacleBlasted -= OnBlast;
        }

        Vector3 Centre => game.rex.transform.position + Vector3.up * centreHeight;

        void OnActivated(PowerUpDefinition d)
        {
            if (d.id != PowerUpId.Star) return;
            _flare = 1f;
            if (!game.fx) return;
            game.fx.Shockwave(Centre, d.color, 6.5f);
            game.fx.Shockwave(Centre, Color.white, 4.2f);
            game.fx.Spark(Centre, d.color, 0f, 18);
        }

        void OnBlast(TrackObject o) => _flare = Mathf.Max(_flare, 0.7f); // the shield lights up

        void OnExpired(PowerUpDefinition d) { if (d.id == PowerUpId.Star && game.fx) game.fx.Shockwave(Centre, d.color * 0.8f, 2.4f); }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            bool on = powerUps.IsActive(PowerUpId.Star);
            if (dt > 0f || !on) _show = Mathf.MoveTowards(_show, on ? 1f : 0f, Time.unscaledDeltaTime / 0.25f);
            if (ring.gameObject.activeSelf != _show > 0f) ring.gameObject.SetActive(_show > 0f);
            if (_show <= 0f) { Light(Color.clear); return; }
            _flare = Mathf.MoveTowards(_flare, 0f, Time.unscaledDeltaTime / 0.5f);

            _angle += degreesPerSecond * dt;
            _blink += dt;
            float pulse = powerUps.IsEnding(PowerUpId.Star) ? 0.4f + 0.6f * (0.5f + 0.5f * Mathf.Cos(_blink * 14f)) : 1f; // slower than a strobe
            ring.position = Centre;
            float grow = _show * _show * (3f - 2f * _show);
            for (int i = 0; i < stars.Length; i++)
            {
                float a = (_angle + i * 360f / stars.Length) * Mathf.Deg2Rad;
                stars[i].localPosition = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * 0.3f + Mathf.Sin(a * 2f + _blink) * 0.12f, Mathf.Sin(a) * radius * 0.7f);
                stars[i].localRotation = Quaternion.Euler(0f, 0f, _angle * (i % 2 == 0 ? 1f : -1f));
                stars[i].localScale = Vector3.one * (grow * Mathf.Lerp(0.6f, 1f, pulse));
            }
            var c = powerUps.Definition(PowerUpId.Star).color;
            c.a = 0.34f * grow * pulse;
            _block.SetColor(BaseColorId, c);
            glow.SetPropertyBlock(_block);

            var gold = powerUps.Definition(PowerUpId.Star).color;
            float breathe = 0.5f + 0.5f * Mathf.Sin(_blink * 4.2f);
            Tint(shell, gold, (0.5f + 0.12f * breathe + 0.35f * _flare) * grow * pulse);
            shell.transform.localScale = Vector3.one * (Mathf.Lerp(2.2f, 3.75f, grow) + 0.07f * breathe + 0.5f * _flare);
            float air = Mathf.Max(0f, game.rex.Height);
            Tint(floor, gold, 0.55f * grow * pulse / (1f + air));
            floor.transform.position = new Vector3(game.rex.transform.position.x, game.rex.groundY + 0.05f, game.rex.transform.position.z);
            floor.transform.localScale = Vector3.one * (2.5f + 0.2f * breathe);
            Light(new Color(1.0f, 0.68f, 0.2f) * ((0.75f + 0.25f * breathe + 0.8f * _flare) * grow * pulse));

            _spark += dt * sparksPerSecond;
            if (_spark >= 1f && game.fx) { _spark = 0f; game.fx.Trail(Centre + new Vector3(-0.35f, Random.Range(-0.9f, 0.9f), Random.Range(-0.3f, 0.3f)), powerUps.Definition(PowerUpId.Star).color, game.scroller.Speed); }
        }

        void Tint(Renderer r, Color c, float alpha) { c.a = alpha; _block.SetColor(BaseColorId, c); r.SetPropertyBlock(_block); }

        bool _lit;
        void Light(Color c)
        {
            if (!_outfit || !_outfit.body || (!_lit && c.maxColorComponent <= 0f)) return;
            _lit = c.maxColorComponent > 0f;
            _body.SetColor(PowerGlowId, c);
            _outfit.body.SetPropertyBlock(_lit ? _body : null);
        }
    }
}
