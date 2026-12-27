"""Validate the generated geometry in a fresh Blender process."""
import json
from pathlib import Path
import sys

import bpy

out = Path(sys.argv[sys.argv.index("--") + 1])
for color in ("Blue", "Red"):
    folder = out / color
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(folder / "Pilot.fbx"))
    rig, = [obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE"]
    meshes = {o.name: o for o in bpy.context.scene.objects if o.type == "MESH"}
    bones = json.loads((folder / "humanoid.json").read_text())["humanoid"]
    if not set(bones.values()) <= set(rig.data.bones.keys()):
        raise ValueError("humanoid.json references missing bones")
    if set(meshes) != {"Body", "Suit", "Boots", "Ribbon"}:
        raise ValueError("Expected four separate meshes")
    for name, mesh in meshes.items():
        if mesh.find_armature() != rig or not mesh.data.uv_layers or mesh.data.materials[0].name != name:
            raise ValueError("Lost rig, material or UVs on " + name)
        if not all(v.groups for v in mesh.data.vertices):
            raise ValueError("Unweighted vertices on " + name)
    ribbon = meshes["Ribbon"]
    if not ribbon.vertex_groups.get("skirt_01") or len(ribbon.data.vertices) < 30:
        raise ValueError("Missing weighted bone control")
    if (ribbon.dimensions.z > .32) != (color == "Red"):
        raise ValueError("Ribbon length swapped")
    print("FORK_FBX_OK", color)
