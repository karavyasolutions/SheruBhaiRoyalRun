using System;
using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Google Analytics for Firebase, through Google's Android SDK (dependency in mainTemplate.gradle, project keys from
    /// Assets/google-services.json, see Editor/FirebaseSetup). Event names follow Google's recommended names for games.
    /// Never sends the player's name. Collection is off in the manifest and switched on here: at once outside Europe,
    /// in Europe only after the player agreed. In the Unity editor nothing is sent.
    /// </summary>
    public sealed class GameAnalytics : MonoBehaviour
    {
        static GameAnalytics _i;
        GameManager _game;
        GameState _last;
        int _run;
        float _seconds;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            var game = FindAnyObjectByType<GameManager>();
            if (!game) return;
            var go = new GameObject("GameAnalytics") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            _i = go.AddComponent<GameAnalytics>(); // before Begin, which applies the consent
            _i.Begin(game);
#endif
        }

        void Begin(GameManager game)
        {
            _game = game;
            _run = game.RunCount;
            Connect();
            game.StateChanged += OnState;
            game.RunEnded += OnRunEnded;
        }

        void OnDestroy()
        {
            if (!_game) return;
            _game.StateChanged -= OnState;
            _game.RunEnded -= OnRunEnded;
        }

        void Update()
        {
            if (_game && _game.State == GameState.Playing) _seconds += Time.unscaledDeltaTime;
        }

        // ------------------------------------------------------------------ what is recorded

        string Stage => _game.CurrentStage ? _game.CurrentStage.displayName : "";
        // Scores are reset before the Home event, so a run that is given up is remembered while it is paused.
        int _score, _metres, _coins, _gems;

        void Remember() { _score = _game.Score; _metres = _game.Metres; _coins = _game.Coins; _gems = _game.Gems; }

        void OnState(GameState state)
        {
            if (state == GameState.Playing && _game.RunCount != _run)
            {
                if (_last == GameState.Paused) EndRun("restart", false);
                _run = _game.RunCount;
                _seconds = 0f;
                Log("level_start", ("level_name", Stage));
            }
            else if (state == GameState.Paused) Remember();
            else if (state == GameState.Home && _last == GameState.Paused) EndRun("quit", false);
            _last = state;
        }

        void OnRunEnded(int score, bool best)
        {
            Remember();
            EndRun("crash", best);
            Log("post_score", ("score", score), ("level", _game.CurrentStageIndex + 1), ("level_name", Stage));
            if (_coins > 0) Log("earn_virtual_currency", ("virtual_currency_name", "coins"), ("value", _coins), ("source", "run"));
            if (_gems > 0) Log("earn_virtual_currency", ("virtual_currency_name", "diamonds"), ("value", _gems), ("source", "run"));
        }

        void EndRun(string how, bool best) => Log("level_end", ("level_name", Stage), ("result", how), ("score", _score), ("metres", _metres),
            ("coins", _coins), ("diamonds", _gems), ("seconds", Mathf.RoundToInt(_seconds)), ("new_best", best ? 1 : 0));

        public static void StageBought(string stage, int coins, int gems)
        {
            if (coins > 0) Log("spend_virtual_currency", ("virtual_currency_name", "coins"), ("value", coins), ("item_name", stage));
            if (gems > 0) Log("spend_virtual_currency", ("virtual_currency_name", "diamonds"), ("value", gems), ("item_name", stage));
            Log("unlock_stage", ("level_name", stage));
        }

        public static void VideoWatched(int coins, int gems)
        {
            Log("reward_video_watched", ("coins", coins), ("diamonds", gems));
            Log("earn_virtual_currency", ("virtual_currency_name", "coins"), ("value", coins), ("source", "video"));
            Log("earn_virtual_currency", ("virtual_currency_name", "diamonds"), ("value", gems), ("source", "video"));
        }

        // ------------------------------------------------------------------ Google's SDK

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject _firebase;

        void Connect()
        {
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var type = new AndroidJavaClass("com.google.firebase.analytics.FirebaseAnalytics"))
                    _firebase = type.CallStatic<AndroidJavaObject>("getInstance", activity);
#if SHERU_TEST_ADS
                _firebase.Call("setUserProperty", "build_type", "test"); // lets you filter your own test runs out
#else
                _firebase.Call("setUserProperty", "build_type", "release");
#endif
                ApplyConsent();
            }
            catch (Exception e) { _firebase = null; Debug.LogWarning("[Analytics] Not available: " + e.Message); }
        }

        /// <summary>Call after the player answered or changed the consent question.</summary>
        public static void ApplyConsent()
        {
            if (_i) _i.Collect(!AdService.MayNeedConsent() || AgreedInEurope());
        }

        void Collect(bool on)
        {
            if (_firebase == null) return;
            _firebase.Call("setAnalyticsCollectionEnabled", on);
            Debug.Log("[Analytics] Collection " + (on ? "on" : "off (no consent)"));
        }

        /// <summary>Google's consent form stores the answer in the IAB format, one digit per purpose: 1 = store data on the
        /// device, 8 = measure how content performs. Both are needed.</summary>
        static bool AgreedInEurope()
        {
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var prefs = activity.Call<AndroidJavaObject>("getSharedPreferences", Application.identifier + "_preferences", 0))
                {
                    string purposes = prefs.Call<string>("getString", "IABTCF_PurposeConsents", "") ?? "";
                    return purposes.Length >= 8 && purposes[0] == '1' && purposes[7] == '1';
                }
            }
            catch (Exception e) { Debug.LogWarning("[Analytics] Consent: " + e.Message); return false; }
        }
#else
        void Connect() { }
        public static void ApplyConsent() { }
#endif

        static void Log(string name, params (string key, object value)[] values)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!_i || _i._firebase == null) return;
            try
            {
                using (var bundle = new AndroidJavaObject("android.os.Bundle"))
                {
                    foreach (var (key, value) in values)
                        if (value is int number) bundle.Call("putLong", key, (long)number);
                        else bundle.Call("putString", key, (string)value);
                    _i._firebase.Call("logEvent", name, bundle);
                }
            }
            catch (Exception e) { Debug.LogWarning("[Analytics] " + name + ": " + e.Message); }
#endif
        }
    }
}
