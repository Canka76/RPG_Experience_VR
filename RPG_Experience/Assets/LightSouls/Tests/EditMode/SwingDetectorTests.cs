using LightSouls.Combat;
using NUnit.Framework;

namespace LightSouls.Tests
{
    /// <summary>Sword swing whoosh detection (<see cref="SwingDetector"/>): one sound per swing, re-armed after slowing down.</summary>
    public class SwingDetectorTests
    {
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
    }
}
