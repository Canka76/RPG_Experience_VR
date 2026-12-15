using LightSouls.Player;
using NUnit.Framework;

namespace LightSouls.Tests
{
    public class ResourcePoolTests
    {
        [Test]
        public void StartsAtStartValue_ClampedToMax()
        {
            Assert.AreEqual(100f, new ResourcePool(max: 100f, start: 250f).Current);
            Assert.AreEqual(40f, new ResourcePool(max: 100f, start: 40f).Current);
        }

        [Test]
        public void Add_ReturnsOnlyWhatFits()
        {
            var pool = new ResourcePool(max: 100f, start: 80f);

            Assert.AreEqual(20f, pool.Add(50f));
            Assert.IsTrue(pool.IsFull);
        }

        [Test]
        public void Remove_ReturnsOnlyWhatWasThere()
        {
            var pool = new ResourcePool(max: 100f, start: 30f);

            Assert.AreEqual(30f, pool.Remove(50f));
            Assert.IsTrue(pool.IsEmpty);
        }

        [Test]
        public void TrySpend_IsAllOrNothing()
        {
            var pool = new ResourcePool(max: 100f, start: 30f);

            Assert.IsFalse(pool.TrySpend(31f));
            Assert.AreEqual(30f, pool.Current);
            Assert.IsTrue(pool.TrySpend(30f));
            Assert.AreEqual(0f, pool.Current);
        }

        [Test]
        public void NegativeAmounts_AreIgnored()
        {
            var pool = new ResourcePool(max: 100f, start: 50f);

            Assert.AreEqual(0f, pool.Add(-10f));
            Assert.AreEqual(0f, pool.Remove(-10f));
            Assert.AreEqual(50f, pool.Current);
        }

        [Test]
        public void Changed_ReportsCurrentAndMax()
        {
            var pool = new ResourcePool(max: 100f, start: 100f);
            float reportedCurrent = -1f, reportedMax = -1f;
            pool.Changed += (current, max) => { reportedCurrent = current; reportedMax = max; };

            pool.Remove(25f);

            Assert.AreEqual(75f, reportedCurrent);
            Assert.AreEqual(100f, reportedMax);
        }

        [Test]
        public void NonFiniteAmounts_AreIgnored()
        {
            var pool = new ResourcePool(max: 100f, start: 50f);

            Assert.AreEqual(0f, pool.Add(float.NaN));
            Assert.AreEqual(0f, pool.Remove(float.NaN));
            Assert.AreEqual(0f, pool.Add(float.PositiveInfinity));
            Assert.AreEqual(0f, pool.Remove(float.NegativeInfinity));
            Assert.IsFalse(pool.TrySpend(float.NaN));
            Assert.IsFalse(pool.TrySpend(float.PositiveInfinity));
            Assert.AreEqual(50f, pool.Current);
        }
    }
}
