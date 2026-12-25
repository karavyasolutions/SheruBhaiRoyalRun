using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CanyonRexDash.Tests
{
    /// <summary>Phase 4: the full game loop in the real Game scene.</summary>
    public class GameLoopPlayModeTests
    {
        GameManager _game;
        TrackSpawner _spawner;
        RexController _rex;
        WorldScroller _scroller;
        string _savedPrefix;
        readonly System.Collections.Generic.List<InputDevice> _muted = new System.Collections.Generic.List<InputDevice>();

        [UnitySetUp]
        public IEnumerator Load()
        {
            _savedPrefix = SaveData.KeyPrefix;
            SaveData.KeyPrefix = "crd.tests.";
            SaveData.DeleteAll();
            Application.targetFrameRate = 60;
            Time.captureDeltaTime = 1f / 60f; // deterministic frame time, runs as fast as possible
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            yield return null;
            _game = Object.FindAnyObjectByType<GameManager>();
            Assert.That(_game, Is.Not.Null, "Game scene has no GameManager");
            _spawner = _game.spawner;
            _rex = _game.rex;
            _scroller = _game.scroller;
            _game.seedOverride = 2024;
            // Someone using the PC meanwhile must not pause the run or add jumps.
            _game.pauseOnFocusLoss = false;
            foreach (var dev in InputSystem.devices) if (dev.enabled) _muted.Add(dev);
            foreach (var dev in _muted) InputSystem.DisableDevice(dev);
        }

        [UnityTearDown]
        public IEnumerator Restore()
        {
            foreach (var dev in _muted) InputSystem.EnableDevice(dev);
            _muted.Clear();
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            SaveData.DeleteAll();
            SaveData.KeyPrefix = _savedPrefix;
            yield return null;
        }

        [UnityTest]
        public IEnumerator StartsAtHome_ThenRunSpawnsMovingObstacles()
        {
            Assert.That(_game.State, Is.EqualTo(GameState.Home));
            Assert.That(_spawner.ActiveCount, Is.EqualTo(0));
            _game.StartRun();
            Assert.That(_game.State, Is.EqualTo(GameState.Playing));
            Assert.That(_rex.State, Is.EqualTo(RexState.Run));

            TrackObject first = null;
            for (int i = 0; i < 480 && first == null; i++)
            {
                yield return null;
                foreach (var o in Object.FindObjectsByType<TrackObject>(FindObjectsSortMode.None))
                    if (o.Spec.IsObstacle) { first = o; break; }
            }
            Assert.That(first, Is.Not.Null, "no obstacle spawned within 8 s");
            float x0 = first.transform.position.x;
            yield return null;
            yield return null;
            Assert.That(first.transform.position.x, Is.LessThan(x0), "obstacle does not move towards the rex");
            // The chase view shows obstacles far ahead, often before the run has reached full speed.
            for (int i = 0; i < 240 && _scroller.Speed <= 5f; i++) yield return null;
            Assert.That(_scroller.Speed, Is.GreaterThan(5f));
        }

        /// <summary>
        /// A bot jumps at the planner's ideal take-off points. It must survive well past the point
        /// where boulders and gliders unlock, collecting coins, with no instantiation mid-run.
        /// </summary>
        [UnityTest]
        public IEnumerator Bot_FollowingThePlan_Survives1200m_AndCollectsCoins([Values(0, 1, 2)] int stage)
        {
            Assert.That(_game.SelectStage(stage, true), Is.True);
            Assert.That(_spawner.prefabs, Is.EqualTo(_game.stages[stage].trackPrefabs));
            // Unlock every obstacle early so each kind is met in-engine, not only in the EditMode sim.
            var d = _game.difficulty;
            d.tallCactusFrom = d.hurdleFrom = d.doubleCactusFrom = d.boulderFrom = d.pairFrom = d.gliderFrom = 60f;
            var seen = new System.Collections.Generic.HashSet<TrackItemKind>();
            _spawner.Collected += o => seen.Add(o.kind);
            _game.StartRun();
            yield return null;
            int pooled = Object.FindObjectsByType<TrackObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            float lastPressedTakeoff = -1f;
            bool second = false;
            int frames = 0;
            float minY = float.MaxValue, maxY = float.MinValue;
            while (_scroller.Distance < 1200f)
            {
                if (_rex.State == RexState.Run)
                {
                    minY = Mathf.Min(minY, _rex.transform.position.y);
                    maxY = Mathf.Max(maxY, _rex.transform.position.y);
                }
                Assert.That(_game.State, Is.EqualTo(GameState.Playing),
                    $"run ended at {_scroller.Distance:F1} m (rex {_rex.State})");
                Assert.That(_rex.IsDefeated, Is.False, $"rex was hit at {_scroller.Distance:F1} m");

                float halfStep = _scroller.Speed * Time.deltaTime * 0.5f;
                foreach (var g in _spawner.Groups)
                {
                    if (!g.requiresJump || g.takeoff <= lastPressedTakeoff) continue;
                    if (_scroller.Distance >= g.takeoff - halfStep)
                    {
                        _rex.PressJump(true);
                        lastPressedTakeoff = g.takeoff;
                        second = g.requiresDoubleJump;
                    }
                    break;
                }
                if (second && _rex.State == RexState.Fall) { _rex.PressJump(true); second = false; }
                yield return null;
                foreach (var o in Object.FindObjectsByType<TrackObject>(FindObjectsSortMode.None))
                    if (o.Spec.IsObstacle && o.transform.position.x < _rex.transform.position.x) seen.Add(o.kind);
                if (++frames > 60 * 200) Assert.Fail("bot run took too long");
            }
            for (int k = 0; k <= (int)TrackItemKind.GliderHigh; k++)
                Assert.That(seen.Contains((TrackItemKind)k), Is.True, $"never passed a {(TrackItemKind)k}");
            Assert.That(_game.Coins, Is.GreaterThan(10), "bot collected almost no coins");
            Assert.That(maxY - minY, Is.GreaterThan(0.5f), "the road never climbed or dipped");
            Assert.That(_game.Score, Is.GreaterThanOrEqualTo(1200 + _game.Coins * _game.coinValue));
            int after = Object.FindObjectsByType<TrackObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            Assert.That(after, Is.EqualTo(pooled), "track objects were instantiated during the run (pool too small)");
        }

        [UnityTest]
        public IEnumerator NoInput_HitsAnObstacle_GameOver_SavesBest_ThenRestartsCleanly()
        {
            _game.StartRun();
            float timeout = 30f;
            while (_game.State != GameState.GameOver && timeout > 0f)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }
            Assert.That(_game.State, Is.EqualTo(GameState.GameOver), "never hit anything");
            Assert.That(_rex.State, Is.EqualTo(RexState.GameOver));
            Assert.That(Time.timeScale, Is.EqualTo(1f), "hit-stop never released");
            int score = _game.Score;
            Assert.That(score, Is.GreaterThan(20));
            Assert.That(SaveData.BestScore, Is.EqualTo(score));
            Assert.That(_game.IsNewRecord, Is.True);

            // Speed settles to 0 after the knockback.
            yield return new WaitForSeconds(0.6f);
            Assert.That(_scroller.Speed, Is.EqualTo(0f).Within(1e-3f));

            _game.StartRun();
            Assert.That(_game.State, Is.EqualTo(GameState.Playing));
            Assert.That(_game.Score, Is.EqualTo(0));
            Assert.That(_scroller.Distance, Is.EqualTo(0f));
            Assert.That(_spawner.ActiveCount, Is.EqualTo(0));
            Assert.That(_rex.State, Is.EqualTo(RexState.Run));
            yield return new WaitForSeconds(1f);
            Assert.That(_game.State, Is.EqualTo(GameState.Playing));
            Assert.That(_scroller.Speed, Is.GreaterThan(5f));
        }

        [UnityTest]
        public IEnumerator Stages_LockedUntilScore_SelectingSwitchesSceneryAndObstacles()
        {
            Assert.That(_game.CurrentStageIndex, Is.EqualTo(0), "fresh save should start in the first stage");
            Assert.That(_game.IsStageUnlocked(0), Is.True);
            Assert.That(_game.IsStageUnlocked(2), Is.False);
            Assert.That(_game.BuyStage(2), Is.False, "bought without money");
            SaveData.TotalCoins = StagePresets.UnlockCoins[2]; SaveData.TotalGems = StagePresets.UnlockGems[2];
            Assert.That(_game.BuyStage(2), Is.True);
            Assert.That(SaveData.TotalCoins + SaveData.TotalGems, Is.EqualTo(0));
            Assert.That(_game.SelectStage(2), Is.True);
            yield return null;
            int active = 0;
            foreach (var env in Object.FindObjectsByType<StageEnvironment>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (env.gameObject.activeInHierarchy) { active++; Assert.That(env.id, Is.EqualTo(StageId.EmberPeaks)); }
            Assert.That(active, Is.EqualTo(1));
            Assert.That(_spawner.prefabs, Is.EqualTo(_game.stages[2].trackPrefabs));
            Assert.That(_game.difficulty.startSpeed, Is.EqualTo(_game.stages[2].difficulty.startSpeed));
            Assert.That(SaveData.SelectedStage, Is.EqualTo(2));

            _game.StartRun();
            Assert.That(_game.SelectStage(0), Is.False, "stage switched mid-run");
            Assert.That(_game.CurrentStageIndex, Is.EqualTo(2));
            yield return null;
        }

        [UnityTest]
        public IEnumerator Ui_Splash_Home_Hud_Pause_GameOver_Ranks()
        {
            var ui = Object.FindAnyObjectByType<CanyonRexDash.UI.UiController>();
            Assert.That(ui, Is.Not.Null, "Game scene has no UiController");
            Assert.That(ui.SplashActive, Is.True, "no splash on boot");
            Assert.That(_game.KeysBlocked, Is.True, "keys must not start a run during the splash");
            ui.SkipSplash();
            yield return WaitReal(0.5f);
            Assert.That(ui.HomePanel.gameObject.activeSelf && ui.HomePanel.alpha > 0.99f, Is.True, "home not shown");
            Assert.That(ui.HudPanel.gameObject.activeSelf, Is.False);

            ui.OpenRanks();
            yield return WaitReal(0.4f);
            Assert.That(ui.RanksPanel.gameObject.activeSelf, Is.True);
            Assert.That(_game.KeysBlocked, Is.True, "keys must be blocked behind a modal");
            ui.CloseAll();
            yield return WaitReal(0.4f);
            Assert.That(ui.RanksPanel.gameObject.activeSelf, Is.False);
            Assert.That(_game.KeysBlocked, Is.False);

            _game.StartRun();
            yield return WaitReal(0.5f);
            Assert.That(ui.HudPanel.gameObject.activeSelf && ui.HudPanel.alpha > 0.99f, Is.True, "HUD not shown");
            Assert.That(ui.HomePanel.gameObject.activeSelf, Is.False, "home still shown during the run");

            _game.Pause();
            yield return WaitReal(0.5f);
            Assert.That(ui.PausePanel.gameObject.activeSelf, Is.True);
            _game.Resume();
            yield return WaitReal(0.4f);
            Assert.That(ui.PausePanel.gameObject.activeSelf, Is.False);

            float timeout = 40f;
            while (_game.State != GameState.GameOver && timeout > 0f) { timeout -= Time.deltaTime; yield return null; }
            Assert.That(_game.State, Is.EqualTo(GameState.GameOver));
            yield return WaitReal(1.5f);
            Assert.That(ui.GameOverPanel.gameObject.activeSelf && ui.GameOverPanel.alpha > 0.99f, Is.True, "game over panel not shown");
            Assert.That(_game.LastRank, Is.EqualTo(1), "first run should top the empty local board");
            Assert.That(RankBoard.Load().Count, Is.EqualTo(1));

            _game.GoHome();
            yield return WaitReal(0.5f);
            Assert.That(ui.GameOverPanel.gameObject.activeSelf, Is.False);
            Assert.That(ui.HomePanel.gameObject.activeSelf, Is.True);
        }

        static IEnumerator WaitReal(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            int frames = 0;
            while (Time.realtimeSinceStartup < end || frames < 30) { frames++; yield return null; }
        }

        [UnityTest]
        public IEnumerator Pause_FreezesTheWorld_AndResumeContinues()
        {
            _game.StartRun();
            yield return new WaitForSeconds(0.5f);
            _game.Pause();
            Assert.That(_game.State, Is.EqualTo(GameState.Paused));
            float d = _scroller.Distance;
            for (int i = 0; i < 10; i++) yield return null;
            Assert.That(_scroller.Distance, Is.EqualTo(d), "world moved while paused");
            _game.Resume();
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return new WaitForSeconds(0.2f);
            Assert.That(_scroller.Distance, Is.GreaterThan(d));
        }
    }
}
