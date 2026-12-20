using LightSouls.EditorTools;
using NUnit.Framework;

namespace LightSouls.Tests
{
    /// <summary>G2 – Unit tests for <see cref="TextureImportAuditRules"/>.</summary>
    public class TextureImportAuditRulesTests
    {
        [TestCase("Assets/Samples/XR Interaction Toolkit/3.4.1/foo.png", true)]
        [TestCase("Assets/TextMesh Pro/Fonts/Atlas.png", true)]
        [TestCase("Assets/VRTemplateAssets/Sprites/icon.png", true)]
        [TestCase("Assets/ThirdParty/PolyHaven/HDRI/kloofendal_48d_partly_cloudy_puresky_4k.hdr", true)]
        [TestCase("Packages/com.unity.render-pipelines.universal/Textures/noise.png", true)]
        [TestCase("Assets/Sahne Dosyaları/Medieval Pack/MI_Wood_Planks_004_Normal.png", false)]
        [TestCase("Assets/ThirdParty/PolyHaven/LargeCastleDoor/textures/door_diff_2k.png", false)]
        public void IsExcludedPath_RespectsScopeAndExclusions(string path, bool expectedExcluded)
        {
            Assert.AreEqual(expectedExcluded, TextureImportAuditRules.IsExcludedPath(path));
        }

        [TestCase("Assets/Sahne Dosyaları/Baslangic_Koyu_Unity/Textures/aerial_grass_rock_diff_2k.jpg", 8)]
        [TestCase("Assets/Sahne Dosyaları/Medieval Pack/MI_Wood_Planks_004_BaseColor.png", 4)]
        public void GetAnisoLevel_BoostsGroundTexturesOnly(string path, int expectedAniso)
        {
            Assert.AreEqual(expectedAniso, TextureImportAuditRules.GetAnisoLevel(path));
        }

        [TestCase("Assets/Sahne Dosyaları/Medieval Pack/MI_Wood_Planks_004_BaseColor.png", 2048)]
        [TestCase("Assets/Sahne Dosyaları/Baslangic_Koyu_Unity/Textures/rocky_trail_diff_2k.jpg", 2048)]
        [TestCase("Assets/ThirdParty/AmbientCG/Bricks089/Bricks089_2K-JPG_Color.jpg", 2048)]
        [TestCase("Assets/ThirdParty/PolyHaven/LargeCastleDoor/textures/large_castle_door_diff_2k.png", 2048)]
        [TestCase("Assets/ThirdParty/PolyHaven/LargeIronGate/textures/large_iron_gate_diff_2k.png", 2048)]
        [TestCase("Assets/ThirdParty/PolyHaven/SandstoneCracks/sandstone_cracks_diff_2k.jpg", 2048)]
        [TestCase("Assets/ThirdParty/PolyHaven/RockFace01/textures/rock_face_01_diff_2k.jpg", 2048)]
        [TestCase("Assets/ThirdParty/PolyHaven/Fern02/textures/fern_02_diff_2k.jpg", 1024)]
        [TestCase("Assets/ThirdParty/PolyHaven/WoodenLantern01/textures/wooden_lantern_01_diff_2k.jpg", 1024)]
        [TestCase("Assets/Sahne Dosyaları/Karakterler/Black Smith/BlackSmith.jpg", 1024)]
        [TestCase("Assets/ThirdParty/PolyHaven/WoodenCrate01/textures/wooden_crate_01_diff_2k.png", 1024)]
        public void GetAndroidMaxSize_SplitsEnvironmentsAndProps(string path, int expectedMaxSize)
        {
            Assert.AreEqual(expectedMaxSize, TextureImportAuditRules.GetAndroidMaxSize(path));
        }

        [TestCase(512, 512, 512)]
        [TestCase(1024, 512, 1024)]
        [TestCase(2048, 2048, 2048)]
        [TestCase(4096, 4096, 4096)]
        [TestCase(8192, 4096, 4096)]
        public void GetDefaultMaxSize_CapsAtSourceOr4096(int w, int h, int expected)
        {
            Assert.AreEqual(expected, TextureImportAuditRules.GetDefaultMaxSize(w, h));
        }

        [TestCase(1024, 1024, 2048)]
        [TestCase(2048, 2048, 2048)]
        [TestCase(4096, 2048, 4096)]
        public void GetStandaloneMaxSize_CapsAt2048Or4096(int w, int h, int expected)
        {
            Assert.AreEqual(expected, TextureImportAuditRules.GetStandaloneMaxSize(w, h));
        }

        [TestCase("MI_Wood_Planks_004_Normal", false, "Normal", TextureImportAuditRules.CategoryNormal)]
        [TestCase("MI_Branch_Pine_Short_Normal_1", false, "Normal", TextureImportAuditRules.CategoryNormal)]
        [TestCase("MI_Decorative_Metal_01_MetallicRoughness", false, "MetallicRoughness", TextureImportAuditRules.CategoryMask)]
        [TestCase("MI_Roof_Tiles_Displaced_001_Specular", false, "Specular", TextureImportAuditRules.CategoryMask)]
        [TestCase("Bricks089_MetallicSmoothness", false, "MetallicSmoothness", TextureImportAuditRules.CategoryMask)]
        [TestCase("chemistry_set_BaseColorAlpha", false, "BaseColorAlpha", TextureImportAuditRules.CategoryBaseColor)]
        [TestCase("BlackSmith", false, "Unclassified", TextureImportAuditRules.CategoryUnclassified)]
        [TestCase("CustomSurface", true, "NormalMap", TextureImportAuditRules.CategoryNormal)]
        public void ClassifyTexture_HandlesPrimarySecondaryAndFallback(
            string fileName, bool isAlreadyNormal, string expectedLabel, string expectedCategory)
        {
            TextureImportAuditRules.ClassifyTexture(fileName, isAlreadyNormal, out var label, out var category);
            Assert.AreEqual(expectedLabel, label);
            Assert.AreEqual(expectedCategory, category);
        }
    }
}
