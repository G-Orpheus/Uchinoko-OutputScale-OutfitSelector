"""Batch MO2 shipping from completed builds. No game or writable MO2 required."""
import hashlib
import json
from pathlib import Path
import sys
import zipfile

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "pipeline" / "py"))
import avatar_assets
import local_bundle
import local_controller
import local_export
import outfit_selection
from test_local_controller import CLOTH, IRON, profile


def make_item(directory, name, key, label, scale, calm):
    saved, routes, _ = profile(name, [key], scale, gliders=scale != 1, weapons=scale != 1, seats=scale != 1)
    outfit = next(o for o in outfit_selection.catalog() if Path(o).name == key)
    saved.update(selected_outfits=[outfit], sway_intensity="normal", _built_head_sway=calm)
    build = directory / name / "build"
    build.mkdir(parents=True)
    pak = build / (name + "_PlayerSwap_P.pak")
    pak.write_bytes(name.encode())
    data = json.dumps(saved).encode("utf-8-sig")
    pak.with_name("job_snapshot.json").write_bytes(data)
    return {"pak": str(pak), "snapshot": hashlib.sha256(data).hexdigest().upper(),
            "outfits": {outfit: label}, "calm": calm, "gliders": True,
            "weapons": not calm, "seats": calm}, (avatar_assets.namespace_for_job(saved), routes)


@pytest.fixture
def builds(tmp_path, monkeypatch):
    # Stub only reading Unreal assets. Exercise real controller, profile, guide and ZIP generation.
    data = [
        make_item(tmp_path, "Alpha", IRON, "男性用 / 金属アーマー", 0.8, False),
        make_item(tmp_path, "Beta", CLOTH, "男性用 / 布の服", 0.5, True),
        make_item(tmp_path, "Gamma", IRON, "男性用 / 金属アーマー", 1.2, False),
    ]
    routes = {Path(item["pak"]): details for item, details in data}

    def build(sources, dest, *, calm_hair, namespace, shared_outfits=None, conflicts=()):
        source, = sources
        expected, mapping = routes[source]
        assert namespace == expected
        if shared_outfits:
            assert {Path(k).name for k in shared_outfits} == {k.split(".")[-1] for k in mapping}
            mapping = {k: (k, layer, mat) for k, (_, layer, mat) in mapping.items()}
        dest.write_bytes(source.read_bytes() + (b"-calm" if calm_hair else b""))
        return None, mapping

    monkeypatch.setattr(local_controller.avatar, "build", build)
    return [item for item, _ in data]


@pytest.mark.parametrize("root_builder", [True, False])
@pytest.mark.parametrize("mode", ["bundle", "avatar"])
def test_one_zip_per_selection(tmp_path, builds, mode, root_builder):
    destination = tmp_path / "一括 出力.zip"
    destination.write_bytes(b"old")
    request = dict(items=builds[:2], root_builder=root_builder, mode=mode)
    assert local_bundle.export_bundle(request, destination) == destination
    prefix = ("Root/Pal/" if root_builder else "") + "Binaries/Win64/ue4ss/Mods/UchinokoLocal/"
    with zipfile.ZipFile(destination) as z:
        assert z.testzip() is None
        assert not any(k.startswith("[UE4SS]") for k in z.namelist())
        if mode == "bundle":
            assert len(z.namelist()) == 7
            assert z.read(prefix + "Scripts/main.lua") == local_controller.controller_lua().encode()
            assert z.read(prefix + "enabled.txt") == b""
        else:
            assert len(z.namelist()) == 5
            assert not any("Binaries/" in k or k == "README_Uchinoko.txt" for k in z.namelist())
        guide = z.read(next(k for k in z.namelist() if k.startswith("README_"))).decode("utf-8-sig")
        assert all(x in guide for x in ["Alpha", "Beta", "金属アーマー", "布の服", "0.8x", "0.5x", "UE4SS"])
        assert "mods フォルダ直下" not in guide
        assert ("Requires Root Builder" in guide) == (mode == "bundle" and root_builder)
        assert ("共通制御MODは同梱済み" in guide) == (mode == "bundle")
        assert ("Avatars only" in guide) == (mode == "avatar")
        assert "Gamma" not in guide and "Conflicting outfits" not in guide
        assert "@LAYOUT@" not in guide and "@AVATARS@" not in guide
        for name in z.namelist():
            assert b"private/input/" not in z.read(name) and str(tmp_path).encode() not in z.read(name)
        for item in request["items"]:
            source = Path(item["pak"])
            ns = avatar_assets.namespace_for_job(json.loads(source.with_name("job_snapshot.json").read_bytes()))
            stem = "Content/Paks/[UE4SS]Uchi_" + ns + "_LocalOnly"
            assert z.read(stem + "_P.pak") == source.read_bytes() + (b"-calm" if item["calm"] else b"")
            text = z.read(stem + ".uchinoko").decode()
            for key in ["gliders", "weapons", "seats", "calm"]:
                assert ("hairCalm" if key == "calm" else key) + "=" + str(int(item[key])) in text
            assert ("scale=0.5" if item["calm"] else "scale=0.8") in text


def test_single_and_overlap(tmp_path, builds):
    destination = tmp_path / "select.zip"
    for selected in (builds[1:2], builds):
        local_bundle.export_bundle(dict(items=selected), destination)
        with zipfile.ZipFile(destination) as z:
            assert len(z.namelist()) == 3 + 2 * len(selected)
            guide = z.read("README_Uchinoko.txt").decode("utf-8-sig")
            assert ("金属アーマー  Alpha / Gamma" in guide) == (len(selected) == 3)


@pytest.mark.parametrize("error", ["empty", "duplicate", "snapshot", "incomplete", "missing", "flags",
                                   "outfits", "unsafe_label", "physics", "changed", "write"])
def test_no_partial_zip(tmp_path, builds, monkeypatch, error):
    destination = tmp_path / "existing.zip"
    destination.write_bytes(b"keep")
    item = builds[-1]
    pak = Path(item["pak"])
    snapshot = pak.with_name("job_snapshot.json")
    if error == "empty":
        builds.clear()
    elif error == "duplicate":
        builds.append(builds[0])
    elif error == "snapshot":
        snapshot.write_bytes(snapshot.read_bytes() + b" ")
    elif error == "incomplete":
        pak.with_name(".noue-incomplete").touch()
    elif error == "missing":
        pak.unlink()
    elif error == "flags":
        item["seats"] = "false"
    elif error == "outfits":
        item["outfits"] = builds[1]["outfits"]
    elif error == "unsafe_label":
        item["outfits"][next(iter(item["outfits"]))] = "D:\\private\\avatar.vrm"
    elif error == "physics":
        item["calm"] = True
    else:
        original = local_export._archive

        def change(*args, **kwargs):
            result = original(*args, **kwargs)
            if error == "write":
                raise OSError("out of space")
            snapshot.write_bytes(snapshot.read_bytes() + b" ")
            return result

        monkeypatch.setattr(local_export, "_archive", change)
    before = set(tmp_path.iterdir())
    with pytest.raises(OSError if error == "write" else ValueError):
        local_bundle.export_bundle(dict(items=builds), destination)
    assert destination.read_bytes() == b"keep"
    assert set(tmp_path.iterdir()) == before


@pytest.mark.parametrize("root_builder", [True, False])
def test_controller_needs_no_avatar(tmp_path, root_builder):
    dest = tmp_path / "controller.zip"
    local_bundle.export_bundle(dict(mode="controller", root_builder=root_builder, items=[]), dest)
    with zipfile.ZipFile(dest) as z:
        names = z.namelist()
        folder = ("Root/Pal/" if root_builder else "") + "Binaries/Win64/ue4ss/Mods/UchinokoLocal/"
        assert set(names) == {folder + "Scripts/main.lua", folder + "enabled.txt", "README_UchinokoController.txt"}
        assert z.read(folder + "Scripts/main.lua") == local_controller.controller_lua().encode()


def test_raw_paks_no_settings_or_legacy_snapshots_required(tmp_path, builds, monkeypatch):
    dest = tmp_path / "normal.zip"
    paths = [Path(o["pak"]) for o in builds]
    for pak in paths:
        pak.with_name("job_snapshot.json").unlink()

    def entries(path):
        return "", {"Player/Outfit/" + (CLOTH if "Beta" in path else IRON) + ".uasset": {}}

    monkeypatch.setattr(local_bundle.vp_core, "read_pak_entries", entries)
    request = dict(mode="normal", items=[dict(pak=str(path)) for path in paths[:2]])
    local_bundle.export_bundle(request, dest)
    with zipfile.ZipFile(dest) as z:
        assert {k: z.read(k) for k in z.namelist()} == {
            "Content/Paks/" + pak.name: pak.read_bytes() for pak in paths[:2]}
    previous = dest.read_bytes()
    request["items"].append(dict(pak=str(paths[-1])))
    with pytest.raises(ValueError, match="Conflicting normal outfits"):
        local_bundle.export_bundle(request, dest)
    assert dest.read_bytes() == previous


def test_avatar_only_zips_do_not_overwrite_each_other_or_controller(tmp_path, builds):
    names = set()
    for i, items in enumerate([[], builds[:1], builds[1:2]]):
        dest = tmp_path / f"mod{i}.zip"
        local_bundle.export_bundle(dict(mode="avatar" if items else "controller", items=items), dest)
        with zipfile.ZipFile(dest) as z:
            assert not names.intersection(z.namelist())
            names.update(z.namelist())


@pytest.mark.parametrize("mode", ["separate", "unknown", "controller"])
def test_reject_ambiguous_mode(tmp_path, builds, mode):
    dest = tmp_path / "existing.zip"
    dest.write_bytes(b"old")
    with pytest.raises(ValueError):
        local_bundle.export_bundle(dict(mode=mode, items=builds), dest)
    assert dest.read_bytes() == b"old"


def test_default_alignment_and_opt_in_scope_per_row(tmp_path, builds):
    items = builds[:2]
    for item in items:
        del item["gliders"], item["seats"]
    items[0]["others"] = True
    dest = tmp_path / "per-avatar.zip"
    local_bundle.export_bundle(dict(items=items), dest)
    with zipfile.ZipFile(dest) as z:
        guide = z.read("README_Uchinoko.txt").decode("utf-8-sig")
        assert "自分と他人 / Me and others" in guide and "自分だけ / Me only" in guide
        assert "others=ON" not in guide
        configs = [z.read(p).decode() for p in z.namelist() if p.endswith(".uchinoko")]
        assert len(configs) == 2
        shared = next(v for v in configs if IRON in v)
        mine = next(v for v in configs if CLOTH in v)
        assert shared.startswith("UchinokoAvatar/3\n") and "\nothers=1\nmesh=outfit\n" in shared
        assert mine.startswith("UchinokoAvatar/1\n") and "others=" not in mine
        for text in configs:
            assert "gliders=1\n" in text and "seats=1\n" in text
            ns = text.splitlines()[1].removeprefix("id=")
            stem = "Content/Paks/[UE4SS]Uchi_" + ns + "_LocalOnly"
            assert z.read(stem + ".uchinoko").decode() == text
            suffix = "_1_P.pak" if text == shared else "_P.pak"
            assert [p for p in z.namelist() if p.startswith(stem) and p.endswith(".pak")] == [stem + suffix]


@pytest.mark.parametrize("scale,enabled", [(1, False), (0.5, True), (1.25, True)])
def test_auto_alignment_uses_snapshot_not_weapon_choice(tmp_path, scale, enabled):
    item, _ = make_item(tmp_path, "User", CLOTH, "布の服", scale, False)
    del item["gliders"], item["seats"]
    item["weapons"] = False
    plan, _ = local_bundle._plan(dict(items=[item]))
    assert plan[0][-1] == dict(seats=enabled, gliders=enabled, weapons=False, others=False, calm=False)


@pytest.mark.parametrize("value", ["false", None, 0, 1, "yes"])
def test_invalid_scope_cannot_enable_others(builds, value):
    builds[0]["others"] = value
    with pytest.raises(ValueError, match="others"):
        local_bundle._plan(dict(items=builds[:1]))


def test_direct_plan_binds_settings_to_the_extracted_routes(tmp_path, monkeypatch):
    import local_avatar
    import local_install
    items, paths = [], {}
    for i, (key, scale) in enumerate([(CLOTH, 0.5), (IRON, 0.8)]):
        item, (ns, routes) = make_item(tmp_path, "A" + str(i), key, "防具", scale, bool(i))
        del item["gliders"], item["seats"]
        item["others"] = i == 1
        items.append(item)
        paths[Path(item["pak"])] = ns, routes, bool(i)

    def extract(path, routes, add, *, namespace, calm_hair, shared=False):
        ns, new, expected_calm = paths[path]
        assert ns == namespace and calm_hair == expected_calm
        assert shared == expected_calm
        if shared:
            new = {k: (k, layer, mat) for k, (_, layer, mat) in new.items()}
            add(next(iter(new)).split(".")[0].removeprefix(local_avatar.BASE), (b"mesh", b"data"))
        routes.update(new)
        add(local_avatar.PRIVATE + ns + "/Mesh", (b"header", b"body"))

    monkeypatch.setattr(local_avatar, "_extract", extract)
    plan, _ = local_bundle._plan(dict(items=items))
    stage = tmp_path / "stage"
    stage.mkdir()
    assert local_install._stage(stage, list(paths), plan=plan) == 2
    script = (stage / local_install.MOD / local_install.SCRIPT).read_text(encoding="utf-8")
    assert str(tmp_path) not in script
    ctx = pytest.importorskip("lupa.lua54").LuaRuntime()
    ctx.compile(script)
    rules = ctx.execute(script.split("local headParts")[0] + "return outfits")
    for path, (ns, routes, shared) in paths.items():
        rule = rules[next(iter(routes))]
        assert bool(rule.others) == shared and bool(rule.pak) == shared
        assert (rule.mesh == next(iter(routes))) if shared else (ns in rule.mesh)
        assert rule.fit.scale == (0.8 if shared else 0.5)
        assert rule.fit.weapons != shared and rule.fit.seats and rule.fit.gliders
