using LightSouls.Performance;
using NUnit.Framework;

namespace LightSouls.Tests
{
    /// <summary>
    /// K12.5 – EditMode unit tests for <see cref="FrameTimeStats"/>.
    /// </summary>
    public class FrameTimeStatsTests
    {
        [Test]
        public void EmptyStats_ReturnsZeroesAndHasNoSamples()
        {
            var stats = new FrameTimeStats(windowSize: 60);

            Assert.IsFalse(stats.HasSamples);
            Assert.AreEqual(0, stats.SampleCount);
            Assert.AreEqual(0f, stats.AverageFps);
            Assert.AreEqual(0f, stats.OnePercentLowFps);
            Assert.AreEqual(0f, stats.AverageFrameTimeMs);
            Assert.AreEqual(0f, stats.MaxFrameTimeMs);
        }

        [Test]
        public void ConstantFrameRate_ComputesExactAvgOnePercentLowAndMax()
        {
            var stats = new FrameTimeStats(windowSize: 100);
            const float delta = 1f / 72f;

            for (var i = 0; i < 100; i++)
                stats.Record(delta);

            Assert.IsTrue(stats.HasSamples);
            Assert.AreEqual(100, stats.SampleCount);
            Assert.AreEqual(72f, stats.AverageFps, 0.05f);
            Assert.AreEqual(72f, stats.OnePercentLowFps, 0.05f);
            Assert.AreEqual(delta * 1000f, stats.AverageFrameTimeMs, 0.02f);
            Assert.AreEqual(delta * 1000f, stats.MaxFrameTimeMs, 0.02f);
        }

        [Test]
        public void SingleSpikeIn100Frames_DropsOnePercentLowAndUpdatesMax()
        {
            var stats = new FrameTimeStats(windowSize: 100);
            const float normalDelta = 0.01f; // 100 FPS
            const float spikeDelta = 0.05f;  // 20 FPS

            for (var i = 0; i < 99; i++)
                stats.Record(normalDelta);
            stats.Record(spikeDelta);

            Assert.AreEqual(20f, stats.OnePercentLowFps, 0.05f);
            Assert.AreEqual(50f, stats.MaxFrameTimeMs, 0.01f);
            Assert.Less(stats.AverageFps, 100f);
            Assert.Greater(stats.AverageFps, 90f);
        }

        [Test]
        public void RollingWindow_EvictsOldSpikesOnceWindowFills()
        {
            var stats = new FrameTimeStats(windowSize: 10);
            stats.Record(0.1f); // 100 ms spike

            for (var i = 0; i < 10; i++)
                stats.Record(0.01f); // fills 10-frame window, evicting index 0

            Assert.AreEqual(10, stats.SampleCount);
            Assert.AreEqual(100f, stats.AverageFps, 0.05f);
            Assert.AreEqual(100f, stats.OnePercentLowFps, 0.05f);
            Assert.AreEqual(10f, stats.MaxFrameTimeMs, 0.01f);
        }

        [Test]
        public void InvalidSamples_AreIgnored()
        {
            var stats = new FrameTimeStats(windowSize: 10);
            stats.Record(0.01f);

            stats.Record(0f);
            stats.Record(-0.02f);
            stats.Record(float.NaN);
            stats.Record(float.PositiveInfinity);
            stats.Record(float.NegativeInfinity);

            Assert.AreEqual(1, stats.SampleCount);
            Assert.AreEqual(100f, stats.AverageFps, 0.05f);
            Assert.AreEqual(10f, stats.MaxFrameTimeMs, 0.01f);
        }

        [Test]
        public void Reset_ClearsSamplesAndStats()
        {
            var stats = new FrameTimeStats(windowSize: 10);
            stats.Record(0.02f);
            _ = stats.AverageFps;

            stats.Reset();

            Assert.IsFalse(stats.HasSamples);
            Assert.AreEqual(0, stats.SampleCount);
            Assert.AreEqual(0f, stats.AverageFps);
            Assert.AreEqual(0f, stats.OnePercentLowFps);
            Assert.AreEqual(0f, stats.MaxFrameTimeMs);
        }
    }
}
