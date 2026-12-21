namespace LightSouls.EditorTools
{
    /// <summary>
    /// K12.1 / K1.5 – Role of one texture inside a PBR texture set (Poly Haven / ambientCG naming), as recognised by
    /// <see cref="PbrTextureName"/>.
    /// </summary>
    public enum PbrTextureSlot
    {
        BaseColor,
        /// <summary>OpenGL-style normal map (+Y up), what Unity expects.</summary>
        Normal,
        /// <summary>DirectX-style normal map (-Y). Recognised so it is not mistaken for anything else; not used.</summary>
        NormalDirectX,
        Roughness,
        Metallic,
        /// <summary>Packed metallic/roughness map (linear mask, e.g. glTF / Medieval Pack).</summary>
        MetallicRoughness,
        AmbientOcclusion,
        /// <summary>Specular intensity/color mask (linear).</summary>
        Specular,
        Opacity
    }
}
