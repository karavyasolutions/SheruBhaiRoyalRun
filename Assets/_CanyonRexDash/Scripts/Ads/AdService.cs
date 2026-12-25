using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
#endif

namespace CanyonRexDash
{
    /// <summary>
    /// Google AdMob: a banner under every screen, a full-screen ad after a completed run and a reward video.
    /// Asks for consent first where the law requires it. The game never waits for the network: without an
    /// ad ready, a full-screen ad is simply skipped. In the Unity editor there are no ads.
    /// Test builds (SHERU_TEST_ADS, set by AndroidBuilder for the APK) use Google's public test ads, because
    /// watching or tapping your own live ads can get an AdMob account suspended.
    /// </summary>
    public sealed class AdService : MonoBehaviour
    {
#if SHERU_TEST_ADS
        const string BannerId = "ca-app-pub-3940256099942544/6300978111";
        const string InterstitialId = "ca-app-pub-3940256099942544/1033173712";
        const string RewardedId = "ca-app-pub-3940256099942544/5224354917";
#else
        const string BannerId = "ca-app-pub-7687233197856980/2030919777";
        const string InterstitialId = "ca-app-pub-7687233197856980/3023748883";
        const string RewardedId = "ca-app-pub-7687233197856980/3215320578";
#endif

        static AdService _i;

        /// <summary>Height in pixels to keep free at the bottom of the screen; 0 until a banner has loaded.</summary>
        public static int BannerPixels { get; private set; }
        /// <summary>A full-screen ad is covering the game.</summary>
        public static bool Covering { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            var go = new GameObject("AdService") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            _i = go.AddComponent<AdService>();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        const int BannerDp = 50, GapDp = 4; // the gap keeps thumbs off the ad
        const float KeepSeconds = 3300f;    // a loaded full-screen ad expires after an hour

        bool _started, _bannerShown;
        BannerView _banner;
        readonly Slot _run = new Slot(), _video = new Slot();
        InterstitialAd _interstitial;
        RewardedAd _rewarded;
        Action _closed;

        /// <summary>Loading state of one full-screen ad: retries wait longer each time.</summary>
        sealed class Slot
        {
            public bool loading;
            public float next, loadedAt;
            int _fails;
            public void Loaded() { loading = false; _fails = 0; loadedAt = Time.realtimeSinceStartup; }
            public void Failed() { loading = false; _fails++; next = Time.realtimeSinceStartup + Mathf.Min(120f, 5f * Mathf.Pow(2f, _fails)); }
            public bool Old => Time.realtimeSinceStartup - loadedAt > KeepSeconds;
            public bool Due => !loading && Time.realtimeSinceStartup >= next;
        }

        void Start()
        {
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            if (ConsentInformation.CanRequestAds()) Begin(); // agreed on an earlier launch
            ConsentInformation.Update(new ConsentRequestParameters(), error => OnMain(() =>
            {
                if (error != null) { Debug.LogWarning("[Ads] Consent update: " + error.Message); TryBegin(); return; }
                ConsentForm.LoadAndShowConsentFormIfRequired(shown => OnMain(() =>
                {
                    if (shown != null) Debug.LogWarning("[Ads] Consent form: " + shown.Message);
                    TryBegin();
                }));
            }));
        }

        static void OnMain(Action a) => GoogleMobileAds.Common.MobileAdsEventExecutor.ExecuteInUpdate(a);

        void TryBegin() { if (ConsentInformation.CanRequestAds()) Begin(); }

        void Begin()
        {
            if (_started) return;
            _started = true;
            MobileAds.Initialize(_ => OnMain(() =>
            {
                LoadBanner();
                LoadInterstitial();
                LoadRewarded();
            }));
        }

        void Update()
        {
            if (!_started || Covering) return;
            if (_interstitial != null && _run.Old) { _interstitial.Destroy(); _interstitial = null; }
            if (_rewarded != null && _video.Old) { _rewarded.Destroy(); _rewarded = null; }
            if (_run.next > 0f && _interstitial == null && _run.Due) LoadInterstitial();
            if (_video.next > 0f && _rewarded == null && _video.Due) LoadRewarded();
        }

        void LoadBanner()
        {
            if (_banner != null) return;
            _banner = new BannerView(BannerId, AdSize.Banner, AdPosition.Bottom);
            _banner.OnBannerAdLoaded += () =>
            {
                if (!_bannerShown) _banner.Hide(); // until the picture has made room for it
                float scale = MobileAds.Utils.GetDeviceScale();
                BannerPixels = Mathf.CeilToInt((BannerDp + GapDp) * (scale > 0f ? scale : Screen.dpi / 160f));
            };
            _banner.OnBannerAdLoadFailed += e => Debug.Log("[Ads] Banner: " + e.GetMessage()); // refreshed by RetryBanner
            _banner.LoadAd(new AdRequest());
            InvokeRepeating(nameof(RetryBanner), 30f, 30f);
        }

        void RetryBanner()
        {
            if (BannerPixels > 0) { CancelInvoke(nameof(RetryBanner)); return; } // from here AdMob refreshes it
            _banner.LoadAd(new AdRequest());
        }

        void LoadInterstitial()
        {
            _run.next = 0.01f;
            _run.loading = true;
            InterstitialAd.Load(InterstitialId, new AdRequest(), (ad, error) => OnMain(() =>
            {
                if (error != null || ad == null) { _run.Failed(); Debug.Log("[Ads] Full screen: " + error?.GetMessage()); return; }
                _run.Loaded();
                _interstitial = ad;
                ad.OnAdFullScreenContentClosed += () => Closed(ad);
                ad.OnAdFullScreenContentFailed += _ => Closed(ad);
            }));
        }

        void LoadRewarded()
        {
            _video.next = 0.01f;
            _video.loading = true;
            RewardedAd.Load(RewardedId, new AdRequest(), (ad, error) => OnMain(() =>
            {
                if (error != null || ad == null) { _video.Failed(); Debug.Log("[Ads] Reward video: " + error?.GetMessage()); return; }
                _video.Loaded();
                _rewarded = ad;
                ad.OnAdFullScreenContentClosed += () => Closed(ad);
                ad.OnAdFullScreenContentFailed += _ => Closed(ad);
            }));
        }

        void Closed(object ad)
        {
            if (ReferenceEquals(ad, _interstitial)) { _interstitial.Destroy(); _interstitial = null; }
            else if (ReferenceEquals(ad, _rewarded)) { _rewarded.Destroy(); _rewarded = null; }
            else return;
            Covering = false;
            var done = _closed;
            _closed = null;
            done?.Invoke();
        }
#endif

        // ------------------------------------------------------------------ used by the UI

        /// <summary>The picture now leaves room at the bottom, so the banner may appear there.</summary>
        public static void ShowBanner()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!_i || _i._banner == null || _i._bannerShown) return;
            _i._bannerShown = true;
            _i._banner.Show();
#endif
        }

        /// <summary>Full-screen ad after a completed run. <paramref name="done"/> always runs, at once if no ad is ready.</summary>
        public static void ShowAfterRun(Action done)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_i && !Covering && _i._interstitial != null && _i._interstitial.CanShowAd())
            {
                Covering = true;
                _i._closed = done;
                _i._interstitial.Show();
                return;
            }
#endif
            done?.Invoke();
        }

        public static bool VideoReady
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return _i && _i._rewarded != null && _i._rewarded.CanShowAd();
#else
                return Application.isEditor;
#endif
            }
        }

        /// <summary>Plays the reward video. <paramref name="earned"/> runs only if it was watched to the end.</summary>
        /// <returns>False if no video is ready.</returns>
        public static bool ShowVideo(Action earned, Action done)
        {
            if (!VideoReady || Covering) return false;
#if UNITY_ANDROID && !UNITY_EDITOR
            Covering = true;
            _i._closed = done;
            _i._rewarded.Show(_ => OnMain(() => earned?.Invoke()));
#else
            earned?.Invoke();
            done?.Invoke();
#endif
            return true;
        }

        /// <summary>True where the player must be able to change the ad consent later (Europe, UK, some US states).</summary>
        public static bool ConsentChangeable
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
#else
                return false;
#endif
            }
        }

        public static void ChangeConsent()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            ConsentForm.ShowPrivacyOptionsForm(e => { if (e != null) Debug.LogWarning("[Ads] Privacy options: " + e.Message); });
#endif
        }
    }
}
