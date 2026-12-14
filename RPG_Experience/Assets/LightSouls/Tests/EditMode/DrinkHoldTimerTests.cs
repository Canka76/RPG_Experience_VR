using LightSouls.Potions;
using NUnit.Framework;

namespace LightSouls.Tests
{
    /// <summary>K5.1 – The drinking pose must be held without interruption.</summary>
    public class DrinkHoldTimerTests
    {
        const float k_Required = 0.4f;

        [Test]
        public void CompletesOnlyAfterRequiredDuration()
        {
            var timer = new DrinkHoldTimer();

            Assert.IsFalse(timer.Tick(true, 0.2f, k_Required));
            Assert.IsTrue(timer.Tick(true, 0.25f, k_Required));
        }

        [Test]
        public void InterruptionResetsProgress()
        {
            var timer = new DrinkHoldTimer();

            timer.Tick(true, 0.3f, k_Required);
            Assert.IsFalse(timer.Tick(false, 0.01f, k_Required));
            Assert.AreEqual(0f, timer.Elapsed);
            Assert.IsFalse(timer.Tick(true, 0.3f, k_Required));
        }
    }
}
