using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Single source of truth for every colour in the game (see Docs/VisualPlan.md §3).
    /// One asset per time of day; character/prop colours are shared across them.
    /// </summary>
    [CreateAssetMenu(menuName = "Sheru Bhai Royal Run/Palette", fileName = "Palette")]
    public sealed class Palette : ScriptableObject
    {
        [Header("Environment (varies by time of day)")]
        public Color skyTop = Hex("#3E9BE0");
        public Color skyHorizon = Hex("#FFE3B0");
        public Color farMountains = Hex("#C98B7A");
        public Color sandstone = Hex("#E08A4F");
        public Color sandstoneShadow = Hex("#B4583A");
        public Color groundSand = Hex("#F2C27B");
        public Color shadowTint = Hex("#7A4E6B");
        public Color sunLight = Hex("#FFEBD0");

        [Header("Lighting & atmosphere (varies by time of day)")]
        [Min(0f)] public float sunIntensity = 1.0f;
        [Tooltip("Key light elevation / azimuth in degrees. Keep it behind camera-left so the rex's face stays lit.")]
        public Vector2 sunAngles = new Vector2(42f, 35f);
        [Tooltip("Multiplier for the unlit side of every toon surface (never black).")]
        public Color shadowMultiply = Hex("#B09AC0");
        public Color ambientSky = Hex("#18283A");
        public Color ambientGround = Hex("#24170F");
        public Color rimColor = Hex("#FFE2B8");
        public Color fogColor = Hex("#F3DDBA");
        public Vector2 fogRange = new Vector2(45f, 230f);
        [Tooltip("Direction of the decorative sun/moon disc drawn in the sky.")]
        public Vector3 skyDiscDirection = new Vector3(0.45f, 0.32f, 1f);
        public Color skyDiscColor = Hex("#FFF4D6");
        [Tooltip("1 - cos(angular radius). 0.0012 ≈ 2.8°.")]
        [Range(0.0001f, 0.02f)] public float skyDiscSize = 0.0012f;
        [Range(0f, 2f)] public float starIntensity;
        [Range(0f, 1f)] public float lightShaftAlpha = 0.06f;
        public Color dustMoteColor = new Color(1f, 0.96f, 0.85f, 0.55f);

        [Header("Character")]
        public Color rexPrimary = Hex("#2EC4B6");
        public Color rexBelly = Hex("#F7E8B5");
        public Color rexDark = Hex("#1E7F78");
        public Color scarf = Hex("#FF5D5D");
        public Color eyeWhite = Hex("#FFFDF6");
        public Color eyePupil = Hex("#2A1E2E");

        [Header("Props & accents")]
        public Color cactus = Hex("#5E9C2F");
        public Color cactusFlower = Hex("#FF6F91");
        public Color wood = Hex("#A86B3C");
        public Color coin = Hex("#FFC93C");
        public Color gem = Hex("#FF5DA2");
        public Color dust = Hex("#F7DDB0");

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
        }
    }
}
