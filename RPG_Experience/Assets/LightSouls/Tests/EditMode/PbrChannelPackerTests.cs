using LightSouls.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace LightSouls.Tests
{
    /// <summary>K12.1 / K1.5 – Channel-packing math for URP Lit metallic/smoothness and transparent base maps.</summary>
    public class PbrChannelPackerTests
    {
        [TestCase(0f, 1f)]
        [TestCase(1f, 0f)]
        [TestCase(0.25f, 0.75f)]
        [TestCase(-0.5f, 1f)]
        [TestCase(1.5f, 0f)]
        public void SmoothnessFromRoughness_InvertsAndClamps(float roughness, float expected)
        {
            Assert.AreEqual(expected, PbrChannelPacker.SmoothnessFromRoughness(roughness), 1e-5f);
        }

        [TestCase(0f, (byte)0)]
        [TestCase(1f, (byte)255)]
        [TestCase(-0.2f, (byte)0)]
        [TestCase(1.5f, (byte)255)]
        [TestCase(0.5f, (byte)128)]
        public void ToByte_ClampsAndRounds(float value, byte expected)
        {
            Assert.AreEqual(expected, PbrChannelPacker.ToByte(value));
        }

        [Test]
        public void PackMetallicSmoothness_Scalar_WritesMetalRgbAndSmoothnessAlpha()
        {
            var packed = PbrChannelPacker.PackMetallicSmoothness(1f, 0.25f);

            Assert.AreEqual(new Color32(255, 255, 255, 191), packed);
        }

        [Test]
        public void PackMetallicSmoothness_Arrays_HandleNullInputsWithDefaults()
        {
            var onlyRoughness = PbrChannelPacker.PackMetallicSmoothness(null, new[] { 0f, 1f }, 2);
            Assert.AreEqual(new Color32(0, 0, 0, 255), onlyRoughness[0]);
            Assert.AreEqual(new Color32(0, 0, 0, 0), onlyRoughness[1]);

            var onlyMetallic = PbrChannelPacker.PackMetallicSmoothness(new[] { 1f }, null, 1);
            Assert.AreEqual(new Color32(255, 255, 255, 128), onlyMetallic[0]);

            var both = PbrChannelPacker.PackMetallicSmoothness(new[] { 0.5f }, new[] { 0f }, 1);
            Assert.AreEqual(new Color32(128, 128, 128, 255), both[0]);
        }

        [Test]
        public void PackBaseColorAlpha_PreservesRgbWritesClampedAlphaWithoutMutatingSource()
        {
            var source = new[]
            {
                new Color32(120, 45, 200, 255),
                new Color32(10, 20, 30, 255)
            };

            var packed = PbrChannelPacker.PackBaseColorAlpha(source, new[] { 0f, 1.4f });

            Assert.AreEqual(new Color32(120, 45, 200, 0), packed[0]);
            Assert.AreEqual(new Color32(10, 20, 30, 255), packed[1]);
            Assert.AreEqual(255, source[0].a);
        }
    }
}
