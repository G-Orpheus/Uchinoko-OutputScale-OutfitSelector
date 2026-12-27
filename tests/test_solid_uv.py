"""Single-colour surfaces can be valid even without a texture coordinate set."""
import json
import math
from pathlib import Path
import subprocess
import sys
from types import SimpleNamespace

import pytest

ROOT = Path(__file__).resolve().parents[1]
PY = ROOT / "pipeline/py"
sys.path.insert(0, str(PY))
import vp_atlas as atlas


IVORY = {"base_color": [0.89, 0.82, 0.72, 1.0], "texture": None}
RED = {"base_color": [1, 0, 0, 1]}
IMAGE = {"texture": "t00.png", "base_color": [1, 1, 1, 1]}


@pytest.mark.parametrize("info,match", [
    (IMAGE, "画像付き"),
    ({}, "単色"),
    ({"base_color": [1, 1, 1]}, "単色"),
    ({"base_color": [1, 1, math.nan, 1]}, "単色"),
])
def test_reject_unknown_or_textured_face_before_creating_uv(info, match):
    mesh = SimpleNamespace(name="surface", uv_layers=[], polygons=[
        SimpleNamespace(material_index=i) for i in (0, 1)])
    with pytest.raises(RuntimeError, match=match):
        atlas.ensure_solid_uv(mesh, ["m00", "m01"], {"m00": IVORY, "m01": info},
                              {"m00", "m01"})
    assert not mesh.uv_layers


def test_cannot_silently_sample_the_wrong_atlas_cell():
    mesh = SimpleNamespace(name="part", uv_layers=[], polygons=[SimpleNamespace(material_index=0)])
    slots = {"m00": IVORY, "m01": IMAGE}
    with pytest.raises(RuntimeError, match="アトラス領域"):
        atlas.ensure_solid_uv(mesh, ["m00"], slots, {"m01"})
    with pytest.raises(RuntimeError, match="アトラス変換後"):
        atlas.ensure_solid_uv(mesh, ["m00"], slots)


def test_existing_uv_is_untouched():
    layer = object()
    mesh = SimpleNamespace(uv_layers=[layer])
    assert not atlas.ensure_solid_uv(mesh, [], {})
    assert mesh.uv_layers == [layer]


# Two coplanar triangles facing +X. A default +X tangent would be parallel
# to the normal. Shared vertices must split only if the two colours differ.
CREATE_MESH = """
import bpy, sys
bpy.ops.wm.read_factory_settings(use_empty=True)
mesh = bpy.data.meshes.new("surface")
mesh.from_pydata([(0, 0, 0), (0, 1, 0), (0, 1, 1), (0, 0, 1)], [], [(0, 1, 2), (0, 2, 3)])
obj = bpy.data.objects.new("surface", mesh)
bpy.context.scene.collection.objects.link(obj)
for name in ("m00", "m01", "m02"):
    mesh.materials.append(bpy.data.materials.new(name))
mesh.polygons[1].material_index = 2
obj.vertex_groups.new(name="head").add([0, 1, 2, 3], 1, "REPLACE")
assert not mesh.uv_layers
bpy.ops.wm.save_as_mainfile(filepath=sys.argv[-1])
"""


def test_blender_uvless_solid_dump_and_atlas(request, tmp_path):
    if not request.config.getoption("allow_convert"):
        pytest.skip("Blenderの実変換には --allow-convert が必要です")
    tools = [ROOT / "assets/tools", ROOT / "tools"]
    blender = next((p for folder in tools for p in folder.glob("blender-*-windows-x64/blender.exe")), None)
    if not blender:
        if request.config.getoption("require_specimens"):
            pytest.fail("Blenderが見つかりません")
        pytest.skip("Blenderが見つかりません")

    def run(script, *args):
        proc = subprocess.run([blender, "--background", "--factory-startup", "-t", "1",
                               "--python-exit-code", "1", "--python", script, "--", *args],
                              stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=90)
        assert proc.returncode == 0, proc.stdout.decode("utf-8", "replace")

    fixture = tmp_path / "fixture.py"
    fixture.write_text(CREATE_MESH, encoding="utf-8")
    source = tmp_path / "step02.blend"
    run(fixture, source)
    original = source.read_bytes()
    metadata = tmp_path / "avatar_meta.json"
    dump = tmp_path / "dump.json"

    def check(blend, uv_pairs, count):
        run(PY / "dump_avatar_mesh.py", blend, "Male", dump)
        result = json.loads(dump.read_text(encoding="utf-8"))
        assert result["num_triangles"] == 2
        assert result["num_vertices"] == count
        for tri, uv in zip(result["triangles"], uv_pairs):
            for index in tri[:3]:
                v = result["vertices"][index]
                assert v["uv"] == pytest.approx(uv)
                assert v["weights"] == [["head", 1.0]]
                assert v["normal"] == pytest.approx([1, 0, 0])
                assert math.hypot(*v["tangent"]) == pytest.approx(1)
                assert v["tangent"][0] == pytest.approx(0)
                assert abs(v["bitangent_sign"]) == 1

    single = {"slots": {"m00": IVORY, "m01": IVORY, "m02": IVORY}}
    metadata.write_text(json.dumps(single), encoding="utf-8")
    check(source, [(0.5, 0.5)] * 2, 4)

    # m01 is an unused textured slot. Both faces only use solid colours.
    multi = {"slots": {"m00": IVORY, "m01": IMAGE, "m02": RED}}
    metadata.write_text(json.dumps(multi), encoding="utf-8")
    cells = tmp_path / "cells.json"
    cells.write_text(json.dumps(atlas.slot_transforms(atlas.plan_avatar(multi)[0])), encoding="utf-8")
    baked = tmp_path / "baked.blend"
    report = tmp_path / "report.json"
    run(PY / "vp_atlas_uvbake.py", source, baked, cells, report)
    check(baked, [(0.25, 0.75), (0.25, 0.25)], 6)
    results = json.loads(report.read_text(encoding="utf-8"))
    for slot in ("m00", "m02"):
        assert results[slot]["applied"] and not results[slot]["out_of_cell"]
    assert not results["m01"]["applied"]
    assert source.read_bytes() == original
