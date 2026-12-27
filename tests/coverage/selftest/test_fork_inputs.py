"""Negative controls for the fork's prepared inputs and live verification."""
import hashlib
import io
import json
from pathlib import Path
import shutil
import zipfile

import pytest

import fork_assets as assets
import gates
import matrix
import prepare_fork
import probes


def test_reject_displaced_forearm_even_when_preview_is_intact(tmp_path):
    out = tmp_path / "converted"
    out.mkdir()
    heads = {f"{key}_{side}": [value * sign, 0, 118] for side, sign in (("l", 1), ("r", -1))
             for key, value in (("upperarm", 15.47), ("lowerarm", 41.07), ("hand", 63.63))}
    for gender in ("female", "male"):
        path = out / f"chibi_bone_world_head_{gender}.json"
        path.write_text(json.dumps(heads), encoding="utf-8")
    assets.check_pilot_arms(tmp_path)
    heads["lowerarm_r"][0] = -258
    heads["hand_r"][0] = -280.6
    path.write_text(json.dumps(heads), encoding="utf-8")
    with pytest.raises(ValueError, match="male upperarm_r"):
        assets.check_pilot_arms(tmp_path)


@pytest.mark.parametrize("legacy", [True, False])
@pytest.mark.parametrize("gender,side", [("female", "l"), ("male", "r")])
def test_vrm_arm_lengths_follow_source_bind_pose(tmp_path, legacy, gender, side):
    import struct
    import numpy as np

    # Deliberately unlike Pilot, including different left/right proportions.
    joints = {"hips": [0, 1, 0], "head": [0, 1.5, 0]}
    heads = {}
    for label, short, sign in (("left", "l", 1), ("right", "r", -1)):
        for key, pal, x in (("UpperArm", "upperarm", .12), ("LowerArm", "lowerarm", .44),
                            ("Hand", "hand", .72 if sign > 0 else .75)):
            joints[label + key] = [sign * x, 1.4, 0]
            heads[f"{pal}_{short}"] = [sign * x * (51.20846 / .5), 0, 120]
    human = {name: {"node": i} for i, name in enumerate(joints)}
    if legacy:
        human = [dict(bone=name, **entry) for name, entry in human.items()]
    matrices = np.tile(np.eye(4, dtype="<f4"), (len(joints), 1, 1))
    matrices[:, 3, :3] = -np.array(list(joints.values()))
    data = b"skip" + matrices.tobytes()
    doc = {
        "extensions": {"VRM" if legacy else "VRMC_vrm": {"humanoid": {"humanBones": human}}},
        "skins": [{"joints": list(range(len(joints))), "inverseBindMatrices": 0}],
        "accessors": [{"bufferView": 0, "count": len(joints), "type": "MAT4", "componentType": 5126}],
        "bufferViews": [{"byteOffset": 4, "byteLength": len(data)-4}],
    }
    raw = json.dumps(doc).encode()
    raw += b" " * (-len(raw) % 4)
    path = tmp_path / "source.vrm"
    path.write_bytes(struct.pack("<4sIII4s", b"glTF", 2, len(data)+len(raw)+28, len(raw), b"JSON")
                     + raw + struct.pack("<I4s", len(data), b"BIN\0") + data)
    out = tmp_path / "converted"
    out.mkdir()
    for sex in ("female", "male"):
        (out / f"chibi_bone_world_head_{sex}.json").write_text(json.dumps(heads), encoding="utf-8")
    assets.check_vrm_arms(tmp_path, path)
    heads["hand_" + side][0] += 1
    (out / f"chibi_bone_world_head_{gender}.json").write_text(json.dumps(heads), encoding="utf-8")
    with pytest.raises(ValueError, match=f"{gender} lowerarm_{side}"):
        assets.check_vrm_arms(tmp_path, path)


def test_fork_and_original_remain_independent():
    # Collection owns the active profile. Inspect the fixed definitions without changing it.
    assert {"vrm_vrm1", "fbx_flat_ma"} <= matrix.ORIGINAL_INPUTS.keys()
    assert len(matrix.ORIGINAL_PREFABS) == 4
    if matrix.SUITE == "fork":
        assert not {"vrm_vrm1", "fbx_flat_ma"}.intersection(matrix.SPECIMENS)
        assert {"vrm_reversed", "fbx_blue", "fbx_red"} <= matrix.SPECIMENS.keys()
        assert not set(matrix.PREFAB_SPECIMENS).intersection(matrix.ORIGINAL_PREFABS)
    else:
        assert matrix.SPECIMENS == matrix.ORIGINAL_INPUTS
        assert matrix.PREFAB_SPECIMENS == matrix.ORIGINAL_PREFABS


def test_shipcheck_reuses_the_correct_cases():
    import cases
    matched = set()
    for case in cases.SETTINGS_FLIPS:
        overrides = cases.flipped_setting(matrix.BASELINE_OVERRIDES, case)
        name = cases.fork_flip_case(overrides)
        assert name not in matched and name != "flip_baseline"
        matched.add(name)
        assert matrix.BASELINE_OVERRIDES[case["name"]] != overrides[case["name"]]
    with pytest.raises(ValueError, match="exactly one"):
        cases.fork_flip_case({"unlit": True, "shadow_lift": 0.7})


def test_shared_builder_rejects_foreign_output_directory(tmp_path, monkeypatch):
    monkeypatch.setattr(probes, "CASES_DIR", str(tmp_path / "dedicated"))
    with pytest.raises(ValueError, match="dedicated"):
        probes.build_case("blue", str(tmp_path / "other" / "blue" / "job.json"), False)
    with pytest.raises(ValueError, match="dedicated"):
        probes.build_case("blue", str(tmp_path / "dedicated" / "red" / "job.json"), False)


def test_every_setting_reports_to_a_declared_axis():
    assert {flip["axis"] for flip in matrix.SETTING_FLIPS} <= matrix.AXES.keys()
    assert all(axis in matrix.AXES for names in matrix.REQUIRED_AXES.values() for axis in names)


def test_interrupted_download_cannot_replace_pinned_asset(tmp_path, monkeypatch):
    dest = tmp_path / "test.vrm"
    expected = b"complete"
    lock = {"url": "https://example.invalid/", "sha256": hashlib.sha256(expected).hexdigest()}
    monkeypatch.setattr(prepare_fork.urllib.request, "urlopen", lambda *a, **kw: io.BytesIO(b"partial"))
    with pytest.raises(ValueError, match="SHA-256"):
        prepare_fork.obtain(dest, lock, True)
    assert not list(tmp_path.iterdir())
    monkeypatch.setattr(prepare_fork.urllib.request, "urlopen", lambda *a, **kw: io.BytesIO(expected))
    prepare_fork.obtain(dest, lock, True)
    assert dest.read_bytes() == expected
    dest.write_bytes(b"local copy")
    with pytest.raises(ValueError, match="SHA-256"):
        prepare_fork.obtain(dest, lock, True)
    assert dest.read_bytes() == b"local copy"


@pytest.mark.parametrize("damage", ["manifest", "package", "source", "missing", "archive"])
def test_package_directory_alone_cannot_satisfy_dependency(tmp_path, monkeypatch, damage):
    name = "fixture.test"
    packages = tmp_path / "Packages"
    dest = packages / name
    dest.mkdir(parents=True)
    manifest = packages / "manifest.json"
    manifest.write_text(json.dumps({"dependencies": assets.DEPENDENCIES}), encoding="utf-8")
    archive = tmp_path / "original.zip"
    with zipfile.ZipFile(archive, "w") as handle:
        handle.writestr("package.json", json.dumps({"name": name, "version": "1.0"}))
        handle.writestr("Runtime/Control.cs", "class Control {}")
    with zipfile.ZipFile(archive) as handle:
        handle.extractall(dest)
    monkeypatch.setitem(assets.LOCK, "packages", {
        name: {"file": archive.name, "sha256": assets.digest(archive)}})
    assets.check_packages(tmp_path, tmp_path)
    if damage == "manifest":
        manifest.write_text('{"dependencies": {}}')
    elif damage == "package":
        (dest / "package.json").write_text('{"name": "different"}')
    elif damage == "source":
        (dest / "Runtime/Control.cs").write_text("// empty")
    elif damage == "missing":
        (dest / "Runtime/Control.cs").unlink()
    else:
        archive.write_bytes(b"incomplete")
    with pytest.raises((OSError, ValueError)):
        assets.check_packages(tmp_path, tmp_path)


@pytest.mark.parametrize("change", ["fbx", "humanoid", "map", "png", "subdir", "absent"])
def test_cached_fbx_includes_its_sidecars(tmp_path, monkeypatch, change):
    monkeypatch.setattr(gates, "source_fingerprint", lambda *a: "same pipeline")
    fbx = tmp_path / "Pilot.fbx"
    relative = "outfit/Suit.png" if change == "subdir" else "Suit.png"
    image = tmp_path / relative
    image.parent.mkdir(exist_ok=True)
    human = tmp_path / "humanoid.json"
    materials = tmp_path / "material_map.json"
    materials.write_text(json.dumps({"meshes": {"Suit": [{"texture": relative}]}}))
    for path in (image, human, fbx):
        path.write_bytes(b"first")
    job = {"vrm_path": str(fbx), "humanoid_json": str(human)}
    baseline = gates.cache_key(job)
    if change == "absent":
        image.unlink()
    else:
        {"fbx": fbx, "humanoid": human, "map": materials, "png": image, "subdir": image}[change].write_bytes(b"other")
    assert gates.cache_key(job) != baseline


def test_container_names_cannot_hide_a_reused_texture(tmp_path, monkeypatch):
    paths = {}
    for color in ("red", "blue"):
        path = tmp_path / color
        path.write_bytes(color.encode().ljust(10) + b"same")
        paths[color] = path
    monkeypatch.setattr(probes, "pak_entries", lambda p: {
        f"Uchinoko/{p.name}/Textures/T_Base.uexp": {"data_offset": 10, "compression": 0,
                                                    "size": 4, "csize": 4}})
    assert probes.distinct_base_textures(paths).status == "FAIL"
    paths["blue"].write_bytes(b"blue".ljust(10) + b"diff")
    assert probes.distinct_base_textures(paths).status == "PASS"
    paths["blue"].write_bytes(b"truncated")
    assert probes.distinct_base_textures(paths).status == "FAIL"


def test_direct_texture_checks_pixels_through_last_strip(tmp_path, monkeypatch):
    import numpy as np
    from PIL import Image
    import vp_core
    import vp_tex

    for folder in ("converted", "textures"):
        (tmp_path / folder).mkdir()
    meta = tmp_path / "converted/avatar_meta.json"
    meta.write_text(json.dumps({"slots": {"m00": {"texture": "t00.png"}}}), encoding="utf-8")
    image = tmp_path / "textures/t00.png"
    Image.new("RGBA", (4, 66), "red").save(image)
    pak = tmp_path / "sample.pak"
    encoded = vp_tex.encode(np.full((132, 8, 4), [255, 0, 0, 255], dtype=np.uint8), "PF_DXT1")
    pak.write_bytes(b"header" + encoded)
    monkeypatch.setattr(probes, "pak_entries", lambda p: {
        "private/Textures/T_Base.uexp": {"compression": 0, "data_offset": 6, "size": len(encoded)}})
    monkeypatch.setattr(vp_core, "parse_texture2d", lambda b: {
        "pixel_format": "PF_DXT1", "size_x": 8, "size_y": 132,
        "mips": [{"offset": 0, "size": len(encoded), "w": 8, "h": 132}]})
    assert probes.gate_direct_texture(tmp_path, pak).status == "PASS"
    Image.new("RGBA", (4, 66), "blue").save(image)
    assert probes.gate_direct_texture(tmp_path, pak).status == "FAIL"
    Image.new("RGBA", (4, 66), "red").save(image)
    pak.write_bytes(b"header" + encoded[:-1] + bytes([encoded[-1] ^ 1]))
    assert probes.gate_direct_texture(tmp_path, pak).status == "FAIL"
    pak.write_bytes(b"header" + encoded[:-1])
    assert probes.gate_direct_texture(tmp_path, pak).status == "FAIL"


def test_bake_markers_alone_do_not_prove_composition(tmp_path):
    ok = probes.NDMF_BAKED_MARKER
    skipped = probes.NDMF_SKIPPED_MARKER
    for log in (skipped, ok + "\n" + skipped, "", "D2P_EXPORT_DONE"):
        assert probes.gate_ma_bake_executed("bake", log).status != "PASS"
    log = ok + "\nD2P_EXPORT_DONE folder"
    with pytest.raises(ValueError, match="attachment"):
        assets.check_export(tmp_path, log, "blue")
    with pytest.raises(ValueError, match="Foreign"):
        assets.check_export(tmp_path, log + "\nFORK_MA_HEAD_OK", "plugin")
    with pytest.raises(ValueError, match="Bind mismatch"):
        assets.check_export(tmp_path, log + "\nFORK_MA_HEAD_OK", "posed")
    with pytest.raises(ValueError, match="not restored"):
        assets.check_export(tmp_path, log + "\nFORK_MA_HEAD_OK\nバインド行列が不一致", "posed")
    with pytest.raises(ValueError, match="unexpectedly changed"):
        assets.check_export(tmp_path, log + "\nFORK_MA_HEAD_OK\n関節位置を復元: RightLowerArm", "red")


@pytest.mark.parametrize("defect", ["wrong-fbx", "wrong-bones", "swapped-suit", "missing-texture", "truncated"])
def test_fork_rejects_damaged_fbx_input(tmp_path, defect):
    models = Path(matrix.FORK_DIR) / "models"
    if not (models / "Blue").is_dir() or not (models / "Red").is_dir():
        pytest.skip("Generate the fork fixtures to exercise the binary inputs")
    target = tmp_path / "Blue"
    shutil.copytree(models / "Blue", target)
    fbx = target / "Pilot.fbx"
    assets.check_fbx(fbx)
    if defect == "swapped-suit":
        shutil.copyfile(models / "Red/Suit.png", target / "Suit.png")
    elif defect == "wrong-fbx":
        (target / "material_map.json").write_text('{"format":"divetopalworld-materials-1","fbx":"x.fbx"}')
    elif defect == "wrong-bones":
        (target / "humanoid.json").write_text('{"format":"divetopalworld-humanoid-1","humanoid":{}}')
    elif defect == "missing-texture":
        (target / "Suit.png").unlink()
    else:
        fbx.write_bytes(fbx.read_bytes()[:23])
    with pytest.raises((ValueError, OSError)):
        assets.check_fbx(fbx)


@pytest.mark.parametrize("case", ["renamed", "same", "header", "missing", "collision", "changed", "wrong-target"])
def test_live_diff_requires_material_payload_change(case):
    def parts(pak):
        label = "one" if pak == "base" or case in ("same", "header") else "two"
        prefix = "Uchinoko/" + label + "/Materials/MI_Body"
        hits = {prefix + ".uasset": label, prefix + ".uexp": "payload"}
        if pak != "base":
            if case == "header":
                hits[prefix + ".uasset"] = "other"
            elif case == "missing":
                del hits[prefix + ".uexp"]
            elif case == "collision":
                hits.update(parts("base"))
            elif case == "changed":
                hits[prefix + ".uexp"] = "other"
            elif case == "wrong-target":
                hits = {k.replace("MI_Body", "MI_Hand"): v for k, v in hits.items()}
        return hits

    def references(pak):
        return dict(material_entries=set(parts(pak)), mesh_entries=set(), dead_entries=set())

    gate = probes.gate_live_diff("control", "base", "flip", hasher=parts, live_fn=references)
    assert gate.status == ("PASS" if case == "changed" else "FAIL")
    if case in ("missing", "collision", "wrong-target"):
        assert "n_payload_hits" not in gate.detail  # Cannot qualify as the known no-op.


@pytest.mark.parametrize("side", ["l", "r"])
@pytest.mark.parametrize("gender", ["female", "male"])
def test_reversed_vrm_checks_each_converted_foot(tmp_path, gender, side):
    from test_inputs import _check_converted_pose

    output = tmp_path / "converted"
    output.mkdir()
    points = {"ball_l": [0, -12], "ball_r": [0, -12], "foot_l": [0, 0], "foot_r": [0, 0]}
    for name in ("female", "male"):
        (output / f"chibi_bone_world_head_{name}.json").write_text(json.dumps(points))
    _check_converted_pose(tmp_path, True)
    points["ball_" + side][1] = 12
    (output / f"chibi_bone_world_head_{gender}.json").write_text(json.dumps(points))
    with pytest.raises(AssertionError):
        _check_converted_pose(tmp_path, True)
