using UnityEngine;

namespace CanyonRexDash
{
    public enum StageId { FernValley = 0, RedCanyon = 1, EmberPeaks = 2 }

    /// <summary>
    /// One playable stage: its look (environment root, palettes, obstacle skins, music) and its
    /// difficulty (speed, obstacle unlocks, how hilly the road is). Stages are opened with coins and diamonds (StagePresets).
    /// </summary>
    [CreateAssetMenu(menuName = "Sheru Bhai Royal Run/Stage", fileName = "Stage")]
    public sealed class StageDefinition : ScriptableObject
    {
        public StageId id;
        public string displayName = "Stage";
        [TextArea] public string tagline;
        [Tooltip("Best score (any stage) needed to unlock. 0 = always open.")]
        [Min(0)] public int unlockScore;
        public Sprite thumbnail;
        public Color accent = Color.white;

        [Header("Look")]
        [Tooltip("Name of the environment root in the Game scene enabled for this stage.")]
        public string environmentRoot;
        [Tooltip("Time-of-day palettes cycled by distance.")]
        public Palette[] palettes;
        [Tooltip("Obstacle and pickup prefabs (one per TrackItemKind).")]
        public TrackObject[] trackPrefabs;
        public AudioClip music;

        [Header("Difficulty")]
        public DifficultySettings difficulty = new DifficultySettings();

        public bool IsUnlocked(int bestScore) => bestScore >= unlockScore;
    }

    /// <summary>Default stage tuning, shared by the content builder and the tests.</summary>
    public static class StagePresets
    {
        public static readonly string[] Names = { "Royal Airport", "Boss Boulevard", "Commando Camp" };
        public static readonly string[] Taglines =
        {
            "Bhai bought the airport. Mind the luggage!",
            "Casinos, bank vaults and stacks of cash!",
            "Army base at dusk. Grab the gun, clear the road!",
        };
        public static readonly int[] UnlockScores = { 0, 0, 0 }; // no score needed: stages are bought

        /// <summary>Price of each stage. The first is free. Playing alone gets there slowly; reward videos are the quick way.</summary>
        public static readonly int[] UnlockCoins = { 0, 2500, 6000 };
        public static readonly int[] UnlockGems = { 0, 25, 50 };
        /// <summary>Earned by watching one reward video.</summary>
        public const int VideoCoins = 300, VideoGems = 5;

        public static DifficultySettings Difficulty(StageId id)
        {
            var d = new DifficultySettings();
            switch (id)
            {
                case StageId.FernValley:
                    d.startSpeed = 9f; d.maxSpeed = 17f; d.speedRampDistance = 450f;
                    d.difficultyRampDistance = 2600f;
                    d.extraGapEasy = new Vector2(0.7f, 1.8f); d.extraGapHard = new Vector2(0.2f, 0.9f);
                    d.tallCactusFrom = 150f; d.hurdleFrom = 220f; d.doubleCactusFrom = 450f;
                    d.boulderFrom = 650f; d.pairFrom = 800f; d.gliderFrom = 1100f;
                    d.towerFrom = 240f;
                    d.terrainMaxHeight = 2.8f; d.terrainMaxSlope = 0.27f; d.hillChance = 0.65f; d.rollChance = 0.6f;
                    d.coinArcChance = 0.55f; d.coinLineChance = 0.45f; d.gemChance = 0.06f;
                    break;
                case StageId.RedCanyon:
                    d.startSpeed = 10f; d.maxSpeed = 19f; d.speedRampDistance = 400f;
                    d.towerFrom = 180f;
                    d.terrainMaxHeight = 3.5f; d.terrainMaxSlope = 0.31f; d.hillChance = 0.7f; d.rollChance = 0.65f;
                    break;
                case StageId.EmberPeaks:
                    d.startSpeed = 11.5f; d.maxSpeed = 21f; d.speedRampDistance = 350f;
                    d.difficultyRampDistance = 1400f;
                    d.extraGapEasy = new Vector2(0.4f, 1.2f); d.extraGapHard = new Vector2(0.1f, 0.6f);
                    d.tallCactusFrom = 40f; d.hurdleFrom = 60f; d.doubleCactusFrom = 120f;
                    d.boulderFrom = 160f; d.pairFrom = 250f; d.gliderFrom = 320f;
                    d.towerFrom = 120f;
                    d.breakableFrom = 70f;
                    d.terrainMaxHeight = 4.2f; d.terrainMaxSlope = 0.35f; d.hillChance = 0.75f; d.rollChance = 0.7f;
                    d.gemChance = 0.12f;
                    break;
            }
            return d;
        }
    }
}
