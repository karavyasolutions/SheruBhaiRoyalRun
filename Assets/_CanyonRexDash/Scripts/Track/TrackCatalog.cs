using System;
using UnityEngine;

namespace CanyonRexDash
{
    public enum TrackItemKind
    {
        SmallCactus = 0,
        TallCactus = 1,
        DoubleCactus = 2,
        Rock = 3,
        Hurdle = 4,
        Boulder = 5,
        GliderLow = 6,
        GliderHigh = 7,
        Coin = 8,
        Gem = 9,
        /// <summary>Too tall for one jump: needs a double jump.</summary>
        Tower = 10,
        Cash = 11,
        GoldBar = 12,
        Crown = 13,
        /// <summary>Power-up: invincibility.</summary>
        Star = 14,
        /// <summary>Power-up: a gun that shoots obstacles.</summary>
        Gun = 15,
        /// <summary>Breakable obstacles made for the gun (only in stages that set breakableFrom).</summary>
        CrateStack = 16,
        Barricade = 17,
        /// <summary>Power-up: pulls all money to him.</summary>
        Magnet = 18,
        /// <summary>Power-up: a hoverboard that takes one crash for him.</summary>
        Hoverboard = 19,
    }

    public enum ShapeType { Box, Circle }

    /// <summary>2D hitbox on the track plane (x along the track, y up), relative to the item's root.</summary>
    [Serializable]
    public struct Shape2D
    {
        public ShapeType type;
        public Vector2 center;
        public Vector2 halfSize;
        public float radius;

        public static Shape2D Box(float cx, float cy, float width, float height) => new Shape2D
        {
            type = ShapeType.Box, center = new Vector2(cx, cy), halfSize = new Vector2(width * 0.5f, height * 0.5f),
        };

        public static Shape2D Circle(float cx, float cy, float r) => new Shape2D
        {
            type = ShapeType.Circle, center = new Vector2(cx, cy), radius = r,
        };

        public float MinX => type == ShapeType.Box ? center.x - halfSize.x : center.x - radius;
        public float MaxX => type == ShapeType.Box ? center.x + halfSize.x : center.x + radius;
        public float Bottom => type == ShapeType.Box ? center.y - halfSize.y : center.y - radius;
        public float Top => type == ShapeType.Box ? center.y + halfSize.y : center.y + radius;
    }

    public readonly struct TrackItemSpec
    {
        public readonly TrackItemKind Kind;
        /// <summary>Gameplay hitbox, deliberately smaller than the visual for obstacles (fairness) and larger for pickups (generosity).</summary>
        public readonly Shape2D Hitbox;
        /// <summary>Speed relative to the scrolling ground: 1 = static, 1.2 = rolls towards the rex 20% faster.</summary>
        public readonly float Approach;
        public readonly bool IsObstacle;
        /// <summary>True if the rex must stay on the ground to pass (runs underneath).</summary>
        public readonly bool PassUnder;

        public TrackItemSpec(TrackItemKind kind, Shape2D hitbox, float approach, bool obstacle, bool passUnder = false)
        {
            Kind = kind; Hitbox = hitbox; Approach = approach; IsObstacle = obstacle; PassUnder = passUnder;
        }
    }

    /// <summary>
    /// Gameplay dimensions of every track item (Docs/VisualPlan.md §6). The editor builder
    /// generates meshes to match these visual sizes; the hitboxes here are what collision,
    /// the spawn planner and the fairness tests all use.
    /// </summary>
    public static class TrackCatalog
    {
        public const int KindCount = 20;

        // Visual sizes (metres) the generated meshes are built to. Hitboxes are % of these.
        public const float SmallCactusW = 0.8f, SmallCactusH = 1.1f;
        public const float TallCactusW = 1.05f, TallCactusH = 1.6f;
        public const float DoubleCactusW = 1.7f, DoubleCactusH = 1.25f;
        public const float RockW = 1.7f, RockH = 0.95f;
        public const float HurdleW = 1.9f, HurdleH = 1.15f;
        public const float BoulderR = 0.72f;
        public const float GliderLength = 1.7f, GliderBodyH = 0.58f;
        public const float GliderLowY = 0.78f, GliderHighY = 3.3f;
        public const float CoinR = 0.3f, GemR = 0.33f, CashR = 0.36f, GoldBarR = 0.36f, CrownR = 0.4f;
        public const float TowerW = 1.15f, TowerH = 3f;
        public const float PowerUpR = 0.46f;
        public const float CrateStackW = 1.25f, CrateStackH = 1.45f;
        public const float BarricadeW = 1.6f, BarricadeH = 1.05f;

        static readonly TrackItemSpec[] Specs =
        {
            new TrackItemSpec(TrackItemKind.SmallCactus, Shape2D.Box(0f, SmallCactusH * 0.45f, SmallCactusW * 0.8f, SmallCactusH * 0.9f), 1f, true),
            new TrackItemSpec(TrackItemKind.TallCactus, Shape2D.Box(0f, TallCactusH * 0.46f, TallCactusW * 0.7f, TallCactusH * 0.92f), 1f, true),
            new TrackItemSpec(TrackItemKind.DoubleCactus, Shape2D.Box(0f, DoubleCactusH * 0.45f, DoubleCactusW * 0.85f, DoubleCactusH * 0.9f), 1f, true),
            new TrackItemSpec(TrackItemKind.Rock, Shape2D.Box(0f, RockH * 0.425f, RockW * 0.85f, RockH * 0.85f), 1f, true),
            new TrackItemSpec(TrackItemKind.Hurdle, Shape2D.Box(0f, HurdleH * 0.46f, HurdleW * 0.86f, HurdleH * 0.92f), 1f, true),
            new TrackItemSpec(TrackItemKind.Boulder, Shape2D.Circle(0f, BoulderR, BoulderR * 0.85f), 1.2f, true),
            new TrackItemSpec(TrackItemKind.GliderLow, Shape2D.Box(0f, GliderLowY, GliderLength * 0.75f, GliderBodyH * 0.75f), 1.1f, true),
            new TrackItemSpec(TrackItemKind.GliderHigh, Shape2D.Box(0f, GliderHighY, GliderLength * 0.75f, GliderBodyH * 0.75f), 1.1f, true, passUnder: true),
            new TrackItemSpec(TrackItemKind.Coin, Shape2D.Circle(0f, 0f, CoinR * 1.3f), 1f, false),
            new TrackItemSpec(TrackItemKind.Gem, Shape2D.Circle(0f, 0f, GemR * 1.3f), 1f, false),
            new TrackItemSpec(TrackItemKind.Tower, Shape2D.Box(0f, TowerH * 0.475f, TowerW * 0.56f, TowerH * 0.95f), 1f, true),
            new TrackItemSpec(TrackItemKind.Cash, Shape2D.Circle(0f, 0f, CashR * 1.25f), 1f, false),
            new TrackItemSpec(TrackItemKind.GoldBar, Shape2D.Circle(0f, 0f, GoldBarR * 1.25f), 1f, false),
            new TrackItemSpec(TrackItemKind.Crown, Shape2D.Circle(0f, 0f, CrownR * 1.25f), 1f, false),
            new TrackItemSpec(TrackItemKind.Star, Shape2D.Circle(0f, 0f, PowerUpR * 1.3f), 1f, false),
            new TrackItemSpec(TrackItemKind.Gun, Shape2D.Circle(0f, 0f, PowerUpR * 1.3f), 1f, false),
            new TrackItemSpec(TrackItemKind.CrateStack, Shape2D.Box(0f, CrateStackH * 0.46f, CrateStackW * 0.8f, CrateStackH * 0.92f), 1f, true),
            new TrackItemSpec(TrackItemKind.Barricade, Shape2D.Box(0f, BarricadeH * 0.45f, BarricadeW * 0.84f, BarricadeH * 0.9f), 1f, true),
            new TrackItemSpec(TrackItemKind.Magnet, Shape2D.Circle(0f, 0f, PowerUpR * 1.3f), 1f, false),
            new TrackItemSpec(TrackItemKind.Hoverboard, Shape2D.Circle(0f, 0f, PowerUpR * 1.3f), 1f, false),
        };

        public static TrackItemSpec Get(TrackItemKind kind) => Specs[(int)kind];

        public static bool IsPowerUp(TrackItemKind kind) => 
            kind == TrackItemKind.Star || kind == TrackItemKind.Gun || kind == TrackItemKind.Magnet || kind == TrackItemKind.Hoverboard;

        /// <summary>How many coins a pickup is worth.</summary>
        public static int CoinWorth(TrackItemKind kind)
        {
            switch (kind)
            {
                case TrackItemKind.Coin: return 1;
                case TrackItemKind.Cash: return 2;
                case TrackItemKind.GoldBar: return 3;
                case TrackItemKind.Gem: return 5;
                case TrackItemKind.Crown: return 10;
                default: return 0;
            }
        }
    }

    /// <summary>
    /// The rex's hitbox: a vertical capsule, smaller than the body (fairness). Relative to the
    /// rex root (feet at y = 0).
    /// </summary>
    [Serializable]
    public struct RexHitbox
    {
        public float centerX;
        public float bottom;
        public float top;
        public float radius;

        public static RexHitbox Default => new RexHitbox { centerX = 0.08f, bottom = 0.12f, top = 1.12f, radius = 0.3f };

        /// <summary>
        /// What collects money and power-ups: his whole visible body, head and hands included (he is 2.7 m tall),
        /// with a little to spare. Obstacles keep using the small box above.
        /// </summary>
        public static RexHitbox Pickup => new RexHitbox { centerX = 0.08f, bottom = -0.1f, top = 2.95f, radius = 0.7f };

        /// <summary>How far the capsule reaches in front of / behind the rex root.</summary>
        public float Front => centerX + radius;
        public float Back => radius - centerX;
        public float MidHeight => (bottom + top) * 0.5f;
    }

    public static class TrackCollision
    {
        /// <summary>Capsule (rex) vs box/circle (item) on the track plane. Exact, allocation-free.</summary>
        public static bool Overlaps(in RexHitbox rex, float rexX, float rexY, in Shape2D shape, float itemX, float itemY)
        {
            float cx = rexX + rex.centerX;
            float segA = rexY + rex.bottom + rex.radius;
            float segB = Mathf.Max(segA, rexY + rex.top - rex.radius);
            float ox = itemX + shape.center.x;
            float oy = itemY + shape.center.y;

            if (shape.type == ShapeType.Box)
            {
                float dx = Mathf.Max(Mathf.Abs(cx - ox) - shape.halfSize.x, 0f);
                float dy = Mathf.Max(Mathf.Max(oy - shape.halfSize.y - segB, segA - (oy + shape.halfSize.y)), 0f);
                return dx * dx + dy * dy < rex.radius * rex.radius;
            }
            else
            {
                float dy = Mathf.Clamp(oy, segA, segB) - oy;
                float dx = cx - ox;
                float rr = rex.radius + shape.radius;
                return dx * dx + dy * dy < rr * rr;
            }
        }
    }
}
