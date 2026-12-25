using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CanyonRexDash.EditorTools
{
    /// <summary>
    /// Android player builds, signed with the upload key described in android/key.properties (never in version control).
    /// The test APK is for trying the game on a phone and shows Google's test ads; the release app bundle (.aab, for the
    /// Play Store) and the release APK show the real ads. Raise the version code (BumpVersion) before every new upload.
    ///
    /// Menu: Tools ▸ Sheru Bhai Royal Run
    /// CLI:  unity build &lt;project&gt; --target Android --execute-method CanyonRexDash.EditorTools.AndroidBuilder.BuildApk --output Builds/Test/SheruBhaiRoyalRun-Test.apk
    /// </summary>
    public static class AndroidBuilder
    {
        const string GameName = "SheruBhaiRoyalRun";

        const string AppId = "com.karavyasolutions.sherubhairoyalrun";

        [MenuItem("Tools/Sheru Bhai Royal Run/Build APK for testing (test ads)")]
        public static void BuildApk() => Build(false, true);

        [MenuItem("Tools/Sheru Bhai Royal Run/Build AAB for Play Store (real ads)")]
        public static void BuildAab() => Build(true, false);

        [MenuItem("Tools/Sheru Bhai Royal Run/Build release APK (real ads)")]
        public static void BuildReleaseApk() => Build(false, false);

        [MenuItem("Tools/Sheru Bhai Royal Run/Raise version code")]
        public static void BumpVersion()
        {
            PlayerSettings.Android.bundleVersionCode++;
            AssetDatabase.SaveAssets();
            Debug.Log("[CanyonRexDash] Version code is now " + PlayerSettings.Android.bundleVersionCode);
        }

        static System.Collections.Generic.Dictionary<string, string> Properties(string path)
        {
            if (!File.Exists(path)) throw new Exception("Missing " + path);
            return File.ReadAllLines(path).Where(l => l.Contains('=') && !l.TrimStart().StartsWith("#"))
                .ToDictionary(l => l.Substring(0, l.IndexOf('=')).Trim(), l => l.Substring(l.IndexOf('=') + 1).Trim());
        }

        /// <summary>Signs with the upload key. Passwords are only held in memory; Unity does not save them.</summary>
        static void ConfigureSigning()
        {
            var key = Properties("android/key.properties");
            string store = Path.GetFullPath(Path.Combine("android", key["storeFile"]));
            if (!File.Exists(store)) throw new Exception("Missing upload key " + store);
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = store;
            PlayerSettings.Android.keystorePass = key["storePassword"];
            PlayerSettings.Android.keyaliasName = key["keyAlias"];
            PlayerSettings.Android.keyaliasPass = key["keyPassword"];
        }

        static void CheckIdentity()
        {
            string id = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android);
            if (id != AppId) throw new Exception("Application ID is " + id + ", expected " + AppId);
            if (!File.ReadAllText("Assets/google-services.json").Contains("\"" + AppId + "\""))
                throw new Exception("google-services.json has no entry for " + AppId);
        }

        /// <summary>One-off release settings: identity, version, target API and the AdMob app ID (android/admob.properties).</summary>
        [MenuItem("Tools/Sheru Bhai Royal Run/Apply release settings")]
        public static void ApplyReleaseSettings()
        {
            PlayerSettings.companyName = "Karavya Solutions";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, AppId);
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;

            const string dir = "Assets/GoogleMobileAds/Resources", file = dir + "/GoogleMobileAdsSettings.asset";
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("GoogleMobileAds.Editor.GoogleMobileAdsSettings")).First(t => t != null);
            var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>(file);
            if (!settings)
            {
                Directory.CreateDirectory(dir);
                settings = ScriptableObject.CreateInstance(type);
                AssetDatabase.CreateAsset(settings, file);
            }
            var so = new SerializedObject(settings);
            so.FindProperty("adMobAndroidAppId").stringValue = Properties("android/admob.properties")["admob.appId"];
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        static void Build(bool appBundle, bool testAds)
        {
            CheckIdentity();
            ConfigureOrientation();
            ConfigureSigning();

            string output = ArgValue("-buildOutput") ?? (testAds ? $"Builds/Test/{GameName}-Test.apk" : $"Builds/Release/{GameName}-v{PlayerSettings.bundleVersion}" + (appBundle ? ".aab" : ".apk"));
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)) ?? ".");
            EditorUserBuildSettings.buildAppBundle = appBundle;

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) throw new Exception("No enabled scenes in Build Settings.");

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
                extraScriptingDefines = testAds ? new[] { "SHERU_TEST_ADS" } : null,
            });

            var s = report.summary;
            Debug.Log($"[CanyonRexDash] Android build {s.result}: {output} ({s.totalSize / (1024f * 1024f):0.0} MB, {s.totalTime.TotalSeconds:0}s, {s.totalErrors} errors)");
            if (s.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }

        public static void ConfigureOrientation()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            // Landscape first: with every orientation off, Unity turns portrait back on.
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            // By the motion sensor: either landscape side, also while the phone's own auto-rotate is locked.
            PlayerSettings.Android.autoRotationBehavior = AndroidAutoRotationBehavior.Sensor;
            // Back reaches the game as Escape (exit question, close pop-ups, pause) instead of closing the app.
            PlayerSettings.Android.predictiveBackSupport = false;
        }

        static string ArgValue(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
