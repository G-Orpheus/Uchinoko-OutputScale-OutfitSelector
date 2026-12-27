"""Build two original, skinned FBX inputs with the same basename. Run under Blender."""
import json
from pathlib import Path
import sys

import bpy

OUT = Path(sys.argv[sys.argv.index("--") + 1])


def generate(folder, variant):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    folder.mkdir(parents=True, exist_ok=False)
    armature = bpy.data.armatures.new("Rig")
    rig = bpy.data.objects.new("Rig", armature)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    mapping = {}
    segments = []

    def bone(name, parent, start, end, radius, material=0):
        b = armature.edit_bones.new(name.replace(" ", ""))
        b.head = start
        b.tail = end
        if parent:
            b.parent = armature.edit_bones[mapping[parent]]
        segments.append((b.name, tuple(b.head), tuple(b.tail), radius, material))
        mapping[name] = b.name

    for name, parent, z, height, radius, mat in [
        ("Hips", None, .90, .13, .148, 1),
        ("Spine", "Hips", 1.03, .15, .147, 1),
        ("Chest", "Spine", 1.18, .22, .166, 1),
        ("Neck", "Chest", 1.40, .09, .052, 0),
        ("Head", "Neck", 1.49, .22, .129, 0),
    ]:
        bone(name, parent, (0, 0, z), (0, 0, z + height), radius, mat)
    for side, sign in [("Left", 1), ("Right", -1)]:
        hip = sign * .094
        bone(side + "UpperLeg", "Hips", (hip, 0, .92), (hip, -.02, .49), .077, 1)
        bone(side + "LowerLeg", side + "UpperLeg", (hip, -.02, .49), (hip, 0, .09), .061)
        bone(side + "Foot", side + "LowerLeg", (hip, 0, .09), (hip, -.14, .046), .064, 2)
        bone(side + "Toes", side + "Foot", (hip, -.14, .046), (hip, -.22, .046), .044, 2)
        parent = "Chest"
        for name, start, end, radius in [
            ("Shoulder", .05, .185, .075), ("UpperArm", .185, .48, .056),
            ("LowerArm", .48, .74, .049), ("Hand", .74, .82, .038)
        ]:
            bone(side + name, parent, (sign * start, 0, 1.36), (sign * end, 0, 1.36), radius)
            parent = side + name
        for i, finger in enumerate(("Thumb", "Index", "Middle", "Ring", "Little")):
            parent = side + "Hand"
            y = (i - 2) * .016
            start = .78 if not i else .82
            for seg in ("Proximal", "Intermediate", "Distal"):
                name = f"{side} {finger} {seg}"
                bone(name, parent, (sign * start, y, 1.36), (sign * (start + .025), y, 1.36), .007)
                parent = name
                start += .025
    bone("skirt_01", "Hips", (0, .13, 1), (0, .17, .67 if variant else .80), .065, 3)
    mapping.pop("skirt_01")
    bpy.ops.object.mode_set(mode="OBJECT")
    meshes = {}
    for index, name in enumerate(("Body", "Suit", "Boots", "Ribbon")):
        obj_list = []
        material = bpy.data.materials.new(name)
        for group, head, tail, radius, material_index in segments:
            if index != material_index:
                continue
            from mathutils import Vector
            a, b = Vector(head), Vector(tail)
            bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, location=(a + b) / 2)
            mesh = bpy.context.object
            mesh.rotation_euler = (b - a).to_track_quat("Z", "Y").to_euler()
            mesh.scale = (radius, radius, (b - a).length / 2 + radius * .48)
            mesh.vertex_groups.new(name=group).add(list(range(len(mesh.data.vertices))), 1, "REPLACE")
            obj_list.append(mesh)
        bpy.ops.object.select_all(action="DESELECT")
        for part in obj_list:
            part.select_set(True)
        bpy.context.view_layer.objects.active = obj_list[0]
        if len(obj_list) > 1:
            bpy.ops.object.join()
        obj = obj_list[0]
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        obj.name = obj.data.name = name
        obj.parent = rig
        obj.modifiers.new("Armature", "ARMATURE").object = rig
        obj.data.materials.append(material)
        # Asymmetric bands make UV flips and single-image substitutions observable.
        palette = [(.82, .6, .38), (.06, .33, .75), (.12, .15, .19), (.86, .22, .04)]
        if variant:
            palette[1] = (.73, .07, .28)
        color = palette[index]
        image = bpy.data.images.new(name, width=128, height=128, alpha=True)
        image.pixels[:] = [v for y in range(128) for x in range(128)
                           for v in (*((.96, .84, .50) if 19 < x < 45 and y < 70 else color), 1.)]
        image.filepath_raw = str(folder / (name + ".png"))
        image.file_format = "PNG"
        image.save()
        meshes[name] = [dict(material_name=name, texture=name + ".png",
                             color=[1, 1, 1, 1], double_sided=False)]
    bpy.ops.export_scene.fbx(filepath=str(folder / "Pilot.fbx"), add_leaf_bones=False,
                             bake_anim=False, object_types={"MESH", "ARMATURE"})
    for filename, payload in [
        ("material_map.json", dict(format="divetopalworld-materials-1", fbx="Pilot.fbx", meshes=meshes)),
        ("humanoid.json", dict(format="divetopalworld-humanoid-1", humanoid=mapping)),
    ]:
        (folder / filename).write_text(json.dumps(payload, indent=2), encoding="utf-8")


generate(OUT / "Blue", 0)
generate(OUT / "Red", 1)
