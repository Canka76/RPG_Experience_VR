"""Builds the crystal growths the golem-spawn minions carry and exports Minion_Crystals.fbx.

Each cluster is one object with its origin at the base, so the Unity builder can drop it
on a bone. The crowns echo the golem's crown spikes, but grown from crystal.

blender -b --factory-startup --python-exit-code 1 -P make_crystals.py -- <RPG_Experience dir>
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector


def crystal(bm, base, direction, length, radius, sides=6, tip=0.35, twist=0.0):
    """Hexagonal prism with a pointed tip, growing from base along direction."""
    d = Vector(direction).normalized()
    rot = d.to_track_quat('Z', 'Y').to_matrix().to_4x4() @ Matrix.Rotation(twist, 4, 'Z')
    body = length * (1 - tip)
    rings = []
    for z, scale in ((0.0, 0.85), (body, 1.0)):
        ring = []
        for i in range(sides):
            a = 2 * math.pi * i / sides
            local = Vector((math.cos(a) * radius * scale, math.sin(a) * radius * scale, z))
            ring.append(bm.verts.new(Vector(base) + (rot @ local.to_4d()).to_3d()))
        rings.append(ring)
    apex = bm.verts.new(Vector(base) + (rot @ Vector((0, 0, length, 1))).to_3d())
    bottom, top = rings
    bm.faces.new(list(reversed(bottom)))
    for i in range(sides):
        j = (i + 1) % sides
        bm.faces.new((bottom[i], bottom[j], top[j], top[i]))
        bm.faces.new((top[i], top[j], apex))


def ring_cluster(bm, rng, count, ring_radius, lean, lengths, radii, center=None):
    for i in range(count):
        a = 2 * math.pi * i / count + rng.uniform(-0.15, 0.15)
        out = Vector((math.cos(a), math.sin(a), 0))
        tilt = math.radians(rng.uniform(*lean))
        direction = Vector((0, 0, 1)) * math.cos(tilt) + out * math.sin(tilt)
        crystal(bm, out * ring_radius, direction, rng.uniform(*lengths), rng.uniform(*radii),
                twist=rng.uniform(0, 1))
    if center:
        crystal(bm, (0, 0, -0.01), (0, 0, 1), center[0], center[1])


def fan_cluster(bm, rng, count, axis, spread, lengths, radii):
    """Crystals bursting out around an axis (shoulders, back)."""
    axis = Vector(axis).normalized()
    side = axis.orthogonal().normalized()
    for i in range(count):
        q = Matrix.Rotation(math.radians(rng.uniform(-spread, spread)), 3, side) @ \
            Matrix.Rotation(rng.uniform(0, 2 * math.pi), 3, axis)
        direction = (q @ axis).normalized()
        offset = Vector((rng.uniform(-0.03, 0.03), rng.uniform(-0.03, 0.03), rng.uniform(-0.02, 0.02)))
        crystal(bm, offset, direction, rng.uniform(*lengths), rng.uniform(*radii), twist=rng.uniform(0, 1))


def shard(bm):
    """Double-pointed hand shard."""
    crystal(bm, (0, 0, 0), (0, 0, 1), 0.16, 0.035, tip=0.4)
    crystal(bm, (0, 0, 0.005), (0, 0, -1), 0.09, 0.035, tip=0.6)
    crystal(bm, (0.02, 0, 0.02), (0.5, 0.2, 1), 0.07, 0.015)
    crystal(bm, (-0.02, 0.01, 0.01), (-0.4, -0.3, 1), 0.06, 0.013)


def make_object(name, build, material):
    bm = bmesh.new()
    build(bm)
    for face in bm.faces:
        face.smooth = False
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(material)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def crystal_material():
    mat = bpy.data.materials.new("M_Minion_Crystal")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (0.55, 0.85, 1.0, 1)
    bsdf.inputs["Roughness"].default_value = 0.15
    bsdf.inputs["Emission Color"].default_value = (0.35, 0.75, 1.0, 1)
    bsdf.inputs["Emission Strength"].default_value = 1.2
    return mat


def build_all():
    """Creates every cluster in the current scene; returns the objects."""
    mat = crystal_material()
    rng = random.Random(7)
    specs = {
        "Crystal_Crown_Small": lambda bm: ring_cluster(bm, rng, 7, 0.08, (12, 30), (0.07, 0.14), (0.016, 0.026),
                                                       center=(0.18, 0.03)),
        "Crystal_Crown_Tall": lambda bm: ring_cluster(bm, rng, 9, 0.09, (8, 22), (0.12, 0.24), (0.016, 0.028),
                                                      center=(0.3, 0.035)),
        "Crystal_Shoulder_L": lambda bm: fan_cluster(bm, rng, 5, (0.6, 0.15, 1), 28, (0.09, 0.2), (0.018, 0.03)),
        "Crystal_Shoulder_R": lambda bm: fan_cluster(bm, rng, 5, (-0.6, 0.15, 1), 28, (0.09, 0.2), (0.018, 0.03)),
        "Crystal_Back": lambda bm: fan_cluster(bm, rng, 6, (0, 1, 0.9), 30, (0.12, 0.26), (0.02, 0.035)),
        "Crystal_Shard": shard,
    }
    return [make_object(name, build, mat) for name, build in specs.items()]


def export(path, objects):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'},
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             mesh_smooth_type='FACE', bake_anim=False)


if __name__ == "__main__":
    project = sys.argv[sys.argv.index("--") + 1]
    out_dir = os.path.join(project, "Assets", "_Project", "Art", "Minions", "Models")
    os.makedirs(out_dir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    export(os.path.join(out_dir, "Minion_Crystals.fbx"), build_all())
    print("CRYSTALS exported")
