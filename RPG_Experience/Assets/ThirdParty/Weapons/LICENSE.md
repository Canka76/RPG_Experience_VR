# Weapons – CC0 1.0 (public domain)

The quest weapons' art. Everything downloaded here comes from [Poly Haven](https://polyhaven.com) and is licensed
**CC0 1.0 Universal** (<https://creativecommons.org/publicdomain/zero/1.0/>; Poly Haven's terms:
<https://polyhaven.com/license>). You may use, change and ship it in commercial or non-commercial work. Attribution is
not required. We credit the authors anyway (also for the credits screen).

Downloaded 2026-12-21 via the public API (`https://api.polyhaven.com/files/<id>`). Each folder has a `SOURCE.txt`.

| Folder | Asset id | Source URL | Author(s) | Used for | Triangles | Textures |
|---|---|---|---|---|---|---|
| AntiqueEstoc | `antique_estoc` | <https://polyhaven.com/a/antique_estoc> | Ulan Cabanilla (model), James Ray Cock (texturing) | QuestSword (scaled 1.49 m → 1.04 m) | 8,246 | 2K: diff JPG, normal/rough/metal EXR |
| WizardStaff | `japanese_sycamore` (texture) | <https://polyhaven.com/a/japanese_sycamore> | Charlotte Baglioni | QuestStaff wood | — | 2K (2048×4096 source, imported at 1024×2048): diff, nor_gl, rough, ao JPG |

The staff also reuses two CC0 Poly Haven sets already in `Assets/ThirdParty/PolyHaven`: `brown_leather` (grip wrap) and
`metal_plate` (iron ferrule and head band), both by Rob Tuytel.

Generated files are **not** from Poly Haven: `*_URP.mat`, `*_MetallicSmoothness.png` (made by
`LightSouls/Art/Create URP Materials From PBR Folder` / `PbrMaterialBuilder`) and, in `WizardStaff/`, the procedural
meshes `WizardStaff_Shaft.asset`, `WizardStaff_Crystal.asset` and the material `WizardStaff_Crystal_URP.mat`
(made by `LightSouls/Art/Swap Weapon Models (Sword + Staff)`, see `Assets/LightSouls/Editor/Art/StaffMeshBuilder.cs`).
