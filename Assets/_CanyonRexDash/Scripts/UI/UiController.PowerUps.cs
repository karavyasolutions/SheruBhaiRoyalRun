using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CanyonRexDash.UI
{
    /// <summary>The power-ups on the HUD, next to the pause button: grey until collected, then lit with a circular clock and the seconds left.
    /// While the star runs there is also a strip in the top middle that says so and drains.</summary>
    public sealed partial class UiController
    {
        [Tooltip("Shown on the HUD.")]
        public PowerUpController powerUps;

        sealed class PowerBadge
        {
            public PowerUpId id;
            public Color color;
            public RectTransform rect;
            public Image back, ring, icon;
            public TextMeshProUGUI seconds;
            public float lit, fill;
            public int shown = -1;
        }

        PowerBadge[] _badges = new PowerBadge[0];
        static readonly Color BadgeOff = new Color(0.62f, 0.64f, 0.72f, 0.42f);

        void BuildPowerUpHud()
        {
            if (!powerUps) return;
            // Right to left, ending just before the pause button (104 wide, 30 from the edge).
            _badges = new[]
            {
                BuildBadge(PowerUpId.Star, skin.star, -502f), BuildBadge(PowerUpId.Gun, skin.gun, -386f),
                BuildBadge(PowerUpId.Magnet, skin.magnet, -270f), BuildBadge(PowerUpId.Board, skin.board, -154f),
            };
            BuildStarStrip();
            BuildShootButton();
        }

        // ---- shoot button: bottom left, only while he has the gun
        GunWeapon _gun;
        RectTransform _shootRect;
        CanvasGroup _shoot;
        Image _shootRing, _shootGlow;
        float _shootShow, _shootGuard;

        void BuildShootButton()
        {
            _gun = FindAnyObjectByType<GunWeapon>(FindObjectsInactive.Include);
            if (!_gun) return;
            var d = powerUps.Definition(PowerUpId.Gun);
            var tint = d ? d.color : Cream;
            _shoot = Group(_hud.transform, "Shoot");
            _shootRect = (RectTransform)_shoot.transform;
            Place(_shootRect, new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(176f, 270f), new Vector2(236f, 236f));
            _shootGlow = Img(_shootRect, "Glow", skin.glow, tint);
            Stretch(_shootGlow.rectTransform, -70f, -70f, -70f, -70f);
            var body = Img(_shootRect, "Button", skin.circle, new Color(0.05f, 0.12f, 0.16f, 0.82f));
            Stretch(body.rectTransform);
            body.gameObject.AddComponent<UiPress>().pressedScale = 0.86f;
            body.gameObject.AddComponent<UiHold>().onChange = _gun.Trigger;
            var track = Img(body.transform, "Track", skin.timerRing, new Color(1f, 1f, 1f, 0.18f));
            Stretch(track.rectTransform);
            _shootRing = Img(body.transform, "Time", skin.timerRing, tint);
            Stretch(_shootRing.rectTransform);
            _shootRing.type = Image.Type.Filled;
            _shootRing.fillMethod = Image.FillMethod.Radial360;
            _shootRing.fillOrigin = (int)Image.Origin360.Top;
            _shootRing.fillClockwise = false;
            var icon = Img(body.transform, "Icon", skin.gun, Color.white);
            Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(112f, 112f));
            var label = Txt(body.transform, "Label", "SHOOT", 32f, tint, TextAlignmentOptions.Center, skin.outlined);
            Place(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -56f), new Vector2(180f, 40f));
            foreach (var im in _shootRect.GetComponentsInChildren<Image>()) im.raycastTarget = im == body;
            label.raycastTarget = false;
            _shoot.alpha = 0f;
            _shoot.gameObject.SetActive(false);
        }

        void TickShootButton(float dt)
        {
            if (!_shoot) return;
            bool on = powerUps.IsActive(PowerUpId.Gun);
            _shootGuard = on ? 0.7f : _shootGuard - dt; // a thumb that is still tapping there when the gun goes does not jump
            _shootShow = Mathf.MoveTowards(_shootShow, on ? 1f : 0f, dt / 0.22f);
            if (_shoot.gameObject.activeSelf != _shootShow > 0f) _shoot.gameObject.SetActive(_shootShow > 0f);
            if (_shootShow <= 0f) return;
            _shoot.alpha = _shootShow;
            _shootRect.localScale = Vector3.one * (Mathf.Lerp(0.5f, 1f, _shootShow) + 0.16f * Mathf.Sin(_shootShow * Mathf.PI));
            _shootRing.fillAmount = powerUps.Remaining01(PowerUpId.Gun);
            var tint = powerUps.Definition(PowerUpId.Gun).color;
            _shootRing.color = powerUps.IsEnding(PowerUpId.Gun) ? Color.Lerp(Red, tint, 0.35f) : tint;
            tint.a = 0.22f + 0.1f * Mathf.Sin(Time.unscaledTime * 5f);
            _shootGlow.color = tint;
        }

        bool OverShootButton(Vector2 screenPos) =>
            _shoot && _shootGuard > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(_shootRect, screenPos, null, out var p) && p.magnitude < 160f;

        // ---- "star power on"
        CanvasGroup _starStrip;
        Image _starBar, _starIcon;
        RectTransform _starRect;
        float _starShow;

        void BuildStarStrip()
        {
            var d = powerUps.Definition(PowerUpId.Star);
            var gold = d ? d.color : Gold;
            _starStrip = Group(_hud.transform, "StarStrip");
            _starStrip.blocksRaycasts = false;
            _starRect = (RectTransform)_starStrip.transform;
            Place(_starRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -172f), new Vector2(470f, 70f));
            var glow = Img(_starRect, "Glow", skin.glow, new Color(gold.r, gold.g, gold.b, 0.4f));
            Stretch(glow.rectTransform, -90f, -90f, -60f, -60f);
            var body = Img(_starRect, "Body", skin.round, new Color(0.13f, 0.1f, 0.05f, 0.88f));
            Stretch(body.rectTransform);
            Hairline(body, 28f);
            _starIcon = Img(_starRect, "Icon", skin.star, gold);
            Place(_starIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(42f, 0f), new Vector2(50f, 50f));
            var label = Txt(_starRect, "Label", "STAR POWER ON", 30f, Cream, TextAlignmentOptions.Left, skin.outlined);
            Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(80f, -7f), new Vector2(370f, 38f));
            var track = Img(_starRect, "Track", skin.round, new Color(1f, 1f, 1f, 0.14f));
            Place(track.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(80f, 13f), new Vector2(364f, 10f));
            track.pixelsPerUnitMultiplier = 6f;
            _starBar = Img(_starRect, "Bar", skin.round, gold);
            Place(_starBar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(80f, 13f), new Vector2(364f, 10f));
            _starBar.pixelsPerUnitMultiplier = 6f;
            foreach (var im in _starRect.GetComponentsInChildren<Image>()) im.raycastTarget = false;
            label.raycastTarget = false;
            _starStrip.alpha = 0f;
        }

        void TickStarStrip(float dt)
        {
            if (!_starStrip) return;
            bool on = powerUps.IsActive(PowerUpId.Star);
            _starShow = Mathf.MoveTowards(_starShow, on ? 1f : 0f, dt / 0.28f);
            _starStrip.alpha = _starShow;
            if (_starShow <= 0f) return;
            float e = 1f - (1f - _starShow) * (1f - _starShow);
            float over = Mathf.Sin(_starShow * Mathf.PI) * 0.12f;
            _starRect.localScale = Vector3.one * (Mathf.Lerp(0.6f, 1f, e) + over);
            float left = powerUps.Remaining01(PowerUpId.Star);
            _starBar.rectTransform.sizeDelta = new Vector2(Mathf.Max(10f, 364f * left), 10f);
            bool ending = powerUps.IsEnding(PowerUpId.Star);
            float beat = 0.5f + 0.5f * Mathf.Cos(powerUps.Remaining(PowerUpId.Star) * Mathf.PI * 2f);
            _starBar.color = ending ? Color.Lerp(Red, powerUps.Definition(PowerUpId.Star).color, beat * 0.5f) : powerUps.Definition(PowerUpId.Star).color;
            _starIcon.rectTransform.localScale = Vector3.one * (1f + 0.1f * beat);
        }

        void OnBoardBroken(TrackObject o)
        {
            var b = Badge(PowerUpId.Board);
            if (b != null) Punch(b.rect, 0.8f);
            if (game.rex) Popup("BOARD GONE. KEEP RUNNING!", b != null ? b.color : Cream, HudPoint(game.rex.transform.position + Vector3.up * 4.4f));
        }

        PowerBadge BuildBadge(PowerUpId id, Sprite sprite, float right)
        {
            var d = powerUps.Definition(id);
            var b = new PowerBadge { id = id, color = d ? d.color : Gold };
            b.back = Img(_hud.transform, "Power_" + id, skin.circle, PillBg);
            b.back.raycastTarget = false;
            b.rect = b.back.rectTransform;
            Place(b.rect, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(right - 52f, -76f), new Vector2(104f, 104f));
            var track = Img(b.rect, "Track", skin.timerRing, new Color(1f, 1f, 1f, 0.13f));
            track.raycastTarget = false;
            Stretch(track.rectTransform);
            b.ring = Img(b.rect, "Time", skin.timerRing, b.color);
            b.ring.raycastTarget = false;
            Stretch(b.ring.rectTransform);
            b.ring.type = Image.Type.Filled;
            b.ring.fillMethod = Image.FillMethod.Radial360;
            b.ring.fillOrigin = (int)Image.Origin360.Top;
            b.ring.fillClockwise = false; // empties clockwise
            b.ring.fillAmount = 0f;
            b.icon = Img(b.rect, "Icon", sprite, BadgeOff);
            b.icon.raycastTarget = false;
            Stretch(b.icon.rectTransform, 25f, 25f, 25f, 25f);
            b.seconds = Txt(b.rect, "Seconds", "", 34f, Cream, TextAlignmentOptions.Center, skin.outlined);
            b.seconds.raycastTarget = false;
            Place(b.seconds.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(120f, 40f));
            return b;
        }

        void TickPowerUpHud()
        {
            if (!powerUps || !_hud || _hud.alpha <= 0f) return;
            float dt = Time.unscaledDeltaTime;
            TickStarStrip(dt);
            TickShootButton(dt);
            foreach (var b in _badges)
            {
                bool on = powerUps.IsActive(b.id);
                bool ending = powerUps.IsEnding(b.id);
                b.lit = Mathf.MoveTowards(b.lit, on ? 1f : 0f, dt / 0.25f);
                float want = powerUps.Remaining01(b.id);
                b.fill = want > b.fill ? Mathf.MoveTowards(b.fill, want, dt / 0.3f) : want; // fills up quickly, then follows the clock
                b.ring.fillAmount = b.fill;
                // In the last seconds the whole badge pulses once a second.
                float beat = ending ? 0.5f + 0.5f * Mathf.Cos(powerUps.Remaining(b.id) * Mathf.PI * 2f) : 1f;
                var ring = ending ? Color.Lerp(Red, b.color, 0.35f) : b.color;
                ring.a = b.lit;
                b.ring.color = ring;
                var icon = Color.Lerp(BadgeOff, b.color, b.lit);
                icon.a *= ending ? Mathf.Lerp(0.6f, 1f, beat) : 1f;
                b.icon.color = icon;
                b.back.color = Color.Lerp(PillBg, new Color(b.color.r * 0.22f, b.color.g * 0.22f, b.color.b * 0.26f, 0.82f), b.lit);
                b.seconds.alpha = b.lit;
                int s = on ? Mathf.CeilToInt(powerUps.Remaining(b.id)) : 0;
                if (s == b.shown) continue;
                b.shown = s;
                if (s > 0) b.seconds.SetText("{0}s", s);
            }
        }

        PowerBadge Badge(PowerUpId id)
        {
            foreach (var b in _badges) if (b.id == id) return b;
            return null;
        }

        void OnPowerUp(PowerUpDefinition d)
        {
            var b = Badge(d.id);
            if (b != null) Punch(b.rect, 1.25f);
            if (game.rex) Popup(d.title, d.color, HudPoint(game.rex.transform.position + Vector3.up * 3f));
        }

        void OnPowerUpOver(PowerUpDefinition d)
        {
            var b = Badge(d.id);
            if (b != null) Punch(b.rect, 0.85f);
        }
    }
}
