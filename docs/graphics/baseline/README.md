# Graphics Overhaul Baseline (Phase 0)

Captured via `AgentCommandBridge` `capture` command at `1920×1080`, FOV `90°`, near `0.05`, URP post-processing enabled on the temporary capture camera.

## Quality Levels
- **`_pc` → `Ultra`** (`QualitySettings` PC URP pipeline asset)
- **`_quest` → `Low`** (`QualitySettings` Performance/Android URP pipeline asset)

## Reusable Camera Poses
| Scene | Pose | Command pose (`px py pz yaw pitch`) | Scene bounds (center / size) |
|---|---|---|---|
| `Assets/Sahne Dosyaları/AnaScene.unity` | `default` | *(scene camera)* `(-30.73, 1.46, -36.60) 180.0 0.0` | `(-31.0, 5.4, -54.4)` / `(90.0, 11.6, 95.0)` |
| `Assets/Sahne Dosyaları/AnaScene.unity` | `overview` | `-10 22 -20 211 26` | `(-31.0, 5.4, -54.4)` / `(90.0, 11.6, 95.0)` |
| `Assets/Sahne Dosyaları/Orman.unity` | `default` | *(scene camera)* `(0.00, 1.00, -10.00) 0.0 0.0` | empty starter scene (Main Camera + Directional Light only) |
| `Assets/Sahne Dosyaları/Orman.unity` | `overview` | `0 10 -15 0 25` | empty starter scene |
| `Assets/LightSouls/Scenes/Hub.unity` | `default` | *(scene camera)* `(0.00, 1.36, 0.00) 0.0 0.0` | `(0.0, 1.5, 0.0)` / `(10.0, 3.0, 10.0)` |
| `Assets/LightSouls/Scenes/Hub.unity` | `overview` | `-5.5 4.8 -4.5 40 24` | `(0.0, 1.5, 0.0)` / `(10.0, 3.0, 10.0)` |
| `Assets/LightSouls/Scenes/WolfArena.unity` | `default` | *(scene camera)* `(0.00, 1.36, 0.00) 0.0 0.0` | `(0.0, 1.4, 0.0)` / `(18.0, 3.2, 18.0)` |
| `Assets/LightSouls/Scenes/WolfArena.unity` | `overview` | `-10 9 -10 45 28` | `(0.0, 1.4, 0.0)` / `(18.0, 3.2, 18.0)` |

## Baseline Stats Table
| File | Scene | Pose | Quality | Enabled Renderers | Visible Renderers | Visible Tris | Unique Mats | Unique Shaders | Bad/Legacy Shader Renderers | Bad Mats (up to 20) |
|---|---|---|---|---:|---:|---:|---:|---:|---:|---|
| `AnaScene_default_pc.png` | `AnaScene` | `default` | `Ultra` | 1811 | 1231 | 1,924,085 | 63 | 4 | 2 | `Default-Line` |
| `AnaScene_default_quest.png` | `AnaScene` | `default` | `Low` | 1811 | 1231 | 1,924,085 | 63 | 4 | 2 | `Default-Line` |
| `AnaScene_overview_pc.png` | `AnaScene` | `overview` | `Ultra` | 1811 | 1781 | 2,939,340 | 63 | 4 | 2 | `Default-Line` |
| `AnaScene_overview_quest.png` | `AnaScene` | `overview` | `Low` | 1811 | 1781 | 2,939,340 | 63 | 4 | 2 | `Default-Line` |
| `Orman_default_pc.png` | `Orman` | `default` | `Ultra` | 0 | 0 | 0 | 0 | 0 | 0 | `<none>` |
| `Orman_default_quest.png` | `Orman` | `default` | `Low` | 0 | 0 | 0 | 0 | 0 | 0 | `<none>` |
| `Orman_overview_pc.png` | `Orman` | `overview` | `Ultra` | 0 | 0 | 0 | 0 | 0 | 0 | `<none>` |
| `Orman_overview_quest.png` | `Orman` | `overview` | `Low` | 0 | 0 | 0 | 0 | 0 | 0 | `<none>` |
| `Hub_default_pc.png` | `Hub` | `default` | `Ultra` | 41 | 19 | 17,780 | 15 | 5 | 2 | `Default-Line` |
| `Hub_default_quest.png` | `Hub` | `default` | `Low` | 41 | 19 | 17,780 | 15 | 5 | 2 | `Default-Line` |
| `Hub_overview_pc.png` | `Hub` | `overview` | `Ultra` | 41 | 41 | 33,812 | 15 | 5 | 2 | `Default-Line` |
| `Hub_overview_quest.png` | `Hub` | `overview` | `Low` | 41 | 41 | 33,812 | 15 | 5 | 2 | `Default-Line` |
| `WolfArena_default_pc.png` | `WolfArena` | `default` | `Ultra` | 31 | 5 | 2,032 | 9 | 5 | 2 | `Default-Line` |
| `WolfArena_default_quest.png` | `WolfArena` | `default` | `Low` | 31 | 5 | 2,032 | 9 | 5 | 2 | `Default-Line` |
| `WolfArena_overview_pc.png` | `WolfArena` | `overview` | `Ultra` | 31 | 31 | 30,728 | 9 | 5 | 2 | `Default-Line` |
| `WolfArena_overview_quest.png` | `WolfArena` | `overview` | `Low` | 31 | 31 | 30,728 | 9 | 5 | 2 | `Default-Line` |

## Notable Observations
- **`AnaScene`** renders **1.92M–2.94M triangles** in view (very heavy for Quest VR) with 1,811 enabled renderers; `Default-Line` accounts for the 2 XR ray line renderers flagged as non-URP (`Sprites/Default` or `Unlit`/line). In `AnaScene_overview_pc.png`, a small magenta/pink patch is visible under the awning of one stall (upper-right village building), worth checking in the overhaul.
- **`AnaScene_default_pc.png` vs `_quest.png`**: `Ultra` shows crisp directional shadows while `Low` (Quest Performance URP) disables shadows.
- **`Orman.unity`** is currently an empty starter scene (8,476 bytes: only `Main Camera` and `Directional Light`).
- **`Hub`** and **`WolfArena`** are clean placeholder scenes (`33.8K` / `30.7K` overview tris).

## Replay Commands (`Temp/AgentCommands/command.txt`)
```text
capture "Assets/Sahne Dosyaları/AnaScene.unity" "C:/Users/Ben/Desktop/RPG_Experience_VR/docs/graphics/baseline/AnaScene_default_pc.png" --quality Ultra
capture "Assets/Sahne Dosyaları/AnaScene.unity" "C:/Users/Ben/Desktop/RPG_Experience_VR/docs/graphics/baseline/AnaScene_default_quest.png" --quality Low
capture "Assets/Sahne Dosyaları/AnaScene.unity" "C:/Users/Ben/Desktop/RPG_Experience_VR/docs/graphics/baseline/AnaScene_overview_pc.png" -10 22 -20 211 26 --quality Ultra
capture "Assets/Sahne Dosyaları/AnaScene.unity" "C:/Users/Ben/Desktop/RPG_Experience_VR/docs/graphics/baseline/AnaScene_overview_quest.png" -10 22 -20 211 26 --quality Low
capture "Assets/Sahne Dosyaları/Orman.unity" "C:/Users/Ben/Desktop/RPG_Experience_VR/docs/graphics/baseline/Orman_default_pc.png" --quality Ultra
capture "Assets/Sahne Dosyaları/Orman.unity" "C:/Users/Ben/Desktop/RPG_Experience_VR/docs/graphics/baseline/Orman_default_quest.png" --quality Low
capture "Assets/Sahne Dosyaları/Orman.unity" "C:/Users/Ben/Desktop/RPG_Experience_VR/docs/graphics/baseline/Orman_overview_pc.png" 0 10 -15 0 25 --quality Ultra
capture "Assets/Sahne Dosyaları/Orman.unity" "C:/Users/Ben/Desktop/RPG_Experience_VR/docs/graphics/baseline/Orman_overview_quest.png" 0 10 -15 0 25 --quality Low
capture "Assets/LightSouls/Scenes/Hub.unity" "C:/Users/Ben/Desktop/RPG_Experience_VR/docs/graphics/baseline/Hub_default_pc.png" --quality Ultra
capture "Assets/LightSouls/Scenes/Hub.unity" "C:/Users/Ben/Desktop/RPG_Experience_VR/docs/graphics/baseline/Hub_default_quest.png" --quality Low
capture "Assets/LightSouls/Scenes/Hub.unity" "C:/Users/Ben/Desktop/RPG_Experience_VR/docs/graphics/baseline/Hub_overview_pc.png" -5.5 4.8 -4.5 40 24 --quality Ultra
capture "Assets/LightSouls/Scenes/Hub.unity" "C:/Users/Ben/Desktop/RPG_Experience_VR/docs/graphics/baseline/Hub_overview_quest.png" -5.5 4.8 -4.5 40 24 --quality Low
capture "Assets/LightSouls/Scenes/WolfArena.unity" "C:/Users/Ben/Desktop/RPG_Experience_VR/docs/graphics/baseline/WolfArena_default_pc.png" --quality Ultra
capture "Assets/LightSouls/Scenes/WolfArena.unity" "C:/Users/Ben/Desktop/RPG_Experience_VR/docs/graphics/baseline/WolfArena_default_quest.png" --quality Low
capture "Assets/LightSouls/Scenes/WolfArena.unity" "C:/Users/Ben/Desktop/RPG_Experience_VR/docs/graphics/baseline/WolfArena_overview_pc.png" -10 9 -10 45 28 --quality Ultra
capture "Assets/LightSouls/Scenes/WolfArena.unity" "C:/Users/Ben/Desktop/RPG_Experience_VR/docs/graphics/baseline/WolfArena_overview_quest.png" -10 9 -10 45 28 --quality Low
```
