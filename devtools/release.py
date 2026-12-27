"""Local, read-only checks on a built runtime ZIP. Never publish or install."""
import argparse
import json
from pathlib import Path
import sys
import zipfile

import build_provenance as bp
import u28_zip_audit

sys.path.insert(0, str(bp.ROOT / "tests" / "shipcheck"))
import dll_closure_check


class Report:
    def __init__(self, path):
        self.path = Path(path)
        self.path.write_text("# Uchinoko ZIP checks\n\n", encoding="utf-8")

    def log(self, message):
        print(message)
        with self.path.open("a", encoding="utf-8") as report:
            report.write("- " + message + "\n")


def result(report, name, ok, detail):
    report.log(f"{name} {'PASS' if ok else 'FAIL'} {detail}")
    return dict(name=name, ok=ok, rc=0 if ok else 1)


def run_provenance_gate(path, out, report):
    summary = bp.write_ledger(bp.zip_hashes(path), Path(out) / "provenance.json")
    ok = not summary["unclassified"] and not summary["palworld_derived"]
    return result(report, "provenance", ok, summary)


def run_u28_zip_audit(path, out, report):
    ok = u28_zip_audit.audit(path, bp.ROOT, Path(out) / "freshness.json")
    return result(report, "u28_zip_audit", ok, "freshness.json")


def runtime_inputs():
    """Mirror build/make_dist.ps1. Compare even the GUI with the installed local build."""
    expected = {name: bp.ROOT / name for name in bp.DOCUMENTS | {"Uchinoko.exe"}}
    expected["manual.md"] = bp.ROOT / "manual/manual.md"
    excluded = {"pipeline/cli/smoke_all.ps1", "pipeline/py/test_vp_atlas.py",
                "pipeline/py/test_vp_provenance.py", "pipeline/py/devtool_make_t00_4096.py",
                "pipeline/job.example.json"}
    for folder in ("pipeline", "unity", "third_party", "assets/blender_patch"):
        for f in (bp.ROOT / folder).rglob("*"):
            if not f.is_file() or "__pycache__" in f.parts:
                continue
            rel = f.relative_to(bp.ROOT).as_posix()
            if rel.startswith(("pipeline/ue/", "pipeline/templates/")) or rel in excluded:
                continue
            expected[("assets/" if folder == "third_party" else "") + rel] = f
    return expected


def run_dist_smoke(path, out, report, *, built_exe=None):
    expected = runtime_inputs()
    if built_exe is not None:
        expected["Uchinoko.exe"] = Path(built_exe)
    hashes = bp.zip_hashes(path)
    wrong = sorted(set(expected) ^ set(hashes))
    for rel in sorted(set(expected) & set(hashes)):
        if bp.digest(expected[rel].read_bytes()) != hashes[rel]:
            wrong.append(rel)
    with zipfile.ZipFile(path) as zf:
        if any("/_internal/" in "/" + n.replace("\\", "/") for n in zf.namelist()):
            wrong.append("obsolete _internal directory")
    return result(report, "dist_smoke", not wrong, wrong or f"{len(hashes)} files (static)")


def run_dll_closure_check(path, out, report):
    data = dll_closure_check.scan_zip_closure(str(path))
    (Path(out) / "dlls.json").write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")
    return result(report, "dll_closure_check", data["ok"] and bool(data["scanned"]),
                  f"{len(data['scanned'])} scanned, {len(data['deferred'])} deferred")


def run_zip_content_gates(path, out, report, *, built_exe=None):
    gates = []
    for check in (run_provenance_gate, run_u28_zip_audit, run_dist_smoke, run_dll_closure_check):
        try:
            options = {"built_exe": built_exe} if check is run_dist_smoke and built_exe is not None else {}
            gates.append(check(path, out, report, **options))
        except (ValueError, OSError, RuntimeError, zipfile.BadZipFile) as exc:
            gates.append(result(report, check.__name__, False, exc))
    return gates


def all_green(results):
    return ({row["name"] for row in results} ==
            {"provenance", "u28_zip_audit", "dist_smoke", "dll_closure_check"}
            and all(row["ok"] and row["rc"] == 0 for row in results))


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("zip", type=Path)
    cli.add_argument("--out-dir", required=True, type=Path)
    cli.add_argument("--built-exe", type=Path, help="Copy saved by make_dist.ps1 -CheckExeOut before packing")
    args = cli.parse_args()
    args.out_dir.mkdir(parents=True, exist_ok=True)
    report = Report(args.out_dir / "report.md")
    sys.exit(int(not all_green(run_zip_content_gates(args.zip, args.out_dir, report, built_exe=args.built_exe))))
