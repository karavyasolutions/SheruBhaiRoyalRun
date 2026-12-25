using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CanyonRexDash.UI
{
    /// <summary>
    /// Everything around ads and the wallet: room for the banner under every screen, the price tag of a locked
    /// stage with its UNLOCK / WATCH VIDEO button, and the privacy policy.
    /// </summary>
    public sealed partial class UiController
    {
        // ================================================================== banner strip

        Image _bannerStrip;
        float _inset; // pixels at the bottom that belong to the banner
        int _insetTarget;
        static readonly object BannerTimer = new object();

        void BuildBannerStrip()
        {
            _bannerStrip = Img(_canvasRect, "BannerStrip", null, Hex("#0A0D22"));
            _bannerStrip.raycastTarget = true; // a tap just beside the ad does nothing
            var line = Img(_bannerStrip.transform, "Edge", null, new Color(Gold.r, Gold.g, Gold.b, 0.6f));
            line.rectTransform.anchorMin = new Vector2(0f, 1f); line.rectTransform.anchorMax = Vector2.one;
            line.rectTransform.pivot = new Vector2(0.5f, 1f); line.rectTransform.sizeDelta = new Vector2(0f, 2f);
            _bannerStrip.gameObject.SetActive(false);
        }

        /// <summary>Once a banner has loaded the whole picture moves up above it, so it never covers the game or a button. Not in the middle of a run.</summary>
        void TickBanner()
        {
            int want = AdService.BannerPixels;
            if (want == _insetTarget || _splashActive || game.State == GameState.Playing || game.State == GameState.Paused) return;
            _insetTarget = want;
            Animate(BannerTimer, 0.35f, k => { _inset = want * EaseOut(k); ApplySafeArea(true); }, AdService.ShowBanner);
        }

        /// <summary>The menus keep their layout: the free area is treated as a whole screen of its own, drawn a little smaller.</summary>
        void FitAboveBanner(Vector2Int screen)
        {
            float share = Mathf.Clamp(_inset / screen.y, 0f, 0.4f), k = 1f - share;
            _bannerStrip.gameObject.SetActive(share > 0f);
            _bannerStrip.rectTransform.anchorMin = Vector2.zero; _bannerStrip.rectTransform.anchorMax = new Vector2(1f, share);
            _bannerStrip.rectTransform.offsetMin = _bannerStrip.rectTransform.offsetMax = Vector2.zero;
            if (!_cam) _cam = Camera.main;
            if (_cam) _cam.rect = new Rect(0f, share, 1f, k);

            _safe.anchorMin = new Vector2(_safe.anchorMin.x, Mathf.Max(_safe.anchorMin.y, share));
            float unit = 1f / Mathf.Min(screen.x / 1920f, screen.y / 1080f); // canvas units per pixel (CanvasScaler: Expand)
            var free = Vector2.Scale(new Vector2(screen.x, screen.y), _safe.anchorMax - _safe.anchorMin) * unit;
            _safe.localScale = new Vector3(k, k, 1f);
            _safe.sizeDelta = free * (1f / k - 1f);
            _safe.anchoredPosition = Vector2.zero;
        }

        // ================================================================== locked stage

        TextMeshProUGUI _homeGems, _priceCoins, _priceGems, _videoLabel;
        GameObject _unlockButton, _videoButton;
        bool _videoWasReady;

        void BuildLockInfo(Transform t, float cx)
        {
            _lockInfo = Glass(t, "LockInfo", new Vector2(cx, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 112f), new Vector2(790f, 136f));
            var li = Img(_lockInfo, "Icon", skin.lockIcon, Champagne);
            Place(li.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(54f, 54f));
            _priceCoins = PriceRow("Coins", skin.coin, 27f);
            _priceGems = PriceRow("Gems", skin.gem, -27f);

            var size = new Vector2(374f, 108f);
            var unlock = Btn(_lockInfo, "Unlock", "UNLOCK", skin.lockIcon, Orange, size, 42f, OnUnlock);
            Place((RectTransform)unlock.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), size);
            _unlockButton = unlock.gameObject;
            var video = Btn(_lockInfo, "Video", "-", skin.play, Orange, size, 30f, OnVideo);
            Place((RectTransform)video.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), size);
            _videoButton = video.gameObject;
            _videoLabel = video.GetComponentInChildren<TextMeshProUGUI>();
            _videoLabel.characterSpacing = 0f; _videoLabel.lineSpacing = -12f;
        }

        TextMeshProUGUI PriceRow(string name, Sprite icon, float y)
        {
            var ic = Img(_lockInfo, name + "Icon", icon, Champagne);
            Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(112f, y), new Vector2(38f, 38f));
            var v = Modern(_lockInfo, name, "", 32f, Color.white, TextAlignmentOptions.Left, 0f);
            Place(v.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(162f, y), new Vector2(228f, 44f));
            v.enableAutoSizing = true; v.fontSizeMin = 18f; v.fontSizeMax = 32f;
            return v;
        }

        void RefreshPrice()
        {
            int coins = GameManager.StagePrice(_view, out int gems);
            Price(_priceCoins, SaveData.TotalCoins, coins);
            Price(_priceGems, SaveData.TotalGems, gems);
            bool rich = GameManager.CanAfford(_view);
            _unlockButton.SetActive(rich);
            _videoButton.SetActive(!rich);
            _videoWasReady = AdService.VideoReady;
            _videoLabel.text = _videoWasReady
                ? "WATCH VIDEO\n<size=78%>+" + StagePresets.VideoCoins + " coins  +" + StagePresets.VideoGems + " diamonds"
                : Application.internetReachability == NetworkReachability.NotReachable ? "NO INTERNET\n<size=78%>Connect to get videos" : "WATCH VIDEO\n<size=78%>Loading...";
        }

        static void Price(TextMeshProUGUI t, int have, int need)
        {
            t.text = have + " / " + need;
            t.color = have >= need ? Hex("#8FE6A0") : Color.white;
        }

        float _nextPriceCheck;

        /// <summary>The video button follows what is really ready to play.</summary>
        void TickPrice()
        {
            if (game.State != GameState.Home || !_lockInfo.gameObject.activeInHierarchy || Time.unscaledTime < _nextPriceCheck) return;
            _nextPriceCheck = Time.unscaledTime + 0.5f;
            if (_videoWasReady != AdService.VideoReady || !_videoWasReady) RefreshPrice();
        }

        void OnUnlock()
        {
            int stage = _view;
            if (!game.BuyStage(stage)) { Shake(_lockInfo); return; }
            game.SelectStage(stage);
            RefreshHome();
            if (showcase) { showcase.Cheer(); showcase.SpinWorld(); showcase.MoneyShow(); }
            if (audioManager) audioManager.Play(audioManager.gem, 1f, 1f);
            Punch(_stageInfo, 1.12f);
        }

        void OnVideo()
        {
            if (!AdService.ShowVideo(GameManager.EarnVideoReward, OnVideoClosed)) Shake(_lockInfo);
        }

        void OnVideoClosed()
        {
            RefreshHome();
            if (audioManager) audioManager.Play(audioManager.gem, 1f, 1f);
            Punch(_homeCoins.rectTransform, 1.25f);
            Punch(_homeGems.rectTransform, 1.25f);
        }

        /// <summary>Results card: what the next stage still costs.</summary>
        string NextUnlockHint()
        {
            if (game.stages == null) return "";
            for (int i = 0; i < game.stages.Length; i++)
            {
                if (game.IsStageUnlocked(i)) continue;
                if (GameManager.CanAfford(i)) return "You can open " + game.stages[i].displayName + " now!";
                int coins = Mathf.Max(0, GameManager.StagePrice(i, out int gems) - SaveData.TotalCoins);
                gems = Mathf.Max(0, gems - SaveData.TotalGems);
                string need = coins > 0 && gems > 0 ? coins + " coins and " + gems + " diamonds" : coins > 0 ? coins + " coins" : gems + " diamonds";
                return need + " more to open " + game.stages[i].displayName;
            }
            return "";
        }

        // ================================================================== privacy policy

        CanvasGroup _privacy;
        GameObject _consentButton;
        TextMeshProUGUI _privacyText, _privacyMore;

        const string DisclaimerText =
            "This application is designed strictly for entertainment purposes only.\n" +
            "<b>1. User Responsibility:</b> You use this application entirely at your own risk. We are not responsible for any loss, damage or harm resulting from its use, to the extent permitted by applicable law.\n" +
            "<b>2. Advertisements:</b> This application may display advertisements provided by third-party advertising partners. We are not responsible for third-party advertisements, products, services or external links.\n" +
            "<b>3. Privacy:</b> We respect your privacy. The application or its third-party partners may collect certain information for advertising, analytics and app functionality, as described in the applicable privacy policy.\n" +
            "<b>4. No Guarantee:</b> We do not guarantee uninterrupted, error-free operation or availability of the application. We are not liable for technical issues, device problems or data loss, to the extent permitted by law.\n" +
            "<b>5. Acceptance:</b> By using this application, you agree to this disclaimer and applicable terms.\n" +
            "Thank you for playing! Enjoy responsibly.\n" +
            "© All Rights Reserved";

        /// <summary>Second page: what Google Play requires a game with AdMob ads to say.</summary>
        const string PrivacyText =
            "<b>Sheru Bhai Royal Run</b> is made by Karavya Solutions LLP. Last updated: 25 December 2026.\n" +
            "<b>On your phone.</b> Your player name, scores, coins, diamonds, opened stages and settings are stored on this device. Removing the app deletes them there.\n" +
            "<b>Ads.</b> The game shows ads from Google AdMob. Google may collect and share your advertising ID and other device IDs, IP address and approximate location, how you use the app and its ads, and diagnostic data, to show and measure ads and prevent fraud. More: policies.google.com/technologies/partner-sites\n" +
            "<b>Analytics.</b> The game uses Google Analytics for Firebase to see how it is played: runs, scores, coins and diamonds, stages opened, videos watched, an app instance ID, advertising ID, device type and approximate location. Your player name is not sent.\n" +
            "<b>Your choices.</b> Where the law asks for it, we ask for your consent before showing ads or using analytics, and you can change it in Settings. You can also reset or delete the advertising ID in your phone's settings.\n" +
            "<b>Children.</b> The game is not directed at children under 13.\n" +
            "<b>Contact.</b> Write to us at the developer contact on our Google Play page.";

        void BuildPrivacy()
        {
            _privacy = Group(_safe, "Privacy");
            Stretch((RectTransform)_privacy.transform);
            var card = Card(_privacy.transform, "Card", new Vector2(1320f, 880f), "DISCLAIMER & PRIVACY");
            CloseButton(card);
            var text = _privacyText = Txt(card, "Text", DisclaimerText, 32f, Cream, TextAlignmentOptions.TopLeft, skin.font.material);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.enableAutoSizing = true; text.fontSizeMin = 20f; text.fontSizeMax = 32f;
            text.paragraphSpacing = 22f;
            Stretch(text.rectTransform, 110f, 110f, 112f, 136f);
            var more = Btn(card, "More", "-", null, Plum, new Vector2(420f, 74f), 27f, () => PrivacyPage(_privacyText.text == DisclaimerText));
            Place((RectTransform)more.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(420f, 74f));
            _privacyMore = more.GetComponentInChildren<TextMeshProUGUI>();
            PrivacyPage(false);
        }

        void PrivacyPage(bool details)
        {
            _privacyText.text = details ? PrivacyText : DisclaimerText;
            _privacyMore.text = details ? "BACK" : "PRIVACY DETAILS";
        }

        void PrivacyButtons(Transform card)
        {
            var size = new Vector2(350f, 70f);
            var policy = Btn(card, "Privacy", "PRIVACY POLICY", null, Plum, size, 27f, OpenPrivacy);
            Place((RectTransform)policy.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-182f, -566f), size);
            var consent = Btn(card, "Consent", "AD CHOICES", null, Plum, size, 27f, AdService.ChangeConsent);
            Place((RectTransform)consent.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(182f, -566f), size);
            _consentButton = consent.gameObject;
        }

        void RefreshConsent()
        {
            _consentButton.SetActive(AdService.ConsentChangeable);
            var policy = (RectTransform)_consentButton.transform.parent.Find("Privacy");
            policy.anchoredPosition = new Vector2(_consentButton.activeSelf ? -182f : 0f, policy.anchoredPosition.y);
        }

        public void OpenPrivacy()
        {
            Show(_settings, false);
            PrivacyPage(false);
            OpenModal(_privacy);
        }
    }
}
