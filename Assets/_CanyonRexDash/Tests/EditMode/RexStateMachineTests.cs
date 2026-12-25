using System.Collections.Generic;
using NUnit.Framework;

namespace CanyonRexDash.Tests
{
    public class RexStateMachineTests
    {
        const float Dt = 1f / 60f;

        RexMotor _motor;
        RexStateMachine _sm;
        List<RexState> _visited;

        [SetUp]
        public void SetUp()
        {
            _motor = new RexMotor(new RexMotorSettings());
            _sm = new RexStateMachine();
            _visited = new List<RexState>();
            _sm.Changed += (_, to) => _visited.Add(to);
        }

        void Frame(bool press = false, bool held = false)
        {
            _motor.Step(Dt, press, held, _sm.CanJump);
            _sm.Tick(Dt, _motor);
        }

        [Test]
        public void StartsIdle_AndCannotJumpBeforeRunning()
        {
            Assert.That(_sm.State, Is.EqualTo(RexState.Idle));
            Frame(press: true, held: true);
            Assert.That(_sm.State, Is.EqualTo(RexState.Idle));
            Assert.That(_motor.IsGrounded, Is.True);
        }

        [Test]
        public void FullJumpCycle_GoesThroughEveryAirState_ThenBackToRun()
        {
            _sm.StartRun();
            Frame(press: true, held: true);
            Assert.That(_sm.State, Is.EqualTo(RexState.Jump));
            for (int i = 0; i < 300 && _sm.State != RexState.Run; i++) Frame(held: true);

            Assert.That(_visited, Is.EqualTo(new[]
            {
                RexState.Run, RexState.Jump, RexState.Fall, RexState.Land, RexState.Run,
            }));
        }

        [Test]
        public void Hit_LeadsToGameOver_AndBlocksJumping()
        {
            _sm.StartRun();
            _sm.TriggerHit();
            Assert.That(_sm.State, Is.EqualTo(RexState.Hit));
            Assert.That(_sm.CanJump, Is.False);
            for (int i = 0; i < 60; i++) Frame(press: true, held: true);
            Assert.That(_sm.State, Is.EqualTo(RexState.GameOver));
            Assert.That(_motor.IsGrounded, Is.True);
        }

        [Test]
        public void Victory_OnlyFromRun_AndReturnsToRun()
        {
            Assert.That(_sm.TriggerVictory(), Is.False, "not while idle");
            _sm.StartRun();
            Assert.That(_sm.TriggerVictory(), Is.True);
            for (int i = 0; i < 120; i++) Frame();
            Assert.That(_sm.State, Is.EqualTo(RexState.Run));
        }

        [Test]
        public void JumpDuringVictory_IsResponsive()
        {
            _sm.StartRun();
            _sm.TriggerVictory();
            Frame(press: true, held: true);
            Assert.That(_sm.State, Is.EqualTo(RexState.Jump));
        }

        [Test]
        public void Reset_ReturnsToIdle()
        {
            _sm.StartRun();
            _sm.TriggerHit();
            _sm.Reset();
            Assert.That(_sm.State, Is.EqualTo(RexState.Idle));
            Assert.That(_sm.IsRunning, Is.False);
        }
    }
}
