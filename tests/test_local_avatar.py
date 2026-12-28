"""Local-only package, lifecycle, rollback and optional Lua engine regressions."""
import json
from pathlib import Path
import sys

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "pipeline" / "py"))
import boss_sway as boss
import local_avatar as avatar
import local_install as install
import outfit_selection
import outfit_sway
import sway_abp_build
import vp_core
import vp_pakwrite


def test_routes_cover_the_head_parts_in_the_manifest():
    parts = avatar._heads()
    assert len(parts) == 154
    assert [sum(("/" + k + "/") in part for part in parts)
            for k in ("Head", "Hair", "HeadEquip")] == [52, 37, 65]
    assert all(p.endswith("." + p.split("/")[-1].split(".")[0]) for p in parts)
    with pytest.raises(ValueError, match="Invalid local asset"):
        avatar.lua_source({'bad"\nprint(1)': ("mesh", None, "material")})


def test_private_sway_package_preserves_serialized_layer():
    template = next(t for t in sway_abp_build.load_template_manifest()
                    if Path(t["target_abp"]).name == boss.SOURCE)
    ua, ue = sway_abp_build.patch_template_bytes(template)
    path = avatar.BASE + avatar.LOCAL + "Layers/" + boss.SOURCE
    relocated, payload = avatar.relocate(ua, ue, template["target_abp"], path)
    assert template["target_abp"].encode() not in relocated
    assert relocated.count(path.encode()) == 2 and payload == ue
    with pytest.raises(ValueError, match="Invalid package"):
        avatar.relocate(ua, ue[:-1], template["target_abp"], path)


def test_layer_selection_for_mixed_outfits_and_sway_off():
    keys = {"ABP_F_DesertBoss001_Implimentation", "ABP_M_GrassBoss001_Implimentation"}
    choices = {boss.boss_ids()[k] for k in keys}
    entries = {boss.ABP + boss.PRIVATE + e for e in avatar.EXTS}
    saved = {"sway_intensity": "normal", "_repack_inputs": {"boss_split": list(keys)}}
    assert avatar._animations(saved, choices, entries) == dict.fromkeys(keys, boss.ABP + boss.PRIVATE)
    with pytest.raises(ValueError, match="Missing private"):
        avatar._animations(saved, choices, set())
    with pytest.raises(ValueError, match="Stale"):
        avatar._animations(saved, set(), entries)
    assert not avatar._animations({}, choices, set())


def test_pack_contract_rejects_global_paths_and_collisions(tmp_path, monkeypatch):
    out = tmp_path / "Local.pak"
    def invalid(path, routes, add, *, calm_hair=False, namespace=None):
        add(avatar.PRIVATE + "../Player/Head", (b"1", b"2"))
    monkeypatch.setattr(avatar, "_extract", invalid)
    with pytest.raises(ValueError, match="global override"):
        avatar.build(["one"], out)
    assert not out.exists()

    def extract(path, routes, add, *, calm_hair=False, namespace=None):
        add(avatar.LOCAL + "Meshes/SK_Uchi", (b"one", str(path).encode()))
    monkeypatch.setattr(avatar, "_extract", extract)
    with pytest.raises(ValueError, match="collision"):
        avatar.build(["one", "two"], out)
    assert not out.exists()


def test_source_pak_cannot_override_saved_selection(tmp_path):
    src = tmp_path / "original.pak"
    saved = {"selected_outfits": outfit_selection.catalog()[:1]}
    src.with_name("job_snapshot.json").write_text(json.dumps(saved))
    vp_pakwrite.build_pak([], str(src))
    with pytest.raises(ValueError, match="differs"):
        avatar.build([src], tmp_path / "Local.pak")


def test_shared_pak_retains_only_selected_nonconflicting_bodies(tmp_path, monkeypatch):
    # Real source/output PAKs. Substitute only the UE package tables.
    chosen = outfit_selection.catalog()[:2]
    saved = dict(avatar_name="Shared", selected_outfits=chosen)
    paths = avatar.avatar_assets.package_paths(saved)
    src = tmp_path / "source.pak"
    src.with_name("job_snapshot.json").write_text(json.dumps(saved))
    private = {paths[k].removeprefix(avatar.BASE) for k in ("mi", "base", "normal", "orm")}
    outfits = [outfit_sway.BODY + k for k in chosen]
    unwanted = {"Model/Character/Player/" + folder + "/Dummy"
                for folder in ("Head", "Hair", "HeadEquip", "Body")}
    unwanted.add("DataTable/Item/DT_ItemArmor")
    payload = tmp_path / "payload"
    payload.write_bytes(b"avatar")
    vp_pakwrite.build_pak([(str(payload), k + ext)
                           for k in sorted(private | set(outfits) | unwanted) for ext in avatar.EXTS],
                          str(src), mount_point=outfit_sway.COMMON)
    names = ["MaterialInstanceConstant", "Package", paths["mi"]]
    imports = [dict(class_name_idx=0, outer_index=-2), dict(class_name_idx=1, object_name_idx=2)]
    monkeypatch.setattr(avatar, "_validate", lambda *args: (None, names, imports, None, None))
    out = tmp_path / "pak.pak"
    _, routes = avatar.build([src], out, shared_outfits=chosen, namespace=paths["namespace"],
                             conflicts={chosen[1]})
    mount, entries = vp_core.read_pak_entries(str(out))
    assert mount == outfit_sway.COMMON
    assert set(entries) == {k + ext for k in private | {outfits[0]} for ext in avatar.EXTS}
    assert len(routes) == 2 and all(k == route[0] for k, route in routes.items())
    bad = tmp_path / "rejected.pak"
    for selection in (["Player/Head/Dummy"], chosen[:1], [chosen[0], outfit_selection.catalog()[2]]):
        with pytest.raises(ValueError, match="shared outfit|global override"):
            avatar.build([src], bad, shared_outfits=selection, namespace=paths["namespace"])
        assert not bad.exists()
    names[2] = "/Game/Pal/Unrelated"
    with pytest.raises(ValueError, match="private material"):
        avatar.build([src], bad, shared_outfits=chosen, namespace=paths["namespace"])
    assert not bad.exists()


def test_corrupt_payload_rejected(tmp_path):
    src = tmp_path / "source"
    src.write_bytes(b"input")
    pak = tmp_path / "source.pak"
    vp_pakwrite.build_pak([(str(src), "dir/test")], str(pak))
    _, entries = vp_core.read_pak_entries(str(pak))
    with pak.open("r+b") as f:
        f.seek(entries["dir/test"]["data_offset"])
        f.write(b"other")
        with pytest.raises(ValueError):
            avatar._read(f, entries["dir/test"])


@pytest.fixture
def game(tmp_path, monkeypatch):
    root = tmp_path / "Pal"
    paks = root / "Content" / "Paks"
    loader = root / "Binaries" / "Win64" / "ue4ss"
    helpers = loader / "Mods" / "shared" / "UEHelpers"
    helpers.mkdir(parents=True)
    paks.mkdir(parents=True)
    (paks / "Pal-Windows.pak").write_bytes(b"game")
    (loader / "UE4SS.dll").write_bytes(b"RegisterHook\x00ExecuteInGameThreadWithDelay\x00")
    (helpers / "UEHelpers.lua").touch()
    def stage(paths, pak, *, calm_hair=False):
        assert not calm_hair
        if not paths:
            raise ValueError("Empty")
        pak.write_bytes(paths[0].encode())
        return "--" + paths[0], paths
    monkeypatch.setattr(avatar, "build", stage)
    return paks


def test_reapply_remove_and_unmanaged_guard(game):
    pak, mod = install._targets(game)
    assert install.change(game, ["A"]) == 1
    assert install._owned(pak, mod)
    assert install.change(game, ["B", "C"]) == 2
    assert pak.read_bytes() == b"B"
    assert (mod / install.SCRIPT).read_bytes() == b"--B"
    (mod / "custom.lua").touch()
    with pytest.raises(ValueError, match="Unmanaged"):
        install.change(game)
    (mod / "custom.lua").unlink()
    pak.write_bytes(b"third-party")
    with pytest.raises(ValueError, match="Modified"):
        install.change(game, ["D"])
    assert pak.read_bytes() == b"third-party"
    pak.write_bytes(b"B")
    install.change(game)
    assert not pak.exists() and not mod.exists()
    assert (game / "Pal-Windows.pak").read_bytes() == b"game"
    assert (mod.parent.parent / "UE4SS.dll").exists()


def test_swap_rollback_if_lua_rename_fails(game, monkeypatch):
    pak, mod = install._targets(game)
    install.change(game, ["old"])
    rename = Path.rename
    def interrupted(src, dest):
        if dest == mod and src.parent.name.startswith("Uchinoko-stage-"):
            raise PermissionError("in use")
        return rename(src, dest)
    monkeypatch.setattr(Path, "rename", interrupted)
    with pytest.raises(PermissionError):
        install.change(game, ["new"])
    assert install._owned(pak, mod)
    assert pak.read_bytes() == b"old"


@pytest.mark.parametrize("api", [
    b"LoopInGameThreadWithDelay\x00",
    b"RegisterHook\x00",
    b"ExecuteInGameThreadWithDelay\x00",
])
def test_incompatible_loader_cannot_install_event_controller(game, api):
    pak, mod = install._targets(game)
    (mod.parent.parent / "UE4SS.dll").write_bytes(api)
    with pytest.raises(ValueError, match="UE4SS"):
        install.change(game, ["new"])
    assert not pak.exists() and not mod.exists()


def test_loader_or_global_conflict_never_falls_back_to_global(game):
    pak, mod = install._targets(game)
    other = game / "~mods" / "Uchinoko_Multi_123_P.pak"
    other.parent.mkdir()
    other.touch()
    with pytest.raises(ValueError, match="global"):
        install.change(game, ["new"])
    assert other.exists()
    other.unlink()
    for name in ("[UE4SS]Avatar_LocalOnly_P.pak", "[UE4SS]Uchi_test_LocalOnly_1_P.pak"):
        local = game / name
        local.touch()
        with pytest.raises(ValueError, match="exported local"):
            install.change(game, ["new"])
        local.unlink()
    (mod.parent.parent / "UE4SS.dll").unlink()
    with pytest.raises(ValueError, match="UE4SS"):
        install.change(game, ["new"])
    assert not pak.exists() and not mod.exists()


@pytest.mark.parametrize("wrapped", [False, True], ids=["tarray", "table_of_params"])
def test_ownership_lifecycle_in_lua(wrapped):
    lua = pytest.importorskip("lupa.lua54")
    ctx = lua.LuaRuntime(unpack_returned_tuples=True)
    ctx.execute(Path(__file__).with_name("local_avatar_mock.lua").read_text(encoding="utf-8"))

    def source(gender, boss_name):
        key = f"ABP_{gender}_{boss_name}Boss001_Implimentation"
        return avatar._object(avatar.BASE + outfit_sway.BODY + boss.boss_ids()[key])

    one, two = source("F", "Desert"), source("M", "WorldTree")
    mesh, mat, layer = "/Game/Pal/X.X", "/Game/Pal/MI.MI", "/Game/Pal/ABP.ABP_C"
    routes = {one: (mesh, layer, mat), two: (mesh + "2", None, mat + "2")}
    parts = avatar._heads()
    head, hair, gear = [sorted(v for v in parts if key in v)[0]
                        for key in ("/Head/", "/Hair/", "/HeadEquip/")]
    loops, foreign = ctx.globals().exercise(
        avatar.lua_source(routes), one, two, source("F", "Grass"), source("M", "Desert"),
        head, hair, gear, mesh, mesh + "2", mat, mat + "2", layer, wrapped)
    assert loops >= 90 and foreign == 0


def test_lua_updates_only_on_local_events_or_incomplete_transitions():
    lua = pytest.importorskip("lupa.lua54")
    ctx = lua.LuaRuntime(unpack_returned_tuples=True)
    ctx.execute(Path(__file__).with_name("local_avatar_mock.lua").read_text(encoding="utf-8"))
    original, mesh, mat = "/Game/Pal/A.A", "/Game/Pal/B.B", "/Game/Pal/MI.MI"
    source = avatar.lua_source({original: (mesh, None, mat)})
    ctx.globals().exerciseEvents(source, original, mesh, mat)


@pytest.mark.parametrize("weapon_scale,late,pak", [
    (None, False, False), (0.8, False, False), (1.25, False, False), (0.5, True, False), (0.5, False, True)])
def test_inventory_uses_only_the_local_inventory_camera_and_matching_outfit(weapon_scale, late, pak):
    lua = pytest.importorskip("lupa.lua54")
    ctx = lua.LuaRuntime(unpack_returned_tuples=True)
    ctx.execute("\n".join(Path(__file__).with_name(n).read_text(encoding="utf-8")
                          for n in ("local_avatar_mock.lua", "local_inventory_mock.lua")))
    original, mesh = "/Game/Pal/A.A", "/Game/Pal/B.B"
    mat, layer = "/Game/Pal/MI.MI", "/Game/Pal/ABP.ABP_C"
    if pak:
        mesh = original
        settings = {original: (weapon_scale, dict(others=True, weapons=True, seats=True, gliders=True))}
    else:
        settings = None
    source = avatar.lua_source({original: (mesh, layer, mat)}, settings=settings)
    parts = avatar._heads()
    head, hair, gear = [sorted(v for v in parts if key in v)[0]
                        for key in ("/Head/", "/Hair/", "/HeadEquip/")]
    if weapon_scale and not pak:
        source = avatar.with_alignment(source, weapon_scale, True, True, True)
    loops = ctx.globals().exerciseInventory(source, original, mesh, mat, layer, head, hair, gear, weapon_scale, late)
    assert loops > (10 if pak else 30 if late else 70)


@pytest.mark.parametrize("request_data", [None, {}, {"mode": "normal"}, {"mode": "bundle", "items": []}])
def test_invalid_direct_plan_never_removes_install(game, request_data):
    install.change(game, ["A"])
    pak, mod = install._targets(game)
    with pytest.raises(ValueError):
        install.apply_plan(game, request_data)
    assert pak.read_bytes() == b"A" and (mod / install.SCRIPT).read_bytes() == b"--A"
