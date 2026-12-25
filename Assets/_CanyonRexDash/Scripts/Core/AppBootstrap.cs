using UnityEngine;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

namespace CanyonRexDash
{
    /// <summary>
    /// App-wide runtime settings applied before the first scene loads.
    /// Android defaults to 30 fps unless asked otherwise; the game holds a steady 60.
    /// </summary>
    public static class AppBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            QualitySettings.vSyncCount = 0; // let targetFrameRate govern on mobile
            FramePacer.Begin();
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
#if UNITY_EDITOR
            AcceptInputInEditor();
#endif
        }

#if UNITY_EDITOR
        /// <summary>
        /// Editor only: Play mode can start without the Input System being told that the window has
        /// focus, and it then ignores every click and key. Let input reach the game regardless.
        /// </summary>
        static void AcceptInputInEditor()
        {
            var settings = InputSystem.settings;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            foreach (var device in InputSystem.devices)
                if (!device.enabled) InputSystem.EnableDevice(device);
        }
#endif
    }
}
