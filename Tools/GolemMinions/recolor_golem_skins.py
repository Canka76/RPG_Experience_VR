"""Derives the minion team skins from the StoneGolem textures.

The minions are scaled-down StoneGolems. Their stone body and armour are recoloured
per team (blue / red) through a luminance ramp that keeps the golem's carved detail,
and the emission maps (eyes, chest core, armour runes) glow in the team colour. Light
also leaks from the deep crevices (from the occlusion map), as if the golem's core
energy runs through them.
Normal, metallic/gloss and occlusion maps are reused from the golem as they are.

blender -b --factory-startup --python-exit-code 1 -P recolor_golem_skins.py -- <RPG_Experience dir>
Writes Assets/_Project/Art/Minions/Textures/T_Minion_<Part>_<Map>_<Team>.png (2048 px).
"""
import os
import sys

import bpy
import numpy as np

OUT_SIZE = 2048

# Each ramp maps luminance 0 / 0.5 / 1 to a colour; strength blends it over the original.
TEAMS = {
    "Blue": {
        "Body": (((0.06, 0.07, 0.10), (0.24, 0.27, 0.32), (0.58, 0.62, 0.66)), 0.65),
        "Armor": (((0.04, 0.06, 0.12), (0.18, 0.27, 0.44), (0.62, 0.70, 0.80)), 0.8),
        "Glow": (0.35, 0.75, 1.0),
    },
    "Red": {
        "Body": (((0.10, 0.07, 0.06), (0.31, 0.24, 0.20), (0.64, 0.56, 0.50)), 0.65),
        "Armor": (((0.11, 0.04, 0.03), (0.44, 0.17, 0.11), (0.82, 0.64, 0.54)), 0.8),
        "Glow": (1.0, 0.45, 0.18),
    },
}


def load(path):
    image = bpy.data.images.load(path)
    image.scale(OUT_SIZE, OUT_SIZE)
    pixels = np.array(image.pixels[:], dtype=np.float32).reshape(OUT_SIZE, OUT_SIZE, 4)
    bpy.data.images.remove(image)
    return pixels


def save(path, pixels):
    image = bpy.data.images.new(os.path.basename(path), OUT_SIZE, OUT_SIZE, alpha=True)
    image.pixels.foreach_set(np.clip(pixels, 0, 1).astype(np.float32).ravel())
    image.filepath_raw = path
    image.file_format = 'PNG'
    image.save()
    bpy.data.images.remove(image)


def luminance(rgb):
    return rgb[..., 0] * 0.2126 + rgb[..., 1] * 0.7152 + rgb[..., 2] * 0.0722


def ramp(lum, stops):
    dark, mid, light = (np.array(c, np.float32) for c in stops)
    lum = lum[..., None]
    low = dark + (mid - dark) * np.clip(lum * 2, 0, 1)
    high = mid + (light - mid) * np.clip(lum * 2 - 1, 0, 1)
    return np.where(lum < 0.5, low, high)


def recolor_albedo(pixels, stops, strength):
    rgb = pixels[..., :3]
    # Stretch luminance so the golem's mostly-mid stone uses the whole ramp.
    lum = luminance(rgb)
    lo, hi = np.percentile(lum, 2), np.percentile(lum, 98)
    lum = np.clip((lum - lo) / (hi - lo + 1e-6), 0, 1)
    out = pixels.copy()
    out[..., :3] = rgb * (1 - strength) + ramp(lum, stops) * strength
    return out


def recolor_emission(pixels, glow):
    out = pixels.copy()
    out[..., :3] = luminance(pixels[..., :3])[..., None] * np.array(glow, np.float32)
    return out


def crack_glow(occlusion, glow):
    """Energy leaking from the deep crevices: dark occlusion becomes team-coloured light."""
    cavity = np.clip((0.55 - luminance(occlusion[..., :3])) / 0.35, 0, 1) ** 1.5
    out = np.zeros_like(occlusion)
    out[..., :3] = cavity[..., None] * np.array(glow, np.float32) * 0.6
    out[..., 3] = 1
    return out


def main():
    project = sys.argv[sys.argv.index("--") + 1]
    src = os.path.join(project, "Assets", "ThirdParty", "Characters", "StoneGolem", "Textures")
    out = os.path.join(project, "Assets", "_Project", "Art", "Minions", "Textures")
    os.makedirs(out, exist_ok=True)

    sources = {
        "Body_Albedo": load(os.path.join(src, "T_StoneGolem_Body_Albedo_Skin1.tga")),
        "Armor_Albedo": load(os.path.join(src, "T_StoneGolem_Armor_Albedo_Skin1.tga")),
        "Body_Emission": load(os.path.join(src, "T_StoneGolem_Body_Emission_Skin1.tga")),
        "Armor_Emission": load(os.path.join(src, "T_StoneGolem_Armor_Emission.tga")),
        "Body_Occlusion": load(os.path.join(src, "T_StoneGolem_Body_Occlusion.tga")),
    }
    for team, spec in TEAMS.items():
        save(os.path.join(out, f"T_Minion_Body_Albedo_{team}.png"),
             recolor_albedo(sources["Body_Albedo"], *spec["Body"]))
        save(os.path.join(out, f"T_Minion_Armor_Albedo_{team}.png"),
             recolor_albedo(sources["Armor_Albedo"], *spec["Armor"]))
        save(os.path.join(out, f"T_Minion_Body_Emission_{team}.png"),
             np.maximum(recolor_emission(sources["Body_Emission"], spec["Glow"]),
                        crack_glow(sources["Body_Occlusion"], spec["Glow"])))
        save(os.path.join(out, f"T_Minion_Armor_Emission_{team}.png"),
             recolor_emission(sources["Armor_Emission"], spec["Glow"]))
        print("SKIN", team)


main()
