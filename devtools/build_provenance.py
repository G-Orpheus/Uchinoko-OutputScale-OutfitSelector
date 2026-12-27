"""Inventory reviewed build inputs or a staged runtime. No network or execution."""
import argparse
import hashlib
import json
from pathlib import Path
import stat
import sys
import zipfile

ROOT = Path(__file__).resolve().parents[1]
ATTESTATION = Path(__file__).with_name("runtime_attestation.json")
DOCUMENTS = {"LICENSE", "manual.md", "PRIVACY.en.md", "PRIVACY.md",
             "PROVENANCE_NOUE_ASSETS.md", "README.md", "SECURITY.md",
             "THIRD_PARTY_LICENSES.txt", "THIRD_PARTY_NOTICES.md"}
STAGE_ROOT = "Uchinoko_for_Palworld"


def load_attestation(path=ATTESTATION):
    data = json.loads(Path(path).read_text(encoding="utf-8"))
    if not isinstance(data, dict) or not data:
        raise ValueError("Missing attestation entries")
    for name, row in data.items():
        if (row["class"] not in ("first_party", "third_party") or not row["license"]
                or len(row["sha256"]) != 64):
            raise ValueError("Invalid attestation entry: " + name)
    return data


def is_stub(rel):
    f = Path(rel)
    return f.name.upper().startswith("SK_") and f.suffix.lower() in (".uasset", ".uexp")


def classify(rel, sha256, attestation):
    rel = rel.replace("\\", "/")
    if is_stub(rel):
        return "palworld_derived", "", "SK系スタブ"
    key = rel.removeprefix("assets/") if rel.startswith("assets/third_party/") else rel
    if key in attestation:
        row = attestation[key]
        if row["sha256"] != sha256:
            return "unclassified", "", "SHA256不一致"
        return row["class"], row["license"], "attestation"
    if rel in DOCUMENTS or rel == "Uchinoko.exe":
        return "first_party", "See LICENSE", "distribution"
    f = ROOT / rel
    if (rel.startswith(("pipeline/", "unity/")) and ".." not in rel.split("/")
            and f.suffix in {".cs", ".md", ".py", ".ps1", ".lua", ".ini", ".uproject", ".txt"}
            and f.is_file() and digest(f.read_bytes()) == sha256):
        return "first_party", "See LICENSE", "matches source"
    return "unclassified", "", "No matching reviewed input"


def digest(data):
    return hashlib.sha256(data).hexdigest()


def zip_hashes(path):
    """Reject ambiguous Windows destinations, even across old _internal paths."""
    files = {}
    seen = set()
    with zipfile.ZipFile(path) as archive:
        for entry in archive.infolist():
            name = entry.filename.replace("\\", "/")
            parts = name.removesuffix("/").split("/")
            if (parts[0] != STAGE_ROOT or stat.S_ISLNK(entry.external_attr >> 16)
                    or any(not p or p.endswith((" ", ".")) or ":" in p for p in parts)):
                raise ValueError("Invalid entry: " + name)
            if name.endswith("/"):
                continue
            rel = "/".join(parts[1:]).removeprefix("_internal/")
            if not rel or rel.casefold() in seen:
                raise ValueError("Duplicate or missing path: " + name)
            seen.add(rel.casefold())
            files[rel] = digest(archive.read(entry))
    if not files:
        raise ValueError("Empty ZIP")
    return files


def source_hashes(stage=None):
    root = stage or ROOT
    folders = [stage] if stage else [ROOT / d for d in ("pipeline", "unity", "third_party")]
    result = {}
    for folder in folders:
        if not folder.is_dir():
            raise ValueError("Missing input: " + str(folder))
        for f in folder.rglob("*"):
            if f.is_symlink():
                raise ValueError("Symlink: " + str(f))
            if not f.is_file() or (not stage and "__pycache__" in f.parts):
                continue
            result[f.relative_to(root).as_posix()] = digest(f.read_bytes())
    return result


def write_ledger(hashes, out, attestation=ATTESTATION):
    att = load_attestation(attestation)
    summary = dict(first_party=0, third_party=0, unclassified=0, palworld_derived=0)
    files = []
    for rel, sha in sorted(hashes.items()):
        kind, license_name, note = classify(rel, sha, att)
        summary[kind] += 1
        files.append(dict(path=rel, sha256=sha, license=license_name, note=note,
                          **{"class": kind}))
    Path(out).write_text(json.dumps(dict(files=files, summary=summary), indent=2,
                                    ensure_ascii=False) + "\n", encoding="utf-8")
    return summary


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--stage-dir", type=Path)
    cli.add_argument("--attestation", type=Path, default=ATTESTATION)
    cli.add_argument("--out", type=Path, required=True)
    cli.add_argument("--strict", action="store_true")
    cli.add_argument("--require-zero-palworld", action="store_true")
    args = cli.parse_args()
    try:
        hashes = source_hashes(args.stage_dir)
        summary = write_ledger(hashes, args.out, args.attestation)
        print(summary)
        return int(not hashes or (args.strict and summary["unclassified"] > 0)
                   or (args.require_zero_palworld and summary["palworld_derived"] > 0))
    except (ValueError, OSError, KeyError, TypeError) as err:
        print("FAIL attestation:", err, file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
