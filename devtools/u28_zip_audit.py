"""Check the runtime archive against current pipeline files without extraction."""
import argparse
import json
from pathlib import Path
import sys
import zipfile

from build_provenance import ROOT, digest, is_stub, zip_hashes


def audit(path, repo_root, out):
    checked = 0
    errors = []
    for rel, sha in zip_hashes(path).items():
        if is_stub(rel):
            errors.append("SK系スタブ " + rel)
        if not rel.startswith("pipeline/"):
            continue
        source = Path(repo_root) / rel
        if not source.is_file() or digest(source.read_bytes()) != sha:
            errors.append("内容不一致 " + rel)
        else:
            checked += 1
    if checked == 0:
        errors.append("比較件数0件")
    Path(out).write_text(json.dumps(dict(checked=checked, errors=errors),
                                    ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print("FAIL" if errors else "PASS", checked, *errors, sep="\n")
    return not errors


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("zip")
    cli.add_argument("--repo-root", type=Path, default=ROOT)
    cli.add_argument("--out", type=Path, required=True)
    args = cli.parse_args()
    try:
        return int(not audit(args.zip, args.repo_root, args.out))
    except (ValueError, OSError, zipfile.BadZipFile) as err:
        print("FAIL", err)
        return 1


if __name__ == "__main__":
    sys.exit(main())
