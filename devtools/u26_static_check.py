"""Offline inspection of generated no-UE export pairs for shipcheck."""
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "pipeline" / "py"))

import parse_sk_structure
import parse_uasset_header


def collect_targets(job_dir):
    base = Path(job_dir) / "build"
    targets = []
    for folder in ("preflight_g5_tmp", "noue_mat_override", "noue_mi_override",
                   "noue_work/avatar_assets", "noue_work/sway_abp", "noue_work/variant"):
        files = {f.with_suffix("") for f in (base / folder).rglob("*")
                 if f.suffix.lower() in {".uasset", ".uexp"}}
        for f in sorted(files):
            targets.append((f.relative_to(base).as_posix(), str(f) + ".uasset",
                            str(f) + ".uexp", None, None, f.name.startswith("SK_")))
    return targets


def check_one(label, uasset, uexp, is_sk):
    ua, ue = Path(uasset), Path(uexp)
    result = dict(label=label, missing=not (ua.is_file() and ue.is_file()),
                  header_consistent=False, verify_ok=False)
    if result["missing"]:
        return result
    try:
        summary, exports = parse_uasset_header.parse_uasset_exports(str(ua))
        pos = ua.stat().st_size
        if not exports or summary["total_header_size"] != pos:
            return result
        for export in sorted(exports, key=lambda row: row["serial_offset"]):
            if export["serial_offset"] != pos or export["serial_size"] < 0:
                return result
            pos += export["serial_size"]
        result["header_consistent"] = True
        if pos + 4 != ua.stat().st_size + ue.stat().st_size:
            return result
        with ue.open("rb") as payload:
            payload.seek(-4, 2)
            if payload.read(4) != b"\xc1\x83\x2a\x9e":
                return result
        if is_sk:
            mesh = parse_sk_structure.parse_sk_structure(str(ue), str(ua))
            result.update(sk_tri_match=mesh["tri_match"], sk_vtx_match=mesh["vtx_match"])
        result["verify_ok"] = True
    except (Exception, SystemExit) as exc:
        result["error"] = str(exc)
    return result
