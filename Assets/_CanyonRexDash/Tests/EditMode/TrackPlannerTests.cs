using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CanyonRexDash.Tests
{
    /// <summary>
    /// Phase 4 verification (Docs/VisualPlan.md §12): generated obstacle groups are always
    /// clearable. Every group is re-checked by simulating the real RexMotor against the real
    /// hitboxes — independent of the planner's own analytic maths.
    /// </summary>
    public class TrackPlannerTests
    {
        const float SimDt = 1f / 240f;

        static TrackPlanner NewPlanner(int seed, out DifficultySettings d, out RexMotorSettings m)
        {
            d = new DifficultySettings();
            m = new RexMotorSettings();
            return new TrackPlanner(d, m, RexHitbox.Default, seed);
        }

        struct GroupRecord
        {
            public PlannedGroup group;
            public int first, count;
        }

        static List<GroupRecord> Generate(TrackPlanner planner, List<PlannedItem> items, int groups)
        {
            var records = new List<GroupRecord>(groups);
            for (int i = 0; i < groups; i++)
            {
                int first = items.Count;
                var g = planner.PlanNext(items);
                records.Add(new GroupRecord { group = g, first = first, count = items.Count - first });
            }
            return records;
        }

        /// <summary>
        /// Runs the rex through one group. Returns false on collision. <paramref name="landDistance"/>
        /// is where the jump touched down (or the group end for pass-under groups).
        /// </summary>
        static bool Simulate(GroupRecord rec, List<PlannedItem> items, DifficultySettings d, RexMotorSettings m,
            float takeoffShiftSeconds, out float landDistance, out int coins, out int coinsTotal)
        {
            var g = rec.group;
            var rex = RexHitbox.Default;
            var motor = new RexMotor(m);
            float dist = g.takeoff - g.speed * 0.6f;
            for (int i = rec.first; i < rec.first + rec.count; i++)
                dist = Mathf.Min(dist, items[i].arrival - 2f); // include the coin line in the open ground before
            float takeoff = g.takeoff + takeoffShiftSeconds * g.speed;
            bool jumped = false, twice = false;
            landDistance = g.land;
            coins = 0;
            coinsTotal = 0;
            var collected = new HashSet<int>();
            for (int i = rec.first; i < rec.first + rec.count; i++)
                if (!TrackCatalog.Get(items[i].kind).IsObstacle) coinsTotal++;

            float end = g.land + g.speed * 0.4f;
            while (dist < end)
            {
                bool press = g.requiresJump && !jumped && dist >= takeoff;
                if (press) jumped = true;
                else if (g.requiresDoubleJump && jumped && !twice && motor.VerticalVelocity <= 0f) press = twice = true;
                motor.Step(SimDt, press, true, true);
                dist += d.Speed(dist) * SimDt;
                if (motor.JustLanded) landDistance = dist;

                for (int i = rec.first; i < rec.first + rec.count; i++)
                {
                    var it = items[i];
                    var spec = TrackCatalog.Get(it.kind);
                    float x = spec.Approach * (it.arrival - dist);
                    if (!TrackCollision.Overlaps(rex, 0f, motor.Height, spec.Hitbox, x, it.y)) continue;
                    if (spec.IsObstacle) return false;
                    if (collected.Add(i)) coins++;
                }
            }
            return true;
        }

        [Test]
        public void TenThousandGroups_AreAllClearable_WithTimingTolerance_AndReactionTime()
        {
            var planner = NewPlanner(12345, out var d, out var m);
            var items = new List<PlannedItem>(200000);
            var records = Generate(planner, items, 10000);

            int arcCoins = 0, arcCoinsCollected = 0;
            float prevLand = 0f;
            var kinds = new int[TrackCatalog.KindCount];
            for (int r = 0; r < records.Count; r++)
            {
                var rec = records[r];
                var g = rec.group;
                kinds[(int)g.mainKind]++;

                Assert.That(Simulate(rec, items, d, m, 0f, out float land, out int c, out int ct), Is.True,
                    $"group {r} ({g.mainKind} x{g.obstacleCount}) at {g.takeoff:F1} m, {g.speed:F1} m/s: perfect jump collides");
                if (g.requiresJump) { arcCoins += ct; arcCoinsCollected += c; }

                if (g.requiresJump)
                {
                    float tol = d.minTimingSlack - 2f * SimDt;
                    Assert.That(Simulate(rec, items, d, m, -tol, out _, out _, out _), Is.True,
                        $"group {r} ({g.mainKind}) not clearable {tol:F3}s early");
                    Assert.That(Simulate(rec, items, d, m, +tol, out _, out _, out _), Is.True,
                        $"group {r} ({g.mainKind}) not clearable {tol:F3}s late");
                    Assert.That(g.slack, Is.GreaterThanOrEqualTo(d.minTimingSlack - 1e-4f));
                }

                // Reaction time between landing and the next required action.
                if (r > 0)
                {
                    float gapSeconds = (g.takeoff - prevLand) / g.speed;
                    Assert.That(gapSeconds, Is.GreaterThanOrEqualTo(d.reactionTime * 0.95f),
                        $"group {r} ({g.mainKind}): only {gapSeconds:F3}s after the previous landing");
                }
                prevLand = land;
            }

            for (int k = 0; k <= (int)TrackItemKind.GliderHigh; k++)
                Assert.That(kinds[k], Is.GreaterThan(50), $"{(TrackItemKind)k} never/rarely generated");
            Assert.That(arcCoinsCollected, Is.GreaterThanOrEqualTo(arcCoins * 0.95f), "coin arcs do not follow the jump");
            Assert.That(kinds[(int)TrackItemKind.Tower], Is.GreaterThan(50), "double-jump obstacles never/rarely generated");
        }

        /// <summary>
        /// Every stage preset: all groups clearable (perfect and ±slack jumps), each group sits on a
        /// flat plateau (so the flat-ground simulation above is exact), and the road really is hilly
        /// within the stage's height / slope limits.
        /// </summary>
        [TestCase(StageId.FernValley)]
        [TestCase(StageId.RedCanyon)]
        [TestCase(StageId.EmberPeaks)]
        public void StagePresets_AreClearable_OnFlatPlateaus_AndTheRoadClimbsAndDips(StageId id)
        {
            var d = StagePresets.Difficulty(id);
            var m = new RexMotorSettings();
            var planner = new TrackPlanner(d, m, RexHitbox.Default, 777 + (int)id);
            var items = new List<PlannedItem>(80000);
            var records = Generate(planner, items, 3000);
            var terrain = planner.Terrain;
            var kinds = new int[TrackCatalog.KindCount];

            for (int r = 0; r < records.Count; r++)
            {
                var rec = records[r];
                var g = rec.group;
                kinds[(int)g.mainKind]++;
                Assert.That(Simulate(rec, items, d, m, 0f, out _, out _, out _), Is.True,
                    $"{id} group {r} ({g.mainKind}) at {g.takeoff:F1} m: perfect jump collides");
                if (g.requiresJump)
                {
                    float tol = d.minTimingSlack - 2f * SimDt;
                    Assert.That(Simulate(rec, items, d, m, -tol, out _, out _, out _), Is.True, $"{id} group {r} early");
                    Assert.That(Simulate(rec, items, d, m, +tol, out _, out _, out _), Is.True, $"{id} group {r} late");
                }

                // Flat from just before take-off to just after landing, and under every item.
                float from = g.takeoff - g.speed * 0.3f, to = g.land + g.speed * 0.25f;
                for (int i = rec.first; i < rec.first + rec.count; i++)
                {
                    if (!TrackCatalog.Get(items[i].kind).IsObstacle) continue;
                    from = Mathf.Min(from, items[i].arrival - 1f);
                    to = Mathf.Max(to, items[i].arrival + 1f);
                }
                float h0 = terrain.HeightAt(from);
                for (float x = from; x <= to; x += 0.25f)
                    Assert.That(terrain.HeightAt(x), Is.EqualTo(h0).Within(1e-3f),
                        $"{id} group {r} ({g.mainKind}): road not flat at {x:F1} m (take-off {g.takeoff:F1}, land {g.land:F1})");
            }

            float minH = float.MaxValue, maxH = float.MinValue, maxSlope = 0f;
            float end = records[records.Count - 1].group.land;
            for (float x = 0f; x < end; x += 0.5f)
            {
                float h = terrain.HeightAt(x);
                minH = Mathf.Min(minH, h);
                maxH = Mathf.Max(maxH, h);
                maxSlope = Mathf.Max(maxSlope, Mathf.Abs(terrain.SlopeAt(x)));
            }
            Assert.That(minH, Is.GreaterThanOrEqualTo(-1e-3f));
            Assert.That(maxH, Is.LessThanOrEqualTo(d.terrainMaxHeight + 1e-3f));
            Assert.That(maxH, Is.GreaterThan(d.terrainMaxHeight * 0.6f), "road is (almost) straight");
            Assert.That(maxSlope, Is.LessThanOrEqualTo(d.terrainMaxSlope * 1.5f + 0.02f), "ramp too steep");
            for (int k = 0; k <= (int)TrackItemKind.GliderHigh; k++)
                Assert.That(kinds[k], Is.GreaterThan(15), $"{id}: {(TrackItemKind)k} rarely generated");
        }

        [Test]
        public void StagePresets_GetHarderStageByStage()
        {
            var fern = StagePresets.Difficulty(StageId.FernValley);
            var canyon = StagePresets.Difficulty(StageId.RedCanyon);
            var ember = StagePresets.Difficulty(StageId.EmberPeaks);
            Assert.That(fern.startSpeed, Is.LessThan(canyon.startSpeed));
            Assert.That(canyon.startSpeed, Is.LessThan(ember.startSpeed));
            Assert.That(fern.maxSpeed, Is.LessThan(canyon.maxSpeed));
            Assert.That(canyon.maxSpeed, Is.LessThanOrEqualTo(ember.maxSpeed));
            Assert.That(fern.terrainMaxHeight, Is.LessThan(canyon.terrainMaxHeight));
            Assert.That(canyon.terrainMaxHeight, Is.LessThan(ember.terrainMaxHeight));
            Assert.That(fern.gliderFrom, Is.GreaterThan(ember.gliderFrom));
            Assert.That(StagePresets.UnlockScores[0], Is.EqualTo(0));
            Assert.That(StagePresets.UnlockScores, Is.All.EqualTo(0), "stages are bought, not earned by score");
            Assert.That(StagePresets.UnlockCoins[0] + StagePresets.UnlockGems[0], Is.EqualTo(0), "the airport is free");
        }

        [Test]
        public void TerrainProfile_FlatRunway_SmoothRamps_NeverBackwards_PruneKeepsShape()
        {
            var t = new TerrainProfile();
            t.Reset(0f, 20f);
            Assert.That(t.HeightAt(-50f), Is.EqualTo(0f));
            Assert.That(t.HeightAt(19f), Is.EqualTo(0f));
            t.Add(40f, 2f);
            t.Add(30f, 5f); // backwards: ignored
            t.Add(60f, 2f);
            Assert.That(t.KnotCount, Is.EqualTo(4));
            Assert.That(t.HeightAt(30f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(t.SlopeAt(20.05f), Is.LessThan(0.02f), "ramp must ease in");
            Assert.That(t.HeightAt(50f), Is.EqualTo(2f));
            Assert.That(t.HeightAt(999f), Is.EqualTo(2f));
            float before = t.HeightAt(45f);
            t.Prune(42f);
            Assert.That(t.HeightAt(45f), Is.EqualTo(before));
        }

        [Test]
        public void Groups_RespectUnlockDistances()
        {
            var planner = NewPlanner(7, out var d, out _);
            var items = new List<PlannedItem>();
            var records = Generate(planner, items, 3000);
            foreach (var rec in records)
            {
                var g = rec.group;
                if (g.mainKind == TrackItemKind.Boulder) Assert.That(g.takeoff, Is.GreaterThanOrEqualTo(d.boulderFrom - 80f));
                if (g.mainKind == TrackItemKind.GliderLow || g.mainKind == TrackItemKind.GliderHigh)
                    Assert.That(g.takeoff, Is.GreaterThanOrEqualTo(d.gliderFrom - 80f));
                if (g.mainKind == TrackItemKind.DoubleCactus) Assert.That(g.takeoff, Is.GreaterThanOrEqualTo(d.doubleCactusFrom - 80f));
            }
            Assert.That(records[0].group.takeoff, Is.GreaterThanOrEqualTo(d.firstObstacleDistance));
            for (int i = 0; i < items.Count; i++)
                if (items[i].kind == TrackItemKind.Gem)
                    Assert.That(items[i].arrival, Is.GreaterThanOrEqualTo(d.gemFrom - 10f));
        }

        [Test]
        public void Items_AreSortedByArrival()
        {
            var planner = NewPlanner(99, out _, out _);
            var items = new List<PlannedItem>();
            Generate(planner, items, 2000);
            for (int i = 1; i < items.Count; i++)
                Assert.That(items[i].arrival, Is.GreaterThanOrEqualTo(items[i - 1].arrival), $"item {i}");
        }

        [Test]
        public void SameSeed_SameTrack()
        {
            var a = NewPlanner(42, out _, out _);
            var b = NewPlanner(42, out _, out _);
            var ia = new List<PlannedItem>();
            var ib = new List<PlannedItem>();
            Generate(a, ia, 300);
            Generate(b, ib, 300);
            Assert.That(ia.Count, Is.EqualTo(ib.Count));
            for (int i = 0; i < ia.Count; i++)
            {
                Assert.That(ia[i].kind, Is.EqualTo(ib[i].kind));
                Assert.That(ia[i].arrival, Is.EqualTo(ib[i].arrival));
            }
        }

        [Test]
        public void SpeedCurve_StartsAtStart_RisesMonotonically_NeverExceedsMax()
        {
            var d = new DifficultySettings();
            Assert.That(d.Speed(0f), Is.EqualTo(d.startSpeed).Within(1e-4f));
            float prev = 0f;
            for (float x = 0f; x < 20000f; x += 50f)
            {
                float s = d.Speed(x);
                Assert.That(s, Is.GreaterThanOrEqualTo(prev));
                Assert.That(s, Is.LessThanOrEqualTo(d.maxSpeed));
                prev = s;
            }
            Assert.That(d.Speed(10000f), Is.GreaterThan(d.maxSpeed - 0.1f));
        }

        [Test]
        public void HighGlider_IsPassedOnTheGround_ButHitWhenJumpingUnderIt()
        {
            var rex = RexHitbox.Default;
            var spec = TrackCatalog.Get(TrackItemKind.GliderHigh);
            Assert.That(TrackCollision.Overlaps(rex, 0f, 0f, spec.Hitbox, 0f, 0f), Is.False, "running under must be safe");
            Assert.That(spec.Hitbox.Bottom, Is.GreaterThanOrEqualTo(1.3f * 1.25f), "high flyer underside ≥ 1.3 × rex height");
            Assert.That(TrackCollision.Overlaps(rex, 0f, 1.2f, spec.Hitbox, 0f, 0f), Is.True, "jumping into it must hit");
        }

        [Test]
        public void Collision_CapsuleVsBoxAndCircle()
        {
            var rex = RexHitbox.Default;
            var box = Shape2D.Box(0f, 0.4f, 0.4f, 0.8f);
            Assert.That(TrackCollision.Overlaps(rex, 0f, 0f, box, 0.2f, 0f), Is.True);
            Assert.That(TrackCollision.Overlaps(rex, 0f, 0f, box, 1.0f, 0f), Is.False);
            Assert.That(TrackCollision.Overlaps(rex, 0f, 0.9f, box, 0.2f, 0f), Is.False, "above the box");
            Assert.That(TrackCollision.Overlaps(rex, 0f, 0.6f, box, 0.2f, 0f), Is.True, "feet inside the box top");
            var circle = Shape2D.Circle(0f, 0.5f, 0.4f);
            Assert.That(TrackCollision.Overlaps(rex, 0f, 0f, circle, 0.7f, 0f), Is.True);
            Assert.That(TrackCollision.Overlaps(rex, 0f, 0f, circle, 1.2f, 0f), Is.False);
        }
    }
}
