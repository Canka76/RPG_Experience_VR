# Sound effect sources

Every clip under `Audio/Sfx/` is **CC0 1.0 (public domain)**: https://creativecommons.org/publicdomain/zero/1.0/
No attribution is required; the credits below are a courtesy (also usable on the credits screen).

All clips were converted to 44.1 kHz mono 16-bit WAV, trimmed of silence and peak-normalised with ffmpeg.
"Layered" clips mix two CC0 sources. Unity imports them as Vorbis (quality 70), Decompress On Load
(`Editor/Audio/SfxImportSettings.cs`). The cue tuning lives in `Resources/SfxLibrary.asset`; after adding or removing
clips run **LightSouls/Audio/Rebuild Sfx Library**.

## Source packs

| Id | Pack | Author | License | Page |
|----|------|--------|---------|------|
| A | RPG Sound Pack | artisticdude | CC0 | https://opengameart.org/content/rpg-sound-pack |
| B | 80 CC0 RPG SFX | rubberduck | CC0 | https://opengameart.org/content/80-cc0-rpg-sfx |
| C | Impact Sounds | Kenney (kenney.nl) | CC0 | https://kenney.nl/assets/impact-sounds |
| D | Fireball 1 (JM FX Fireball 01) | Julien Matthey (submitted by diligentcircle; original: https://freesound.org/people/Julien%20Matthey/sounds/105016/) | CC0 | https://opengameart.org/content/fireball-1 |
| E | Dull Explosion | qubodup (Iwan Gabovitch) | CC0 | https://opengameart.org/content/dull-explosion |
| F | Hurt Sound Effects | EZduzziteh | CC0 | https://opengameart.org/content/hurt-sound-effects |

## Clips

| Cue | File | Made from |
|-----|------|-----------|
| SwordSwing | `Sfx/SwordSwing/sfx_sword_swing_01.wav` | A `battle/swing.wav` |
| SwordSwing | `Sfx/SwordSwing/sfx_sword_swing_02.wav` | A `battle/swing2.wav` |
| SwordSwing | `Sfx/SwordSwing/sfx_sword_swing_03.wav` | A `battle/swing3.wav` |
| SwordHit | `Sfx/SwordHit/sfx_sword_hit_01.wav` | Layered: C `impactPunch_heavy_000.ogg` + B `blade_01.ogg` (-7 dB) |
| SwordHit | `Sfx/SwordHit/sfx_sword_hit_02.wav` | Layered: C `impactPunch_heavy_001.ogg` + B `blade_02.ogg` (-7 dB) |
| SwordHit | `Sfx/SwordHit/sfx_sword_hit_03.wav` | Layered: C `impactPunch_heavy_002.ogg` + B `blade_03.ogg` (-7 dB) |
| RuneSuccess | `Sfx/RuneSuccess/sfx_rune_success_01.wav` | B `spell_01.ogg` |
| RuneSuccess | `Sfx/RuneSuccess/sfx_rune_success_02.wav` | B `spell_02.ogg` |
| RuneSuccess | `Sfx/RuneSuccess/sfx_rune_success_03.wav` | A `battle/magic1.wav` |
| FireballCast | `Sfx/FireballCast/sfx_fireball_cast_01.wav` | D `105016__julien-matthey__jm-fx-fireball-01.wav` (first 1.4 s, faded) |
| FireballCast | `Sfx/FireballCast/sfx_fireball_cast_02.wav` | B `spell_fire_06.ogg` |
| FireballCast | `Sfx/FireballCast/sfx_fireball_cast_03.wav` | B `spell_fire_07.ogg` |
| FireballImpact | `Sfx/FireballImpact/sfx_fireball_impact_01.wav` | Layered: E `explosion_dull.flac` + B `spell_fire_03.ogg` (+6 dB, 30 ms later) |
| FireballImpact | `Sfx/FireballImpact/sfx_fireball_impact_02.wav` | Layered: E `explosion_dull.flac` + B `spell_fire_04.ogg` (+6 dB, 30 ms later) |
| FireballImpact | `Sfx/FireballImpact/sfx_fireball_impact_03.wav` | Layered: E `explosion_dull.flac` + B `spell_fire_05.ogg` (+6 dB, 30 ms later) |
| PlayerHurt | `Sfx/PlayerHurt/sfx_player_hurt_01.wav` | F `hurt_01_0.mp3` |
| PlayerHurt | `Sfx/PlayerHurt/sfx_player_hurt_02.wav` | F `hurt_03.mp3` |
| PlayerHurt | `Sfx/PlayerHurt/sfx_player_hurt_03.wav` | F `hurt_05.mp3` |
| PlayerHurt | `Sfx/PlayerHurt/sfx_player_hurt_04.wav` | F `hurt_02.mp3` |

Download URLs: A `https://opengameart.org/sites/default/files/rpg_sound_pack.zip`,
B `https://opengameart.org/sites/default/files/80-CC0-RPG-SFX_0.zip`, C via the kenney.nl download button,
D `https://opengameart.org/sites/default/files/105016__julien-matthey__jm-fx-fireball-01.wav`,
E `https://opengameart.org/sites/default/files/explosion_dull.flac`,
F `https://opengameart.org/sites/default/files/hurt_0N.mp3` (N = 01_0, 02, 03, 05).
