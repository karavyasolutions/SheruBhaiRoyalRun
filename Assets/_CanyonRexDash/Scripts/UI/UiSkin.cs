using TMPro;
using UnityEngine;

namespace CanyonRexDash.UI
{
    /// <summary>
    /// Generated UI art (UiBuilder): the Yatra One font asset with its outline / logo
    /// materials, 9-slice panel sprites, the icon set and the rendered rex emblem.
    /// </summary>
    public sealed class UiSkin : ScriptableObject
    {
        [Header("Text")]
        public TMP_FontAsset font;
        [Tooltip("Face for all menu and HUD text.")]
        public TMP_FontAsset modern;
        [Tooltip("The same face with a soft shadow, for text over the game world.")]
        public Material modernSoft;
        [Tooltip("Font material with a dark outline: buttons, HUD.")]
        public Material outlined;
        [Tooltip("Thick outline + drop shadow: logo and big titles.")]
        public Material logo;

        [Header("Shapes")]
        public Sprite round;      // 9-slice rounded rect
        public Sprite roundRing;  // 9-slice rounded outline (selection frame)
        public Sprite pill;       // 9-slice capsule
        public Sprite circle;
        public Sprite timerRing;  // circle outline, filled radially
        public Sprite hairline;   // 9-slice rounded outline, thin
        public Sprite chevron;    // points right
        public Sprite glow;       // soft radial
        public Sprite gradient;   // vertical white → clear

        [Header("Popups (boss style)")]
        public Sprite plaque;     // 9-slice panel with stepped art-deco corners
        public Sprite frame;      // 9-slice gold double frame for the panel
        public Sprite pinstripe;  // suit cloth, tiles
        public Sprite plate, plateTrim; // engraved title plate
        public Sprite rays, note, coinStack, divider;

        [Header("Icons (white, tinted at runtime)")]
        public Sprite pause, play, home, retry, gear, trophy, podium, music, sound, vibrate,
            lockIcon, gun, magnet, board, coin, gem, cash, bag, goldBar, crown, star, close, check, bolt, flag, user, exit;

        [Header("Art")]
        public Sprite rexEmblem; // 3/4 view, app icon
        public Sprite boss;      // front view, results popup
    }
}
