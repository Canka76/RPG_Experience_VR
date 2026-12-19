"""Shared description of the two golem-spawn minions (mirrored by MinionPrefabBuilder.cs).

Positions are in the StoneGolem's model space at bind pose, Blender axes (metres, Z up,
the golem faces -Y). Unity model space is (-x, z, -y).
"""

# Golem mesh parts each minion keeps (the golem's helmet/crown is never kept:
# the crystal crown replaces it, which reads as "grown from the golem", not a copy).
PARTS = {
    "Brute": {"Body", "HandArmor", "Belt"},
    "Caster": {"Body", "Bracers", "Belt"},
}

# LoL-minion proportions: big head and hands, applied as bone scale every frame.
BONE_SCALES = {
    "Brute": {"head": 1.45, "hand_l": 1.4, "hand_r": 1.4, "spine_05": 1.12},
    "Caster": {"head": 1.5, "hand_l": 1.2, "hand_r": 1.2},
}

# (crystal object in Minion_Crystals.fbx, bone, base position, extra uniform scale).
# Bases sit on the measured golem surface (head top 1.82, shoulder top 1.50 at x 0.25,
# back 0.20 at chest height, hand centre (0.49, -0.16, 1.04)); bone scale applies on top.
ATTACHMENTS = {
    "Brute": [
        ("Crystal_Crown_Small", "head", (0.0, -0.03, 1.79), 1.0),
        ("Crystal_Shoulder_L", "clavicle_l", (0.25, 0.02, 1.48), 1.0),
        ("Crystal_Shoulder_R", "clavicle_r", (-0.25, 0.02, 1.48), 1.0),
        ("Crystal_Back", "spine_05", (0.0, 0.18, 1.42), 1.1),
    ],
    "Caster": [
        ("Crystal_Crown_Tall", "head", (0.0, -0.03, 1.79), 1.0),
        ("Crystal_Shard", "hand_r", (-0.5, -0.2, 0.99), 1.0),
        ("Crystal_Shard", "hand_l", (0.5, -0.2, 0.99), 0.8),
    ],
}

TEAMS = ("Blue", "Red")
MINION_SCALE = 0.6  # the golem is ~1.9 m; minions ~1.15 m
