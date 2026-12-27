"""Sidedness of the single material actually referenced by each outfit."""
import struct
import sys
from pathlib import Path
from types import SimpleNamespace

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "pipeline/py"))
import convert_noue
import vp_matparam as mp
import vp_sidedness as sides


def model(*items):
    return {"slots": {"m%02d" % i: {"orig_name": label, "double_sided": flag}
                      for i, (label, flag) in enumerate(items)}}


def test_single_and_mixed_materials():
    source = model(("Body", False), ("Skirt", True), ("Bow", False), ("Hair", True))
    assert sides.plan(source, True) == (True, set())
    assert sides.plan(source, False) == (False, {"m01", "m03"})
    assert sides.plan(model(("Dress", True)), False) == (True, set())
    assert sides.plan(model(("Body", False)), False) == (False, set())
    with pytest.raises(ValueError):
        sides.plan(source, "false")


@pytest.mark.parametrize("label", ["Mt_Hair_Outline", "服の輪郭"])
def test_outline_shell_is_not_forced_over_the_front(label):
    source = model(("Body", False), (label, False), ("Skirt", True))
    assert sides.plan(source, True) == (False, {"m00", "m02"})
    assert sides.plan(source, False) == (False, {"m02"})
    assert sides.plan(model((label, True)), True) == (True, set())


def test_back_face_shares_only_back_vertices_and_preserves_skin_and_uv():
    vertices = [dict(pos=point, normal=[0, 0, 1], tangent=[1, 0, 0], bitangent_sign=1,
                     weights=[["Head", .3], ["Neck", .7]], uv=point[:2])
                for point in [(0, 0, 0), (1, 0, 0), (1, 1, 0), (0, 1, 0)]]
    cache = {}
    for front in [[0, 1, 2, 0], [0, 2, 3, 0]]:
        back = sides.back_face(vertices, cache, front)
        assert back[3] == front[3]
        for i, j in zip([front[0], front[2], front[1]], back):
            assert j >= 4 and i != j
            assert vertices[j] == dict(vertices[i], normal=[0, 0, -1], bitangent_sign=-1)
            assert vertices[i]["normal"] == [0, 0, 1]
    assert len(vertices) == 8


# Minimal UE5.1 unversioned export, with empty TextureParameterValues (17)
# followed by BasePropertyOverrides (20). No game files are needed.
PREFIX = bytes.fromhex("11 02 02 03 00 00 00 00")
MASK = bytes.fromhex("01 04 4c a6 aa 3e")
TAIL = b"untouched shader data"
DONOR = PREFIX + bytes.fromhex("0b 07") + MASK + TAIL


def test_override_changes_only_culling_and_adjusts_export_size(monkeypatch):
    header = SimpleNamespace(export_count=1, export_offset=0)
    monkeypatch.setattr(mp._lt, "_parse_header_with_offsets", lambda _: header)
    monkeypatch.setattr(mp._puh, "parse_export_entry", lambda ua, offset: (
        dict(serial_size=struct.unpack("<i", ua)[0], serial_offset=len(ua)), 0))
    monkeypatch.setattr(mp, "_patch_uasset_for_names", lambda ua, h, names, grow:
                        struct.pack("<i", struct.unpack("<i", ua)[0] + grow))
    ua = struct.pack("<i", len(DONOR) - 4)
    assert mp.two_sided_override(DONOR) is None
    for enabled in (False, True):
        header_out, body = mp.set_two_sided(ua, DONOR, enabled)
        # Independent expected fragments: skip 5, skip 1, skip 3, then 3 properties.
        expected = PREFIX + bytes.fromhex("05 02 01 02 03 07 01") + bytes([enabled]) + MASK + TAIL
        assert body == expected
        assert struct.unpack("<i", header_out)[0] == len(body) - 4
        assert mp.two_sided_override(body) is enabled
        assert mp.set_two_sided(header_out, body, enabled) == (header_out, body)


@pytest.mark.parametrize("bad", [
    DONOR.replace(MASK, b"\0" + MASK[1:]),  # wrong blend mode
    DONOR.replace(b"\x0b\x07", b"\x0a\x07"),  # unknown override layout
    DONOR.replace(PREFIX, bytes.fromhex("11 02 03 03 00 00 00 00")),  # different struct
    DONOR[:12],
])
def test_unknown_cooked_layout_is_rejected(bad):
    with pytest.raises(mp.MatParamError):
        mp.two_sided_override(bad)


def test_sides_invalidate_repack_but_shadow_does_not():
    base = convert_noue.repack_inputs({}, "v1")
    assert base["sidedness_version"] == 1
    assert base == convert_noue.repack_inputs(dict(force_two_sided=True, shadow_lift=.7), "v1")
    assert base != convert_noue.repack_inputs(dict(force_two_sided=False), "v1")


def test_no_atlas_retains_material_flags_for_preflight_and_repack(tmp_path):
    import json
    converted = tmp_path / "converted"
    converted.mkdir()
    meta = converted / "avatar_meta.json"
    atlas = tmp_path / "build" / "atlas"
    job = dict(job_dir=str(tmp_path), force_two_sided=False)
    for declared in (True, False):
        meta.write_text(json.dumps(model(("Body", declared))), encoding="utf-8")
        assert convert_noue.apply_atlas_uv_bake(job, {}, None, "a", "b") == ("a", "b", {})
        assert sides.for_atlas(atlas, job) == (declared, set())
