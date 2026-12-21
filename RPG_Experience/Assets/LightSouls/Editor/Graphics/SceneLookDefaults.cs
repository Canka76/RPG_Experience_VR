using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// The art direction of each story scene as default <see cref="SceneLook"/> values. One palette across the world:
    /// cold moonlight (#8DA9C4) and cold shadows (#273447) against warm artificial light (torch #FFAB52, forge #FF692E),
    /// arcane cyan (#55DFFF) and dark-magic violet (#9854EA) for magic. Fog is the depth tool (cheap on Quest); colour
    /// grading only fine-tunes PC, so every look has to read well without it.
    /// </summary>
    static class SceneLookDefaults
    {
        static Color Hex(string hex, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            c.a = alpha;
            return c;
        }

        const string k_DayHdri = "Assets/ThirdParty/PolyHaven/HDRI/kloofendal_48d_partly_cloudy_puresky_4k.hdr";

        public static void Fill(string key, SceneLook l, Texture2D night, Texture2D dusk, Texture2D overcast)
        {
            // Shared starting point.
            l.SkyRotation = 0f;
            l.HorizonFogHeight = 0.08f;
            l.HorizonFogFalloff = 0.25f;
            l.SkyTint = Color.white;
            l.SkyGroundColor = Hex("#141618");
            l.HasSun = true;
            l.SunFromHdri = true;
            l.SunShadowStrength = 0.85f;
            l.AmbientMode = AmbientMode.Trilight;
            l.AmbientIntensity = 1f;
            l.FogFromHorizon = false;
            l.LightmapMaxSize = 2048;
            l.DirectionalLightmaps = false;
            l.BakedAoDistance = 0.6f;
            l.Bounces = 2;
            l.PostExposure = 0f;
            l.ColorFilter = Color.white;
            l.ShadowsTint = Color.white;
            l.HighlightsTint = Color.white;
            l.GloomyHdri = null;

            switch (key)
            {
                case "Village":
                    // After the quest: a bright, lively afternoon. Blue sky with clouds, a warm sun high enough for
                    // crisp house shadows across the street, saturated green meadow, light valley haze only far away.
                    l.Hdri = AssetDatabase.LoadAssetAtPath<Texture2D>(k_DayHdri) ?? dusk;
                    l.SkyExposure = 1.0f;
                    l.SunColor = Hex("#FFE0B5");
                    l.SunIntensity = 2.1f;
                    l.SunShadowStrength = 0.8f;
                    l.AmbientMode = AmbientMode.Skybox;
                    l.AmbientIntensity = 1.0f;
                    l.ReflectionIntensity = 0.9f;
                    l.FogFromHorizon = true;
                    l.FogColor = Hex("#CFDDEA");
                    l.FogDensity = 0.0035f;
                    l.LightmapResolution = 8f;
                    l.BakedAoDistance = 0.8f;
                    l.Temperature = 5f; l.Tint = 0f; l.Contrast = 14f; l.Saturation = 14f;
                    l.BloomIntensity = 0.25f; l.BloomThreshold = 1.2f;
                    l.ShadowsTint = Hex("#E4ECFF");
                    l.HighlightsTint = Hex("#FFF6E8");
                    l.Ambience = SceneLook.AmbienceKind.Motes;
                    l.AmbienceColor = Hex("#FFF0C8", 0.25f);
                    l.AmbienceCount = 40;
                    l.AmbienceBox = new Vector3(16f, 4f, 16f);
                    // During the story (most of the game): cold overcast, mist between the houses, lanterns carry the warmth.
                    l.GloomyHdri = overcast;
                    l.GloomyExposure = 0.6f;
                    l.GloomyTint = Hex("#C8D2E2");
                    l.GloomyFogColor = Hex("#6B7785");
                    l.GloomyFogDensity = 0.016f;
                    l.GloomySunColor = Hex("#9DB0C8");
                    l.GloomySunScale = 0.32f;
                    l.GloomyAmbientScale = 0.72f;
                    break;

                case "Hub":
                    // Usta's workshop: a closed room in his house at night. No sun reaches inside (and Quest saves the
                    // shadow pass); the forge is the warm heart, torches and two hanging lanterns fill the rest, and the
                    // timber ceiling bounces a little warm light back down so the corners never go pitch black.
                    l.Hdri = night;                          // only feeds reflections now: the ceiling hides the sky
                    l.SkyExposure = 0.5f;
                    l.HasSun = false;
                    l.AmbientSky = Hex("#5A4C40");
                    l.AmbientEquator = Hex("#3E3229");
                    l.AmbientGround = Hex("#1E1813");
                    l.ReflectionIntensity = 0.3f;
                    l.FogColor = Hex("#1C1712");             // a little forge smoke in the air, not outdoor haze
                    l.FogDensity = 0.006f;
                    l.LightmapResolution = 14f;
                    l.LightmapMaxSize = 1024;
                    l.DirectionalLightmaps = true;
                    l.BakedAoDistance = 0.8f;
                    l.Bounces = 3;
                    l.Temperature = 3f; l.Tint = 0f; l.Contrast = 12f; l.Saturation = -4f;
                    l.BloomIntensity = 0.45f; l.BloomThreshold = 1.0f;
                    l.ShadowsTint = Hex("#E8ECF8");
                    l.HighlightsTint = Hex("#FFF2E0");
                    l.Ambience = SceneLook.AmbienceKind.Dust;
                    l.AmbienceColor = Hex("#FFD49A", 0.3f);
                    l.AmbienceCount = 70;
                    l.AmbienceBox = new Vector3(10f, 3.5f, 10f);
                    // The Shadow Heart's gloom still weighs on the room, just more softly than outdoors.
                    l.GloomyExposure = 0.4f;
                    l.GloomyTint = Hex("#C8D2E2");
                    l.GloomyFogColor = Hex("#191A1F");
                    l.GloomyFogDensity = 0.009f;
                    l.GloomySunColor = Hex("#7F96B2");
                    l.GloomySunScale = 1f;
                    l.GloomyAmbientScale = 0.85f;
                    break;

                case "WolfArena":
                    // The dark forest under a cold moon: blue-grey mist that the wolves stand out against, the camp fire warm.
                    l.Hdri = night;
                    l.SkyExposure = 1.0f;
                    l.SunColor = Hex("#8DA9C4");
                    l.SunIntensity = 0.6f;
                    l.AmbientSky = Hex("#3E4C62");
                    l.AmbientEquator = Hex("#263040");
                    l.AmbientGround = Hex("#121416");
                    l.ReflectionIntensity = 0.5f;
                    l.FogColor = Hex("#2E3A4A");
                    l.FogDensity = 0.028f;
                    l.LightmapResolution = 8f;
                    l.Temperature = -12f; l.Tint = -2f; l.Contrast = 10f; l.Saturation = -12f;
                    l.BloomIntensity = 0.25f; l.BloomThreshold = 1.1f;
                    l.ShadowsTint = Hex("#DDE6FF");
                    l.Ambience = SceneLook.AmbienceKind.Motes;
                    l.AmbienceColor = Hex("#A8E6FF", 0.3f);
                    l.AmbienceCount = 50;
                    l.AmbienceBox = new Vector3(16f, 4f, 16f);
                    l.GloomyExposure = 0.8f;
                    l.GloomyTint = Hex("#C0CADA");
                    l.GloomyFogColor = Hex("#2A3442");
                    l.GloomyFogDensity = 0.032f;
                    l.GloomySunColor = Hex("#7F96B2");
                    l.GloomySunScale = 0.85f;
                    l.GloomyAmbientScale = 0.9f;
                    break;

                case "Dungeon":
                    // The old mine: violet evil in the air, warm torches marking the safe way, never pitch black.
                    l.Hdri = null;
                    l.HasSun = false;
                    l.AmbientSky = Hex("#463A6A");
                    l.AmbientEquator = Hex("#312E48");
                    l.AmbientGround = Hex("#18141C");
                    l.ReflectionIntensity = 0.4f;
                    l.FogColor = Hex("#140C1E");
                    l.FogDensity = 0.032f;
                    l.LightmapResolution = 12f;
                    l.DirectionalLightmaps = true;
                    l.BakedAoDistance = 0.8f;
                    l.Bounces = 3;
                    l.Temperature = -4f; l.Tint = 8f; l.Contrast = 14f; l.Saturation = -2f;
                    l.BloomIntensity = 0.5f; l.BloomThreshold = 1.0f;
                    l.ShadowsTint = Hex("#EDE4FF");
                    l.Ambience = SceneLook.AmbienceKind.Dust;
                    l.AmbienceColor = Hex("#D8CCE8", 0.22f);
                    l.AmbienceCount = 80;
                    l.AmbienceBox = new Vector3(8f, 3f, 8f);
                    break;

                case "MainMenu":
                    // A moonlit clearing: mist, a small fire, arcane motes drifting past the title.
                    l.Hdri = night;
                    l.SkyExposure = 0.85f;
                    l.SunColor = Hex("#8DA9C4");
                    l.SunIntensity = 0.5f;
                    l.AmbientSky = Hex("#3C4A60");
                    l.AmbientEquator = Hex("#252D3A");
                    l.AmbientGround = Hex("#14120F");
                    l.ReflectionIntensity = 0.5f;
                    l.FogColor = Hex("#283444");
                    l.FogDensity = 0.028f;
                    l.Temperature = -8f; l.Tint = 0f; l.Contrast = 10f; l.Saturation = -8f;
                    l.BloomIntensity = 0.4f; l.BloomThreshold = 1.0f;
                    l.ShadowsTint = Hex("#DDE6FF");
                    l.Ambience = SceneLook.AmbienceKind.Motes;
                    l.AmbienceColor = Hex("#55DFFF", 0.45f);
                    l.AmbienceCount = 70;
                    l.AmbienceBox = new Vector3(14f, 4f, 14f);
                    break;
            }
        }
    }
}
