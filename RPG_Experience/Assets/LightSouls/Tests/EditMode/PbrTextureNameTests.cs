using LightSouls.EditorTools;
using NUnit.Framework;

namespace LightSouls.Tests
{
    /// <summary>K12.1 / K1.5 – Parsing of Poly Haven and ambientCG PBR texture file names.</summary>
    public class PbrTextureNameTests
    {
        [TestCase("large_castle_door_diff_2k", "large_castle_door", PbrTextureSlot.BaseColor)]
        [TestCase("large_castle_door_nor_gl_2k", "large_castle_door", PbrTextureSlot.Normal)]
        [TestCase("large_castle_door_nor_dx_2k", "large_castle_door", PbrTextureSlot.NormalDirectX)]
        [TestCase("large_castle_door_rough_2k", "large_castle_door", PbrTextureSlot.Roughness)]
        [TestCase("large_iron_gate_metal_2k", "large_iron_gate", PbrTextureSlot.Metallic)]
        [TestCase("chemistry_set_ao_2k", "chemistry_set", PbrTextureSlot.AmbientOcclusion)]
        [TestCase("chemistry_set_alpha_2k", "chemistry_set", PbrTextureSlot.Opacity)]
        public void TryParse_PolyHavenNames_ExtractSetAndSlot(string fileName, string expectedSet, PbrTextureSlot expectedSlot)
        {
            Assert.IsTrue(PbrTextureName.TryParse(fileName, out var setName, out var slot));
            Assert.AreEqual(expectedSet, setName);
            Assert.AreEqual(expectedSlot, slot);
        }

        [TestCase("Paper006_2K-JPG_Color", "Paper006", PbrTextureSlot.BaseColor)]
        [TestCase("Paper006_2K-JPG_NormalGL", "Paper006", PbrTextureSlot.Normal)]
        [TestCase("Paper006_2K-JPG_NormalDX", "Paper006", PbrTextureSlot.NormalDirectX)]
        [TestCase("Paper006_2K-JPG_Roughness", "Paper006", PbrTextureSlot.Roughness)]
        [TestCase("Bricks089_2K-JPG_AmbientOcclusion", "Bricks089", PbrTextureSlot.AmbientOcclusion)]
        [TestCase("Wood035_4K-PNG_ROUGHNESS", "Wood035", PbrTextureSlot.Roughness)]
        [TestCase("Wood061_1K-JPG_NormalGL", "Wood061", PbrTextureSlot.Normal)]
        public void TryParse_AmbientCGNames_ExtractSetAndSlot(string fileName, string expectedSet, PbrTextureSlot expectedSlot)
        {
            Assert.IsTrue(PbrTextureName.TryParse(fileName, out var setName, out var slot));
            Assert.AreEqual(expectedSet, setName);
            Assert.AreEqual(expectedSlot, slot);
        }

        [TestCase("MI_Wood_Planks_004_Normal", "MI_Wood_Planks_004", PbrTextureSlot.Normal)]
        [TestCase("MI_Branch_Pine_Short_Normal_1", "MI_Branch_Pine_Short", PbrTextureSlot.Normal)]
        [TestCase("MI_Decorative_Metal_01_MetallicRoughness", "MI_Decorative_Metal_01", PbrTextureSlot.MetallicRoughness)]
        [TestCase("MI_Roof_Tiles_Displaced_001_Specular", "MI_Roof_Tiles_Displaced_001", PbrTextureSlot.Specular)]
        [TestCase("MI_Wood_Planks_004_Occlusion", "MI_Wood_Planks_004", PbrTextureSlot.AmbientOcclusion)]
        [TestCase("aerial_grass_rock_nor_gl_2k", "aerial_grass_rock", PbrTextureSlot.Normal)]
        public void TryParse_SceneAndMedievalPackNames_ExtractSetAndSlot(string fileName, string expectedSet, PbrTextureSlot expectedSlot)
        {
            Assert.IsTrue(PbrTextureName.TryParse(fileName, out var setName, out var slot));
            Assert.AreEqual(expectedSet, setName);
            Assert.AreEqual(expectedSlot, slot);
        }

        [Test]
        public void TryParse_SlotWordInsideSetName_UsesTrailingSlotToken()
        {
            Assert.IsTrue(PbrTextureName.TryParse("metal_jug_diff_2k", out var setName, out var slot));
            Assert.AreEqual("metal_jug", setName);
            Assert.AreEqual(PbrTextureSlot.BaseColor, slot);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("Paper006_2K-JPG_Displacement")]
        [TestCase("wooden_crate_01_arm_2k")]
        [TestCase("Paper006_MetallicSmoothness")]
        [TestCase("Paper006_BaseColorAlpha")]
        [TestCase("diff_2k")]
        public void TryParse_UnsupportedOrStemlessNames_ReturnFalse(string fileName)
        {
            Assert.IsFalse(PbrTextureName.TryParse(fileName, out _, out _));
        }
    }
}
