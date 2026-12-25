using UnityEngine;

namespace CanyonRexDash
{
    public enum PowerUpId { Star = 0, Gun = 1, Magnet = 2, Board = 3 }

    /// <summary>Tuning and look of one power-up. The rules are the same in every stage.</summary>
    [CreateAssetMenu(menuName = "Sheru Bhai Royal Run/Power-up", fileName = "PowerUp")]
    public sealed class PowerUpDefinition : ScriptableObject
    {
        public PowerUpId id;
        [Tooltip("The pickup on the road that gives it.")]
        public TrackItemKind pickup = TrackItemKind.Star;
        [Tooltip("Shown when it is collected.")]
        public string title = "STAR POWER!";
        [Tooltip("How long it lasts, seconds of running time (stands still while paused).")]
        [Min(0.5f)] public float duration = 15f;
        [Tooltip("The effect and the HUD start to blink this long before the end.")]
        [Min(0f)] public float warning = 3f;
        public Color color = Color.white;
    }
}
