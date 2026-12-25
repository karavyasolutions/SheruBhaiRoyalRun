using System;
using UnityEngine;

namespace CanyonRexDash
{
    public enum JumpStyle { Normal = 0, FrontFlip = 1, SideRoll = 2, CinematicFlip = 3 }

    /// <summary>Which jump goes with which obstacle, and how often the slow-motion one is shown.</summary>
    [CreateAssetMenu(menuName = "Sheru Bhai Royal Run/Jump styles", fileName = "JumpStyles")]
    public sealed class JumpStyleSettings : ScriptableObject
    {
        [Serializable] public struct Rule { public TrackItemKind obstacle; public JumpStyle style; }

        [Tooltip("Obstacles that are not listed get a normal jump. Two obstacles in one jump always get a flip.")]
        public Rule[] rules;
        [Tooltip("How far ahead the obstacle being jumped is looked for, seconds of running.")]
        [Min(0.1f)] public float lookAhead = 0.75f;

        [Header("Slow-motion flip")]
        [Tooltip("Chance that a flip or roll becomes the slow-motion flip.")]
        [Range(0f, 1f)] public float cinematicChance = 0.16f;
        [Tooltip("At least this many seconds between two of them.")]
        [Min(0f)] public float cinematicEvery = 14f;
        [Range(0.2f, 1f)] public float cinematicSpeed = 0.42f;
        [Tooltip("Length in real seconds, including easing in and out.")]
        [Min(0.1f)] public float cinematicSeconds = 0.85f;

        [Header("Slow motion over the tall arrow obstacles (every double jump that clears one)")]
        [Range(0.2f, 1f)] public float tallSpeed = 0.36f;
        [Min(0.1f)] public float tallSeconds = 1.25f;

        public JumpStyle StyleFor(TrackItemKind kind)
        {
            if (rules != null) foreach (var r in rules) if (r.obstacle == kind) return r.style;
            return JumpStyle.Normal;
        }

        public static Rule[] DefaultRules() => new[]
        {
            // long or high: flip over it
            new Rule { obstacle = TrackItemKind.TallCactus, style = JumpStyle.FrontFlip },
            new Rule { obstacle = TrackItemKind.DoubleCactus, style = JumpStyle.FrontFlip },
            new Rule { obstacle = TrackItemKind.CrateStack, style = JumpStyle.FrontFlip },
            // vehicles, barriers and things that roll or fly at him: side roll
            new Rule { obstacle = TrackItemKind.Hurdle, style = JumpStyle.SideRoll },
            new Rule { obstacle = TrackItemKind.Boulder, style = JumpStyle.SideRoll },
            new Rule { obstacle = TrackItemKind.GliderLow, style = JumpStyle.SideRoll },
        };
    }
}
