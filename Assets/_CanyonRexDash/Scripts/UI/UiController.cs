using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CanyonRexDash.UI
{
    /// <summary>
    /// All game UI, built in code from the generated UiSkin (uGUI + TextMeshPro): splash, home
    /// (logo, player name, best / rank / coins, stage cards, start), HUD (score, best, speed,
    /// coins, pause), banners and pop-ups, pause, game over, local ranks and settings.
    /// It only listens to GameManager events and calls its public commands.
    /// Layout is authored for a 1920×1080 landscape reference, scaled by height, inside the safe area.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public sealed partial class UiController : MonoBehaviour
    {
        public GameManager game;
        public AudioManager audioManager;
        public UiSkin skin;
        [Tooltip("The live 3D set behind the splash and home screens.")]
        public HomeShowcase showcase;
        public bool showSplash = true;
        [Min(0.5f)] public float splashDuration = 5f;

        // ------------------------------------------------------------------ palette
        static readonly Color Cream = Hex("#F5F1E6");
        static readonly Color CreamDim = Hex("#CFC6AE");
        static readonly Color Ink = Hex("#0C1130");
        static readonly Color Onyx = Hex("#0D0E13"), Smoke = Hex("#1E4A38"), GoldPlate = Hex("#F2BE4E"), Engraved = Hex("#2A1804");
        static readonly Color Row = new Color(0.02f, 0.03f, 0.03f, 0.72f);
        static readonly Color PanelLight = Hex("#3A3B46");
        static readonly Color PillBg = new Color(0.05f, 0.07f, 0.19f, 0.66f);
        static readonly Color Orange = Hex("#E2A83E");
        static readonly Color Gold = Hex("#F6CF7A");
        static readonly Color Teal = Hex("#0E6B48");
        static readonly Color Plum = Hex("#2C2D38");
        static readonly Color Red = Hex("#CB2748");
        static readonly Color Pink = Hex("#E08A1E");
        static readonly Color Green = Hex("#6CC24A");
        static readonly string[] DifficultyNames = { "EASY", "MEDIUM", "HARD" };
        static readonly Color[] DifficultyColors = { Hex("#6CC24A"), Hex("#FF9F1C"), Hex("#F2545B") };

        // ------------------------------------------------------------------ built UI
        RectTransform _canvasRect, _safe;
        CanvasGroup _splash, _home, _hud, _pause, _over, _ranks, _settings, _exit;
        CanvasGroup _modalDim;

        // home
        TMP_InputField _nameField;
        TextMeshProUGUI _homeBest, _homeRank, _homeCoins;
        RectTransform _startPulse;
        TextMeshProUGUI _stageName, _stageTag, _stageDiff;
        RectTransform _stageInfo, _lockInfo, _startShine, _wipe;
        readonly List<Image> _dots = new List<Image>();
        int _view; // stage shown in the carousel (may be locked, so not always the selected one)

        // hud
        TextMeshProUGUI _hudScore, _hudBest, _hudSpeed, _hudCoins;
        RectTransform _coinPill, _bestPill, _pauseRect;
        TextMeshProUGUI _banner, _bannerSub, _hint;
        CanvasGroup _bannerBox, _hintBox, _speech;
        CanvasGroup _captionBox;
        TextMeshProUGUI _speechText, _caption;
        RectTransform _cashButton;
        int _bossLine;
        RectTransform _overRays;
        readonly List<TextMeshProUGUI> _popups = new List<TextMeshProUGUI>();
        int _popupNext;

        /// <summary>A collected coin or diamond on its way from the track to the coin counter.</summary>
        sealed class Flight
        {
            public RectTransform rect;
            public Image rim, face;
            public bool busy;
            public int worth;
        }
        readonly List<Flight> _flights = new List<Flight>();
        int _coinsInFlight;
        Camera _cam;
        int _lastSpeedTenths = -1;

        // game over
        TextMeshProUGUI _overTitle, _overScore, _overDistance, _overCoins, _overBest, _overRank, _overUnlock;

        // ranks
        readonly List<RankRow> _rankRows = new List<RankRow>();
        TextMeshProUGUI _ranksEmpty;

        // toggles (pause + settings share state)
        readonly List<ToggleView> _toggles = new List<ToggleView>();

        // state
        GameState _shownState = (GameState)(-1);
        bool _splashActive;
        Rect _lastSafeArea;
        Vector2Int _lastScreen;
        bool _hintShown;

        sealed class RankRow
        {
            public GameObject root;
            public Image badge, bg;
            public TextMeshProUGUI rank, name, stage, score;
        }

        sealed class ToggleView
        {
            public Func<bool> get;
            public Action<bool> set;
            public Image knob, track, icon;
            public RectTransform knobRect;
            public bool round; // round icon button (pause screen) vs switch (settings)
        }

        // ================================================================== lifecycle

        void Awake()
        {
            if (!skin) { Debug.LogError("[UiController] No UiSkin assigned."); enabled = false; return; }
            EnsureEventSystem();
            BuildCanvas();
            BuildHud();
            BuildHome();
            BuildPause();
            BuildGameOver();
            BuildRanks();
            BuildSettings();
            BuildExit();
            BuildPrivacy();
            BuildCaption();
            BuildBannerStrip();
            BuildSplash();
            BuildWipe();
            BuildPowerUpHud();
            foreach (var g in new[] { _home, _hud, _pause, _over, _ranks, _settings, _exit, _privacy }) SetVisible(g, false);
            SetVisible(_modalDim, false);
            ApplySafeArea(true);
        }

        void OnEnable()
        {
            if (!game) return;
            game.StateChanged += OnState;
            if (powerUps) { powerUps.Activated += OnPowerUp; powerUps.Expired += OnPowerUpOver; powerUps.BoardBroken += OnBoardBroken; }
            game.ScoreChanged += OnScore;
            game.CoinsChanged += OnCoins;
            game.ItemCollected += OnItem;
            game.NearMiss += OnNearMiss;
            if (game.spawner) game.spawner.DoubleJumpAhead += OnDoubleJumpAhead;
            game.MilestoneReached += OnMilestone;
            game.NewRecord += OnRecord;
            game.RunEnded += OnRunEnded;
            game.StageChanged += OnStageChanged;
            game.RexHit += OnRexHit;
            if (audioManager) audioManager.Spoke += OnSpoke;
            if (game.rex) game.rex.Jumped += OnJumped;
            RexController.PointerGuard = IsOverHudButton;
        }

        void OnDisable()
        {
            if (RexController.PointerGuard == (Func<Vector2, bool>)IsOverHudButton) RexController.PointerGuard = null;
            if (!game) return;
            game.StateChanged -= OnState;
            if (powerUps) { powerUps.Activated -= OnPowerUp; powerUps.Expired -= OnPowerUpOver; powerUps.BoardBroken -= OnBoardBroken; }
            game.ScoreChanged -= OnScore;
            game.CoinsChanged -= OnCoins;
            game.ItemCollected -= OnItem;
            game.NearMiss -= OnNearMiss;
            if (game.spawner) game.spawner.DoubleJumpAhead -= OnDoubleJumpAhead;
            game.MilestoneReached -= OnMilestone;
            game.NewRecord -= OnRecord;
            game.RunEnded -= OnRunEnded;
            game.StageChanged -= OnStageChanged;
            game.RexHit -= OnRexHit;
            if (audioManager) audioManager.Spoke -= OnSpoke;
            if (game.rex) game.rex.Jumped -= OnJumped;
            game.KeysBlocked = false;
        }

        void Start()
        {
            if (showSplash) PlaySplash();
            if (game && _shownState != game.State) OnState(game.State);
        }

        void Update()
        {
            if (_overRays && _over.gameObject.activeSelf) _overRays.Rotate(0f, 0f, 9f * Time.unscaledDeltaTime);
            ApplySafeArea(false);
            RunTweens();
            if (!game) return;
            TickPowerUpHud();
            TickBanner();
            TickPrice();

            if (game.State == GameState.Playing)
            {
                int tenths = Mathf.RoundToInt(game.SpeedMultiplier * 10f);
                if (tenths != _lastSpeedTenths)
                {
                    _lastSpeedTenths = tenths;
                    _hudSpeed.SetText("{0:1}x", tenths / 10f);
                }
            }

            bool modal = _ranks.blocksRaycasts || _settings.blocksRaycasts || _exit.blocksRaycasts || _privacy.blocksRaycasts;
            bool typing = _nameField && _nameField.isFocused;
            game.KeysBlocked = modal || typing || _splashActive || AdService.Covering;
            var kb = Keyboard.current; // Android's back button is Escape
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (modal) CloseModals();
                else if (game.State == GameState.Home && !_splashActive && !typing) OpenModal(_exit);
            }
            if (_startPulse && _home.alpha > 0f)
            {
                float s = 1f + 0.035f * Mathf.Sin(Time.unscaledTime * 4.2f);
                _startPulse.localScale = new Vector3(s, s, 1f);
                // A glint runs across the button every few seconds.
                float g = Mathf.Repeat(Time.unscaledTime, 2.6f) / 0.7f;
                _startShine.anchoredPosition = new Vector2(Mathf.Lerp(-460f, 460f, g), 0f);
            }
        }

        bool IsOverHudButton(Vector2 screenPos)
        {
            if (!_pauseRect || !_hud || _hud.alpha < 0.5f) return false;
            if (OverShootButton(screenPos)) return true;
            // Generous margin: a thumb near the pause button should never jump instead.
            var r = _pauseRect;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(r, screenPos, null, out var local))
            {
                var rect = r.rect;
                rect.xMin -= 40f; rect.xMax += 40f; rect.yMin -= 40f; rect.yMax += 40f;
                return rect.Contains(local);
            }
            return false;
        }

        // ================================================================== game events

        void OnState(GameState s)
        {
            var prev = _shownState;
            _shownState = s;
            if (showcase && (prev == GameState.Home) != (s == GameState.Home) && (int)prev >= 0) Wipe();
            switch (s)
            {
                case GameState.Home:
                    CloseModals();
                    _view = game.CurrentStageIndex;
                    RefreshHome();
                    Show(_hud, false);
                    Show(_pause, false);
                    Show(_over, false);
                    if (!_splashActive) Show(_home, true, new Vector2(0f, -120f));
                    break;

                case GameState.Playing:
                    CloseModals();
                    Show(_home, false);
                    Show(_pause, false);
                    Show(_over, false);
                    Show(_hud, true, new Vector2(0f, 60f));
                    if (prev != GameState.Paused)
                    {
                        _lastSpeedTenths = -1;
                        ClearFlights();
                        OnScore(game.Score);
                        OnCoins(game.Coins);
                        HideHint();
                        if (game.CurrentStage) Banner(game.CurrentStage.displayName.ToUpperInvariant(), "CHALO!", game.CurrentStage.accent);
                        if (!SaveData.TutorialSeen) ShowHint();
                    }
                    break;

                case GameState.Paused:
                    RefreshToggles();
                    Show(_pause, true, Vector2.zero, true);
                    break;

                case GameState.GameOver:
                    HideHint();
                    Show(_pause, false);
                    break; // the panel appears from OnRunEnded after a short beat
            }
        }

        void OnScore(int score)
        {
            if (!_hudScore) return;
            _hudScore.SetText("{0}", score);
            int best = Mathf.Max(game.BestScore, score);
            _hudBest.SetText("{0}", best);
        }

        void OnCoins(int coins)
        {
            if (_hudCoins) _hudCoins.SetText("{0}", Mathf.Max(0, coins - _coinsInFlight));
        }

        void OnItem(TrackObject item)
        {
            if (!item) return;
            if (TrackCatalog.IsPowerUp(item.kind)) return; // UiController.PowerUps shows these
            var from = HudPoint(item.transform.position);
            if (item.kind == TrackItemKind.Coin) { Fly(from, item.kind); return; } // so many of these: no text, no jumping counter
            string points = "+" + TrackCatalog.CoinWorth(item.kind) * game.coinValue;
            if (item.kind == TrackItemKind.Crown) points = "ROYAL CROWN! " + points;
            Popup(points, ItemColor(item.kind), from + new Vector2(0f, 40f));
            if (!Fly(from, item.kind)) Punch(_coinPill, 1.18f);
        }

        static Color ItemColor(TrackItemKind kind) =>
            kind == TrackItemKind.Gem ? Hex("#8FE9FF") : kind == TrackItemKind.Cash ? Hex("#8FE6A0") : Gold;

        Sprite ItemIcon(TrackItemKind kind)
        {
            switch (kind)
            {
                case TrackItemKind.Gem: return skin.gem;
                case TrackItemKind.Cash: return skin.cash;
                case TrackItemKind.GoldBar: return skin.goldBar;
                case TrackItemKind.Crown: return skin.crown;
                default: return skin.bag;
            }
        }

        int _doubleHintRun, _doubleHints;

        /// <summary>The first few tall obstacles of a run come with a reminder.</summary>
        void OnDoubleJumpAhead(TrackObject obstacle)
        {
            if (_doubleHintRun != game.RunCount) { _doubleHintRun = game.RunCount; _doubleHints = 0; }
            if (_doubleHints++ < 3) Popup("DOUBLE TAP!", Gold, HudPoint(obstacle.transform.position + Vector3.up * 3.4f));
        }

        static readonly string[] NearMissWords = { "CLOSE ONE!", "SHAABASH!", "WAH BHAI!", "KYA BAAT!" };

        void OnNearMiss()
        {
            if (game.rex) Popup(NearMissWords[UnityEngine.Random.Range(0, NearMissWords.Length)], Cream, HudPoint(game.rex.transform.position + Vector3.up * 2f));
        }

        /// <summary>World position → position on the HUD, measured from its centre.</summary>
        Vector2 HudPoint(Vector3 world)
        {
            if (!_cam) _cam = Camera.main;
            if (!_cam) return Vector2.zero;
            var hud = (RectTransform)_hud.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(hud, _cam.WorldToScreenPoint(world), null, out var p);
            return p - hud.rect.center;
        }

        void Popup(string text, Color color, Vector2 start)
        {
            var t = _popups[_popupNext];
            _popupNext = (_popupNext + 1) % _popups.Count;
            FrameWatch.Mark("popup");
            t.text = text;
            t.color = color;
            var rt = t.rectTransform;
            Animate(t, 0.8f, k =>
            {
                rt.anchoredPosition = start + new Vector2(0f, 95f * EaseOut(k));
                t.alpha = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
                float s = k < 0.15f ? Mathf.Lerp(0.4f, 1.2f, k / 0.15f) : Mathf.Lerp(1.2f, 1f, Mathf.Clamp01((k - 0.15f) / 0.2f));
                rt.localScale = new Vector3(s, s, 1f);
            }, () => t.alpha = 0f);
        }

        /// <summary>The collected item hops up, spinning, then swoops into the coin counter, which ticks up when it lands.</summary>
        bool Fly(Vector2 from, TrackItemKind kind)
        {
            Flight f = null;
            foreach (var x in _flights) if (!x.busy) { f = x; break; }
            if (f == null) return false;
            f.busy = true;
            f.worth = TrackCatalog.CoinWorth(kind);
            _coinsInFlight += f.worth;
            f.rim.enabled = false;
            f.face.sprite = ItemIcon(kind);
            f.face.color = ItemColor(kind);
            f.rim.gameObject.SetActive(true);
            var hud = (RectTransform)_hud.transform;
            Vector2 to = (Vector2)hud.InverseTransformPoint(_coinPill.TransformPoint(_coinPill.rect.center)) - hud.rect.center;
            to.x -= _coinPill.rect.width * 0.5f - 48f; // the coin icon on the left of the pill
            var top = from + new Vector2(UnityEngine.Random.Range(-18f, 34f), 165f);
            const float hop = 0.36f;
            bool calm = kind == TrackItemKind.Coin;
            Animate(f, calm ? 0.6f : 0.85f, k =>
            {
                if (calm) // glides straight to the counter, getting smaller and fainter
                {
                    float e = k * k * (3f - 2f * k);
                    f.rect.anchoredPosition = Vector2.Lerp(from, to, e);
                    f.rect.localScale = Vector3.one * Mathf.Lerp(0.8f, 0.5f, e);
                    var c = f.face.color; c.a = 0.75f * (1f - e * 0.6f); f.face.color = c;
                    return;
                }
                float size;
                if (k < hop)
                {
                    float u = k / hop, e = 1f - (1f - u) * (1f - u) * (1f - u);
                    f.rect.anchoredPosition = Vector2.LerpUnclamped(from, top, e);
                    size = Mathf.Lerp(0.95f, 1.35f, e);
                }
                else
                {
                    float u = (k - hop) / (1f - hop), e = u * u * (3f - 2f * u) * Mathf.Lerp(0.55f, 1f, u);
                    var mid = new Vector2(Mathf.Lerp(top.x, to.x, 0.25f), Mathf.Max(top.y, to.y - 60f));
                    f.rect.anchoredPosition = Vector2.Lerp(Vector2.Lerp(top, mid, e), Vector2.Lerp(mid, to, e), e);
                    size = Mathf.Lerp(1.35f, 0.85f, e);
                }
                float flip = Mathf.Abs(Mathf.Cos(k * Mathf.PI * 3f)); // spins, and lands face on
                f.rect.localScale = new Vector3(size * Mathf.Max(0.12f, flip), size, 1f);
            }, () =>
            {
                Release(f);
                OnCoins(game.Coins);
                if (!calm) Punch(_coinPill, 1.2f);
            });
            return true;
        }

        void Release(Flight f)
        {
            if (f.busy) _coinsInFlight -= f.worth;
            f.busy = false;
            f.rim.gameObject.SetActive(false);
        }

        void ClearFlights()
        {
            foreach (var f in _flights)
            {
                if (!f.busy) continue;
                for (int i = _tweens.Count - 1; i >= 0; i--) if (_tweens[i].key == f) _tweens.RemoveAt(i);
                Release(f);
            }
        }

        void OnMilestone(int metres)
        {
            Banner(metres + " m", "BHAI NEVER STOPS!", Gold);
        }

        void OnRecord()
        {
            Banner("NEW RECORD!", "Sheru Bhai on top!", Pink);
            Punch(_bestPill, 1.25f);
        }

        static readonly string[] OopsWords = { "AREY!", "OUCH!", "OH BHAI!", "UFF!" };

        void OnRexHit()
        {
            HideHint();
            Banner(OopsWords[UnityEngine.Random.Range(0, OopsWords.Length)], "", Pink);
        }

        void OnJumped()
        {
            if (_hintShown && game.State == GameState.Playing)
            {
                SaveData.TutorialSeen = true;
                SaveData.Save();
                HideHint();
            }
        }

        void OnStageChanged(StageDefinition stage)
        {
            _view = game.CurrentStageIndex;
            RefreshStage();
        }

        void OnRunEnded(int score, bool newBest)
        {
            _overTitle.text = newBest ? "NEW BIG BOSS!" : "BUSTED!";
            _overDistance.SetText("{0} m", game.Metres);
            _overCoins.SetText("{0}", game.Coins);
            _overBest.SetText("{0}", game.BestScore);
            if (game.LastRank > 0) _overRank.SetText("#{0}", game.LastRank); else _overRank.text = "—";

            string next = NextUnlockHint();
            _overUnlock.text = newBest && !next.EndsWith("!") ? "New record! The city is yours, Bhai!" : next != "" ? next : $"Only {game.BestScore - score + 1} more for a new record!";
            _overUnlock.color = newBest || next.EndsWith("!") ? Gold : CreamDim;

            _overScore.text = "0";
            Delay(1.5f, () => // after he has settled on the road
            {
                if (game.State != GameState.GameOver) return;
                AdService.ShowAfterRun(() => // the full-screen ad, then the results
                {
                    if (game.State != GameState.GameOver) return;
                    Show(_over, true, Vector2.zero, true);
                    Animate(_overScore, 0.9f, k => _overScore.SetText("{0}", Mathf.RoundToInt(score * EaseOut(k))));
                });
            });
        }

        // ================================================================== commands

        void Click()
        {
            if (audioManager) audioManager.Click();
        }

        void OnStartRun()
        {
            if (game.State == GameState.Home || game.State == GameState.GameOver)
            {
                SaveName();
                if (audioManager) audioManager.Whoosh();
                game.StartRun();
            }
        }

        void SaveName()
        {
            if (!_nameField) return;
            var clean = RankBoard.CleanName(_nameField.text);
            if (clean != SaveData.PlayerName)
            {
                SaveData.PlayerName = clean;
                SaveData.Save();
            }
            _nameField.SetTextWithoutNotify(clean);
        }

        /// <summary>Turn the carousel. Unlocked stages are selected at once; locked ones can still be looked at.</summary>
        void StepStage(int dir)
        {
            int n = game.stages != null ? game.stages.Length : 0;
            if (n == 0) return;
            Click();
            if (dir == 0)
            {
                if (game.IsStageUnlocked(_view)) { if (showcase) showcase.Cheer(); Punch(_stageInfo, 1.06f); }
                else Shake(_lockInfo);
                return;
            }
            int next = (_view + dir + n) % n;
            _view = next;
            if (game.IsStageUnlocked(next)) game.SelectStage(next);
            RefreshStage();
            Animate(_stageInfo, 0.35f, k =>
            {
                float e = EaseOutBack(k);
                _stageInfo.localScale = new Vector3(Mathf.LerpUnclamped(0.7f, 1f, e), Mathf.LerpUnclamped(0.7f, 1f, e), 1f);
            });
        }

        void OpenModal(CanvasGroup g)
        {
            if (g == _ranks) RefreshRanks();
            if (g == _settings) { RefreshToggles(); RefreshConsent(); }
            Show(_modalDim, true);
            Show(g, true, Vector2.zero, true);
        }

        void CloseModals()
        {
            if (_ranks && _ranks.blocksRaycasts) Show(_ranks, false);
            if (_settings && _settings.blocksRaycasts) Show(_settings, false);
            if (_exit && _exit.blocksRaycasts) Show(_exit, false);
            if (_privacy && _privacy.blocksRaycasts) Show(_privacy, false);
            if (_modalDim && _modalDim.blocksRaycasts) Show(_modalDim, false);
        }

        // ================================================================== refresh

        void RefreshHome()
        {
            if (_nameField) _nameField.SetTextWithoutNotify(SaveData.PlayerName);
            _homeBest.SetText("{0}", game.BestScore);
            int rank = RankBoard.RankOf(game.BestScore);
            if (rank > 0) _homeRank.SetText("#{0}", rank); else _homeRank.text = "—";
            _homeCoins.SetText("{0}", SaveData.TotalCoins);
            _homeGems.SetText("{0}", SaveData.TotalGems);
            RefreshStage();
        }

        void RefreshStage()
        {
            if (game.stages == null || _view < 0 || _view >= game.stages.Length || !_stageName) return;
            var st = game.stages[_view];
            bool unlocked = game.IsStageUnlocked(_view);
            int d = Mathf.Clamp(_view, 0, 2);
            _stageName.text = st.displayName.ToUpperInvariant();
            _stageTag.text = st.tagline;
            _stageDiff.text = "STAGE " + (_view + 1) + "   •   " + DifficultyNames[d];
            _stageDiff.color = Color.Lerp(DifficultyColors[d], Color.white, 0.25f);
            for (int i = 0; i < _dots.Count; i++)
            {
                _dots[i].color = i == _view ? Champagne : new Color(1f, 1f, 1f, 0.25f);
                _dots[i].rectTransform.sizeDelta = i == _view ? new Vector2(64f, 6f) : new Vector2(28f, 6f);
            }
            _startPulse.gameObject.SetActive(unlocked);
            _lockInfo.gameObject.SetActive(!unlocked);
            if (!unlocked) RefreshPrice();
            if (!showcase) return;
            var locks = new bool[game.stages.Length];
            for (int i = 0; i < locks.Length; i++) locks[i] = !game.IsStageUnlocked(i);
            showcase.SetLocks(locks);
            showcase.View(_view, !_home.gameObject.activeSelf);
        }

        void RefreshRanks()
        {
            var list = RankBoard.Load();
            _ranksEmpty.gameObject.SetActive(list.Count == 0);
            string me = SaveData.PlayerName;
            for (int i = 0; i < _rankRows.Count; i++)
            {
                var row = _rankRows[i];
                bool has = i < list.Count;
                row.root.SetActive(has);
                if (!has) continue;
                var e = list[i];
                row.rank.SetText("{0}", i + 1);
                row.badge.color = i == 0 ? Gold : i == 1 ? Hex("#C9D3DD") : i == 2 ? Hex("#D9925B") : PanelLight;
                row.rank.color = i < 3 ? Ink : Cream;
                row.name.text = e.name;
                int si = Mathf.Clamp(e.stage, 0, StagePresets.Names.Length - 1);
                row.stage.text = StagePresets.Names[si];
                row.stage.color = game.stages != null && si < game.stages.Length && game.stages[si] ? game.stages[si].accent : CreamDim;
                row.score.SetText("{0}", e.score);
                bool mine = e.name == me;
                bool last = game.State == GameState.GameOver && game.LastRank == i + 1;
                row.bg.color = last ? new Color(0.13f, 0.7f, 0.65f, 0.4f) : mine ? new Color(1f, 0.75f, 0.35f, 0.22f) : Row;
            }
        }

        void RefreshToggles()
        {
            foreach (var t in _toggles) PaintToggle(t, t.get());
        }

        static void PaintToggle(ToggleView t, bool on)
        {
            if (t.round)
            {
                t.track.color = on ? Teal : PanelLight;
                t.icon.color = on ? Cream : new Color(Cream.r, Cream.g, Cream.b, 0.4f);
                t.knob.gameObject.SetActive(!on); // slash
            }
            else
            {
                t.track.color = on ? Orange : PanelLight;
                t.knobRect.anchoredPosition = new Vector2(on ? 34f : -34f, 0f);
            }
        }

        // ================================================================== splash

        void BuildSplash()
        {
            // The picture is the live 3D set (HomeShowcase); this is only the frame around it.
            _splash = Group(_canvasRect, "Splash");
            Stretch((RectTransform)_splash.transform);
            var shade = Img(_splash.transform, "Shade", skin.gradient, new Color(0.02f, 0.03f, 0.1f, 0.8f));
            shade.rectTransform.anchorMin = Vector2.zero; shade.rectTransform.anchorMax = new Vector2(1f, 0.34f);
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            shade.rectTransform.localScale = new Vector3(1f, -1f, 1f); // dark at the bottom

            var track = Img(_splash.transform, "LoadTrack", skin.pill, new Color(1f, 1f, 1f, 0.16f));
            Place(track.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 112f), new Vector2(SplashBar, 6f));
            var fill = Img(track.transform, "Fill", skin.pill, Champagne);
            Capsule(track, 6f); Capsule(fill, 6f);
            var fillRt = fill.rectTransform;
            fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = new Vector2(0f, 1f); fillRt.pivot = new Vector2(0f, 0.5f);
            fillRt.offsetMin = fillRt.offsetMax = Vector2.zero;
            var loading = Modern(_splash.transform, "Loading", "THE KING ARRIVES", 30f, Champagne, TextAlignmentOptions.Center, 22f);
            Place(loading.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 158f), new Vector2(900f, 44f));
            var foot = Modern(_splash.transform, "Footer", "TAP TO SKIP", 20f, new Color(1f, 1f, 1f, 0.55f), TextAlignmentOptions.Center, 14f);
            Place(foot.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 66f), new Vector2(900f, 34f));

            var tap = Img(_splash.transform, "SkipArea", null, Color.clear);
            Stretch(tap.rectTransform);
            tap.raycastTarget = true;
            var skip = tap.gameObject.AddComponent<Button>();
            skip.transition = UnityEngine.UI.Selectable.Transition.None;
            skip.onClick.AddListener(() => { if (Time.unscaledTime > _splashSkipFrom) FinishSplash(); });

            _splashBlack = Img(_splash.transform, "Black", null, Color.black);
            Stretch(_splashBlack.rectTransform);
            _splashFill = fillRt;
            SetVisible(_splash, false);
        }

        const float SplashBar = 460f;
        static readonly Color Night = Hex("#0C1130"), Champagne = Hex("#F6DFAE"), Mist = Hex("#AEB4D6");
        RectTransform _splashFill;
        Image _splashBlack;
        float _splashSkipFrom;
        static readonly object SplashTimer = new object();

        void PlaySplash()
        {
            _splashActive = true;
            _splashSkipFrom = Time.unscaledTime + 0.8f;
            SetVisible(_splash, true);
            if (showcase) showcase.PlayIntro(splashDuration);
            Animate(_splashBlack, 0.7f, k => _splashBlack.color = new Color(0f, 0f, 0f, 1f - k));
            Animate(_splashFill, splashDuration - 0.3f, k => _splashFill.sizeDelta = new Vector2(SplashBar * Mathf.SmoothStep(0f, 1f, k), _splashFill.sizeDelta.y));
            Animate(SplashTimer, splashDuration, null, FinishSplash);
        }

        void FinishSplash()
        {
            if (!_splashActive || _splash.blocksRaycasts == false) return;
            for (int i = _tweens.Count - 1; i >= 0; i--) if (_tweens[i].key == SplashTimer) _tweens.RemoveAt(i);
            _splash.blocksRaycasts = false;
            if (showcase) showcase.EndIntro(false); // the camera glides on to the menu
            Animate(_splash, 0.35f, k => _splash.alpha = 1f - k, () =>
            {
                SetVisible(_splash, false);
                _splashActive = false;
                if (game.State != GameState.Home) return;
                Show(_home, true, new Vector2(0f, -120f));
                if (audioManager) audioManager.Say(VoiceCue.Welcome);
            });
        }

        // ================================================================== cut between the 3D set and the road

        void BuildWipe()
        {
            _wipe = R("Wipe", _canvasRect);
            Place(_wipe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3600f, 2600f));
            _wipe.localRotation = Quaternion.Euler(0f, 0f, -14f);
            var gold = Img(_wipe, "Gold", null, Gold); Stretch(gold.rectTransform, -14f, -14f);
            var red = Img(_wipe, "Night", null, Night); Stretch(red.rectTransform);
            _wipe.gameObject.SetActive(false);
        }

        /// <summary>A red-and-gold curtain covers the camera cut, then sweeps off to the side.</summary>
        void Wipe()
        {
            _wipe.gameObject.SetActive(true);
            _wipe.SetAsLastSibling();
            Animate(_wipe, 0.65f, k =>
            {
                float e = Mathf.Clamp01((k - 0.12f) / 0.88f);
                _wipe.anchoredPosition = new Vector2(4300f * e * e, 0f);
            }, () => _wipe.gameObject.SetActive(false));
        }

        // ================================================================== home

        void BuildHome()
        {
            // The 3D set fills the screen: title top-left over Sheru, stage worlds on the right.
            // The UI floats on top and is anchored to the same screen fractions as the set.
            _home = Group(_safe, "Home");
            Stretch((RectTransform)_home.transform);
            var t = _home.transform;

            var shade = Img(t, "Shade", skin.gradient, new Color(0.02f, 0.03f, 0.1f, 0.75f));
            shade.rectTransform.anchorMin = Vector2.zero; shade.rectTransform.anchorMax = new Vector2(1f, 0.42f);
            shade.rectTransform.offsetMin = new Vector2(-400f, -100f); shade.rectTransform.offsetMax = new Vector2(400f, 0f);
            shade.rectTransform.localScale = new Vector3(1f, -1f, 1f);

            // Top right: one glass bar with the player's name and results.
            var bar = Glass(t, "PlayerBar", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -34f), new Vector2(1006f, 88f));
            _nameField = InputField(bar, new Vector2(8f, -8f), new Vector2(312f, 72f));
            _nameField.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.01f);
            _nameField.fontAsset = skin.modern;
            foreach (var txt in new[] { _nameField.textComponent, (TMP_Text)_nameField.placeholder }) { txt.font = skin.modern; txt.fontSize = 32f; }
            _nameField.transform.Find("Icon").GetComponent<Image>().color = Champagne;
            ((RectTransform)_nameField.transform.Find("Icon")).sizeDelta = new Vector2(38f, 38f);
            ((RectTransform)_nameField.transform.Find("TextArea")).offsetMin = new Vector2(76f, 8f);
            _homeBest = Stat(bar, "Best", skin.trophy, 330f, 190f);
            _homeRank = Stat(bar, "Rank", skin.podium, 520f, 150f);
            _homeCoins = Stat(bar, "Coins", skin.coin, 670f, 180f);
            _homeGems = Stat(bar, "Gems", skin.gem, 850f, 150f);

            // Bottom left: dock with the smaller screens.
            var dock = Glass(t, "Dock", Vector2.zero, Vector2.zero, new Vector2(40f, 40f), new Vector2(432f, 124f));
            DockItem(dock, "Ranks", "RANKS", skin.podium, 0, () => OpenModal(_ranks));
            DockItem(dock, "Settings", "SETTINGS", skin.gear, 1, () => OpenModal(_settings));
            DockItem(dock, "Exit", "EXIT", skin.exit, 2, () => OpenModal(_exit));

            // Stage carousel.
            const float cx = HomeShowcase.CarouselX, cy = HomeShowcase.CarouselY;
            var swipe = Img(t, "StageSwipe", null, Color.clear);
            Place(swipe.rectTransform, new Vector2(cx, cy), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(980f, 470f));
            swipe.raycastTarget = true;
            swipe.gameObject.AddComponent<UiSwipe>().onStep = StepStage;
            foreach (int dir in new[] { -1, 1 })
            {
                int step = dir;
                var arrow = Flat(Btn(t, dir < 0 ? "PrevStage" : "NextStage", null, skin.chevron, new Color(Night.r, Night.g, Night.b, 0.6f), new Vector2(92f, 92f), 0f, () => StepStage(step), skin.round, 62f));
                Place((RectTransform)arrow.transform, new Vector2(cx, 0f), new Vector2(0.5f, 0.5f), new Vector2(dir * 440f, 338f), new Vector2(92f, 92f));
                var edge = Img(arrow.transform, "Edge", skin.hairline, new Color(Champagne.r, Champagne.g, Champagne.b, 0.6f));
                Stretch(edge.rectTransform); edge.pixelsPerUnitMultiplier = 40f / 46f;
                var icon = arrow.transform.Find("Content"); Stretch((RectTransform)icon);
                if (dir < 0) icon.localScale = new Vector3(-1f, 1f, 1f);
                icon.GetComponentInChildren<Image>().color = Champagne;
            }

            _stageInfo = R("StageInfo", t);
            Place(_stageInfo, new Vector2(cx, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 334f), new Vector2(780f, 180f));
            _stageDiff = Modern(_stageInfo, "Difficulty", "", 25f, Green, TextAlignmentOptions.Center, 16f);
            Place(_stageDiff.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(780f, 36f));
            _stageName = Modern(_stageInfo, "Name", "", 72f, Color.white, TextAlignmentOptions.Center, 4f);
            Place(_stageName.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(760f, 86f));
            _stageName.enableAutoSizing = true; _stageName.fontSizeMin = 40f; _stageName.fontSizeMax = 72f;
            _stageTag = Modern(_stageInfo, "Tagline", "", 28f, Mist, TextAlignmentOptions.Center, 0f);
            Place(_stageTag.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -126f), new Vector2(780f, 40f));

            int n = game && game.stages != null ? game.stages.Length : 0;
            for (int i = 0; i < n; i++)
            {
                var dot = Img(t, "Dot" + i, skin.pill, Champagne);
                Place(dot.rectTransform, new Vector2(cx, 0f), new Vector2(0.5f, 0.5f), new Vector2((i - (n - 1) * 0.5f) * 76f, 226f), new Vector2(28f, 6f));
                Capsule(dot, 6f);
                _dots.Add(dot);
            }

            // Tap Sheru (or the cash button) and he puts on a money show; tap a stage model and it spins.
            TapZone(t, "TapSheru", new Vector2(0.13f, 0.16f), new Vector2(0.34f, 0.64f), MoneyShow);
            TapZone(t, "TapWorld", new Vector2(cx - 0.12f, 0.44f), new Vector2(cx + 0.12f, 0.8f), SpinWorld);
            var cash = Btn(t, "CashButton", "", skin.cash, Teal, new Vector2(116f, 116f), 32f, MoneyShow, skin.pill, 66f);
            _cashButton = (RectTransform)cash.transform;
            Place(_cashButton, new Vector2(0.235f, 0f), new Vector2(0.5f, 0.5f), new Vector2(210f, 100f), new Vector2(116f, 116f));
            Capsule(cash.transform.Find("Face").GetComponent<Image>(), 116f);
            var rim = cash.transform.Find("Shine").GetComponent<Image>(); rim.sprite = skin.hairline; rim.color = Gold; rim.pixelsPerUnitMultiplier = 38f / 56f;

            _speech = Group(t, "Speech");
            var talk = (RectTransform)_speech.transform;
            Place(talk, new Vector2(0.3f, 0.6f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(500f, 116f));
            _speech.blocksRaycasts = false; _speech.alpha = 0f;
            var tip = Img(talk, "Tip", null, Cream);
            Place(tip.rectTransform, new Vector2(0f, 0.36f), new Vector2(0.5f, 0.5f), new Vector2(8f, 0f), new Vector2(36f, 36f)); tip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var bubble = Img(talk, "Bubble", skin.round, Cream); Stretch(bubble.rectTransform);
            _speechText = Txt(talk, "Text", "", 40f, Engraved, TextAlignmentOptions.Center, skin.font.material);
            Stretch(_speechText.rectTransform, 24f, 24f, 8f, 10f); _speechText.enableAutoSizing = true; _speechText.fontSizeMin = 20f; _speechText.fontSizeMax = 40f; _speechText.textWrappingMode = TextWrappingModes.Normal;

            // Start: a solid bar of gold with dark lettering and a soft glow under it.
            var size = new Vector2(580f, 128f);
            var pulse = R("StartPulse", t);
            Place(pulse, new Vector2(cx, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 112f), size);
            var glow = Img(pulse, "Glow", skin.glow, new Color(1f, 0.7f, 0.28f, 0.45f));
            Stretch(glow.rectTransform, -110f, -110f, -90f, -90f);
            var start = Flat(Btn(pulse, "Start", "START RUN", skin.play, Hex("#E2A83E"), size, 46f, OnStartRun, skin.pill, 40f));
            Stretch((RectTransform)start.transform);
            var mask = R("Glint", start.transform);
            mask.SetSiblingIndex(start.transform.Find("Content").GetSiblingIndex());
            Stretch(mask);
            var shape = mask.gameObject.AddComponent<Image>(); // clips the light to the capsule
            shape.sprite = skin.pill; shape.type = Image.Type.Sliced; shape.raycastTarget = false;
            mask.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;
            var light = Img(mask, "Light", skin.gradient, Hex("#FFF0C2")); Stretch(light.rectTransform);
            var glint = Img(mask, "Bar", null, new Color(1f, 1f, 1f, 0.5f));
            Place(glint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-460f, 0f), new Vector2(44f, 320f));
            glint.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -20f);
            var caption = start.GetComponentInChildren<TextMeshProUGUI>();
            caption.font = skin.modern; caption.fontSharedMaterial = skin.modern.material; caption.color = Night; caption.characterSpacing = 4f;
            start.transform.Find("Content").GetComponentInChildren<Image>().color = Night;
            _startShine = glint.rectTransform;
            _startPulse = pulse;

            // Shown instead of START for a locked stage: its price, and how to pay it.
            BuildLockInfo(t, cx);
        }

        /// <summary>Invisible button over part of the 3D set (screen fractions).</summary>
        void TapZone(Transform parent, string name, Vector2 min, Vector2 max, Action onTap)
        {
            var z = Img(parent, name, null, Color.clear);
            z.rectTransform.anchorMin = min; z.rectTransform.anchorMax = max; z.rectTransform.offsetMin = z.rectTransform.offsetMax = Vector2.zero;
            z.raycastTarget = true;
            var b = z.gameObject.AddComponent<Button>();
            b.transition = UnityEngine.UI.Selectable.Transition.None;
            b.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            b.onClick.AddListener(() => onTap());
        }

        /// <summary>Home screen fun: each tap throws notes, gold or coins, and Sheru says something. Earns nothing.</summary>
        void MoneyShow()
        {
            if (!showcase) return;
            int act = showcase.MoneyShow();
            if (audioManager) audioManager.Lift(0.55f);
            if (audioManager) { audioManager.Whoosh(); audioManager.Play(act == 1 ? audioManager.gem : audioManager.coin, 0.9f, 1f + 0.06f * (_bossLine++ % 4)); audioManager.Say(VoiceCue.Tap); }
            Punch(_cashButton, 1.12f);
        }

        /// <summary>Shows what Sheru says: a bubble next to him at home, a caption during a run.</summary>
        void OnSpoke(string text, float seconds)
        {
            float hold = seconds + 0.5f;
            if (game.State != GameState.Home)
            {
                if (_hintBox.alpha > 0f) return; // the how-to-play plaque has that spot
                _caption.text = "“" + text + "”";
                Animate(_caption, hold, k => _captionBox.alpha = Mathf.Clamp01(k * hold / 0.15f) * Mathf.Clamp01((1f - k) * hold / 0.3f), () => _captionBox.alpha = 0f);
                return;
            }
            _speechText.text = text;
            var rt = (RectTransform)_speech.transform;
            Animate(_speech, hold, k =>
            {
                float s = Mathf.LerpUnclamped(0.4f, 1f, EaseOutBack(Mathf.Clamp01(k * hold / 0.26f)));
                rt.localScale = new Vector3(s, s, 1f);
                _speech.alpha = Mathf.Clamp01(k * hold / 0.1f) * Mathf.Clamp01((1f - k) * hold / 0.26f);
            }, () => _speech.alpha = 0f);
        }

        void SpinWorld()
        {
            if (!showcase) return;
            showcase.SpinWorld();
            if (audioManager) audioManager.Whoosh();
        }

        /// <summary>Text in the slim face, with letter spacing.</summary>
        TextMeshProUGUI Modern(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, float spacing)
        {
            var t = Txt(parent, name, "", size, color, align);
            t.font = skin.modern; t.fontSharedMaterial = skin.modern.material; t.fontSize = size;
            t.characterSpacing = spacing;
            t.text = text;
            return t;
        }

        /// <summary>Smoked glass: translucent night blue with a hairline edge.</summary>
        RectTransform Glass(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var root = R(name, parent);
            Place(root, anchor, pivot, pos, size);
            var body = Img(root, "Body", skin.round, new Color(Night.r, Night.g, Night.b, 0.66f)); Stretch(body.rectTransform);
            var light = Img(root, "Light", skin.gradient, new Color(1f, 1f, 1f, 0.07f)); Stretch(light.rectTransform, 12f, 12f, 2f, 2f);
            var edge = Img(root, "Edge", skin.hairline, new Color(Champagne.r, Champagne.g, Champagne.b, 0.42f)); Stretch(edge.rectTransform);
            body.pixelsPerUnitMultiplier = 40f / 30f; edge.pixelsPerUnitMultiplier = 38f / 30f;
            return root;
        }

        TextMeshProUGUI Stat(RectTransform bar, string name, Sprite icon, float x, float width)
        {
            var line = Img(bar, name + "Line", null, new Color(1f, 1f, 1f, 0.14f));
            Place(line.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(2f, 44f));
            var ic = Img(bar, name + "Icon", icon, Champagne);
            Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x + 22f, 0f), new Vector2(36f, 36f));
            var v = Modern(bar, name, "0", 34f, Color.white, TextAlignmentOptions.Left, 0f);
            Place(v.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x + 72f, 0f), new Vector2(width - 84f, 50f));
            v.enableAutoSizing = true; v.fontSizeMin = 18f; v.fontSizeMax = 34f;
            return v;
        }

        void DockItem(RectTransform dock, string name, string label, Sprite icon, int index, Action onClick)
        {
            var b = Flat(Btn(dock, name, null, icon, new Color(1f, 1f, 1f, 0.01f), new Vector2(136f, 116f), 0f, onClick, null, 44f));
            Place((RectTransform)b.transform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(76f + index * 140f, 0f), new Vector2(136f, 116f));
            var content = (RectTransform)b.transform.Find("Content"); Stretch(content, 0f, 0f, 8f, 36f);
            content.GetComponentInChildren<Image>().color = Champagne;
            var l = Modern(b.transform, "Caption", label, 19f, Color.white, TextAlignmentOptions.Center, 6f);
            Place(l.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(136f, 26f));
        }

        /// <summary>Removes the glossy bevel from a standard button.</summary>
        static Button Flat(Button b)
        {
            b.transform.Find("Shadow").gameObject.SetActive(false);
            b.transform.Find("Shine").gameObject.SetActive(false);
            return b;
        }

        /// <summary>Keeps the ends of a pill sprite round at small heights (uGUI only squashes the border vertically).</summary>
        static void Capsule(Image image, float height)
        {
            var s = image.sprite;
            if (s && s.border.y > 0f) image.pixelsPerUnitMultiplier = s.border.y * 200f / (s.pixelsPerUnit * height);
        }

        TextMeshProUGUI StatPill(Transform parent, string name, Sprite icon, Color iconColor, string label, Vector2 pos, Vector2 size)
        {
            var bg = Img(parent, name, skin.round, Row);
            Hairline(bg, 28f);
            Place(bg.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size);
            var ic = Img(bg.transform, "Icon", icon, iconColor);
            Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(56f, 56f));
            var l = Txt(bg.transform, "Label", label, 32f, CreamDim, TextAlignmentOptions.Left, skin.font.material);
            Place(l.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(92f, 0f), new Vector2(230f, size.y));
            var v = Txt(bg.transform, "Value", "0", 50f, Color.white, TextAlignmentOptions.Right, skin.outlined);
            Place(v.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-26f, 0f), new Vector2(size.x - 330f, 64f));
            v.enableAutoSizing = true; v.fontSizeMin = 24f; v.fontSizeMax = 46f;
            return v;
        }

        static void Quit()
        {
            SaveData.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        TMP_InputField InputField(Transform parent, Vector2 pos, Vector2 size)
        {
            var bg = Img(parent, "NameField", skin.round, new Color(0f, 0f, 0f, 0.4f));
            Place(bg.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size);
            var icon = Img(bg.transform, "Icon", skin.user, CreamDim);
            Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(50f, 50f));
            var area = R("TextArea", bg.transform);
            Stretch(area, 88f, 24f, 8f, 8f);
            area.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var placeholder = Txt(area, "Placeholder", "Tap to enter your name", 40f, new Color(1f, 1f, 1f, 0.35f), TextAlignmentOptions.Left, skin.font.material);
            Stretch(placeholder.rectTransform);
            var text = Txt(area, "Text", "", 44f, Cream, TextAlignmentOptions.Left, skin.font.material);
            Stretch(text.rectTransform);
            bg.gameObject.SetActive(false); // configure before OnEnable runs
            var field = bg.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = bg;
            bg.raycastTarget = true;
            field.textViewport = area;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.fontAsset = skin.modern;
            field.characterLimit = 14;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.caretColor = Gold;
            field.customCaretColor = true;
            field.caretWidth = 4;
            field.selectionColor = new Color(1f, 0.6f, 0.1f, 0.45f);
            field.onEndEdit.AddListener(_ => SaveName());
            field.onDeselect.AddListener(_ => SaveName());
            bg.gameObject.SetActive(true);
            return field;
        }

        // ================================================================== HUD

        void BuildHud()
        {
            _hud = Group(_safe, "Hud");
            Stretch((RectTransform)_hud.transform);
            var t = _hud.transform;
            // Landscape: everything on the top row, pause top-right.
            float x = 28f;
            _hudScore = HudPill(t, "Score", skin.star, Gold, "SCORE", ref x, 300f, out _);
            _hudBest = HudPill(t, "Best", skin.trophy, Gold, "BEST", ref x, 260f, out _bestPill);
            _hudCoins = HudPill(t, "Coins", skin.bag, Gold, "MONEY", ref x, 220f, out _coinPill);
            _hudSpeed = HudPill(t, "Speed", skin.bolt, Gold, "SPEED", ref x, 210f, out _);
            _hudSpeed.text = "1.0x";

            var pause = Btn(t, "Pause", null, skin.pause, Orange, new Vector2(116f, 116f), 0f, () => { if (game.State == GameState.Playing) game.Pause(); }, skin.round, 54f);
            _pauseRect = (RectTransform)pause.transform;
            Place(_pauseRect, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -24f), new Vector2(104f, 104f));

            _bannerBox = Group(t, "BannerBox");
            var box = (RectTransform)_bannerBox.transform;
            Place(box, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -270f), new Vector2(900f, 180f));
            _bannerBox.blocksRaycasts = false;
            var glow = Img(box, "Glow", skin.glow, new Color(1f, 0.74f, 0.3f, 0.5f)); Stretch(glow.rectTransform, -120f, -120f, -110f, -110f);
            Stretch(Img(box, "Plate", skin.plate, Hex("#17553C")).rectTransform); Stretch(Img(box, "Trim", skin.plateTrim, Gold).rectTransform);
            _banner = Txt(box, "Banner", "", 100f, Color.white, TextAlignmentOptions.Center, skin.logo);
            Stretch(_banner.rectTransform, 110f, 110f, 26f, 26f);
            _banner.enableAutoSizing = true; _banner.fontSizeMin = 40f; _banner.fontSizeMax = 92f;
            _bannerSub = Txt(box, "BannerSub", "", 44f, Cream, TextAlignmentOptions.Center, skin.outlined);
            Place(_bannerSub.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 6f), new Vector2(1000f, 60f));
            _bannerBox.alpha = 0f;

            _hintBox = Group(t, "HintBox");
            var hint = (RectTransform)_hintBox.transform;
            Place(hint, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1040f, 164f));
            _hintBox.blocksRaycasts = false;
            Stretch(Img(hint, "Body", skin.plaque, new Color(Onyx.r, Onyx.g, Onyx.b, 0.86f)).rectTransform); Stretch(Img(hint, "Frame", skin.frame, Color.white).rectTransform);
            foreach (var im in hint.GetComponentsInChildren<Image>()) im.pixelsPerUnitMultiplier = 1.7f;
            _hint = Txt(hint, "Hint", "TAP TO JUMP\nDOUBLE TAP FOR A DOUBLE JUMP", 48f, Cream, TextAlignmentOptions.Center, skin.outlined);
            Stretch(_hint.rectTransform, 40f, 40f, 16f, 20f);
            _hintBox.alpha = 0f;

            for (int i = 0; i < 6; i++)
            {
                var p = Txt(t, "Popup" + i, "+10", 46f, Gold, TextAlignmentOptions.Center, skin.outlined);
                Place(p.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 80f));
                p.alpha = 0f;
                _popups.Add(p);
            }
            for (int i = 0; i < 16; i++)
            {
                var rim = Img(t, "Flight" + i, skin.circle, Gold);
                Place(rim.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(74f, 74f));
                rim.raycastTarget = false;
                var face = Img(rim.transform, "Face", skin.coin, Color.white);
                Stretch(face.rectTransform, 6f, 6f, 6f, 6f);
                face.raycastTarget = false;
                rim.gameObject.SetActive(false);
                _flights.Add(new Flight { rect = rim.rectTransform, rim = rim, face = face });
            }
        }

        TextMeshProUGUI HudPill(Transform parent, string name, Sprite icon, Color iconColor, string label, ref float x, float width, out RectTransform rect, float top = -24f)
        {
            var bg = Img(parent, name, skin.round, PillBg);
            Hairline(bg, 28f);
            rect = bg.rectTransform;
            Place(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, top), new Vector2(width, 88f));
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x + width * 0.5f, top - 44f);
            x += width + 14f;
            var circle = Img(bg.transform, "IconBg", skin.circle, Color.clear);
            Place(circle.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(68f, 68f));
            var ic = Img(circle.transform, "Icon", icon, iconColor);
            Stretch(ic.rectTransform, 12f, 12f, 12f, 12f);
            var l = Txt(bg.transform, "Label", label, 20f, CreamDim, TextAlignmentOptions.Left, skin.font.material);
            Place(l.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(88f, -10f), new Vector2(width - 100f, 24f));
            var v = Txt(bg.transform, "Value", "0", 46f, Cream, TextAlignmentOptions.Left, skin.outlined);
            Place(v.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(88f, 6f), new Vector2(width - 102f, 50f));
            v.fontSize = 36f; // fixed: measuring for the best size on every metre is slow
            return v;
        }

        void Banner(string title, string sub, Color color)
        {
            _banner.text = title;
            _bannerSub.text = sub;
            TextGradient(_banner, Color.Lerp(color, Color.white, 0.45f), color);
            var rt = (RectTransform)_bannerBox.transform;
            Animate(_banner, 1.9f, k =>
            {
                float s = k < 0.12f ? Mathf.Lerp(0.3f, 1.12f, k / 0.12f) : k < 0.2f ? Mathf.Lerp(1.12f, 1f, (k - 0.12f) / 0.08f) : 1f;
                rt.localScale = new Vector3(s, s, 1f);
                float a = k < 0.08f ? k / 0.08f : k > 0.8f ? 1f - (k - 0.8f) / 0.2f : 1f;
                _bannerBox.alpha = a;
            }, () => _bannerBox.alpha = 0f);
        }

        void ShowHint()
        {
            _hintShown = true;
            Animate(_hint, 100f, k =>
            {
                float time = k * 100f;
                _hintBox.alpha = Mathf.Clamp01(time / 0.3f) * (0.75f + 0.25f * Mathf.Sin(time * 5f));
            });
        }

        void HideHint()
        {
            if (!_hintShown) return;
            _hintShown = false;
            float from = _hintBox.alpha;
            Animate(_hint, 0.3f, k => _hintBox.alpha = from * (1f - k));
        }

        // ================================================================== pause

        void BuildPause()
        {
            _pause = Group(_safe, "Pause");
            Stretch((RectTransform)_pause.transform);
            var dim = Img(_pause.transform, "Dim", null, new Color(0.05f, 0.02f, 0.08f, 0.6f));
            Stretch(dim.rectTransform, -400f, -400f, -400f, -400f);
            var card = Card(_pause.transform, "Card", new Vector2(820f, 640f), "PAUSED");

            var resume = Btn(card, "Resume", "RESUME", skin.play, Orange, new Vector2(600f, 140f), 58f, () => game.Resume());
            Place((RectTransform)resume.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(600f, 140f));
            var restart = Btn(card, "Restart", "RESTART", skin.retry, Teal, new Vector2(292f, 110f), 36f, () => { if (audioManager) audioManager.Whoosh(); game.StartRun(); });
            Place((RectTransform)restart.transform, new Vector2(0.5f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -272f), new Vector2(292f, 110f));
            var home = Btn(card, "Home", "HOME", skin.home, Plum, new Vector2(292f, 110f), 36f, () => game.GoHome());
            Place((RectTransform)home.transform, new Vector2(0.5f, 1f), new Vector2(0f, 1f), new Vector2(8f, -272f), new Vector2(292f, 110f));

            Divider(card, -412f);
            float[] xs = { -170f, 0f, 170f };
            RoundToggle(card, skin.music, new Vector2(xs[0], -464f), () => SaveData.MusicOn, v => { if (audioManager) audioManager.MusicOn = v; else { SaveData.MusicOn = v; SaveData.Save(); } });
            RoundToggle(card, skin.sound, new Vector2(xs[1], -464f), () => SaveData.SfxOn, v => { if (audioManager) audioManager.SfxOn = v; else { SaveData.SfxOn = v; SaveData.Save(); } });
            RoundToggle(card, skin.vibrate, new Vector2(xs[2], -464f), () => SaveData.VibrationOn, v => { SaveData.VibrationOn = v; SaveData.Save(); });
        }

        void RoundToggle(Transform parent, Sprite icon, Vector2 pos, Func<bool> get, Action<bool> set)
        {
            var view = new ToggleView { get = get, set = set, round = true };
            var btn = Btn(parent, "Toggle", null, icon, Teal, new Vector2(120f, 120f), 0f, null, skin.round, 56f);
            var rt = (RectTransform)btn.transform;
            Place(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), pos, new Vector2(120f, 120f));
            view.track = rt.Find("Face").GetComponent<Image>();
            view.icon = rt.Find("Content/Icon").GetComponent<Image>();
            var slash = Img(rt, "Slash", skin.close, new Color(1f, 0.35f, 0.35f, 0.95f));
            Place(slash.rectTransform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-20f, -20f), new Vector2(52f, 52f));
            slash.raycastTarget = false;
            view.knob = slash;
            btn.onClick.AddListener(() => { bool v = !view.get(); view.set(v); RefreshToggles(); });
            _toggles.Add(view);
        }

        // ================================================================== game over

        void BuildGameOver()
        {
            _over = Group(_safe, "GameOver");
            Stretch((RectTransform)_over.transform);
            var dim = Img(_over.transform, "Dim", null, new Color(0.05f, 0.02f, 0.08f, 0.5f));
            Stretch(dim.rectTransform, -400f, -400f, -400f, -400f);
            var card = Card(_over.transform, "Card", new Vector2(1240f, 760f), "BUSTED!");
            _overTitle = card.Find("Plate/Title").GetComponent<TextMeshProUGUI>();

            // Sheru himself on the left, the score in a slowly turning sunburst, the run's numbers on the right.
            const float left = -118f;
            _overRays = Img(card, "Rays", skin.rays, new Color(1f, 0.78f, 0.3f, 0.3f)).rectTransform;
            Place(_overRays, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(left, -290f), new Vector2(520f, 520f));
            _overRays.SetSiblingIndex(card.Find("Frame").GetSiblingIndex());
            var label = Txt(card, "ScoreLabel", "SCORE", 44f, Gold, TextAlignmentOptions.Center, skin.font.material);
            Place(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(left, -196f), new Vector2(380f, 56f));
            label.characterSpacing = 8f;
            _overScore = Txt(card, "Score", "0", 190f, Color.white, TextAlignmentOptions.Center, skin.logo);
            TextGradient(_overScore, Hex("#FFF3C4"), Hex("#FFB02E"));
            Place(_overScore.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(left, -300f), new Vector2(380f, 190f));
            _overScore.enableAutoSizing = true; _overScore.fontSizeMin = 60f; _overScore.fontSizeMax = 170f;

            var size = new Vector2(470f, 88f);
            _overDistance = StatPill(card, "Distance", skin.flag, Gold, "DISTANCE", new Vector2(716f, -108f), size);
            _overCoins = StatPill(card, "Coins", skin.bag, Gold, "MONEY", new Vector2(716f, -204f), size);
            _overBest = StatPill(card, "Best", skin.trophy, Gold, "BEST", new Vector2(716f, -300f), size);
            _overRank = StatPill(card, "Rank", skin.podium, Gold, "LOCAL RANK", new Vector2(716f, -396f), size);

            _overUnlock = Txt(card, "Unlock", "", 40f, Gold, TextAlignmentOptions.Center, skin.outlined);
            Place(_overUnlock.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(left, -424f), new Vector2(396f, 90f));
            _overUnlock.enableAutoSizing = true; _overUnlock.textWrappingMode = TextWrappingModes.Normal; _overUnlock.fontSizeMin = 20f; _overUnlock.fontSizeMax = 36f;
            Divider(card, -510f, 138f);

            var home = Btn(card, "Home", "HOME", skin.home, Plum, new Vector2(236f, 132f), 34f, () => game.GoHome());
            Place((RectTransform)home.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-196f, 56f), new Vector2(236f, 132f));
            var retry = Btn(card, "Retry", "RUN AGAIN", skin.retry, Orange, new Vector2(404f, 132f), 50f, OnStartRun);
            Place((RectTransform)retry.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(138f, 56f), new Vector2(404f, 132f));
            var ranks = Btn(card, "Ranks", "RANKS", skin.podium, Teal, new Vector2(236f, 132f), 34f, () => OpenModal(_ranks));
            Place((RectTransform)ranks.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(472f, 56f), new Vector2(236f, 132f));

            var boss = Img(card, "Boss", skin.boss, new Color(0.96f, 0.95f, 0.93f));
            Place(boss.rectTransform, new Vector2(0f, 0f), new Vector2(0.5f, 0f), new Vector2(148f, -62f), new Vector2(1000f, 1000f));
        }

        // ================================================================== ranks / settings

        void BuildRanks()
        {
            _modalDim = Group(_safe, "ModalDim");
            var dim = Img(_modalDim.transform, "Dim", null, new Color(0.05f, 0.02f, 0.08f, 0.65f));
            Stretch((RectTransform)_modalDim.transform);
            Stretch(dim.rectTransform, -400f, -400f, -400f, -400f);
            var dimBtn = dim.gameObject.AddComponent<UnityEngine.UI.Button>();
            dimBtn.transition = UnityEngine.UI.Selectable.Transition.None;
            dimBtn.onClick.AddListener(CloseModals);

            _ranks = Group(_safe, "Ranks");
            Stretch((RectTransform)_ranks.transform);
            var card = Card(_ranks.transform, "Card", new Vector2(1040f, 900f), "THE RICH LIST");
            CloseButton(card);
            float y = -92f;
            for (int i = 0; i < RankBoard.Size; i++)
            {
                var row = new RankRow();
                var bg = Img(card, "Row" + i, skin.round, Row);
                Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(880f, 70f));
                row.root = bg.gameObject;
                row.bg = bg;
                row.badge = Img(bg.transform, "Badge", skin.circle, Gold);
                Place(row.badge.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(54f, 54f));
                row.rank = Txt(row.badge.transform, "N", "1", 32f, Ink, TextAlignmentOptions.Center, skin.font.material);
                Stretch(row.rank.rectTransform);
                row.name = Txt(bg.transform, "Name", "", 36f, Cream, TextAlignmentOptions.Left, skin.outlined);
                Place(row.name.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(84f, 0f), new Vector2(380f, 60f));
                row.stage = Txt(bg.transform, "Stage", "", 26f, CreamDim, TextAlignmentOptions.Left, skin.font.material);
                Place(row.stage.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(470f, 0f), new Vector2(200f, 60f));
                row.score = Txt(bg.transform, "Score", "", 38f, Gold, TextAlignmentOptions.Right, skin.outlined);
                Place(row.score.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(200f, 60f));
                _rankRows.Add(row);
                y -= 77f;
            }
            _ranksEmpty = Txt(card, "Empty", "No runs yet.\nFinish a run to claim the top spot!", 40f, CreamDim, TextAlignmentOptions.Center, skin.outlined);
            Place(_ranksEmpty.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 200f));
        }

        void BuildSettings()
        {
            _settings = Group(_safe, "Settings");
            Stretch((RectTransform)_settings.transform);
            var card = Card(_settings.transform, "Card", new Vector2(880f, 830f), "SETTINGS");
            CloseButton(card);
            SwitchRow(card, skin.music, "Music", -96f, () => SaveData.MusicOn, v => { if (audioManager) audioManager.MusicOn = v; else { SaveData.MusicOn = v; SaveData.Save(); } });
            SwitchRow(card, skin.user, "Sheru's voice", -202f, () => SaveData.VoiceOn, v => { if (audioManager) audioManager.VoiceOn = v; else { SaveData.VoiceOn = v; SaveData.Save(); } });
            SwitchRow(card, skin.sound, "Sound effects", -308f, () => SaveData.SfxOn, v => { if (audioManager) audioManager.SfxOn = v; else { SaveData.SfxOn = v; SaveData.Save(); } });
            SwitchRow(card, skin.vibrate, "Vibration", -414f, () => SaveData.VibrationOn, v => { SaveData.VibrationOn = v; SaveData.Save(); });

            var credits = Txt(card, "Credits",
                "<b>SHERU BHAI ROYAL RUN</b>  v" + Application.version + "\n" +
                "Original game, art, music and sound effects made for this project.\n" +
                "Font: Yatra One by The Yatra Project Authors (SIL OFL 1.1).\n" +
                "Scores are stored on this device only. Ads by Google AdMob.",
                23f, CreamDim, TextAlignmentOptions.Center, skin.font.material);
            credits.textWrappingMode = TextWrappingModes.Normal;
            Place(credits.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(760f, 130f));
            Divider(card, -541f);
            PrivacyButtons(card);
        }

        /// <summary>The app only closes after a yes. Back, the dimmed area and NO all return to the home screen.</summary>
        void BuildExit()
        {
            _exit = Group(_safe, "Exit");
            Stretch((RectTransform)_exit.transform);
            var card = Card(_exit.transform, "Card", new Vector2(860f, 500f), "EXIT GAME?");
            var ask = Txt(card, "Ask", "Do you want to leave the game?", 46f, Cream, TextAlignmentOptions.Center, skin.outlined);
            Place(ask.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(740f, 70f));
            var note = Txt(card, "Note", "Your scores and money are saved.", 32f, CreamDim, TextAlignmentOptions.Center, skin.font.material);
            Place(note.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -186f), new Vector2(740f, 50f));
            var yes = Btn(card, "Yes", "YES", skin.exit, Plum, new Vector2(300f, 124f), 46f, Quit);
            Place((RectTransform)yes.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-180f, 140f), new Vector2(300f, 124f));
            var no = Btn(card, "No", "NO", null, Orange, new Vector2(300f, 124f), 46f, CloseModals);
            Place((RectTransform)no.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(180f, 140f), new Vector2(300f, 124f));
        }

        void BuildCaption()
        {
            _captionBox = Group(_safe, "Caption");
            var box = (RectTransform)_captionBox.transform;
            Place(box, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(980f, 64f));
            _captionBox.blocksRaycasts = false; _captionBox.interactable = false; _captionBox.alpha = 0f;
            var bg = Img(box, "Shade", skin.pill, new Color(Onyx.r, Onyx.g, Onyx.b, 0.72f));
            Stretch(bg.rectTransform); Capsule(bg, 64f);
            _caption = Txt(box, "Text", "", 38f, Champagne, TextAlignmentOptions.Center, skin.font.material);
            Stretch(_caption.rectTransform, 30f, 30f, 4f, 6f); _caption.enableAutoSizing = true; _caption.fontSizeMin = 22f; _caption.fontSizeMax = 38f;
        }

        void SwitchRow(Transform card, Sprite icon, string label, float y, Func<bool> get, Action<bool> set)
        {
            var bg = Img(card, label, skin.round, Row);
            Hairline(bg, 28f);
            Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(720f, 100f));
            var ic = Img(bg.transform, "Icon", icon, Cream);
            Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(60f, 60f));
            var t = Txt(bg.transform, "Label", label, 40f, Cream, TextAlignmentOptions.Left, skin.outlined);
            Place(t.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(110f, 0f), new Vector2(400f, 60f));

            var view = new ToggleView { get = get, set = set };
            var track = Img(bg.transform, "Track", skin.pill, Green); Capsule(track, 70f);
            Place(track.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(140f, 70f));
            var knob = Img(track.transform, "Knob", skin.circle, Color.white);
            Place(knob.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(58f, 58f));
            view.track = track;
            view.knob = knob;
            view.knobRect = knob.rectTransform;
            var btn = bg.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => { Click(); bool v = !view.get(); view.set(v); RefreshToggles(); });
            _toggles.Add(view);
        }

        void CloseButton(Transform card)
        {
            var b = Btn(card, "Close", null, skin.close, Plum, new Vector2(80f, 80f), 0f, CloseModals, skin.round, 34f);
            Place((RectTransform)b.transform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-64f, -62f), new Vector2(80f, 80f));
        }

        /// <summary>Gold line with a jewel in the middle.</summary>
        void Divider(Transform card, float y, float x = 0f)
        {
            var line = Img(card, "Divider", skin.divider, Gold);
            Place(line.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(620f, 30f));
        }

        /// <summary>Centred popup: black pinstripe cloth in a stepped gold frame, a gold title plate on a fan of banknotes, coins at the corners. Returns the card.</summary>
        Transform Card(Transform parent, string name, Vector2 size, string title)
        {
            var centre = new Vector2(0f, -30f); // leaves room for the notes above
            var glow = Img(parent, name + "Glow", skin.glow, new Color(1f, 0.74f, 0.28f, 0.3f));
            Place(glow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), centre, size * 1.5f);
            var card = R(name, parent);
            Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), centre, size);

            for (int i = 0; i < 9; i++) // drawn first, so the notes stick out from behind the panel
            {
                float u = (i % 2 == 0 ? i / 2 : -(i + 1) / 2) / 4f; // outer notes last = in front, like a held fan
                var n = Img(card, "Note" + i, skin.note, Color.Lerp(Color.white, new Color(0.78f, 0.84f, 0.76f), Mathf.Abs(u)));
                Place(n.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(u * 190f, -96f), new Vector2(118f, 252f));
                n.rectTransform.sizeDelta = new Vector2(252f, 118f); n.rectTransform.pivot = new Vector2(0f, 0.5f);
                n.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f - u * 62f);
            }

            var body = Img(card, "Body", skin.plaque, Onyx);
            Stretch(body.rectTransform);
            body.raycastTarget = true; // taps on the card must not reach the dimmed area behind it
            body.gameObject.AddComponent<UnityEngine.UI.Mask>();
            Stretch(Img(body.transform, "Sheen", skin.gradient, Smoke).rectTransform, 0f, 0f, 0f, size.y * 0.3f);
            var cloth = Img(body.transform, "Pinstripe", skin.pinstripe, new Color(1f, 0.9f, 0.66f, 0.1f));
            cloth.type = Image.Type.Tiled;
            Stretch(cloth.rectTransform);
            Stretch(Img(card, "Frame", skin.frame, Color.white).rectTransform);

            for (int i = 0; i < 2; i++)
            {
                var coins = Img(card, "Coins" + i, skin.coinStack, Color.white);
                Place(coins.rectTransform, new Vector2(i, 0f), new Vector2(0.5f, 0f), new Vector2(i == 0 ? -18f : 18f, -34f), new Vector2(170f, 149f));
                if (i == 1) coins.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            }
            var plate = Img(card, "Plate", skin.plate, GoldPlate);
            Place(plate.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -8f), new Vector2(620f, 124f));
            Stretch(Img(plate.transform, "Trim", skin.plateTrim, new Color(Engraved.r, Engraved.g, Engraved.b, 0.65f)).rectTransform);
            var t = Txt(plate.transform, "Title", title, 62f, Engraved, TextAlignmentOptions.Center, skin.font.material);
            Stretch(t.rectTransform, 76f, 76f, 16f, 20f);
            t.characterSpacing = 4f;
            t.enableAutoSizing = true; t.fontSizeMin = 28f; t.fontSizeMax = 58f;
            return card;
        }

        // ================================================================== building blocks

        void BuildCanvas()
        {
            var canvasGo = new GameObject("UI", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            canvasGo.layer = 5; // UI
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            canvas.pixelPerfect = false;
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f); // landscape phones
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            _canvasRect = (RectTransform)canvasGo.transform;
            _safe = R("SafeArea", _canvasRect);
            Stretch(_safe);
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current || FindAnyObjectByType<EventSystem>()) return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            DontDestroyOnLoad(go);
        }

        void ApplySafeArea(bool force)
        {
            var area = Screen.safeArea;
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (!force && area == _lastSafeArea && screen == _lastScreen) return;
            _lastSafeArea = area;
            _lastScreen = screen;
            if (screen.x <= 0 || screen.y <= 0) return;
            _safe.anchorMin = new Vector2(area.xMin / screen.x, area.yMin / screen.y);
            _safe.anchorMax = new Vector2(area.xMax / screen.x, area.yMax / screen.y);
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
            FitAboveBanner(screen);
        }

        static RectTransform R(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        static CanvasGroup Group(Transform parent, string name)
        {
            var rt = R(name, parent);
            return rt.gameObject.AddComponent<CanvasGroup>();
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
        }

        static void Stretch(RectTransform rt, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        static Image Img(Transform parent, string name, Sprite sprite, Color color)
        {
            var rt = R(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            if (sprite && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        TextMeshProUGUI Txt(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, Material mat = null)
        {
            var rt = R(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = skin.modern;
            t.fontSharedMaterial = mat == skin.font.material ? skin.modern.material : skin.modernSoft;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        static void TextGradient(TextMeshProUGUI t, Color top, Color bottom)
        {
            t.enableVertexGradient = true;
            t.colorGradient = new VertexGradient(top, top, bottom, bottom);
            t.color = Color.white;
        }

        RectTransform Pill(Transform parent, string name, Sprite icon, Color color, string label, float fontSize, Vector2 size)
        {
            var bg = Img(parent, name, skin.pill, color == Color.white ? PillBg : color);
            bg.rectTransform.sizeDelta = size;
            var t = Txt(bg.transform, "Text", label, fontSize, Cream, TextAlignmentOptions.Center, skin.outlined);
            Stretch(t.rectTransform, 10f, 10f, 0f, 2f);
            t.enableAutoSizing = true; t.fontSizeMin = 12f; t.fontSizeMax = fontSize;
            return bg.rectTransform;
        }

        /// <summary>Thin champagne edge; also sets the corner radius of a rounded panel.</summary>
        void Hairline(Image panel, float radius)
        {
            panel.pixelsPerUnitMultiplier = 40f / radius;
            var edge = Img(panel.transform, "Edge", skin.hairline, new Color(Champagne.r, Champagne.g, Champagne.b, 0.4f));
            Stretch(edge.rectTransform);
            edge.pixelsPerUnitMultiplier = 38f / radius;
        }

        /// <summary>
        /// Button in one of two looks: the main action (Orange) is a bar of gold with dark lettering and a
        /// soft glow; everything else is smoked glass with a thin champagne edge.
        /// </summary>
        Button Btn(Transform parent, string name, string label, Sprite icon, Color face, Vector2 size, float fontSize,
            Action onClick, Sprite shape = null, float iconSize = 0f)
        {
            shape = shape ? shape : skin.round;
            bool primary = face == Orange;
            float radius = Mathf.Min(34f, size.y * 0.3f);
            var root = R(name, parent);
            root.sizeDelta = size;
            var shadow = Img(root, "Shadow", skin.glow, primary ? new Color(1f, 0.7f, 0.28f, 0.32f) : Color.clear);
            Stretch(shadow.rectTransform, -size.y * 0.5f, -size.y * 0.5f, -size.y * 0.45f, -size.y * 0.45f);
            var faceImg = Img(root, "Face", shape, face);
            Stretch(faceImg.rectTransform);
            faceImg.raycastTarget = true;
            if (shape == skin.round) faceImg.pixelsPerUnitMultiplier = 40f / radius;
            var shine = Img(root, "Shine", primary ? shape : skin.hairline, primary ? Color.white : new Color(Champagne.r, Champagne.g, Champagne.b, 0.5f));
            Stretch(shine.rectTransform);
            shine.pixelsPerUnitMultiplier = primary ? faceImg.pixelsPerUnitMultiplier : 38f / radius;
            if (primary)
            {
                shine.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;
                Stretch(Img(shine.transform, "Light", skin.gradient, Hex("#FFF0C2")).rectTransform);
            }

            var content = R("Content", root);
            Stretch(content, 16f, 16f, 6f, 6f);
            var layout = content.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 16f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            if (icon)
            {
                var ic = Img(content, "Icon", icon, primary ? Night : Champagne);
                ic.preserveAspect = true;
                float s = iconSize > 0f ? iconSize : Mathf.Min(size.y * 0.42f, fontSize * 0.9f);
                var le = ic.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                le.preferredWidth = le.preferredHeight = s;
                le.minWidth = le.minHeight = s;
            }
            if (!string.IsNullOrEmpty(label))
            {
                var t = Txt(content, "Label", label, fontSize, primary ? Night : Color.white, TextAlignmentOptions.Center, skin.font.material);
                t.characterSpacing = 3f;
            }

            var b = root.gameObject.AddComponent<Button>();
            b.targetGraphic = faceImg;
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.05f, 1.05f, 1.05f, 1f);
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            colors.selectedColor = Color.white;
            colors.fadeDuration = 0.06f;
            b.colors = colors;
            b.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            b.onClick.AddListener(() =>
            {
                Click();
                onClick?.Invoke();
            });
            root.gameObject.AddComponent<UiPress>();
            return b;
        }

        // ================================================================== visibility + tweens

        static void SetVisible(CanvasGroup g, bool on)
        {
            g.alpha = on ? 1f : 0f;
            g.interactable = on;
            g.blocksRaycasts = on;
            g.gameObject.SetActive(on);
        }

        void Show(CanvasGroup g, bool on, Vector2 slideFrom = default, bool pop = false)
        {
            if (!g) return;
            bool visible = g.gameObject.activeSelf && g.blocksRaycasts;
            if (on == visible && (!on || g.alpha >= 1f)) return;
            var rt = (RectTransform)g.transform;
            g.interactable = on;
            g.blocksRaycasts = on;
            if (on)
            {
                g.gameObject.SetActive(true);
                float from = g.alpha;
                Animate(g, 0.28f, k =>
                {
                    float e = pop ? EaseOutBack(k) : EaseOut(k);
                    g.alpha = Mathf.Lerp(from, 1f, Mathf.Clamp01(k * 1.6f));
                    rt.anchoredPosition = slideFrom * (1f - EaseOut(k));
                    float s = pop ? Mathf.LerpUnclamped(0.86f, 1f, e) : 1f;
                    rt.localScale = new Vector3(s, s, 1f);
                });
            }
            else
            {
                float from = g.alpha;
                Animate(g, 0.16f, k => g.alpha = from * (1f - k), () =>
                {
                    g.gameObject.SetActive(false);
                    rt.anchoredPosition = Vector2.zero;
                    rt.localScale = Vector3.one;
                });
            }
        }

        void Punch(RectTransform rt, float amount)
        {
            if (!rt) return;
            Animate(rt, 0.28f, k =>
            {
                float s = 1f + (amount - 1f) * Mathf.Sin(k * Mathf.PI) * (1f - k * 0.5f);
                rt.localScale = new Vector3(s, s, 1f);
            }, () => rt.localScale = Vector3.one);
        }

        void Shake(RectTransform rt)
        {
            var basePos = rt.anchoredPosition;
            Animate(rt, 0.35f, k =>
            {
                rt.anchoredPosition = basePos + new Vector2(Mathf.Sin(k * 40f) * 14f * (1f - k), 0f);
            }, () => rt.anchoredPosition = basePos);
        }

        void Delay(float seconds, Action done) => Animate(new object(), seconds, null, done);

        sealed class Tween
        {
            public object key;
            public float time, duration;
            public Action<float> step;
            public Action done;
        }

        readonly List<Tween> _tweens = new List<Tween>();

        void Animate(object key, float duration, Action<float> step, Action done = null)
        {
            for (int i = _tweens.Count - 1; i >= 0; i--)
                if (_tweens[i].key == key) _tweens.RemoveAt(i); // replaced: its done callback is skipped
            _tweens.Add(new Tween { key = key, duration = Mathf.Max(0.0001f, duration), step = step, done = done });
            step?.Invoke(0f);
        }

        void RunTweens()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f); // coming back from a full-screen ad is one very long frame
            for (int i = 0; i < _tweens.Count; i++)
            {
                var tw = _tweens[i];
                tw.time += dt;
                float k = Mathf.Clamp01(tw.time / tw.duration);
                tw.step?.Invoke(k);
                if (k >= 1f)
                {
                    _tweens.RemoveAt(i);
                    i--;
                    tw.done?.Invoke();
                }
            }
        }

        static float EaseOut(float k) => 1f - (1f - k) * (1f - k) * (1f - k);

        static float EaseOutBack(float k)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float x = k - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

        // ------------------------------------------------------------------ test hooks
        /// <summary>True while a full-screen panel (splash, game over, pause) is showing.</summary>
        public bool SplashActive => _splashActive;
        public CanvasGroup HomePanel => _home;
        public CanvasGroup HudPanel => _hud;
        public CanvasGroup PausePanel => _pause;
        public CanvasGroup GameOverPanel => _over;
        public CanvasGroup RanksPanel => _ranks;
        public CanvasGroup SettingsPanel => _settings;
        public void OpenRanks() => OpenModal(_ranks);
        public void OpenSettings() => OpenModal(_settings);
        public void OpenExit() => OpenModal(_exit);
        public void CloseAll() => CloseModals();
        public void SkipSplash()
        {
            if (!_splashActive) return;
            _tweens.Clear();
            if (showcase) showcase.EndIntro(true);
            SetVisible(_splash, false);
            _splashActive = false;
            if (game.State == GameState.Home) Show(_home, true);
        }
    }
}
