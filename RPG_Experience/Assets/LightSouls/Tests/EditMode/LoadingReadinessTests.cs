using LightSouls.World.Loading;
using NUnit.Framework;
using UnityEngine;

namespace LightSouls.Tests.EditMode
{
    /// <summary>
    /// Loading – The rules that decide when a loaded scene is shown: the frame-stability count, the minimum/maximum time
    /// policy, the gate that combines the checks, the texture-streaming check, the per-scene lines and the lazy follow.
    /// </summary>
    public class LoadingReadinessTests
    {
        const float k_Target = 1f / 72f;   // budget at 1.5×: 20.8 ms

        // ---------------------------------------------------------------- frame stability

        [Test]
        public void Stability_HoldsAfterTheRequiredStreakUnderBudget()
        {
            var check = new FrameStabilityCheck(10, k_Target, 1.5f, adaptive: false);
            check.Begin();
            for (var i = 0; i < 9; i++)
                Assert.IsFalse(check.Evaluate(0.014f), $"held after only {i + 1} frames");
            Assert.IsTrue(check.Evaluate(0.014f));
            Assert.AreEqual(1f, check.Progress);
        }

        [Test]
        public void Stability_ASpikeRestartsTheCount()
        {
            var check = new FrameStabilityCheck(3, k_Target, 1.5f, adaptive: false);
            check.Begin();
            check.Evaluate(0.014f);
            check.Evaluate(0.014f);
            Assert.IsFalse(check.Evaluate(0.05f), "a 50 ms frame must not count");
            Assert.AreEqual(0, check.StableFrames);
            check.Evaluate(0.014f);
            check.Evaluate(0.014f);
            Assert.IsTrue(check.Evaluate(0.014f));
            Assert.IsFalse(check.Evaluate(0.03f), "a spike after holding drops it again");
        }

        [Test]
        public void Stability_LimitIsMultiplierTimesTargetOnAHeadset()
        {
            var check = new FrameStabilityCheck(1, k_Target, 1.5f, adaptive: false);
            check.Begin();
            Assert.IsTrue(check.Evaluate(0.0205f));
            Assert.IsFalse(check.Evaluate(0.0212f));
            Assert.AreEqual(1.5f / 72f, check.LimitSeconds, 1e-6f);
        }

        [Test]
        public void Stability_AdaptiveAcceptsASlowButSteadyMachine()
        {
            var fixedCheck = new FrameStabilityCheck(10, k_Target, 1.5f, adaptive: false);
            var adaptive = new FrameStabilityCheck(10, k_Target, 1.5f, adaptive: true);
            fixedCheck.Begin();
            adaptive.Begin();
            var fixedHeld = false;
            var adaptiveHeld = false;
            for (var i = 0; i < 20; i++)
            {
                fixedHeld |= fixedCheck.Evaluate(0.033f);   // a steady 30 fps editor
                adaptiveHeld |= adaptive.Evaluate(0.033f);
            }
            Assert.IsFalse(fixedHeld, "30 fps is over a 72 Hz budget");
            Assert.IsTrue(adaptiveHeld, "off-headset, steady frames count even if slow");

            Assert.IsFalse(adaptive.Evaluate(0.2f), "a spike is still a spike for the adaptive check");
        }

        [Test]
        public void Stability_InvalidDeltaNeverCounts()
        {
            var check = new FrameStabilityCheck(1, k_Target, 1.5f, adaptive: true);
            check.Begin();
            Assert.IsFalse(check.Evaluate(float.NaN));
            Assert.IsFalse(check.Evaluate(-1f));
            Assert.IsTrue(check.Evaluate(0.01f));
        }

        // ---------------------------------------------------------------- timing policy

        [Test]
        public void Policy_WaitsForTheMinimumVisibleTimeEvenWhenReady()
        {
            var policy = new LoadTimingPolicy(1f, 15f);
            Assert.AreEqual(RevealDecision.Wait, policy.Decide(true, 0.4f, 0.1f));
            Assert.AreEqual(RevealDecision.Reveal, policy.Decide(true, 1f, 0.7f));
        }

        [Test]
        public void Policy_TimesOutAfterTheLimitWhenNotReady()
        {
            var policy = new LoadTimingPolicy(1f, 15f);
            Assert.AreEqual(RevealDecision.Wait, policy.Decide(false, 20f, 14.9f), "the timeout counts from the readiness phase");
            Assert.AreEqual(RevealDecision.RevealTimedOut, policy.Decide(false, 20f, 15f));
            Assert.AreEqual(RevealDecision.Reveal, policy.Decide(true, 20f, 15f), "ready at the deadline is a normal reveal");
        }

        // ---------------------------------------------------------------- gate

        sealed class FakeCheck : ILoadReadinessCheck
        {
            public bool Holds;
            public int Begun;
            public string Name { get; }
            public float Progress => Holds ? 1f : 0.5f;
            public string Status => Holds ? "ok" : "waiting";
            public FakeCheck(string name) => Name = name;
            public void Begin() => Begun++;
            public bool Evaluate(float unscaledDeltaTime) => Holds;
        }

        [Test]
        public void Gate_RevealsOnlyWhenAllChecksHoldTogether()
        {
            var a = new FakeCheck("a");
            var b = new FakeCheck("b");
            var gate = new LoadReadinessGate(new ILoadReadinessCheck[] { a, b }, new LoadTimingPolicy(0f, 15f));
            gate.Begin();
            Assert.AreEqual(1, a.Begun);

            a.Holds = true;
            Assert.AreEqual(RevealDecision.Wait, gate.Tick(0.1f, 2f));
            Assert.AreEqual(0.75f, gate.Progress, 1e-5f);
            StringAssert.Contains("b (waiting)", gate.DescribeUnmet());

            b.Holds = true;
            Assert.AreEqual(RevealDecision.Reveal, gate.Tick(0.1f, 2f));
            Assert.AreSame(b, gate.LastToHold);
            Assert.AreEqual("none", gate.DescribeUnmet());
        }

        [Test]
        public void Gate_LastToHoldIsTheOneThatCameTrueLast()
        {
            var a = new FakeCheck("a");
            var b = new FakeCheck("b");
            var gate = new LoadReadinessGate(new ILoadReadinessCheck[] { a, b }, new LoadTimingPolicy(5f, 15f));
            gate.Begin();
            b.Holds = true;
            gate.Tick(0.1f, 0.1f);
            a.Holds = true;
            gate.Tick(0.1f, 0.2f);
            Assert.AreSame(a, gate.LastToHold);
            Assert.AreEqual(0.2f, gate.AllReadySince, 1e-5f);

            a.Holds = false;   // dropping out and coming back makes it the last again
            b.Holds = false;
            gate.Tick(0.1f, 0.3f);
            Assert.AreEqual(-1f, gate.AllReadySince);
            a.Holds = true;
            gate.Tick(0.1f, 0.4f);
            b.Holds = true;
            gate.Tick(0.1f, 0.5f);
            Assert.AreSame(b, gate.LastToHold);
        }

        [Test]
        public void Gate_TimesOutAndNamesTheUnmetCheck()
        {
            var slow = new FakeCheck("texture streaming");
            var gate = new LoadReadinessGate(new ILoadReadinessCheck[] { slow }, new LoadTimingPolicy(1f, 2f));
            gate.Begin();
            Assert.AreEqual(RevealDecision.Wait, gate.Tick(1f, 1f));
            Assert.AreEqual(RevealDecision.RevealTimedOut, gate.Tick(1f, 2f));
            StringAssert.Contains("texture streaming", gate.DescribeUnmet());
        }

        [Test]
        public void Gate_WithNoChecksOnlyWaitsForTheMinimumTime()
        {
            var gate = new LoadReadinessGate(null, new LoadTimingPolicy(1f, 15f));
            gate.Begin();
            Assert.AreEqual(1f, gate.Progress);
            Assert.AreEqual(RevealDecision.Wait, gate.Tick(0.016f, 0.5f));
            Assert.AreEqual(RevealDecision.Reveal, gate.Tick(0.016f, 1.1f));
            Assert.IsNull(gate.LastToHold);
        }

        // ---------------------------------------------------------------- texture streaming / warm-up frames

        [Test]
        public void Streaming_HoldsAtOnceWhenStreamingIsOff()
        {
            var check = new TextureStreamingCheck(() => false, () => 99, () => 99);
            check.Begin();
            Assert.IsTrue(check.Evaluate(0.01f));
        }

        [Test]
        public void Streaming_WaitsForThreeIdleFramesInARow()
        {
            var outstanding = 5;
            var check = new TextureStreamingCheck(() => true, () => outstanding, () => 0);
            check.Begin();
            Assert.IsFalse(check.Evaluate(0.01f));
            outstanding = 0;
            Assert.IsFalse(check.Evaluate(0.01f));
            Assert.IsFalse(check.Evaluate(0.01f));
            Assert.IsTrue(check.Evaluate(0.01f));
            outstanding = 2;   // new requests (e.g. the camera turned) drop it again
            Assert.IsFalse(check.Evaluate(0.01f));
        }

        [Test]
        public void HiddenWorldFrames_HoldAfterTheRequiredFrames()
        {
            var check = new HiddenWorldFramesCheck(3);
            check.Begin();
            Assert.IsFalse(check.Evaluate(0.5f));
            Assert.IsFalse(check.Evaluate(0.5f));
            Assert.IsTrue(check.Evaluate(0.5f));
        }

        // ---------------------------------------------------------------- hints

        [Test]
        public void Hint_FoundByNameOrPathIgnoringCase()
        {
            var hints = LoadingScreenSettings.DefaultHints();
            var fallback = LoadingScreenSettings.DefaultHint();
            Assert.AreEqual("Eski Maden", LoadingHint.Find(hints, fallback, "Dungeon").Place);
            Assert.AreEqual("Eski Maden", LoadingHint.Find(hints, fallback, "Assets/LightSouls/Scenes/Dungeon.unity").Place);
            Assert.AreEqual("Işıkköy", LoadingHint.Find(hints, fallback, "assets\\Sahne Dosyaları\\anascene.unity").Place);
            StringAssert.Contains("Gölge Kalbi", LoadingHint.Find(hints, fallback, "Dungeon").Line);
        }

        [Test]
        public void Hint_UnknownSceneGetsTheDefaultLine()
        {
            var fallback = LoadingScreenSettings.DefaultHint();
            Assert.AreSame(fallback, LoadingHint.Find(LoadingScreenSettings.DefaultHints(), fallback, "TestArena"));
            Assert.AreSame(fallback, LoadingHint.Find(LoadingScreenSettings.DefaultHints(), fallback, ""));
            Assert.IsNotNull(LoadingHint.Find(null, null, "Hub"), "never null, even without any table");
        }

        [Test]
        public void SettingsAsset_HasALineForEveryStoryScene()
        {
            var settings = LoadingScreenSettings.Load();
            Assert.IsNotNull(settings);
            foreach (var scene in new[] { "MainMenu", "AnaScene", "Hub", "WolfArena", "Dungeon" })
                Assert.IsNotEmpty(settings.FindHint(scene).Line, $"no loading line for {scene}");
            Assert.IsNotEmpty(settings.FindHint("Unknown").Line);
        }

        // ---------------------------------------------------------------- lazy follow

        [Test]
        public void Follow_StaysPutForSmallTurnsAndRecentresForLargeOnes()
        {
            var follow = new LazyHeadFollow(2f, 35f);
            var eye = new Vector3(0f, 1.6f, 0f);
            follow.Snap(eye, Vector3.forward);
            Assert.That(Vector3.Distance(follow.Position, new Vector3(0f, 1.6f, 2f)), Is.LessThan(1e-4f));

            var small = Quaternion.Euler(0f, 20f, 0f) * Vector3.forward;
            follow.Step(eye, small, 0.1f);
            Assert.IsFalse(follow.IsRecentering, "a 20° glance must not move the panel");
            Assert.That(Vector3.Distance(follow.Position, new Vector3(0f, 1.6f, 2f)), Is.LessThan(1e-4f));

            var right = Vector3.right;   // 90°
            follow.Step(eye, right, 0.02f);
            Assert.IsTrue(follow.IsRecentering);
            Assert.That(follow.Position.x, Is.LessThan(1.9f), "it glides, it does not jump");
            for (var i = 0; i < 300 && follow.IsRecentering; i++)
                follow.Step(eye, right, 0.02f);
            Assert.IsFalse(follow.IsRecentering, "it settles again");
            Assert.That(Vector3.Distance(follow.Position, eye + Vector3.right * 2f), Is.LessThan(0.05f));
            Assert.That(Vector3.Angle(follow.Rotation * Vector3.forward, Vector3.right), Is.LessThan(2f));
        }

        [Test]
        public void Follow_KeepsEyeHeightAndIgnoresPitch()
        {
            var follow = new LazyHeadFollow(2f, 35f);
            follow.Snap(new Vector3(0f, 1.2f, 0f), new Vector3(0f, -0.5f, 1f));
            Assert.AreEqual(1.2f, follow.Position.y, 1e-4f);
            Assert.AreEqual(0f, (follow.Rotation * Vector3.forward).y, 1e-4f, "the panel stays level");
        }
    }
}
