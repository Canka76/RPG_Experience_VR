using System.Collections.Generic;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K12.1 / K1.5 – The texture asset paths of one PBR set (e.g. "large_castle_door" or "Paper006") and the folder that
    /// receives the generated material, as collected by <see cref="PbrMaterialMenu"/>.
    /// </summary>
    public class PbrTextureSet
    {
        readonly Dictionary<PbrTextureSlot, string> m_TexturePaths = new Dictionary<PbrTextureSlot, string>();

        public PbrTextureSet(string setName, string outputFolder)
        {
            SetName = setName;
            OutputFolder = outputFolder;
        }

        public string SetName { get; }

        public string OutputFolder { get; }

        /// <summary>Remembers the texture for <paramref name="slot"/>. The first texture found for a slot wins.</summary>
        public void Add(PbrTextureSlot slot, string assetPath)
        {
            if (!m_TexturePaths.ContainsKey(slot))
                m_TexturePaths.Add(slot, assetPath);
        }

        /// <summary>Asset path of the texture in <paramref name="slot"/>, or null.</summary>
        public string Get(PbrTextureSlot slot) => m_TexturePaths.TryGetValue(slot, out var path) ? path : null;

        public bool Has(PbrTextureSlot slot) => m_TexturePaths.ContainsKey(slot);
    }
}
