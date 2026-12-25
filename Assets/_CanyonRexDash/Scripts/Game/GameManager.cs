using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CanyonRexDash
{
    public enum GameState { Home = 0, Playing = 1, Paused = 2, GameOver = 3 }

    /// <summary>
    /// The game loop (Docs/VisualPlan.md §8): Home → Playing ⇄ Paused → GameOver → Playing.
    /// A single scene, so restarting is instant with no reload. Owns scoring, the best score
    /// (PlayerPrefs, offline), speed pacing, milestones and hit feedback (hit-stop, shake,
    /// impact chips, rex flash, knockback). The Phase 5 UI only listens to its events.
    /// </summary>
    [DefaultExecutionOrder(50)] // after RexController, so the tap that starts a run is not also a jump
    public sealed class GameManager : MonoBehaviour
    {
        [Header("Scene")]
        public RexController rex;
        public WorldScroller scroller;
        public TrackSpawner spawner;
        public EnvironmentDirector director;
        public CameraRig cameraRig;
        public GameFx fx;
        public AudioManager audioManager;

        [Header("Stages")]
        [Tooltip("Playable stages in menu order; index matches StageId.")]
        public StageDefinition[] stages;

        [Header("Rules")]
        [Tooltip("Active run settings (a copy of the selected stage's difficulty).")]
        public DifficultySettings difficulty = new DifficultySettings();
        [Min(0)] public int coinValue = 10;
        [Min(50f)] public float milestoneEvery = 500f;
        [Tooltip("Seconds after game over before a tap restarts (avoids accidental retries).")]
        [Min(0f)] public float retryDelay = 0.7f;
        [Tooltip("Fixed level seed for testing; negative = new layout every run.")]
        public int seedOverride = -1;

        [Header("Hit feedback")]
        [Min(0f)] public float hitStop = 0.06f;
        [Min(0f)] public float hitShakeDuration = 0.18f;
        [Min(0f)] public float hitShakeAmplitude = 0.22f;
        [Min(0f)] public float knockbackSpeed = 4f;

        public event Action<GameState> StateChanged;
        public event Action<int> ScoreChanged;
        public event Action<int> CoinsChanged;
        public event Action<int> MilestoneReached;
        public event Action<TrackObject> ItemCollected;
        public event Action RexHit;
        public event Action<StageDefinition> StageChanged;
        public event Action NewRecord;
        /// <summary>(final score, is new best).</summary>
        public event Action<int, bool> RunEnded;

        public GameState State { get; private set; } = GameState.Home;
        public int Score { get; private set; }
        /// <summary>Everything collected this run, counted in coins (see TrackCatalog.CoinWorth).</summary>
        public int Coins { get; private set; }
        /// <summary>Diamonds collected this run.</summary>
        public int Gems { get; private set; }
        public int Metres { get; private set; }
        public int BestScore { get; private set; }
        public bool IsNewRecord { get; private set; }
        public int RunCount { get; private set; }
        /// <summary>Set by the UI while a text field or modal panel has focus: keys must not start / resume runs.</summary>
        public bool KeysBlocked { get; set; }
        public StageDefinition CurrentStage { get; private set; }
        public int CurrentStageIndex { get; private set; } = -1;
        /// <summary>Rank on the local board earned by the last run (0 = not ranked).</summary>
        public int LastRank { get; private set; }
        /// <summary>Base speed of the current stage, for the "1.0x" speed read-out.</summary>
        public float SpeedMultiplier => difficulty.startSpeed > 0f ? Mathf.Max(0f, scroller.Speed) / difficulty.startSpeed : 1f;

        InputAction _tap;
        InputAction _pause;
        float _maxDistance;
        float _nextMilestone;
        float _hitStopUntil = -1f;
        float _gameOverAt;

        // ------------------------------------------------------------------ lifecycle

        void Awake()
        {
            if (spawner)
            {
                spawner.Configure(difficulty);
                spawner.ObstacleHit += OnObstacleHit;
                spawner.Collected += OnCollected;
                spawner.ObstacleCleared += OnObstacleCleared;
            }

            _tap = new InputAction("Tap", InputActionType.Button);
            // Taps on screen go through the UI buttons; keys/gamepad still work everywhere.
            _tap.AddBinding("<Keyboard>/space");
            _tap.AddBinding("<Keyboard>/upArrow");
            _tap.AddBinding("<Keyboard>/enter");
            _tap.AddBinding("<Gamepad>/buttonSouth");
            _pause = new InputAction("Pause", InputActionType.Button);
            _pause.AddBinding("<Keyboard>/escape"); // also the Android back button
            _pause.AddBinding("<Keyboard>/p");
            _pause.AddBinding("<Gamepad>/start");
            BestScore = SaveData.BestScore;
        }

        void OnEnable() { _tap.Enable(); _pause.Enable(); }
        void OnDisable() { _tap.Disable(); _pause.Disable(); }

        void OnDestroy()
        {
            _tap.Dispose();
            _pause.Dispose();
            if (spawner)
            {
                spawner.ObstacleHit -= OnObstacleHit;
                spawner.Collected -= OnCollected;
                spawner.ObstacleCleared -= OnObstacleCleared;
            }
            Time.timeScale = 1f;
        }

        void Start()
        {
            if (stages != null && stages.Length > 0)
            {
                int saved = Mathf.Clamp(SaveData.SelectedStage, 0, stages.Length - 1);
                if (!IsStageUnlocked(saved)) saved = 0;
                SelectStage(saved, true);
            }
            EnterHome();
        }

        public bool IsStageUnlocked(int index) =>
            stages != null && index >= 0 && index < stages.Length && stages[index] && stages[index].IsUnlocked(BestScore)
            && (StagePrice(index, out _) == 0 || SaveData.IsStageOpen(index));

        /// <summary>Price of a stage in coins and diamonds; 0 = free.</summary>
        public static int StagePrice(int index, out int gems)
        {
            bool known = index >= 0 && index < StagePresets.UnlockCoins.Length;
            gems = known ? StagePresets.UnlockGems[index] : 0;
            return known ? StagePresets.UnlockCoins[index] : 0;
        }

        public static bool CanAfford(int index)
        {
            int coins = StagePrice(index, out int gems);
            return SaveData.TotalCoins >= coins && SaveData.TotalGems >= gems;
        }

        /// <summary>Pays for a stage from the wallet. False if it is open already or too expensive.</summary>
        public bool BuyStage(int index)
        {
            if (stages == null || index < 0 || index >= stages.Length || IsStageUnlocked(index) || !CanAfford(index)) return false;
            SaveData.TotalCoins -= StagePrice(index, out int gems);
            SaveData.TotalGems -= gems;
            SaveData.OpenStage(index);
            SaveData.Save();
            GameAnalytics.StageBought(stages[index].displayName, StagePrice(index, out _), gems);
            return true;
        }

        /// <summary>A reward video was watched to the end.</summary>
        public static void EarnVideoReward()
        {
            SaveData.TotalCoins += StagePresets.VideoCoins;
            SaveData.TotalGems += StagePresets.VideoGems;
            SaveData.Save();
            GameAnalytics.VideoWatched(StagePresets.VideoCoins, StagePresets.VideoGems);
        }

        /// <summary>Switch stage (scenery, palettes, obstacles, music, difficulty). Home / game over only.</summary>
        public bool SelectStage(int index, bool force = false)
        {
            if (stages == null || index < 0 || index >= stages.Length || !stages[index]) return false;
            if (!force && (!IsStageUnlocked(index) || State == GameState.Playing || State == GameState.Paused)) return false;
            if (index == CurrentStageIndex) return true;
            var stage = stages[index];
            CurrentStage = stage;
            CurrentStageIndex = index;
            difficulty = JsonUtility.FromJson<DifficultySettings>(JsonUtility.ToJson(stage.difficulty));
            if (spawner)
            {
                spawner.SetPrefabs(stage.trackPrefabs);
                spawner.Configure(difficulty);
            }
            if (director)
            {
                foreach (var env in FindObjectsByType<StageEnvironment>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (env.id == stage.id) { director.SetStage(env, stage.palettes); if (env.ground) env.ground.spawner = spawner; }
            }
            if (cameraRig)
            {
                cameraRig.speedAtMinFov = difficulty.startSpeed;
                cameraRig.speedAtMaxFov = difficulty.maxSpeed;
            }
            if (rex && rex.TryGetComponent<SheruOutfit>(out var outfit)) outfit.Wear(stage.id);
            if (audioManager) audioManager.SetStageMusic(stage.music);
            SaveData.SelectedStage = index;
            SaveData.Save();
            StageChanged?.Invoke(stage);
            return true;
        }

        /// <summary>Back to the menu from pause or game over.</summary>
        public void GoHome() => EnterHome();

        void OnApplicationPause(bool paused)
        {
            if (paused) AutoPause();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) AutoPause();
        }

        /// <summary>Off only in automated tests, which must keep running while Unity is in the background.</summary>
        [System.NonSerialized] public bool pauseOnFocusLoss = true;

        void AutoPause()
        {
            if (!pauseOnFocusLoss) return;
            if (State == GameState.Playing && rex && !rex.IsDefeated) Pause();
        }

        // ------------------------------------------------------------------ commands

        /// <summary>Back to the title state: rex idling, world still, track cleared.</summary>
        public void EnterHome()
        {
            EndSlowMotion();
            Time.timeScale = 1f;
            _hitStopUntil = -1f;
            if (rex) { rex.ResetRex(); rex.InputEnabled = false; }
            if (scroller) scroller.ResetRun();
            if (spawner) spawner.ClearAll();
            if (cameraRig) cameraRig.SetPlaying(false);
            ResetScore();
            SetState(GameState.Home);
        }

        /// <summary>Starts (or restarts) a run immediately.</summary>
        public void StartRun()
        {
            EndSlowMotion();
            Time.timeScale = 1f;
            _hitStopUntil = -1f;
            if (State == GameState.GameOver || State == GameState.Playing)
            {
                rex.ResetRex();
                scroller.ResetRun();
            }
            ResetScore();
            RunCount++;
            LastRank = 0;
            if (spawner) spawner.Configure(difficulty);
            int seed = seedOverride >= 0 ? seedOverride + RunCount - 1 : Environment.TickCount;
            if (spawner) spawner.BeginRun(seed);
            rex.StartRun();
            rex.InputEnabled = true; // read from next frame: this frame's tap only starts the run
            if (cameraRig) cameraRig.SetPlaying(true);
            SetState(GameState.Playing);
        }

        public void Pause()
        {
            if (State != GameState.Playing) return;
            Time.timeScale = 0f;
            rex.InputEnabled = false;
            SetState(GameState.Paused);
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            Time.timeScale = Time.unscaledTime < _hitStopUntil ? 0f : _runScale;
            rex.InputEnabled = !rex.IsDefeated;
            SetState(GameState.Playing);
        }

        // ------------------------------------------------------------------ slow motion

        float _slowTime, _slowSeconds, _slowScale = 1f;
        /// <summary>Speed of the game while running: 1, or less during a slow-motion moment. Pause and hit-stop go on top of it.</summary>
        float _runScale = 1f;

        /// <summary>Slows the whole game for a moment, easing in and out. Stands still while paused; a crash, a new run or the menu ends it.</summary>
        /// <param name="seconds">Length in real time.</param>
        public void SlowMotion(float scale, float seconds)
        {
            if (State != GameState.Playing || rex.IsDefeated || seconds <= 0f) return;
            _slowTime = 0f;
            _slowSeconds = seconds;
            _slowScale = Mathf.Clamp(scale, 0.1f, 1f);
        }

        void EndSlowMotion()
        {
            _slowSeconds = 0f;
            _runScale = 1f;
            if (cameraRig) cameraRig.focus = 0f;
        }

        void TickSlowMotion()
        {
            if (_slowSeconds <= 0f || State != GameState.Playing || _hitStopUntil > 0f) return;
            _slowTime += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (_slowTime >= _slowSeconds) EndSlowMotion();
            else
            {
                float k = Mathf.SmoothStep(0f, 1f, _slowTime / 0.12f) * Mathf.SmoothStep(0f, 1f, (_slowSeconds - _slowTime) / 0.3f);
                _runScale = Mathf.Lerp(1f, _slowScale, k);
                if (cameraRig) cameraRig.focus = k;
            }
            Time.timeScale = _runScale;
        }

        // ------------------------------------------------------------------ loop

        void Update()
        {
            if (_hitStopUntil > 0f && Time.unscaledTime >= _hitStopUntil)
            {
                _hitStopUntil = -1f;
                if (State != GameState.Paused) Time.timeScale = _runScale;
            }
            TickSlowMotion();

            bool tap = !KeysBlocked && _tap.WasPressedThisFrame();
            bool pause = !KeysBlocked && _pause.WasPressedThisFrame();

            switch (State)
            {
                case GameState.Home:
                    if (tap) StartRun();
                    break;

                case GameState.Playing:
                    if (pause && !rex.IsDefeated) { Pause(); break; }
                    TickRun();
                    break;

                case GameState.Paused:
                    if (tap || pause) Resume();
                    break;

                case GameState.GameOver:
                    if (tap && Time.unscaledTime - _gameOverAt >= retryDelay) StartRun();
                    else if (pause) EnterHome();
                    break;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var kb = Keyboard.current;
            if (kb != null && kb.tKey.wasPressedThisFrame) SkipToNextTimeOfDay();
#endif
        }

        void TickRun()
        {
            FrameWatch.Recording = !rex.IsDefeated;
            if (!rex.IsDefeated) scroller.TargetSpeed = difficulty.Speed(scroller.Distance);
            rex.WorldSpeed = Mathf.Max(0f, scroller.Speed);

            _maxDistance = Mathf.Max(_maxDistance, scroller.Distance);
            int metres = Mathf.FloorToInt(_maxDistance);
            if (metres != Metres)
            {
                Metres = metres;
                RecomputeScore();
            }

            if (!rex.IsDefeated && _maxDistance >= _nextMilestone)
            {
                int reached = Mathf.RoundToInt(_nextMilestone);
                _nextMilestone += milestoneEvery;
                rex.Celebrate();
                if (fx) fx.Confetti(rex.transform.position + Vector3.up * 1.2f, 24, scroller.Speed);
                MilestoneReached?.Invoke(reached);
            }

            if (rex.State == RexState.GameOver) EnterGameOver();
        }

        void EnterGameOver()
        {
            if (spawner) spawner.StopSpawning();
            IsNewRecord = Score > BestScore;
            if (IsNewRecord)
            {
                BestScore = Score;
                SaveData.BestScore = Score;
            }
            SaveData.TotalCoins += Coins;
            SaveData.TotalGems += Gems;
            LastRank = RankBoard.Submit(SaveData.PlayerName, Score, CurrentStage ? CurrentStage.id : StageId.RedCanyon);
            SaveData.Save();
            _gameOverAt = Time.unscaledTime;
            SetState(GameState.GameOver);
            FrameWatch.Recording = false;
            FrameWatch.Report();
            RunEnded?.Invoke(Score, IsNewRecord);
        }

        /// <summary>A blow he survives: for a few hundredths of a second everything all but stands still, and the phone shakes.</summary>
        public void Punch(float seconds)
        {
            if (State != GameState.Playing) return;
            _hitStopUntil = Time.unscaledTime + seconds;
            Time.timeScale = 0.05f;
#if UNITY_ANDROID || UNITY_IOS
            if (SaveData.VibrationOn) Handheld.Vibrate();
#endif
        }

        // ------------------------------------------------------------------ events

        void OnObstacleHit(TrackObject obstacle)
        {
            if (State != GameState.Playing || rex.IsDefeated) return;
            EndSlowMotion();
            Time.timeScale = 1f;
            rex.Hit();
            rex.InputEnabled = false;
            if (spawner) spawner.StopSpawning();

            var rexPos = rex.transform.position + Vector3.up * rex.hitbox.MidHeight;
            var hitPoint = Vector3.Lerp(rexPos, obstacle.transform.position + (Vector3)obstacle.Spec.Hitbox.center, 0.5f);
            if (fx) { fx.Impact(hitPoint, obstacle.fxColor, 0f); fx.CoinSpill(rexPos, 14); }
            obstacle.Knock(scroller.Speed);
            scroller.Knockback(knockbackSpeed);
            if (cameraRig) cameraRig.Shake(hitShakeDuration, hitShakeAmplitude);
            if (hitStop > 0f)
            {
                _hitStopUntil = Time.unscaledTime + hitStop;
                Time.timeScale = 0f;
            }
#if UNITY_ANDROID || UNITY_IOS
            if (SaveData.VibrationOn) Handheld.Vibrate();
#endif
            RexHit?.Invoke();
        }

        /// <summary>An obstacle was only just cleared (feedback only: no score, no rule change).</summary>
        public event Action NearMiss;
        const float NearMissGap = 0.3f, NearMissEvery = 1.5f;
        float _nextNearMiss;

        void OnObstacleCleared(TrackObject obstacle, float gap)
        {
            if (State != GameState.Playing || rex.IsDefeated || gap > NearMissGap || Time.time < _nextNearMiss) return;
            _nextNearMiss = Time.time + NearMissEvery;
            if (fx) fx.Pickup(rex.transform.position + new Vector3(0f, 0.15f, 0f), Color.white, scroller.Speed, false);
            NearMiss?.Invoke();
        }

        void OnCollected(TrackObject item)
        {
            if (State != GameState.Playing) return;
            int worth = TrackCatalog.CoinWorth(item.kind);
            Coins += worth;
            if (item.kind == TrackItemKind.Gem) Gems++;
            if (fx && item.kind == TrackItemKind.Coin) fx.SoftPickup(item.transform.position, item.fxColor, scroller.Speed);
            else if (fx) fx.Pickup(item.transform.position, item.fxColor, scroller.Speed, worth > 1 || TrackCatalog.IsPowerUp(item.kind));
            if (fx && item.kind == TrackItemKind.Crown) fx.Confetti(item.transform.position, 16, scroller.Speed);
            ItemCollected?.Invoke(item);
            CoinsChanged?.Invoke(Coins);
            RecomputeScore();
        }

        // ------------------------------------------------------------------ score

        void ResetScore()
        {
            _maxDistance = 0f;
            _nextMilestone = milestoneEvery;
            Metres = Coins = Gems = 0;
            IsNewRecord = false;
            _recordAnnounced = false;
            Score = 0;
            ScoreChanged?.Invoke(0);
            CoinsChanged?.Invoke(0);
        }

        bool _recordAnnounced;

        void RecomputeScore()
        {
            int score = Metres + Coins * coinValue;
            if (score == Score) return;
            Score = score;
            ScoreChanged?.Invoke(score);
            if (!_recordAnnounced && BestScore > 0 && score > BestScore)
            {
                _recordAnnounced = true;
                if (fx) fx.Confetti(rex.transform.position + Vector3.up * 1.4f, 40, scroller.Speed);
                NewRecord?.Invoke();
            }
        }

        void SetState(GameState next)
        {
            if (State == next) { StateChanged?.Invoke(next); return; }
            State = next;
            StateChanged?.Invoke(next);
        }

        /// <summary>Debug: moves the travelled distance to the start of the next palette blend.</summary>
        public void SkipToNextTimeOfDay()
        {
            if (!scroller || !director) return;
            float cycle = director.cycleDistance;
            float d = scroller.Distance;
            float nextBlendStart = (Mathf.Floor(d / cycle) + 1f) * cycle - director.blendDistance;
            if (nextBlendStart <= d) nextBlendStart += cycle;
            scroller.AddDistance(nextBlendStart - d);
            if (State == GameState.Playing && spawner && spawner.Running)
                spawner.SkipTo(scroller.Distance, Environment.TickCount);
        }
    }
}
