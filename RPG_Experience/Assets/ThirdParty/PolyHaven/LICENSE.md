# Poly Haven models – CC0 1.0 (public domain)

Every asset in this folder comes from [Poly Haven](https://polyhaven.com) and is licensed **CC0 1.0 Universal**
(<https://creativecommons.org/publicdomain/zero/1.0/>; Poly Haven's terms: <https://polyhaven.com/license>).
You may use, change and ship them in commercial or non-commercial work. Attribution is not required. We credit the
authors here anyway.

Downloaded 2026-12-14 via the public API (`https://api.polyhaven.com/files/<id>` → `fbx` → `2k`). Each folder holds the
**2K FBX** plus the textures it references, in Poly Haven's own layout (`<id>_2k.fbx` + `textures/`).
Poly Haven's 2K FBX packs ship some maps as EXR. Unity imports them directly.

Generated files are **not** from Poly Haven. "LightSouls/Art/Create URP Materials From PBR Folder" writes
`<set>_URP.mat`, `<set>_Transparent_URP.mat`, `<set>_MetallicSmoothness.png` and `<set>_BaseColorAlpha.png` next to each `textures/` folder.

| Folder | Asset id | Source URL | Author(s) | Triangles (API polycount) | Size (W×D×H) | Files on disk |
|---|---|---|---|---|---|---|
| LargeCastleDoor | `large_castle_door` | <https://polyhaven.com/a/large_castle_door> | Tina | 12,640 | 2.01 × 0.34 × 2.96 m | 17.6 MB |
| ChemistrySet | `chemistry_set` | <https://polyhaven.com/a/chemistry_set> | Jiří Ptáček | 41,958 (whole set) | 1.08 × 0.35 × 0.43 m | 12.5 MB |
| GothicCabinet01 | `GothicCabinet_01` | <https://polyhaven.com/a/GothicCabinet_01> | Kirill Sannikov | 12,170 | 1.72 × 1.13 × 2.36 m | 5.3 MB |
| WoodenBookshelfWorn | `wooden_bookshelf_worn` | <https://polyhaven.com/a/wooden_bookshelf_worn> | Ulan Cabanilla | 10,106 | 1.37 × 0.58 × 2.06 m | 15.5 MB |
| WoodenTable03 | `WoodenTable_03` | <https://polyhaven.com/a/WoodenTable_03> | Gabriel Radić | 2,298 | 1.33 × 0.56 × 0.83 m | 6.0 MB |
| BookEncyclopediaSet01 | `book_encyclopedia_set_01` | <https://polyhaven.com/a/book_encyclopedia_set_01> | John Malcolm | 67,306 | 0.55 × 0.16 × 0.24 m | 9.9 MB |
| WoodenCandlestick | `wooden_candlestick` | <https://polyhaven.com/a/wooden_candlestick> | Josh Dean | 3,328 | 0.10 × 0.10 × 0.22 m | 18.4 MB |
| LanternChandelier01 | `lantern_chandelier_01` | <https://polyhaven.com/a/lantern_chandelier_01> | Kirill Sannikov | 5,971 | 0.58 × 0.57 × 0.88 m | 17.4 MB |
| GothicStatue | `gothic_statue` | <https://polyhaven.com/a/gothic_statue> | Benny Weimer | 27,739 | 1.48 × 1.56 × 1.74 m | 13.2 MB |
| LargeIronGate | `large_iron_gate` | <https://polyhaven.com/a/large_iron_gate> | Josh Dean | 38,140 | 2.95 × 0.10 × 2.93 m | 12.3 MB |
| WoodenCrate01 | `wooden_crate_01` | <https://polyhaven.com/a/wooden_crate_01> | James Ray Cock | 6,576 | 0.83 × 0.41 × 0.35 m | 11.6 MB |
| WineBarrel01 | `wine_barrel_01` | <https://polyhaven.com/a/wine_barrel_01> | James Ray Cock | 10,820 | 0.74 × 0.76 × 0.87 m | 6.3 MB |
| OrnateMedievalDagger | `ornate_medieval_dagger` | <https://polyhaven.com/a/ornate_medieval_dagger> | Sofia Pahaoja | 6,290 | 0.12 × 0.02 × 0.35 m | 13.9 MB |
| MagnifyingGlass01 | `magnifying_glass_01` | <https://polyhaven.com/a/magnifying_glass_01> | Nazar Borodavka | 7,240 | 0.13 × 0.03 × 0.27 m | 1.5 MB |

Total about 161 MB, all at 2K.

## Notes for level designers
- The dressing kit is **not** placed in any scene. Drag the FBX files in and use them.
- Run the material menu on `Assets/ThirdParty` (or a single asset folder) first.
  Then use the generated `*_URP.mat` instead of the FBX's imported material. Unity's FBX import ignores the EXR roughness and metal maps.
- Heavier props for Quest: `book_encyclopedia_set_01` (67k tris), `large_iron_gate` (38k), `gothic_statue` (28k). Use them as hero pieces, not repeated filler.
