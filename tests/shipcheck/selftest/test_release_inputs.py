"""Negative controls using real export headers and disposable archives."""
from pathlib import Path
import shutil
import sys
from zipfile import ZipFile

import pytest

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "devtools"))
import build_provenance as provenance
import release
import u26_static_check
import u28_zip_audit


def test_real_export_and_damage(tmp_path):
    directory = tmp_path / "build/noue_work/avatar_assets"
    directory.mkdir(parents=True)
    template = ROOT / "pipeline/py/noue_master/tex_src_2048"
    ue = directory / "t00.uexp"
    shutil.copyfile(template / ue.name, ue)
    label, ua, _, _, _, sk = u26_static_check.collect_targets(tmp_path)[0]
    assert not sk
    assert u26_static_check.check_one(label, ua, ue, sk)["missing"]
    shutil.copyfile(template / "t00.uasset", ua)
    assert u26_static_check.check_one(label, ua, ue, sk)["verify_ok"]
    with ue.open("r+b") as payload:
        payload.truncate(ue.stat().st_size - 1)
    assert not u26_static_check.check_one(label, ua, ue, sk)["verify_ok"]
    Path(ua).write_bytes(b"bad")
    assert not u26_static_check.check_one(label, ua, ue, sk)["header_consistent"]


@pytest.mark.parametrize("bad_name", ["../secret", "dir/../x", "file:stream", "file.",
                                      "PIPELINE/py/VP_CORE.py", "_internal/pipeline/py/vp_core.py"])
def test_zip_rejects_ambiguous_entries(tmp_path, bad_name):
    path = tmp_path / "suspect.zip"
    with ZipFile(path, "w") as archive:
        archive.writestr("Uchinoko_for_Palworld/pipeline/py/vp_core.py", "old")
        archive.writestr("Uchinoko_for_Palworld/" + bad_name, "other")
    with pytest.raises(ValueError):
        provenance.zip_hashes(path)


def test_build_reference_must_match_exe_in_archive(tmp_path, monkeypatch):
    zip_path = tmp_path / "release.zip"
    with ZipFile(zip_path, "w") as archive:
        archive.writestr("Uchinoko_for_Palworld/Uchinoko.exe", b"fresh compiler output")
    ref = tmp_path / "reference.exe"
    stale = tmp_path / "existing.exe"
    stale.write_bytes(b"older build")
    ref.write_bytes(b"fresh compiler output")
    monkeypatch.setattr(release, "runtime_inputs", lambda: {"Uchinoko.exe": stale})
    report = release.Report(tmp_path / "report.md")
    assert not release.run_dist_smoke(zip_path, tmp_path, report)["ok"]
    assert release.run_dist_smoke(zip_path, tmp_path, report, built_exe=ref)["ok"]
    ref.write_bytes(b"changed")
    assert not release.run_dist_smoke(zip_path, tmp_path, report, built_exe=ref)["ok"]


def test_stale_lua_and_personal_file_fail(tmp_path):
    path = tmp_path / "wrong.zip"
    with ZipFile(path, "w") as archive:
        archive.writestr("Uchinoko_for_Palworld/pipeline/ue4ss/UchinokoLocal.lua", "stale")
        archive.writestr("Uchinoko_for_Palworld/mine.vrm", "not distributable")
    assert not u28_zip_audit.audit(path, ROOT, tmp_path / "audit.json")
    report = release.Report(tmp_path / "report.md")
    assert not release.run_provenance_gate(path, tmp_path, report)["ok"]
    assert not release.run_dist_smoke(path, tmp_path, report)["ok"]
    assert not release.all_green([])
    assert not release.all_green([{"name": "provenance", "ok": True, "rc": 0}])


def test_corrupt_zip_fails_closed(tmp_path):
    path = tmp_path / "broken.zip"
    path.write_bytes(b"broken")
    report = release.Report(tmp_path / "report.md")
    assert not release.all_green(release.run_zip_content_gates(path, tmp_path, report))
