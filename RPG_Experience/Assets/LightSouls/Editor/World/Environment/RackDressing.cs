using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Graphics overhaul – The equipment rack in the Hub and the Wolf Arena is built from grey primitive cubes; this puts
    /// the dark aged-wood material on its supports and shelf. Materials only: anchors, colliders and the loadout logic
    /// are untouched.
    /// </summary>
    public static class RackDressing
    {
        const string k_RackName = "Equipment Rack";

        public static void Apply(Scene scene)
        {
            var rack = EnvironmentPlacer.FindByName(scene, k_RackName);
            var wood = ThirdPartyArt.LoadMaterial(ThirdPartyArt.DarkWoodMaterialPath);
            if (rack == null || wood == null)
                return;

            foreach (var renderer in rack.GetComponentsInChildren<MeshRenderer>(true))
                EnvironmentPlacer.SetMaterial(renderer, wood);
        }
    }
}
