"""Check the preview's answer against actual VRM remaps without Blender."""
import itertools
from pathlib import Path
import sys
from types import SimpleNamespace as NS

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "pipeline" / "py"))
import outfit_sway as sway


class Identity:
    def __matmul__(self, point):
        return point


def rig(groups, weighted):
    bones, targets = {}, {}
    for name, anchor in groups:
        end = name + "_end"
        bones[end] = NS(name=end, children=[], head=NS(x=0, y=2, z=4))
        bones[name] = NS(name=name, children=[bones[end]], head=NS(x=0, y=2, z=7))
        targets[name] = targets[end] = anchor
    vertex = NS(groups=[NS(group=i, weight=float(n in weighted)) for i, n in enumerate(bones)])
    mesh = NS(data=NS(vertices=[vertex]),
              vertex_groups=[NS(name=n, index=i) for i, n in enumerate(bones)])
    arm = NS(pose=NS(bones=bones), matrix_world=Identity())
    return arm, [mesh], targets


def evaluate(data, roots, enabled=False, source="sample.VRM", protected=()):
    arm, meshes, targets = data
    meta = {"pal_map": dict(enumerate(protected))}
    if roots is not None:
        meta["spring_roots"] = roots
    job = dict(sway_intensity="normal" if enabled else "none", vrm_path=source)
    return sway.evaluate_springs(job, arm, meshes, meta, targets, 10)


@pytest.mark.parametrize("enabled", [True, False])
def test_no_automatic_assignment_even_to_named_weighted_hair_and_skirt(enabled):
    data = rig([("Hair", "head"), ("Skart", "pelvis")],
               {"Hair", "Hair_end", "Skart", "Skart_end"})
    original = data[2].copy()
    assert evaluate(data, [], enabled) == ({}, "empty")
    assert evaluate(data, None, enabled) == ({}, "unknown")
    assert data[2] == original


@pytest.mark.parametrize("enabled", [True, False])
def test_declared_root_must_have_usable_child_weights(enabled):
    data = rig([("Hair", "head"), ("Tail", "pelvis")], {"Hair", "Tail_end"})
    original = data[2].copy()
    assert evaluate(data, ["Hair"], enabled) == ({}, "incompatible")
    assert data[2] == original


@pytest.mark.parametrize("enabled", [True, False])
@pytest.mark.parametrize("source", ["unity.FBX", "file.fbx", "", "not.vrm.txt"])
def test_non_vrm_inputs_never_get_donors(enabled, source):
    data = rig([("Hair", "head")], {"Hair_end"})
    original = data[2].copy()
    assert evaluate(data, ["Hair"], enabled, source) == ({}, "not-vrm")
    assert data[2] == original


@pytest.mark.parametrize("meta", [{}, {"spring_roots": []}])
@pytest.mark.parametrize("mode", ["none", "normal"])
def test_old_job_cannot_add_hair_or_cloth_to_an_unconfigured_vrm(meta, mode):
    job = dict(vrm_path="test.VRM", sway_intensity=mode, hair_sway=True,
               hair_bones=["Hair"], sway_cloth_bones=["Cloth"])
    assert sway.legacy_sway_options(job, meta) == (False, [])
    assert sway.legacy_sway_options(dict(job, hair_bones=[]), meta) == (False, [])


def test_legacy_flags_preserve_configured_jobs():
    job = dict(vrm_path="test.vrm", hair_sway=True, sway_cloth_bones=["Cloth"])
    meta = {"spring_roots": ["Hair", "Cloth"]}
    assert sway.legacy_sway_options(job, meta) == (True, ["Cloth"])
    assert sway.legacy_sway_options(dict(job, sway_intensity="normal"), meta)[0] is False
    assert sway.legacy_sway_options(dict(job, vrm_path="test.fbx"), {}) == (True, ["Cloth"])
    assert sway.legacy_sway_options({"vrm_path": "test.vrm"}, meta) == (False, [])


def test_legacy_ue_does_not_reuse_stale_hair_for_empty_vrm(tmp_path, monkeypatch):
    import json
    import runpy

    job = tmp_path / "job.json"
    job.write_text(json.dumps(dict(vrm_path="test.vrm", hair_sway=True)), encoding="utf-8")
    monkeypatch.setenv("D2P_JOB", str(job))
    converted = tmp_path / "converted"
    converted.mkdir()
    (converted / "HairSway.fbx").touch()
    script = Path(__file__).resolve().parents[1] / "pipeline" / "ue" / "vp_ue.py"
    for roots, expected in [([], False), (["Hair"], True)]:
        (converted / "avatar_meta.json").write_text(
            json.dumps(dict(slots={}, spring_roots=roots)), encoding="utf-8")
        assert runpy.run_path(str(script))["HAIR_SWAY"] is expected


def test_valid_unsupported_and_duplicate_roots_count_actual_chains_only():
    data = rig([("A", "head"), ("B", "pelvis"), ("C", "spine_03"),
                ("D", "spine_01")], {"A_end", "B_end", "C_end", "D"})
    original = data[2].copy()
    roots = ["A", "A", "B", "C", "D", "missing"]
    assert evaluate(data, roots) == ({}, "2")
    assert data[2] == original
    heads, result = evaluate(data, roots, True)
    assert result == "2"
    assert len(heads) == 4
    assert data[2]["C_end"] == "spine_03" and data[2]["D"] == "spine_01"
    assert heads[data[2]["B_end"]] == [0, -2, 14]


def test_coupled_body_springs_are_all_or_none_without_name_or_model_rules():
    # Synthetic rig: two independent ribbons and four interacting fabric panels.
    # p and q share vertices. q, r and s share only mesh edges.
    names = ["aa", "ab", "p", "q", "r", "s"]
    roots = names + ["puff"]
    data = rig([(n, "pelvis") for n in names] + [("puff", "head")],
               {n + "_end" for n in roots})
    obj = data[1][0]
    idx = {g.name: g.index for g in obj.vertex_groups}

    def vertex(*keys):
        return NS(groups=[NS(group=idx[key + "_end"], weight=1 / len(keys)) for key in keys])

    obj.data.vertices = [vertex("aa"), vertex("ab"), vertex("p", "q"), vertex("q"),
                         vertex("r"), vertex("s"), vertex("puff")]
    obj.data.edges = [NS(vertices=e) for e in ((3, 4), (4, 5))]
    original = data[2].copy()
    assert evaluate(data, roots) == ({}, "3") and data[2] == original
    heads, result = evaluate(data, roots[::-1], enabled=True)
    assert result == "3" and len(heads) == 6
    for n in names[2:]:
        assert data[2][n + "_end"] == "pelvis"
    assert all(data[2][n + "_end"] != original[n + "_end"] for n in ["aa", "ab", "puff"])


def test_coupled_springs_that_fit_keep_their_motion():
    roots = ["one", "two", "three"]
    data = rig([(n, "pelvis") for n in roots], {n + "_end" for n in roots})
    obj = data[1][0]
    obj.data.edges = []
    obj.data.vertices *= 2
    assert evaluate(data, roots, True)[1] == "3"


def test_partial_pair_does_not_use_the_last_free_slot():
    roots = ["a", "b", "c", "d"]
    data = rig([(n, "pelvis") for n in roots], {n + "_end" for n in roots})
    obj = data[1][0]
    obj.data.vertices = [NS(groups=[g]) for g in obj.data.vertices[0].groups if g.weight]
    obj.data.edges = [NS(vertices=(2, 3))]
    assert evaluate(data, roots, True)[1] == "2"
    assert data[2]["c_end"] == data[2]["d_end"] == "pelvis"


def test_all_slot_limits_and_source_order():
    groups = [(anchor + str(i), anchor) for anchor, count in
              (("head", 8), ("pelvis", 5), ("spine_01", 3)) for i in range(count)]
    roots = [n for n, _ in groups]
    data = rig(groups, {n + "_end" for n in roots})
    original = data[2].copy()
    assert evaluate(data, list(reversed(roots))) == ({}, "9")
    assert data[2] == original
    heads, result = evaluate(data, roots, True)
    assert result == "9" and len(heads) == 18


@pytest.mark.parametrize("issue", ["missing", "protected", "branch", "nan", "zero", "orphan"])
def test_unusable_chain_fails_closed(issue):
    data = rig([("A", "head")], {"A_end"})
    bones = data[0].pose.bones
    if issue == "missing":
        del bones["A"]
    elif issue == "branch":
        bones["A"].children.append(NS(name="Another"))
    elif issue == "nan":
        bones["A_end"].head.y = float("nan")
    elif issue == "zero":
        bones["A_end"].head = bones["A"].head
    elif issue == "orphan":
        data[2].pop("A_end")
    original = data[2].copy()
    for enabled in (False, True):
        assert evaluate(data, ["A"], enabled, protected=["A"] if issue == "protected" else []) == (
            {}, "incompatible")
        assert data[2] == original


def test_diagnostic_error_does_not_block_off_state_or_suppress_active_errors(monkeypatch):
    data = rig([("A", "head")], {"A_end"})
    def broken(*args):
        raise ValueError("unreadable")
    monkeypatch.setattr(sway, "bind_springs", broken)
    assert evaluate(data, ["A"]) == ({}, "unknown")
    with pytest.raises(ValueError, match="unreadable"):
        evaluate(data, ["A"], True)


def test_off_and_on_agree_for_every_small_rig_and_preserve_legacy_mapping():
    for parents in itertools.product(["head", "spine_01", "pelvis", "hand_l"], repeat=2):
        for weights in itertools.product([False, True], repeat=4):
            names = ["A", "A_end", "B", "B_end"]
            data = rig(list(zip(["A", "B"], parents)), {n for n, w in zip(names, weights) if w})
            original = data[2].copy()
            legacy = original.copy()
            roots = ["B", "A"]
            expected = sway.bind_springs(data[0], data[1],
                                         dict(pal_map={}, spring_roots=roots), legacy, 10)
            heads, status = evaluate(data, roots)
            assert not heads and data[2] == original
            assert status == (str(len(expected) // 2) if expected else "incompatible")
            assert evaluate(data, roots, True) == (expected, status)
            assert data[2] == legacy


def test_winforms_status_and_preview_cache(tmp_path):
    """Compile the test-only partial class away from production jobs and settings."""
    import os
    import subprocess

    csc = Path(os.environ.get("WINDIR", "")) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    if os.name != "nt" or not csc.is_file():
        pytest.skip("Requires the Windows .NET Framework C# compiler")
    root = Path(__file__).resolve().parents[1]
    exe = tmp_path / "SwayCheck.exe"
    subprocess.run([
        str(csc), "/nologo", "/codepage:65001", "/target:exe", "/out:" + str(exe),
        "/main:DiveToPalworld.SwayStatusCheck", "/r:System.Drawing.dll", "/r:System.Windows.Forms.dll",
        str(root / "app/DiveToPalworld.cs"), str(root / "tests/sway_status_check.cs"),
    ], cwd=tmp_path, check=True, timeout=40)
    subprocess.run([str(exe)], cwd=tmp_path, check=True, timeout=30)
