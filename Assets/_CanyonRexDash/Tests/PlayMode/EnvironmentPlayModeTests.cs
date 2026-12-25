using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CanyonRexDash.Tests
{
    /// <summary>
    /// Scenery: every layer scrolls at a fixed fraction of the world speed and its
    /// segments recycle from behind the camera to the far end, so the road never shows a gap.
    /// </summary>
    public class EnvironmentPlayModeTests
    {
        WorldScroller _scroller;
        ParallaxLayer[] _layers;
        Camera _cam;

        // Must match EnvironmentBuilder.FloorHoleMin / FloorHoleMax (editor assembly).
        const float FloorHoleMin = -20f, FloorHoleMax = 150f;
        const float MinAhead = 140f;

        [UnitySetUp]
        public IEnumerator Load()
        {
            Application.targetFrameRate = 60;
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            yield return null;
            _scroller = Object.FindAnyObjectByType<WorldScroller>();
            _layers = Object.FindObjectsByType<ParallaxLayer>(FindObjectsSortMode.None);
            _cam = Camera.main;
            Assert.That(_scroller, Is.Not.Null);
            Assert.That(_layers.Length, Is.EqualTo(4), "expected 4 scrolling layers in the active stage");
        }

        [UnityTearDown]
        public IEnumerator Restore()
        {
            Time.timeScale = 1f;
            yield return null;
        }

        [Test]
        public void ChaseLayers_ScrollAtTheirWorldSpeedFactor()
        {
            bool hasGround = false;
            foreach (var layer in _layers)
            {
                Assert.That(layer.chase, Is.True, layer.name);
                Assert.That(layer.WorldFactor, Is.EqualTo(layer.screenSpeed).Within(1e-4f), layer.name);
                if (layer.GetComponent<GroundDeformer>())
                {
                    hasGround = true;
                    Assert.That(layer.screenSpeed, Is.EqualTo(1f), "the ground must move exactly with the track");
                }
            }
            Assert.That(hasGround, Is.True, "no ground layer");
        }

        [UnityTest]
        public IEnumerator Layers_NeverShowAGap_DuringLongFastScroll()
        {
            _scroller.TargetSpeed = 22f; // home state: nothing else drives the speed
            Time.timeScale = 4f;
            yield return CheckNoGaps(900);
        }

        [UnityTest]
        public IEnumerator Layers_NeverShowAGap_AtTopSpeed_InSideView()
        {
            var game = Object.FindAnyObjectByType<GameManager>();
            Assert.That(game, Is.Not.Null);
            game.spawner.enabled = false; // no obstacles: this test is about the scenery only
            game.difficulty.startSpeed = game.difficulty.maxSpeed = 22f;
            game.StartRun();
            Time.timeScale = 4f;
            yield return CheckNoGaps(900);
            Assert.That(_cam.fieldOfView, Is.GreaterThan(game.cameraRig.playFovMax - 1f), "camera did not widen with speed");
            var view = _cam.WorldToViewportPoint(game.rex.transform.position + Vector3.up);
            Assert.That(view.z, Is.GreaterThan(0f), "character is behind the camera");
            Assert.That(view.x, Is.InRange(0.1f, 0.4f), "side view should keep the character on the left of the screen");
            Assert.That(Vector3.Dot(_cam.transform.forward, Vector3.forward), Is.GreaterThan(0.9f), "camera should look across the road");
        }

        IEnumerator CheckNoGaps(int frames)
        {
            var xs = new List<float>();
            for (int frame = 0; frame < frames; frame++)
            {
                yield return null;
                float camX = _cam.transform.position.x;
                foreach (var layer in _layers)
                {
                    xs.Clear();
                    foreach (Transform seg in layer.transform) xs.Add(seg.position.x);
                    xs.Sort();
                    for (int i = 1; i < xs.Count; i++)
                        Assert.That(xs[i] - xs[i - 1], Is.EqualTo(layer.segmentWidth).Within(0.05f), $"{layer.name} segments not contiguous at frame {frame}");
                    float minLeft = xs[0] - layer.segmentWidth * 0.5f;
                    float maxRight = xs[xs.Count - 1] + layer.segmentWidth * 0.5f;
                    Assert.That(minLeft, Is.LessThanOrEqualTo(camX - 2f), $"{layer.name} gap behind the camera at frame {frame}");
                    Assert.That(maxRight, Is.GreaterThanOrEqualTo(camX + MinAhead), $"{layer.name} ends too close ahead at frame {frame}");
                    if (layer.GetComponent<GroundDeformer>())
                    {
                        Assert.That(minLeft, Is.LessThanOrEqualTo(FloorHoleMin), $"floor hole uncovered behind at frame {frame}");
                        Assert.That(maxRight, Is.GreaterThanOrEqualTo(FloorHoleMax), $"floor hole uncovered ahead at frame {frame}");
                    }
                }
            }
            Assert.That(_scroller.Distance, Is.GreaterThan(500f), "scroll test did not travel far enough");
        }
    }
}
