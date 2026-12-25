using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CanyonRexDash.Tests
{
    /// <summary>Smoke test of the real Game scene + placeholder rex prefab, frame by frame.</summary>
    public class RexPlayModeTests
    {
        RexController _rex;
        HumanRunAnimator _anim;
        BlobShadow _shadow;

        [UnitySetUp]
        public IEnumerator LoadGameScene()
        {
            Application.targetFrameRate = 60;
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            yield return null;
            _rex = Object.FindAnyObjectByType<RexController>();
            Assert.That(_rex, Is.Not.Null, "Game scene has no RexController");
            _anim = _rex.GetComponent<HumanRunAnimator>();
            _shadow = _rex.GetComponentInChildren<BlobShadow>();
        }

        [UnityTest]
        public IEnumerator Idle_Breathes_NeverFreezes()
        {
            yield return new WaitForSeconds(0.3f);
            Assert.That(_rex.State, Is.EqualTo(RexState.Idle));
            float a = _anim.chest.localRotation.z;
            yield return new WaitForSeconds(0.45f);
            float b = _anim.chest.localRotation.z;
            Assert.That(a, Is.Not.EqualTo(b).Within(1e-4f), "idle pose is frozen");
        }

        [UnityTest]
        public IEnumerator Run_LegsAlternate()
        {
            _rex.WorldSpeed = 13f;
            _rex.StartRun();
            yield return new WaitForSeconds(0.5f);
            float l0 = _anim.legL.localEulerAngles.z;
            yield return new WaitForSeconds(0.07f);
            float l1 = _anim.legL.localEulerAngles.z;
            yield return new WaitForSeconds(0.11f);
            float l2 = _anim.legL.localEulerAngles.z;
            Assert.That(_rex.State, Is.EqualTo(RexState.Run));
            Assert.That(l0, Is.Not.EqualTo(l1).Within(0.5f));
            Assert.That(l1, Is.Not.EqualTo(l2).Within(0.5f));
        }

        [UnityTest]
        public IEnumerator Jump_FullCycle_WithShadowAndLanding()
        {
            _rex.WorldSpeed = 13f;
            _rex.StartRun();
            yield return new WaitForSeconds(0.3f);

            float groundShadow = _shadow.transform.localScale.x;
            bool sawJump = false, sawFall = false, sawLand = false, landedEvent = false;
            float apex = 0f, apexShadow = groundShadow;
            _rex.Landed += _ => landedEvent = true;

            _rex.PressJump(fullHeight: true);
            for (float t = 0f; t < 2f; t += Time.deltaTime)
            {
                yield return null;
                sawJump |= _rex.State == RexState.Jump;
                sawFall |= _rex.State == RexState.Fall;
                sawLand |= _rex.State == RexState.Land;
                if (_rex.Height > apex) { apex = _rex.Height; apexShadow = _shadow.transform.localScale.x; }
                if (sawLand && _rex.State == RexState.Run) break;
            }

            Assert.That(sawJump && sawFall && sawLand, Is.True, $"jump {sawJump} fall {sawFall} land {sawLand}");
            Assert.That(landedEvent, Is.True);
            Assert.That(apex, Is.EqualTo(_rex.MotorSettings.maxJumpHeight).Within(0.05f));
            Assert.That(apexShadow, Is.LessThan(groundShadow * 0.7f), "shadow should shrink with height");
            Assert.That(_shadow.transform.position.y, Is.EqualTo(_shadow.groundY).Within(0.001f), "shadow left the ground");
            Assert.That(_rex.State, Is.EqualTo(RexState.Run));
        }

        [UnityTest]
        public IEnumerator Victory_ReturnsToRun()
        {
            _rex.WorldSpeed = 13f;
            _rex.StartRun();
            yield return new WaitForSeconds(0.2f);
            Assert.That(_rex.Celebrate(), Is.True);
            yield return new WaitForSeconds(1.4f);
            Assert.That(_rex.State, Is.EqualTo(RexState.Run));
        }

        [UnityTest]
        public IEnumerator Hit_TopplesIntoGameOver_ThenResets()
        {
            _rex.WorldSpeed = 13f;
            _rex.StartRun();
            yield return new WaitForSeconds(0.2f);
            _rex.Hit();
            Assert.That(_rex.State, Is.EqualTo(RexState.Hit));
            _rex.PressJump();
            yield return null;
            Assert.That(_rex.IsGrounded, Is.True, "cannot jump while hit");

            yield return new WaitForSeconds(1.2f);
            Assert.That(_rex.State, Is.EqualTo(RexState.GameOver));
            Assert.That(_anim.body.localPosition.y, Is.LessThan(0.3f), "rex should have sat down");

            _rex.ResetRex();
            yield return null;
            Assert.That(_rex.State, Is.EqualTo(RexState.Idle));
        }
    }
}
