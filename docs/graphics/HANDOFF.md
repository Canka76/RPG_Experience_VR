# Graphics pass: handoff

State at commit time (2026-12-21). Unity 6000.0.71f1, URP 17.0.4. Nothing here has been measured on a headset.

## Done

| Area | What | Where |
|---|---|---|
| Per-scene look | Lighting, ambient, fog, grade and motes per scene (PC + gloomy variants), applied by the scene builders | `Editor/Graphics/SceneLook*.cs`, `Rendering/Looks/` |
| Hub | Workshop turned into a house interior: plank ceiling, beams, two hanging lanterns (baked) | `Editor/World/Environment/HubRoofBuilder.cs` (called by `HubEnvironmentBuilder`) |
| Dungeon | Torch lights moved out of their own meshes (`ClearTorchLight`) so they light the corridors; scene baked (it had no lighting data before) | `SceneLookDirector.cs` |
| Village ground | Generated 0.6 m grid with the `LightSouls/Ground Blend` shader: leafy_grass meadow, stone_pathway paths (R), plaza cobbles (G, cobblestone_floor_04, painted in place of the plaza mesh). All edges are soft vertex-colour + height blends | `Editor/Story/VillageGroundBuilder.cs`, menu **LightSouls/Story/Rebuild Village Ground** |
| Village grass | ~15k SunTemple grass tufts, merged per 8 m chunk, LOD-culled at ~28 m | same builder |
| Village fields | The 2 garden plots: ridged furrow mesh (farm_furrows), one plot with cabbages and one sown with seedlings, grass along the plot edges | same builder |
| Quest | `M_Village_Ground_Quest` (2 layers) swapped in at runtime by `MobileMaterialSwap` (`Application.isMobilePlatform`; untested on device). The plaza shows as flagstone there | `Scripts/Rendering/MobileMaterialSwap.cs` |
| Shader | Ground Blend got per-layer tints (`_LayerN_Color`) | `Rendering/Shaders/LightSoulsGroundBlend.shader` |
| Assets | Poly Haven CC0 textures, models and HDRIs (rows in `Assets/ThirdParty/PolyHaven/LICENSE.md`), URP materials via `PbrMaterialMenu` | `Assets/ThirdParty/PolyHaven/` |
| Bakes | Hub, Dungeon and WolfArena baked after their changes | `Scenes/*/` |

## Open

- **AnaScene needs a rebake.** Its lightmaps are from before the latest ground, plaza and field changes, and the new field meshes have no lightmap yet. Run **LightSouls/Graphics/Bake Active Scene Lighting**, wait for COMPLETE in `Temp/AgentCommands/bake_status.txt`, then save the scene.
- **Biggest perf cost is the village fences:** 966 renderers, about 3M tris. They need LODs or merging. `Fountain_Basin` is 134k tris.
- Stone, wood and roof materials in the village still use the original textures; the Poly Haven sets (RockWall08, RoofSlates03, weathered/dark planks, and others) are downloaded but not applied.
- VFX: fireball and StaffBolt particles, rune trails, potions.
- Play mode spams Invalid AABB / XRI affordance NREs (not investigated).
- WolfArena hygiene reports "1 dynamic objects un-static'd" on every look apply.
- Deliverables still to write: `docs/graphics/after/` captures and perf tables.

## Tooling

- **Agent bridge (`Editor/AgentBridge/`):** reads command lines from `RPG_Experience/Temp/AgentCommands/command.txt` and writes `result.txt`. Commands:
  - `open`, `save`, `refresh`, `menu "<path>"`, `exec Type.Method args`, `inspect <name> [n]`, `near x y z r`;
  - `capture "<scene>" "<abs.png>" [x y z yaw pitch] --quality Ultra|Low [--gloomy] [--lantern]`;
  - `audit "<scene>" "<out.md>"`, plus `GraphicsAudit.DescribeModel <assetPath>` via `exec`.
- **Recompiling:** Hot Reload can skip recompiles. After editing code, run `refresh` and then `exec UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation`. Check that `Library/ScriptAssemblies/LightSouls.Editor.dll` is newer than your edit and that `Editor.log` has no `error CS`.
- **Before any menu, capture or bake,** `open` the target scene: the open scene may have changed.
- **Captures:** `docs/graphics/before/` holds the baseline; `docs/graphics/wip/` holds a few current shots.
