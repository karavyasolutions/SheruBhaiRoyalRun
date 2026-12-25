using NUnit.Framework;

namespace CanyonRexDash.Tests
{
    public class RexMotorTests
    {
        static RexMotor NewMotor() => new RexMotor(new RexMotorSettings());

        /// <summary>Runs until landing; returns (apex, airtime, steps).</summary>
        static (float apex, float airTime) Simulate(RexMotor m, float dt, int holdFrames, int maxFrames = 2000)
        {
            float apex = 0f, t = 0f;
            for (int i = 0; i < maxFrames; i++)
            {
                bool pressed = i == 0;
                bool held = i < holdFrames;
                m.Step(dt, pressed, held, true);
                if (i > 0 || !m.IsGrounded) t += dt;
                if (m.Height > apex) apex = m.Height;
                if (i > 0 && m.JustLanded) return (apex, t);
            }
            Assert.Fail("Rex never landed");
            return default;
        }

        [TestCase(1f / 30f)]
        [TestCase(1f / 60f)]
        [TestCase(1f / 144f)]
        [TestCase(1f / 20f)]
        public void HeldJump_ReachesConfiguredApex_AtAnyFrameRate(float dt)
        {
            var m = NewMotor();
            var (apex, _) = Simulate(m, dt, holdFrames: int.MaxValue);
            Assert.That(apex, Is.EqualTo(m.Settings.maxJumpHeight).Within(0.01f));
        }

        [TestCase(1f / 30f)]
        [TestCase(1f / 60f)]
        [TestCase(1f / 144f)]
        public void HeldJump_AirTime_MatchesPrediction(float dt)
        {
            var m = NewMotor();
            var (_, air) = Simulate(m, dt, holdFrames: int.MaxValue);
            Assert.That(air, Is.EqualTo(m.Settings.FullJumpAirTime).Within(dt * 1.5f));
        }

        [TestCase(1f / 30f)]
        [TestCase(1f / 60f)]
        [TestCase(1f / 144f)]
        public void QuickTap_NeverDropsBelowMinimumApex(float dt)
        {
            var m = NewMotor();
            var (apex, _) = Simulate(m, dt, holdFrames: 1);
            Assert.That(apex, Is.GreaterThanOrEqualTo(m.Settings.minJumpHeight - 0.01f));
            Assert.That(apex, Is.LessThan(m.Settings.maxJumpHeight - 0.2f), "tap should be lower than a full jump");
        }

        [Test]
        public void QuickTap_AirTime_IsAtLeastPredictedMinimum()
        {
            const float dt = 1f / 60f;
            var m = NewMotor();
            var (_, air) = Simulate(m, dt, holdFrames: 1);
            Assert.That(air, Is.GreaterThanOrEqualTo(m.Settings.MinJumpAirTime - dt * 1.5f));
        }

        [Test]
        public void JumpsOnThePressFrame_NoInputDelay()
        {
            var m = NewMotor();
            m.Step(1f / 60f, true, true, true);
            Assert.That(m.JustJumped, Is.True);
            Assert.That(m.Height, Is.GreaterThan(0f));
        }

        [Test]
        public void PressShortlyBeforeLanding_IsBuffered()
        {
            const float dt = 1f / 60f;
            var m = NewMotor();
            m.Step(dt, true, true, true);
            // Fly until just before touchdown (next step would land).
            int guard = 0;
            while (m.Height > 0.25f || m.VerticalVelocity > 0f) { m.Step(dt, false, true, true); Assert.Less(++guard, 1000); }
            m.Step(dt, true, true, true); // early press, still airborne or landing now
            bool jumped = m.JustJumped;
            for (int i = 0; i < 6 && !jumped; i++) { m.Step(dt, false, true, true); jumped = m.JustJumped; }
            Assert.That(jumped, Is.True, "buffered press should jump on touchdown");
        }

        [Test]
        public void SecondTapInTheAir_DoubleJumps_OnlyOnce()
        {
            const float dt = 1f / 60f;
            var m = NewMotor();
            m.Step(dt, true, true, true);
            for (int i = 0; i < 10; i++) m.Step(dt, false, false, true);
            float from = m.Height;
            m.Step(dt, true, true, true);
            Assert.That(m.JustJumped && m.JustAirJumped, Is.True);
            float apex = 0f;
            while (m.VerticalVelocity > 0f) { m.Step(dt, false, false, true); apex = System.Math.Max(apex, m.Height); }
            Assert.That(apex, Is.EqualTo(System.Math.Max(from + m.Settings.airJumpHeight, m.Settings.minDoubleJumpHeight)).Within(0.05f));
            m.Step(dt, true, true, true); // third tap
            Assert.That(m.JustJumped, Is.False);
            // and the stale press is not replayed on landing much later
            bool jumped = false;
            for (int i = 0; i < 300; i++) { m.Step(dt, false, true, true); jumped |= m.JustJumped; }
            Assert.That(jumped, Is.False);
        }

        [Test]
        public void CannotJump_WhenDisallowed()
        {
            var m = NewMotor();
            m.Step(1f / 60f, true, true, false);
            Assert.That(m.JustJumped, Is.False);
            Assert.That(m.IsGrounded, Is.True);
        }

        [Test]
        public void MinJumpDistance_ScalesWithSpeed()
        {
            var s = new RexMotorSettings();
            Assert.That(s.MinJumpDistance(20f), Is.EqualTo(2f * s.MinJumpDistance(10f)).Within(1e-4f));
        }
    }
}
