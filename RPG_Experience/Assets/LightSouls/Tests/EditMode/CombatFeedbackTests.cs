using LightSouls.Combat;
using NUnit.Framework;

namespace LightSouls.Tests
{
    /// <summary>Hit feel – Stagger poise, swing whoosh detection, health bar fill and the punch/knockback curves.</summary>
    public class CombatFeedbackTests
    {
        [Test]
        public void Stagger_LastsItsDuration()
        {
            var gate = new StaggerGate();
            Assert.IsTrue(gate.TryBegin(10f, 0.4f, 0f));
            Assert.IsTrue(gate.IsStaggered(10.3f));
            Assert.IsFalse(gate.IsStaggered(10.41f));
        }

        [Test]
        public void Stagger_WithoutCooldown_EveryHitStaggers()
        {
            var gate = new StaggerGate();
            Assert.IsTrue(gate.TryBegin(0f, 0.4f, 0f));
            Assert.IsTrue(gate.TryBegin(0.1f, 0.4f, 0f));
            Assert.IsTrue(gate.IsStaggered(0.45f), "the second hit extends the stagger");
        }

        [Test]
        public void Stagger_Cooldown_GivesPoise()
        {
            var gate = new StaggerGate();
            Assert.IsTrue(gate.TryBegin(0f, 0.25f, 3f));
            Assert.IsFalse(gate.TryBegin(1f, 0.25f, 3f));
            Assert.IsFalse(gate.IsStaggered(1f));
            Assert.IsTrue(gate.TryBegin(3f, 0.25f, 3f));
        }

        [Test]
        public void Stagger_ZeroDuration_IsIgnored()
        {
            var gate = new StaggerGate();
            Assert.IsFalse(gate.TryBegin(0f, 0f, 0f));
        }

        [Test]
        public void Stagger_Clear_EndsItAndTheCooldown()
        {
            var gate = new StaggerGate();
            gate.TryBegin(0f, 1f, 5f);
            gate.Clear();
            Assert.IsFalse(gate.IsStaggered(0.5f));
            Assert.IsTrue(gate.TryBegin(0.5f, 1f, 5f));
        }

        [Test]
        public void Swing_BelowThreshold_IsSilent()
        {
            var swing = new SwingDetector(3.5f, 1.4f, 0.3f);
            Assert.IsFalse(swing.Sample(3.4f, 0f));
        }

        [Test]
        public void Swing_FiresOncePerSwing()
        {
            var swing = new SwingDetector(3.5f, 1.4f, 0.3f);
            Assert.IsTrue(swing.Sample(4f, 0f));
            Assert.IsFalse(swing.Sample(6f, 0.02f), "still the same swing");
            Assert.IsFalse(swing.Sample(5f, 0.5f), "has not slowed down yet");
        }

        [Test]
        public void Swing_RearmsAfterSlowingDownAndCooldown()
        {
            var swing = new SwingDetector(3.5f, 1.4f, 0.3f);
            Assert.IsTrue(swing.Sample(4f, 0f));
            Assert.IsFalse(swing.Sample(1f, 0.1f));
            Assert.IsFalse(swing.Sample(4f, 0.2f), "cooldown");
            Assert.IsTrue(swing.Sample(4f, 0.31f));
        }

        [Test]
        public void Swing_Reset_ForgetsTheSwing()
        {
            var swing = new SwingDetector(3.5f, 1.4f, 0.3f);
            swing.Sample(4f, 0f);
            swing.Reset();
            Assert.IsTrue(swing.Sample(4f, 0.05f));
        }

        [Test]
        public void Swing_RearmSpeedNeverAboveStartSpeed()
        {
            var swing = new SwingDetector(3f, 5f, 0f);
            Assert.AreEqual(3f, swing.RearmSpeed);
        }

        [Test]
        public void HealthBar_Fill_IsClamped()
        {
            Assert.AreEqual(0.5f, HealthBarMath.Fill(25f, 50f), 1e-5f);
            Assert.AreEqual(0f, HealthBarMath.Fill(-5f, 50f));
            Assert.AreEqual(1f, HealthBarMath.Fill(80f, 50f));
            Assert.AreEqual(0f, HealthBarMath.Fill(10f, 0f));
        }

        [Test]
        public void HealthBar_ShowsAfterFirstHitUntilDeath()
        {
            Assert.IsFalse(HealthBarMath.ShouldShow(hasBeenHit: false, isDead: false));
            Assert.IsTrue(HealthBarMath.ShouldShow(hasBeenHit: true, isDead: false));
            Assert.IsFalse(HealthBarMath.ShouldShow(hasBeenHit: true, isDead: true));
        }

        [Test]
        public void Punch_PeaksMidwayAndReturnsToZero()
        {
            Assert.AreEqual(0f, HitReactionCurve.Punch(0f, 0.2f, 0.1f));
            Assert.AreEqual(0.1f, HitReactionCurve.Punch(0.1f, 0.2f, 0.1f), 1e-5f);
            Assert.AreEqual(0f, HitReactionCurve.Punch(0.2f, 0.2f, 0.1f));
            Assert.AreEqual(0f, HitReactionCurve.Punch(0.5f, 0.2f, 0.1f));
        }

        [Test]
        public void Knockback_EasesOutToTheFullDistance()
        {
            Assert.AreEqual(0f, HitReactionCurve.Knockback(0f, 0.12f));
            Assert.AreEqual(0.75f, HitReactionCurve.Knockback(0.06f, 0.12f), 1e-5f);
            Assert.AreEqual(1f, HitReactionCurve.Knockback(0.5f, 0.12f));
            Assert.AreEqual(1f, HitReactionCurve.Knockback(0.1f, 0f));
        }
    }
}
