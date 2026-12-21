using System;
using LightSouls.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace LightSouls.Tests
{
    /// <summary>G3 – Unit tests for <see cref="GltfMetallicRoughness"/>.</summary>
    public class GltfMetallicRoughnessTests
    {
        [Test]
        public void Split_ExtractsRoughnessFromGreenAndMetallicFromBlue_IgnoringRed()
        {
            var pixels = new[]
            {
                new Color32(255, 51, 204, 255), // R ignored, G=0.2, B=0.8
                new Color32(128, 255, 0, 255)   // R ignored, G=1.0, B=0.0
            };

            var (metallic, roughness) = GltfMetallicRoughness.Split(pixels);

            Assert.AreEqual(2, metallic.Length);
            Assert.AreEqual(2, roughness.Length);
            Assert.AreEqual(204f / 255f, metallic[0], 1e-5f);
            Assert.AreEqual(51f / 255f, roughness[0], 1e-5f);
            Assert.AreEqual(0f, metallic[1], 1e-5f);
            Assert.AreEqual(1f, roughness[1], 1e-5f);
        }

        [Test]
        public void Split_EmptyArray_ReturnsEmptyArrays()
        {
            var (metallic, roughness) = GltfMetallicRoughness.Split(Array.Empty<Color32>());
            Assert.IsEmpty(metallic);
            Assert.IsEmpty(roughness);
        }

        [Test]
        public void Split_NullInput_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => GltfMetallicRoughness.Split(null));
        }

        [Test]
        public void Split_FeedsPbrChannelPacker_ProducesMetallicRAndSmoothnessA()
        {
            var pixels = new[] { new Color32(0, 64, 255, 255) }; // rough ~0.251, metal = 1.0
            var (metallic, roughness) = GltfMetallicRoughness.Split(pixels);
            var packed = PbrChannelPacker.PackMetallicSmoothness(metallic, roughness, pixels.Length);

            Assert.AreEqual(255, packed[0].r);
            Assert.AreEqual(255, packed[0].g);
            Assert.AreEqual(255, packed[0].b);
            Assert.AreEqual(191, packed[0].a); // 255 - 64 = 191
        }
    }
}
