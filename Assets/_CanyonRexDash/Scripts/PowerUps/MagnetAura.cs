using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>The magnet power-up: he holds a magnet out in front of him and faint rings close in on it, the way the money does.
    /// It is in his near hand; while that one has the gun, he holds it up in the other.</summary>
    [DefaultExecutionOrder(25)]
    public sealed class MagnetAura : MonoBehaviour
    {
        public GameManager game;
        public PowerUpController powerUps;
        public Transform magnet;
        [Tooltip("Rings that shrink towards the magnet, facing the camera.")]
        public Renderer[] rings;
        [Tooltip("His fist, in the space of the forearm.")]
        public Vector3 fist = new Vector3(0.02f, -0.33f, 0.08f);
        [Tooltip("From the fist to the middle of the magnet, metres.")]
        [Min(0f)] public float grip = 0.165f;
        [Min(0.1f)] public float ringSeconds = 0.9f;
        [Min(0.5f)] public float ringSize = 3.2f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock _block;
        HumanRunAnimator _human;
        float _show, _time, _tug;
        bool _far;

        void Awake() { _human = game.rex.GetComponent<HumanRunAnimator>(); _block = new MaterialPropertyBlock(); Visible(false); }

        void OnEnable() { powerUps.Activated += OnActivated; game.ItemCollected += OnItem; }
        void OnDisable() { powerUps.Activated -= OnActivated; if (game) game.ItemCollected -= OnItem; }

        void OnActivated(PowerUpDefinition d)
        {
            if (d.id == PowerUpId.Magnet && game.fx) game.fx.Shockwave(game.rex.transform.position + new Vector3(0.9f, 1.6f, 0f), d.color, 3.4f);
        }

        void OnItem(TrackObject o) { if (TrackCatalog.CoinWorth(o.kind) > 0) _tug = 1f; }

        void Visible(bool on)
        {
            magnet.gameObject.SetActive(on);
            foreach (var r in rings) r.gameObject.SetActive(on);
        }

        void LateUpdate()
        {
            bool on = powerUps.IsActive(PowerUpId.Magnet) && !game.rex.IsDefeated;
            bool far = powerUps.IsActive(PowerUpId.Gun);
            if (far != _far) { _far = far; _show = Mathf.Min(_show, 0.01f); } // changes hands
            _human.Hold(on && !far ? 1f : 0f, on && far ? 1f : 0f);
            _show = Mathf.MoveTowards(_show, on ? 1f : 0f, Time.unscaledDeltaTime / 0.22f);
            if (magnet.gameObject.activeSelf != _show > 0f) Visible(_show > 0f);
            if (_show <= 0f) return;
            float dt = Time.deltaTime;
            _time += dt;
            _tug = Mathf.MoveTowards(_tug, 0f, dt / 0.15f);
            float blink = powerUps.IsEnding(PowerUpId.Magnet) ? 0.55f + 0.45f * Mathf.Cos(_time * 14f) : 1f;
            var arm = _far ? _human.elbowR : _human.elbowL; var hand = _far ? _human.handR : _human.handL;
            var inFist = _far && hand ? new Vector3(fist.x, fist.y, -fist.z) : fist;
            if (hand) { inFist -= hand.localPosition; arm = hand; } // with a wrist it follows the hand itself
            var turn = arm.rotation * Quaternion.Euler(0f, 0f, -90f); // open end away from the hand
            var at = arm.TransformPoint(inFist) + turn * new Vector3(grip, 0f, 0f);
            magnet.SetPositionAndRotation(at, turn);
            game.spawner.MagnetOffset = at - game.rex.transform.position; // the money goes there
            magnet.localScale = Vector3.one * (_show * (1f + 0.16f * _tug));
            var c = powerUps.Definition(PowerUpId.Magnet).color;
            for (int i = 0; i < rings.Length; i++)
            {
                float k = Mathf.Repeat(_time / ringSeconds + i / (float)rings.Length, 1f);
                rings[i].transform.position = at + new Vector3(0.25f, 0f, 0.5f);
                rings[i].transform.localScale = Vector3.one * Mathf.Lerp(ringSize, 0.5f, k * k * 0.4f + k * 0.6f);
                c.a = 0.34f * Mathf.Sin(k * Mathf.PI) * _show * Mathf.Max(0.2f, blink);
                _block.SetColor(BaseColorId, c);
                rings[i].SetPropertyBlock(_block);
            }
        }
    }
}
