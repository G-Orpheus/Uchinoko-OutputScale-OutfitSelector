"""The localized selector still passes the same outfit IDs to the converter."""
import os
from pathlib import Path
import subprocess
import sys

import pytest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "pipeline" / "py"))
import outfit_selection


def test_outfit_dialog_labels_and_search(tmp_path):
    csc = Path(os.environ.get("WINDIR", "")) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    if os.name != "nt" or not csc.is_file():
        pytest.skip("Requires the Windows .NET Framework C# compiler")
    exe = tmp_path / "Outfits.exe"
    subprocess.run([
        str(csc), "/nologo", "/codepage:65001", "/target:exe", "/out:" + str(exe),
        "/main:DiveToPalworld.OutfitNamesCheck", "/r:System.Drawing.dll", "/r:System.Windows.Forms.dll",
        str(ROOT / "app/DiveToPalworld.cs"), str(ROOT / "tests/outfit_names_check.cs"),
    ], cwd=tmp_path, check=True, timeout=40)
    for ids in [outfit_selection.catalog(available=lambda _: False), outfit_selection.catalog()]:
        (tmp_path / "catalog.txt").write_text("\n".join(ids), encoding="utf-8")
        subprocess.run([str(exe)], cwd=tmp_path, check=True, timeout=30)
        labels = (tmp_path / "labels.tsv").read_text(encoding="utf-8").splitlines()
        assert len(labels) == len(ids) * 5
        assert [row.split("\t")[1] for row in labels if row.startswith("Ja\t")] == ids
        assert any(row.endswith("Cloth001_v02\t女性用 / 熱帯地の民族服") for row in labels)
        assert any(row.endswith("Plastic002_v04\t男性用 / 軽量ヘクソライトアーマー") for row in labels)
