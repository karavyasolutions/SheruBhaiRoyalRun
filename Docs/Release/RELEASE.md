# Releasing Sheru Bhai Royal Run

| Item | Where |
|---|---|
| Application ID | `com.karavyasolutions.sherubhairoyalrun` |
| Upload key | `android/upload-keystore.jks` (alias `upload`) |
| Key passwords | `android/key.properties` (not in version control) |
| AdMob IDs (reference) | `android/admob.properties`; ad unit IDs used by the game are in `Scripts/Ads/AdService.cs` |
| Firebase file | `Assets/google-services.json` (read at build time by `Editor/FirebaseSetup.cs` for Google Analytics) |

Keep a copy of `android/upload-keystore.jks` and `android/key.properties` somewhere safe outside this computer.

## Builds (Unity menu: Tools > Sheru Bhai Royal Run)
* **Build APK for testing**: signed, shows Google's TEST ads. Use this one on your own phones.
* **Build AAB for Play Store**: signed, shows the REAL ads. Upload this one.
* **Build release APK**: signed, shows the REAL ads. For sharing the game outside the Play Store.
* Files: `Builds/Release/SheruBhaiRoyalRun-v<version>.aab` and `.apk`; test version `Builds/Test/SheruBhaiRoyalRun-Test.apk`.
* **Raise version code** before every new upload.

This is a Unity game, so the Flutter commands (`flutter build appbundle`) do not apply; the menu items do the same job.

## Stage prices and video reward
`StagePresets` in `Scripts/Core/StageDefinition.cs`: `UnlockCoins`, `UnlockGems`, `VideoCoins`, `VideoGems`.

## In Play Console / AdMob (by hand)
1. Put `privacy-policy.html` online and enter its address in Play Console.
2. App content: Ads = yes; Advertising ID = yes (advertising); target age 13+; content rating questionnaire (the casino stage has slot machines and chips: answer the simulated gambling questions truthfully).
3. Data safety: device or other IDs, approximate location, app interactions, diagnostics; collected and shared by the ads SDK; also collected for analytics (Google Analytics for Firebase); encrypted in transit.
4. AdMob > Privacy & messaging: create the European (GDPR) message, otherwise no consent form can appear there.
5. AdMob: link the app to its store page once it is live, and publish `app-ads.txt` on the developer website.
6. Firebase console > Project settings > Integrations: Google Analytics must be enabled for the project. AdMob > App settings: link the app to Firebase to see ad revenue in Analytics.
