"""Shared controller discovery, data validation and per-outfit equipment lifecycle."""
import json
from pathlib import Path
import sys
import zipfile

import pytest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "pipeline" / "py"))
import avatar_assets
import local_avatar
import local_controller
import local_export
import local_install
import outfit_selection
import outfit_sway
import vp_pakwrite


IRON = "SK_Player_Male_Outfit_Bronze001"
CLOTH = "SK_Player_Male_Outfit_Cloth001"
COLD = "SK_Player_Male_Outfit_Cloth001_v03"


def profile(name, keys, scale=0.8, gliders=True, weapons=True, seats=True, layer="default", others=False, legacy=False):
    saved = dict(avatar_name=name, vrm_path="private/input/" + name + ".vrm", output_scale=scale)
    paths = avatar_assets.package_paths(saved)
    ns = paths["namespace"]
    root = local_avatar.BASE + local_avatar.LOCAL + ns + "/"
    catalog = local_controller._catalog()
    routes = {}
    for key in keys:
        original, layers = catalog[key]
        abp = layers[layer]
        routes[original] = (
            original if others and not legacy else local_avatar._object(root + "Meshes/SK_Uchi_" + key.removeprefix("SK_")),
            local_avatar._object(root + "Layers/" + abp, "_C") if abp else None,
            local_avatar._object(paths["mi"]))
    lines = local_controller._profile_lines(saved, routes, False, gliders, weapons, seats, others and not legacy)
    if legacy:
        assert others
        lines[0] = "UchinokoAvatar/2"
        lines.insert(7, "others=1")
    text = "\n".join(lines) + "\n"
    return saved, routes, text


def files(group):
    saved, _, text = group
    stem = "[UE4SS]Uchi_" + avatar_assets.namespace_for_job(saved) + "_LocalOnly"
    return {stem + ".uchinoko": text, stem + "_P.pak": "PAK"}


def lua_context(folder, data, mock=None):
    lua = pytest.importorskip("lupa.lua54")
    ctx = lua.LuaRuntime(unpack_returned_tuples=True)
    listing = ctx.table()
    for i, (name, content) in enumerate(data.items(), 1):
        path = folder / name
        path.write_bytes(content.encode("utf-8"))
        listing[i] = ctx.table(__name=name, __absolute_path=str(path))
    ctx.globals().testFiles = listing
    ctx.execute("""
        logs, scans = {}, 0
        print = function(msg) logs[#logs+1] = msg end
        function IterateGameDirectories()
            scans = scans + 1
            return {Game={Content={Paks={__files=testFiles}}}}
        end
    """)
    if mock:
        ctx.execute("\n".join((ROOT / "tests" / f"local_{name}_mock.lua").read_text(encoding="utf-8")
                              for name in ("avatar", mock)))
    return ctx


def discover(folder, data):
    ctx = lua_context(folder, data)
    script = local_controller.controller_lua().split('local helpers = require("UEHelpers")')[0]
    routes = ctx.execute(script + "\nreturn outfits")
    assert ctx.globals().scans == 1
    assert ctx.globals().injected is None
    return dict(routes or {}), "".join(ctx.globals().logs.values())


@pytest.mark.parametrize("root", [True, False])
def test_controller_is_independent_of_jobs_and_game_install(tmp_path, root):
    out = tmp_path / "制御.zip"
    local_export.export_controller(out, root_builder=root)
    mod = ("Root/Pal/" if root else "") + "Binaries/Win64/ue4ss/Mods/UchinokoLocal/"
    with zipfile.ZipFile(out) as z:
        assert set(z.namelist()) == {mod + "Scripts/main.lua", mod + "enabled.txt", "README_UchinokoController.txt"}
        assert z.testzip() is None and z.read(mod + "enabled.txt") == b""
        assert z.read(mod + "Scripts/main.lua") == local_controller.controller_lua().encode()
        text = z.read("README_UchinokoController.txt").decode("utf-8-sig")
        assert mod.replace("/", "\\") + "Scripts\\main.lua" in text and "@PATH@" not in text
    out.write_bytes(b"previous")
    with pytest.raises(ValueError):
        local_export.export_controller(out.with_suffix(".pak"))


def test_exported_avatars_have_disjoint_files_and_immutable_build_settings(tmp_path, monkeypatch):
    archives = []
    for label, key, scale, calm in [("A", CLOTH, 0.5, False), ("B", IRON, 0.8, True)]:
        saved, routes, _ = profile(label, [key], scale)
        src = tmp_path / "same_PlayerSwap_P.pak"
        src.write_bytes(b"normal")
        (tmp_path / "job_snapshot.json").write_text(json.dumps(saved))
        (tmp_path / "job.json").write_text('{"output_scale":1.6}')

        def stub(sources, destination, *, calm_hair, namespace):
            assert namespace == avatar_assets.namespace_for_job(saved)
            assert sources == [src] and calm_hair == calm
            destination.write_bytes(b"private")
            return None, routes

        monkeypatch.setattr(local_avatar, "build", stub)
        dest = tmp_path / (label + ".zip")
        local_export.export_zip(src, dest, "avatar-calm" if calm else "avatar", fit_weapons=calm,
                                fit_gliders=True, fit_seats=not calm)
        with zipfile.ZipFile(dest) as z:
            archives.append(set(z.namelist()))
            assert len(z.namelist()) == 3 and not any(k.endswith(".lua") for k in z.namelist())
            assert all(b"private/input" not in z.read(k) for k in z.namelist())
            pak = next(n for n in z.namelist() if n.endswith("_P.pak"))
            assert pak.startswith("Content/Paks/") and z.read(pak) == b"private"
            data = z.read(pak.removesuffix("_P.pak") + ".uchinoko").decode("ascii")
            assert f"scale={scale}\n" in data and f"weapons={int(calm)}\n" in data
            assert f"seats={int(not calm)}\n" in data and f"hairCalm={int(calm)}\n" in data
            assert key in data
        assert src.read_bytes() == b"normal"
    assert archives[0].isdisjoint(archives[1])


@pytest.mark.parametrize("others", [False, True])
def test_catalog_and_variant_paths_round_trip(tmp_path, others):
    keys = [Path(p).name for p in outfit_selection.catalog()]
    group = profile("all", keys, others=others)
    result, _ = discover(tmp_path, files(group))
    assert len(result) == len(keys) == 76
    for path, (mesh, layer, mat) in group[1].items():
        route = result[path]
        assert route.pak == others
        assert (route.mesh, route.layer, route.material) == (mesh, layer, mat)
    boss = profile("boss", ["SK_Player_Female_Outfit_DesertBoss001"], layer="split", others=others)
    result, _ = discover(tmp_path, files(boss))
    assert next(iter(result.values())).layer == next(iter(boss[1].values()))[1]


@pytest.mark.parametrize("others,legacy", [(True, False), (True, True), (False, False)])
def test_numbered_pak_only_pairs_with_shared_outfit_profile(tmp_path, others, legacy):
    group = profile("outfit", [COLD], others=others, legacy=legacy)
    data = files(group)
    pak = next(name for name in data if name.endswith("_P.pak"))
    numbered = pak.removesuffix("_P.pak") + "_1_P.pak"
    # Previous unnumbered profiles and packages still work together.
    assert set(discover(tmp_path, data)[0]) == set(group[1])
    data[numbered] = data.pop(pak)
    routes, log = discover(tmp_path, data)
    if others and not legacy:
        assert set(routes) == set(group[1])
        assert next(iter(routes.values())).pak is True
    else:
        assert not routes and "profile" in log
    # Merging instead of replacing can leave a second active package.
    data[pak] = "old"
    routes, log = discover(tmp_path, data)
    assert "Duplicate" in log
    assert bool(routes) == (others and not legacy)


@pytest.mark.parametrize("reverse", [False, True])
def test_duplicates_skip_only_conflicting_outfit_and_disabling_restores_it(tmp_path, reverse):
    one, two, three = profile("One", [IRON, CLOTH]), profile("Two", [CLOTH, COLD]), profile("Three", [CLOTH])
    data = {**files(one), **files(two), **files(three)}
    if reverse:
        data = dict(reversed(list(data.items())))
    routes, log = discover(tmp_path, data)
    assert set(routes) == set(one[1]) ^ set(two[1])
    assert "Outfit conflict" in log and all(avatar_assets.namespace_for_job(x[0]) in log for x in (one, two, three))
    routes, _ = discover(tmp_path, files(one))
    assert set(routes) == set(one[1])


@pytest.mark.parametrize("error", ["missing-pak", "missing-profile", "scale", "bad-id", "source",
                                   "injection", "oversize", "invalid-version", "flags", "repeat", "bad-layer"])
def test_bad_profile_does_not_affect_others(tmp_path, error):
    good = profile("good", [CLOTH])
    bad = profile("bad", [IRON])
    data = files(bad)
    name, pak = data
    text = data[name]
    if error == "missing-pak":
        del data[pak]
    elif error == "missing-profile":
        del data[name]
    else:
        data[name] = {
            "scale": text.replace("0.8", "1000"),
            "bad-id": text.replace("id=", "id=fake"),
            "source": text.replace(IRON, "SK_Player_Anything"),
            "injection": text + "\ninjected=true\n",
            "oversize": text + "x" * 17000,
            "invalid-version": text.replace("Avatar/1", "Avatar/9"),
            "flags": text.replace("seats=1", "seats=99"),
            "repeat": text + text.splitlines()[-1] + "\n",
            "bad-layer": text.replace("default", "split"),
        }[error]
    result, _ = discover(tmp_path, {**data, **files(good)})
    assert set(result) == set(good[1])


@pytest.mark.parametrize("scale,gliders,weapons,seats", [
    (0.5, True, False, True), (1.25, False, True, False), (1, False, False, False),
    (0.8, False, False, True), (0.5, True, True, True)])
def test_switch_two_avatars_and_reattach_detached_items(tmp_path, scale, gliders, weapons, seats):
    a = profile("one", [IRON])
    b = profile("two", [CLOTH], scale, gliders, weapons, seats, "none")
    ctx = lua_context(tmp_path, {**files(a), **files(b)}, "fit")
    origin, (mesh, layer, mat) = next(iter(a[1].items()))
    other, (mesh2, _, mat2) = next(iter(b[1].items()))
    alt = ctx.table(original=other, replacement=mesh2, mat=mat2, scale=scale, gliders=gliders,
                    weapons=weapons, seats=seats)
    count = ctx.globals().exerciseFit(local_controller.controller_lua(), 0.8, True, True, origin,
                                      mesh, mat, layer, True, alt)
    assert count > 230 and ctx.globals().scans == 1
    assert "skipped:" not in "".join(ctx.globals().logs.values())


def test_legacy_or_global_cannot_run_with_shared_controller(tmp_path):
    good = files(profile("one", [IRON]))
    for legacy in ["[UE4SS]Avatar_LocalOnly_P.pak", local_install.PAK, "Other_PlayerSwap_P.pak"]:
        result, log = discover(tmp_path, {legacy: "old", **good})
        assert not result and "Disable old" in log
    assert not discover(tmp_path, {})[0]


@pytest.mark.parametrize("legacy", [False, True])
def test_shared_and_private_avatars_are_isolated_by_player_and_outfit(tmp_path, legacy):
    a = profile("both", [IRON], others=True, legacy=legacy)
    b = profile("mine", [CLOTH], 0.5, layer="none")
    ctx = lua_context(tmp_path, {**files(a), **files(b)})
    ctx.execute((ROOT / "tests/local_avatar_mock.lua").read_text(encoding="utf-8"))

    def identity(group):
        original, (mesh, layer, mat) = next(iter(group[1].items()))
        return ctx.table(original=original, mesh=mesh, mat=mat, layer=layer)

    head = next(iter(local_avatar._heads()))
    failures = ctx.globals().exerciseAudience(local_controller.controller_lua(), identity(a), identity(b), head)
    assert failures == 0 and ctx.globals().scans == 1
    assert "skipped:" not in "".join(ctx.globals().logs.values())


def test_world_entry_batches_players_and_ignores_unrelated_parts(tmp_path):
    group = profile("all", [COLD], others=True)
    ctx = lua_context(tmp_path, files(group), "join")
    original, (_, layer, material) = next(iter(group[1].items()))
    ctx.globals().exerciseJoin(local_controller.controller_lua(), original, material, layer,
                               next(iter(local_avatar._heads())))
    assert ctx.globals().scans == 1
    assert "skipped:" not in "".join(ctx.globals().logs.values())


@pytest.mark.parametrize("before,after", [
    ("others=1", "others=0"), ("others=1", "others=true"), ("others=1", ""),
    ("others=1", "others=1\nothers=1"), ("Avatar/2", "Avatar/1"), ("Avatar/2", "Avatar/3")])
def test_only_explicit_v2_profiles_can_change_other_players(tmp_path, before, after):
    saved, routes, text = profile("both", [IRON], others=True, legacy=True)
    legacy = profile("mine", [CLOTH])
    data = {**files((saved, routes, text.replace(before, after))), **files(legacy)}
    result, logs = discover(tmp_path, data)
    assert list(result) == list(legacy[1]) and "Invalid or unreadable" in logs
    assert not next(iter(result.values())).others


@pytest.mark.parametrize("before,after", [
    ("others=1", "others=0"), ("others=1", ""), ("mesh=outfit", ""),
    ("mesh=outfit", "mesh=private"), ("Avatar/3", "Avatar/2"), ("Avatar/3", "Avatar/1")])
def test_shared_pak_requires_complete_v3_profile(tmp_path, before, after):
    saved, routes, text = profile("both", [IRON], others=True)
    data = files((saved, routes, text.replace(before, after)))
    result, logs = discover(tmp_path, {**data, **files(profile("mine", [CLOTH]))})
    assert len(result) == 1 and not next(iter(result.values())).others
    assert "Invalid or unreadable" in logs
