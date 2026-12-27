"""MO2 exports must never install, alter the source job or leak a global PAK into local mode."""
import json
from pathlib import Path
import sys
import zipfile

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "pipeline" / "py"))
import avatar_assets
import boss_sway
import local_avatar
import local_export
import local_install
import outfit_sway
import sway_abp_build
import sway_abp_patcher
import vp_pakwrite


@pytest.fixture
def source(tmp_path):
    file = tmp_path / "private-source"
    file.write_bytes(b"source PAK data")
    pak = tmp_path / "Avatar_PlayerSwap_P.pak"
    vp_pakwrite.build_pak([(str(file), "Player/Head/example")], str(pak))
    (tmp_path / "job_snapshot.json").write_text('{"vrm_path":"never in a ZIP"}')
    return pak


def test_normal_export_keeps_the_exact_input_pak(source):
    original = source.read_bytes()
    dest = source.parent / "防具 と 髪.zip"
    local_export.export_zip(source, dest, "normal")
    with zipfile.ZipFile(dest) as z:
        name = "Content/Paks/" + source.name
        assert z.namelist() == [name] and z.read(name) == original == source.read_bytes()


@pytest.mark.parametrize("mode", ["local", "calm"])
def test_local_export_has_a_private_pair_and_setup_guide(source, mode, monkeypatch):
    def build(sources, output, *, calm_hair=False):
        assert sources == [source] and calm_hair == (mode == "calm")
        output.write_bytes(b"private assets")
        return "-- owner-only", {"one": 1}

    monkeypatch.setattr(local_avatar, "build", build)
    data = source.read_bytes()
    dest = source.parent / "[UE4SS]一般.zip"
    local_export.export_zip(source, dest, mode)
    with zipfile.ZipFile(dest) as z:
        folder = "Binaries/Win64/ue4ss/Mods/UchinokoLocal/"
        name = "[UE4SS]Avatar_LocalOnly_P.pak"
        assert set(z.namelist()) == {"Content/Paks/" + name, folder + "Scripts/main.lua",
                                     folder + "enabled.txt", folder + local_install.RECEIPT,
                                     "README_UE4SS.txt"}
        guide = z.read("README_UE4SS.txt").decode("utf-8-sig")
        assert r"Palworld\Pal\Content\Paks" + "\\" + name in guide
        script = r"Binaries\Win64\ue4ss\Mods\UchinokoLocal\Scripts\main.lua"
        assert "Palworld\\Pal\\" + script in guide
        assert "mods\\[UE4SS]Avatar_LocalOnly\\Root\\Pal\\" + script in guide
        assert "enabled.txt" in guide and local_install.RECEIPT in guide
        assert str(source.parent) not in guide and "never in a ZIP" not in guide
        assert "@MOD@" not in guide and "@PAK@" not in guide
        assert z.read("Content/Paks/" + name) == b"private assets"
        assert z.read(folder + "Scripts/main.lua") == b"-- owner-only"
        assert name in json.loads(z.read(folder + local_install.RECEIPT))
    assert source.read_bytes() == data


@pytest.mark.parametrize("scale", [0.5, 0.8, 1.25])
@pytest.mark.parametrize("mode,gliders,seats,weapons", [
    ("local", True, False, False), ("calm", False, True, False),
    ("local", False, False, True), ("calm", True, True, True),
])
def test_fit_reads_only_completed_scale_and_changes_only_lua(source, mode, gliders, seats, weapons, scale, monkeypatch):
    def build(sources, output, *, calm_hair=False):
        assert sources == [source] and calm_hair == (mode == "calm")
        output.write_bytes(b"private pak")
        routes = {"/Game/Pal/A.A": ("/Game/Pal/B.B", None, "/Game/Pal/M.M")}
        return local_avatar.lua_source(routes), routes

    monkeypatch.setattr(local_avatar, "build", build)
    opts = dict(fit_gliders=gliders, fit_seats=seats, fit_weapons=weapons)
    source.with_name("job.json").write_text('{"output_scale":1.7}')
    dest = source.with_name("fit.zip")
    with pytest.raises(ValueError, match="scale"):
        local_export.export_zip(source, dest, mode, **opts)
    source.with_name("job_snapshot.json").write_text(json.dumps({"output_scale": scale}))
    with pytest.raises(ValueError, match="UE4SS"):
        local_export.export_zip(source, dest, "normal", **opts)
    assert not dest.exists()
    local_export.export_zip(source, dest, mode, **opts)
    with zipfile.ZipFile(dest) as z:
        assert z.read("Content/Paks/[UE4SS]Avatar_LocalOnly_P.pak") == b"private pak"
        code = z.read("Binaries/Win64/ue4ss/Mods/UchinokoLocal/Scripts/main.lua").decode()
        assert f"local fitScale = {scale}\n" in code
        assert "local adjustGliders = " + str(gliders).lower() in code
        assert "local adjustWeapons = " + str(weapons).lower() in code
        assert "local adjustSeats = " + str(seats).lower() in code


def test_reject_incomplete_and_preserve_previous_zip(source, monkeypatch):
    dest = source.parent / "old.zip"
    dest.write_bytes(b"previous")
    marker = source.with_name(".noue-incomplete")
    marker.touch()
    with pytest.raises(ValueError, match="full conversion"):
        local_export.export_zip(source, dest, "normal")
    marker.unlink()
    with pytest.raises(ValueError):
        local_export.export_zip(source, source, "local")
    source.with_name("job_snapshot.json").unlink()
    with pytest.raises(ValueError, match="full conversion"):
        local_export.export_zip(source, dest, "local")
    monkeypatch.setattr(zipfile.ZipFile, "testzip", lambda self: "bad entry")
    with pytest.raises(ValueError, match="verification"):
        local_export.export_zip(source, dest, "normal")
    assert dest.read_bytes() == b"previous"


def test_no_new_physics_for_a_build_without_layers(source, monkeypatch):
    def no_layer(path, routes, add, *, calm_hair=False, namespace=None):
        routes["one"] = ("mesh", None, "mat")

    monkeypatch.setattr(local_avatar, "_extract", no_layer)
    dest = source.parent / "no.zip"
    with pytest.raises(ValueError, match="No compatible physics"):
        local_export.export_zip(source, dest, "calm")
    assert not dest.exists()


def test_calm_changes_only_five_private_head_roots_in_every_template():
    for spec in sway_abp_build.load_template_manifest():
        ua, ue = sway_abp_build.patch_template_bytes(spec)
        key = Path(spec["target_abp"]).name
        altered = local_avatar._calm_head(ua, ue, key)
        original_names = avatar_assets._read_tables(ua)[1]
        nodes = [{"root_bone": root} for root in spec["root_bones"]]
        before, after = [sway_abp_patcher.read_kawaii_physics_node_values(
            data, original_names, nodes) for data in (ue, altered)]
        changed = {b["root_bone"] for a, b in zip(before, after) if a != b}
        assert changed == {fmt.format(1) for fmt, _ in outfit_sway.SLOTS["head"]}
        for b in after:
            if b["root_bone"] in changed:
                assert b["params"]["limit_angle"] == 30
                assert b["params"]["damping"] == pytest.approx(0.30)
        if key == boss_sway.SOURCE:
            for layer in (boss_sway.PRIVATE, "ABP_M_GrassBoss001_Implimentation"):
                assets = boss_sway.animation(layer, (ua, ue))
                actual = local_avatar._calm_head(assets[boss_sway.ABP + layer + ".uasset"], ue, layer)
                assert actual == altered
