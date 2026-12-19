"""Preview of the golem-spawn minions next to the StoneGolem (render or Blender UI).

blender -b --factory-startup -P preview_minions.py -- <RPG_Experience dir> <out.png>
blender --factory-startup -P preview_minions.py -- <RPG_Experience dir> - --gui
"""
import math
import os
import sys

import bpy
from mathutils import Euler, Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_crystals  # noqa: E402
import minion_config as cfg  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:]
PROJECT, OUT, GUI = args[0], args[1], "--gui" in args
GOLEM = os.path.join(PROJECT, "Assets/ThirdParty/Characters/StoneGolem")
GT = os.path.join(GOLEM, "Textures")
MT = os.path.join(PROJECT, "Assets/_Project/Art/Minions/Textures")
GLOW = {"Blue": (0.35, 0.75, 1.0), "Red": (1.0, 0.45, 0.18)}


def image(path, non_color=False):
    img = bpy.data.images.load(path, check_existing=True)
    if non_color:
        img.colorspace_settings.name = 'Non-Color'
    return img


def material(name, albedo, normal, emission, strength):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    bsdf = nodes["Principled BSDF"]
    for path, socket in ((albedo, "Base Color"), (emission, "Emission Color")):
        node = nodes.new("ShaderNodeTexImage")
        node.image = image(path)
        links.new(node.outputs[0], bsdf.inputs[socket])
    bsdf.inputs["Emission Strength"].default_value = strength
    bsdf.inputs["Roughness"].default_value = 0.75
    nrm = nodes.new("ShaderNodeTexImage")
    nrm.image = image(normal, True)
    nmap = nodes.new("ShaderNodeNormalMap")
    links.new(nrm.outputs[0], nmap.inputs["Color"])
    links.new(nmap.outputs[0], bsdf.inputs["Normal"])
    return mat


def team_materials(team):
    if team is None:
        return {
            "Body": material("Golem_Body", f"{GT}/T_StoneGolem_Body_Albedo_Skin1.tga", f"{GT}/T_StoneGolem_Body_Normal.tga",
                             f"{GT}/T_StoneGolem_Body_Emission_Skin1.tga", 2),
            "Armor": material("Golem_Armor", f"{GT}/T_StoneGolem_Armor_Albedo_Skin1.tga",
                              f"{GT}/T_StoneGolem_Armor_Normal.tga", f"{GT}/T_StoneGolem_Armor_Emission.tga", 0.3),
        }
    crystal = bpy.data.materials["M_Minion_Crystal"].copy()
    crystal.name = "Crystal_" + team
    bsdf = crystal.node_tree.nodes["Principled BSDF"]
    glow = GLOW[team]
    bsdf.inputs["Base Color"].default_value = (*(0.1 + 0.6 * c for c in glow), 1)
    bsdf.inputs["Emission Color"].default_value = (*glow, 1)
    return {
        "Body": material("Body_" + team, f"{MT}/T_Minion_Body_Albedo_{team}.png", f"{GT}/T_StoneGolem_Body_Normal.tga",
                         f"{MT}/T_Minion_Body_Emission_{team}.png", 6),
        "Armor": material("Armor_" + team, f"{MT}/T_Minion_Armor_Albedo_{team}.png",
                          f"{GT}/T_StoneGolem_Armor_Normal.tga", f"{MT}/T_Minion_Armor_Emission_{team}.png", 1.5),
        "Crystal": crystal,
    }


def spawn(kind, team, x, scale, crystals):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(GOLEM, "Mesh", "StoneGolem.fbx"))
    new = set(bpy.data.objects) - before
    rig = next(o for o in new if o.type == 'ARMATURE')
    roots = [o for o in new if o.parent is None]
    mats = team_materials(team)
    for obj in [o for o in new if o.type == 'MESH']:
        part = obj.name.split("_geo")[0].replace("Armor_", "")
        part = part.split(".")[0]
        if kind and part not in cfg.PARTS[kind]:
            bpy.data.objects.remove(obj)
            continue
        for slot in obj.material_slots:
            slot.material = mats["Body"] if part == "Body" else mats["Armor"]
    if kind:
        bpy.context.view_layer.update()
        for name, bone, pos, extra in cfg.ATTACHMENTS[kind]:
            obj = crystals[name].copy()
            obj.data = crystals[name].data.copy()
            obj.data.materials[0] = mats["Crystal"]
            bpy.context.scene.collection.objects.link(obj)
            obj.parent, obj.parent_type, obj.parent_bone = rig, 'BONE', bone
            bpy.context.view_layer.update()
            obj.matrix_world = Matrix.Translation(pos) @ Matrix.Scale(extra, 4)
        for bone, factor in cfg.BONE_SCALES[kind].items():
            rig.pose.bones[bone].scale = (factor, factor, factor)
    for root in roots:
        root.location.x += x
        root.scale *= scale


def stage():
    scene = bpy.context.scene
    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.3, 0.32, 0.36, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.6
    scene.world = world
    for name, rot, energy in (("Key", (50, 0, -35), 3.5), ("Rim", (60, 0, 150), 2.5), ("Fill", (70, 0, 40), 1.0)):
        light = bpy.data.lights.new(name, 'SUN')
        light.energy = energy
        obj = bpy.data.objects.new(name, light)
        obj.rotation_euler = Euler([math.radians(a) for a in rot])
        scene.collection.objects.link(obj)
    floor = bpy.data.meshes.new("Floor")
    floor.from_pydata([(-6, -6, 0), (6, -6, 0), (6, 6, 0), (-6, 6, 0)], [], [(0, 1, 2, 3)])
    scene.collection.objects.link(bpy.data.objects.new("Floor", floor))
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    cam.data.lens = 45
    scene.collection.objects.link(cam)
    target = Vector((0, 0, 0.85))
    cam.location = target + Euler((math.radians(82), 0, math.radians(-15))).to_matrix() @ Vector((0, 0, 5.2))
    cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam
    return target


def show_in_ui():
    def setup():
        for win in bpy.context.window_manager.windows:
            for area in win.screen.areas:
                if area.type != 'VIEW_3D':
                    continue
                space = area.spaces.active
                space.shading.type = 'SOLID'
                space.shading.color_type = 'TEXTURE'
                region = next(r for r in area.regions if r.type == 'WINDOW')
                with bpy.context.temp_override(window=win, area=area, region=region):
                    for obj in bpy.data.objects:
                        obj.select_set(obj.type == 'MESH' and obj.name != "Floor")
                    bpy.ops.view3d.view_selected()
        print("VIEW SET")
        return None
    bpy.app.timers.register(setup, first_interval=3.0)


def main():
    if GUI:
        for obj in list(bpy.data.objects):
            bpy.data.objects.remove(obj)
    else:
        bpy.ops.wm.read_factory_settings(use_empty=True)
    crystals = {o.name: o for o in make_crystals.build_all()}
    for obj in crystals.values():
        bpy.context.scene.collection.objects.unlink(obj)
    spawn(None, None, -1.3, 1.0, crystals)
    spawn("Brute", "Blue", 0.2, cfg.MINION_SCALE, crystals)
    spawn("Caster", "Red", 1.2, cfg.MINION_SCALE, crystals)
    stage()
    if GUI:
        show_in_ui()
    else:
        scene = bpy.context.scene
        scene.render.engine = 'CYCLES'
        scene.cycles.samples = 40
        scene.render.resolution_x, scene.render.resolution_y = 1300, 850
        scene.render.filepath = OUT
        bpy.ops.render.render(write_still=True)
        print("RENDERED", OUT)


main()
