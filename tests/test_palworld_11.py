"""Offline regressions for Palworld 1.1, optional VRM physics and safe repacking."""
import json
import struct
import sys
from pathlib import Path

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "pipeline" / "py"))
import boss_install
import boss_sway as boss
import stub_skeletal_mesh as stub
import convert_noue
import extract_vanilla
import live_template
import outfit_selection as outfits
import outfit_sway as sway
import sway_abp_build
import sway_abp_patcher
import vp_core
import vp_pakwrite


def test_legacy_and_current_catalog():
    manifest = json.loads(Path(outfits.MANIFEST).read_text(encoding="utf-8"))
    legacy = outfits.catalog(available=lambda _: False)
    assert len(legacy) == 58
    assert outfits.selected({"selected_outfits": legacy}) == set(legacy)
    assert len(outfits.selected({})) == 76
    assert len(manifest["optional_headgear"]) == 1
    assert {n + ".uasset" for n in outfits.catalog() if sway.family(n) in boss.boss_ids()} == set(
        manifest["optional_outfits"])
    assert live_template._include_optional_meshes(manifest, lambda _: False) == manifest
    expanded = live_template._include_optional_meshes(manifest, lambda _: True)
    assert len(expanded["vanilla"]) == len(manifest["vanilla"]) + 36
    assert len(expanded["project"]) == len(manifest["project"]) + 2
    with pytest.raises(RuntimeError, match="Incomplete"):
        live_template._include_optional_meshes(manifest, lambda path: path.endswith(".uexp"))


def chain(prefix, count, anchor="head"):
    names = [prefix + str(i) for i in range(count)]
    return anchor, names, [[0, i, 1] for i in range(count)], set(names)


def test_long_chains_fold_without_losing_endpoints_or_reusing_a_slot():
    mapping, heads = sway.allocate([chain("a", 12), chain("a", 12), chain("b", 4)])
    assert len(mapping) == 16 and len(heads) == 12
    assert heads[mapping["a0"]] == [0, 0, 1]
    assert heads[mapping["a11"]] == [0, 11, 1]
    assert mapping["a0"] != mapping["b0"]
    assert sway.slot_parents()[mapping["b0"]] == "head"
    mapping, heads = sway.allocate([chain(str(i), 3) for i in range(6)])
    assert len(heads) == 15 and "50" not in mapping


def test_skip_invalid_unweighted_and_unrelated_chains():
    bad = [chain("a", 1), chain("b", 2, "hand_l"),
           ("head", ["c", "d"], [[0]*3]*2, {"d"}),
           ("head", ["e", "f"], [[0]*3, [0, 0, float("nan")]], {"f"}),
           ("head", ["g", "h"], [[0]*3, [1]*3], {"g"})]
    assert sway.allocate(bad) == ({}, {})
    assert sway.plans({}, outfits.catalog()) == {}
    assert sway.plans({"sway_intensity": "none"}, outfits.catalog()) == {}


def test_rigid_fallback_keeps_original_anchor_without_mutating_shared_mesh():
    donor = sway.SLOTS["pelvis"][0][0].format(4)
    dump = {"vertices": [{"weights": [(donor, 0.5), ("pelvis", 0.25), ("head", 0.25)]}]}
    assert sway.rigid_dump(dump)["vertices"][0]["weights"] == [("pelvis", 0.75), ("head", 0.25)]
    assert dump["vertices"][0]["weights"][0] == (donor, 0.5)


def test_all_authored_animations_and_normal_preset():
    families = {sway.family(n) for n in outfits.catalog() if sway.family(n) not in boss.boss_ids()}
    assert len(families) == 20
    payloads = sway.animations({key: set(sway.slot_parents()) for key in families})
    assert len(payloads) == 40
    for spec in sway_abp_build.load_template_manifest():
        key = Path(spec["target_abp"]).name
        path = sway_abp_build.TEMPLATES / "cooked" / (key + ".uasset")
        nodes = sway_abp_patcher.read_kawaii_physics_node_values(
            payloads[sway.ABP + key + ".uexp"], vp_core.read_names(str(path)),
            [{"root_bone": r} for r in spec["root_bones"]])
        assert nodes
        for node in nodes:
            assert node["params"]["damping"] == pytest.approx(0.08)
            assert node["params"]["stiffness"] == pytest.approx(0.20)


def test_mounted_pak_and_tamper_detection(tmp_path):
    conv = tmp_path / "converted"
    conv.mkdir()
    sample = conv / "chibi_bone_world_head_male.json"
    sample.write_text(json.dumps({next(iter(sway.slot_parents())): [0, 0, 1]}))
    job = {"job_dir": str(tmp_path), "sway_intensity": "normal"}
    selected = [o for o in outfits.catalog() if "Male_Outfit_Ancient001" in o]
    active = sway.plans(job, selected)
    assert len(active) == 1
    files = [(str(sample), "Player/Outfit/test.uexp")]
    pak = str(tmp_path / "test.pak")
    sway.pack(files, pak, {}, selected, tmp_path)
    assert sway.check_animations(pak, *vp_core.read_pak_entries(pak), {})
    sway.pack(files, pak, job, selected, tmp_path)
    mount, entries = vp_core.read_pak_entries(pak)
    assert list(sway.body_entries(pak)) == [files[0][1]]
    assert sway.check_animations(pak, mount, entries, active)
    assert not sway.check_animations(pak, mount, entries, {})
    with open(pak, "r+b") as stream:
        stream.seek(entries[next(iter(sway.animations(active)))]["data_offset"])
        stream.write(b"BAD")
    assert not sway.check_animations(pak, mount, entries, active)


def test_built_head_sway_needs_selected_head_slots(tmp_path):
    conv = tmp_path / "converted"
    conv.mkdir()
    job = {"job_dir": str(tmp_path), "sway_intensity": "normal",
           "selected_outfits": [o for o in outfits.catalog() if o.endswith("_Male_Outfit_Cloth001")]}
    head = {sway.SLOTS["head"][0][0].format(1): [1, 2, 3]}
    waist = {sway.SLOTS["pelvis"][0][0].format(1): [1, 2, 3]}
    (conv / "chibi_bone_world_head_female.json").write_text(json.dumps(head))
    male = conv / "chibi_bone_world_head_male.json"
    for data in ({}, waist):
        male.write_text(json.dumps(data))
        assert not sway.built_head_sway(job)
    male.write_text(json.dumps(head))
    assert sway.built_head_sway(job)
    assert not sway.built_head_sway(dict(job, sway_intensity="none"))


def test_full_build_marker_depends_on_template_and_preview(tmp_path):
    conv = tmp_path / "converted"
    conv.mkdir()
    for sex in ("female", "male"):
        path = conv / f"chibi_bone_world_head_{sex}.json"
        path.write_text("{}")
    job = {"job_dir": str(tmp_path), "sway_intensity": "normal"}
    old = convert_noue.repack_inputs(job, "version1")
    assert old != convert_noue.repack_inputs(job, "version2")
    assert old == convert_noue.repack_inputs(dict(job, shadow_lift=0.2), "version1")
    path.write_text('{"head": [0,0,0]}')
    assert old != convert_noue.repack_inputs(job, "version1")


def test_failed_preflight_keeps_previous_pak(tmp_path):
    final = tmp_path / "MOD.pak"
    final.write_bytes(b"old")
    with pytest.raises(SystemExit):
        with vp_pakwrite.pending_pak(final) as pending:
            Path(pending).write_bytes(b"bad")
            raise SystemExit(1)
    assert list(tmp_path.iterdir()) == [final] and final.read_bytes() == b"old"
    with vp_pakwrite.pending_pak(final) as pending:
        Path(pending).write_bytes(b"good")
    assert final.read_bytes() == b"good"


def test_same_length_stale_vanilla_refresh(tmp_path):
    cache = tmp_path / "cache"
    local = tmp_path / "vanilla"
    cache.mkdir()
    local.mkdir()
    (cache / "ref.json").write_text("new")
    (local / "ref.json").write_text("old")
    extract_vanilla._sync_job_local_copy({"job_dir": str(tmp_path)}, str(cache), {})
    assert (local / "ref.json").read_text() == "new"



def fake_table():
    # Reuse the project's standalone cooked-header builder. The table body is a
    # synthetic single row with both sex keys and a spurious second row name.
    base = "DesertBoss001"
    shared = "ABP_M_DesertBoss001_Implimentation"
    rows = ["Player_Outfit_" + base, "TypeA", "TypeB", shared + "_C",
            "/Game/Pal/" + boss.ABP + shared]
    for sex in ("Female", "Male"):
        sk = "SK_Player_" + sex + "_Outfit_" + base
        rows.extend([sk, "/Game/Pal/Model/Character/Player/Outfit/" + sk + "/" + sk])
    rows.extend("Padding%d" % i for i in range(65 - len(rows)))
    ua = stub.build_stub_uasset("/Game/Pal/" + boss.TABLE, Path(boss.TABLE).name,
                                rows, "/Game/Pal/Test/SK_Dummy", bytes(16), 7)
    names = stub._sorted_export_names(rows)
    ue = bytearray(stub._UEXP_SERIAL_SIZE + 4)

    def put(pos, name):
        struct.pack_into("<I", ue, pos, names.index(name))

    put(0, "Player_Outfit_" + base)
    put(200, "Player_Outfit_" + base)
    struct.pack_into("<III", ue, 208, 0x01e41380, 0, 2)
    struct.pack_into("<I", ue, 280, 2)
    for i, (sex, body) in enumerate((("Female", "TypeA"), ("Male", "TypeB"))):
        sk = "SK_Player_" + sex + "_Outfit_" + base
        pos = 220 + 28 * i
        put(pos, body)
        put(pos + 8, "/Game/Pal/Model/Character/Player/Outfit/" + sk + "/" + sk)
        put(pos + 16, sk)
        put(pos + 64, body)
        put(pos + 72, "/Game/Pal/" + boss.ABP + shared)
        put(pos + 80, shared + "_C")
    return ua, bytes(ue)


def test_all_boss_pairs_retarget_authored_layer_and_keep_equipment_table(monkeypatch):
    keys = boss.boss_ids()
    pairs, singles = boss.routes(keys)
    assert len(keys) == 18 and len(pairs) == 9 and not singles
    # For every family the shared ABP matches a vanilla male package.
    source = next(t for t in sway_abp_build.load_template_manifest()
                  if t["target_abp"].endswith(boss.SOURCE))
    source_pair = sway_abp_build.patch_template_bytes(source)
    for key in pairs:
        assets = boss.animation(key, source_pair)
        assert assets[boss.ABP + key + ".uexp"] == source_pair[1]
        assert boss.SOURCE.encode() not in assets[boss.ABP + key + ".uasset"]
        assert key.encode() + b"_C\x00" in assets[boss.ABP + key + ".uasset"]
    monkeypatch.setattr(boss, "read_table", lambda _: fake_table())
    active = {k: set(sway.slot_parents()) for k in keys if "Desert" in k}
    assert set(sway.animations(active)) == {
        boss.ABP + "ABP_M_DesertBoss001_Implimentation" + ext for ext in boss.EXTS}


@pytest.mark.parametrize("side,offset", [("F", 292), ("M", 320)])
def test_single_side_changes_only_that_class_reference(side, offset, monkeypatch):
    table = fake_table()
    monkeypatch.setattr(boss, "read_table", lambda _: table)
    key = f"ABP_{side}_DesertBoss001_Implimentation"
    assert boss.table_slots(table, [key]) == {key: offset}
    result = sway.animations({key: set(sway.slot_parents())})
    assert set(result) == boss.PRIVATE_PATHS | {boss.TABLE + e for e in boss.EXTS}
    actual = result[boss.TABLE + ".uexp"]
    expected = bytearray(table[1])
    struct.pack_into("<IIII", expected, offset, 77, 0, 78, 0)
    assert actual == expected
    ua = result[boss.TABLE + ".uasset"]
    h = live_template._parse_header_with_offsets(ua)
    names, end = live_template._read_name_table(ua, h.name_offset, h.name_count)
    assert end == h.import_offset
    assert names[77:] == ["/Game/Pal/" + boss.ABP + boss.PRIVATE, boss.PRIVATE + "_C"]


def test_changed_type_binding_or_duplicate_row_refused():
    ua, raw = fake_table()
    key = "ABP_M_DesertBoss001_Implimentation"
    for start in (220, 248, 284, 312, 320):
        data = bytearray(raw)
        data[start] ^= 1
        with pytest.raises(ValueError):
            boss.table_slots((ua, data), [key])
    data = bytearray(raw)
    data[500:656] = raw[200:356]
    with pytest.raises(ValueError):
        boss.table_slots((ua, data), [key])


def test_split_mod_union_is_order_independent_without_writing_sources(tmp_path, monkeypatch):
    table = fake_table()
    monkeypatch.setattr(boss, "read_table", lambda _: table)
    mods = []
    for side, gender in (("M", "male"), ("F", "female")):
        work = tmp_path / gender
        conv = work / "converted"
        conv.mkdir(parents=True)
        path = conv / f"chibi_bone_world_head_{gender}.json"
        path.write_text(json.dumps({next(iter(sway.slot_parents())): [0, 0, 1]}))
        key = f"ABP_{side}_DesertBoss001_Implimentation"
        asset = boss.boss_ids()[key]
        job = {"job_dir": str(work), "sway_intensity": "normal", "selected_outfits": [asset]}
        # Full builds save both fit files even for single-side selections.
        other = "female" if side == "M" else "male"
        (conv / f"chibi_bone_world_head_{other}.json").write_text("{}")
        assert convert_noue.repack_inputs(job, "cache")["boss_split"] == [key]
        pak = work / "mod.pak"
        sway.pack([(path, asset + ext) for ext in boss.EXTS], pak, job, [asset], work)
        mods.append((pak, {key}))
    original = [path.read_bytes() for path, _ in mods]
    both, changes = boss_install.install_plan(table, mods)
    assert len(changes) == 2
    assert both == boss_install.install_plan(table, mods[::-1])[0]
    expected = bytearray(table[1])
    for pos in (292, 320):
        struct.pack_into("<IIII", expected, pos, 77, 0, 78, 0)
    assert both == expected
    assert [path.read_bytes() for path, _ in mods] == original
    with pytest.raises(ValueError):
        boss_install.install_plan(table, mods + mods)
    with mods[0][0].open("r+b") as stream:
        stream.seek(changes[0][0] + 53 + 320)
        stream.write(b"BAD")
    with pytest.raises(ValueError):
        boss_install.install_plan(table, mods)
