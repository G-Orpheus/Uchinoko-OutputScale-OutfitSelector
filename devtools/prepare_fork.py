"""Prepare pinned test inputs. Never launch Unity or touch existing user projects."""
import argparse
import json
import os
import re
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import urllib.request

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests" / "coverage"))
import matrix
import fork_assets as assets
from fork_assets import direction


def obtain(path, record, fetch):
    if path.is_file():
        assets.verify(path, record["sha256"])
        return
    if not fetch:
        raise FileNotFoundError(f"{path} is missing. See tests/coverage/SPECIMENS.md or use --fetch.")
    path.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=path.parent) as tmp:
        part = Path(tmp) / "download"
        with urllib.request.urlopen(record["url"], timeout=90) as stream, part.open("xb") as out:
            shutil.copyfileobj(stream, out)
        assets.verify(part, record["sha256"])
        part.rename(path)


def blender(script, models):
    exe = matrix.resolve_blender_exe()
    if not exe:
        raise FileNotFoundError("Blender 4.3.2 is required. See BUILD.md.")
    with tempfile.TemporaryDirectory(dir=models.parent) as tmp:
        env = {**os.environ, "BLENDER_USER_RESOURCES": tmp, "BLENDER_USER_EXTENSIONS": tmp}
        subprocess.run([exe, "--background", "--factory-startup", "--disable-autoexec",
                        "--python-exit-code", "1", "--python", str(assets.HERE / script),
                        "--", str(models)], env=env, check=True, timeout=120)


def prepare_blender_archive(work, fetch):
    # Read the production installer's pinned URL and checksum without executing it.
    script = (ROOT / "pipeline/cli/ensure_blender.ps1").read_text(encoding="utf-8-sig")
    settings = dict(re.findall(r'^[$](DownloadUrl|ExpectedSha256) = "([^"]+)"$', script, re.M))
    url = settings["DownloadUrl"]
    checksum = settings["ExpectedSha256"]
    assets.require(url.startswith("https://download.blender.org/release/") and
                   re.fullmatch("[0-9a-f]{64}", checksum), "Unexpected Blender download settings")
    filename = url.rsplit("/", 1)[-1]
    assets.require(filename == "blender-4.3.2-windows-x64.zip", "Unexpected Blender version")
    obtain(work / "downloads" / filename, {"url": url, "sha256": checksum}, fetch)


def prepare(work, fetch=False):
    work.mkdir(parents=True, exist_ok=True)
    downloads = work / "downloads"
    vrms = Path(matrix.TEST_VRM_DIR)
    for record in assets.LOCK["vrm"].values():
        obtain(vrms / record["file"], record, fetch)
    archives = {}
    for name, record in assets.LOCK["packages"].items():
        archives[name] = downloads / record["file"]
        obtain(archives[name], record, fetch)

    with tempfile.TemporaryDirectory(dir=work) as tmp:
        stage = Path(tmp)
        seed = vrms / assets.LOCK["vrm"]["vrm_seed"]["file"]
        control = work / "Seed-reversed.vrm"
        expected = direction.reverse(seed.read_bytes())
        if not control.exists():
            (stage / control.name).write_bytes(expected)
            (stage / control.name).rename(control)
        assets.require(control.read_bytes() == expected, "Changed orientation control")

        target = work / "models"
        models = target if target.exists() else stage / "models"
        if not models.exists():
            blender("make_fbx.py", models)
        for color in ("Blue", "Red"):
            assets.check_fbx(models / color / "Pilot.fbx")
        blender("check_fbx.py", models)
        if models != target:
            models.rename(target)

        dest = work / "projects"
        projects = dest if dest.exists() else stage / "projects"
        for name in matrix.FORK_CASES.values():
            folder = projects / name
            model = target / ("Red" if name == "Red" else "Blue")
            if projects != dest:
                assets.write_project(folder, name, model, archives)
            stem = name if name in ("Plugin", "Posed") else "Pilot"
            assets.check_project(folder / "Assets" / (stem + ".prefab"), name, model)
            assets.check_packages(folder, downloads)
        if projects != dest:
            projects.rename(dest)
        stamp = work / "models.sha256.json"
        current = {p.relative_to(target).as_posix(): assets.digest(p) for p in target.glob("*/*")}
        if not stamp.exists():
            (stage / stamp.name).write_text(json.dumps(current, indent=2), encoding="utf-8")
            (stage / stamp.name).rename(stamp)
        assets.require(assets.load(stamp) == current, "Generated model contents changed")
    print("Fork inputs verified:", work)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--fetch", action="store_true", help="Download missing pinned VRMs and MA/NDMF archives")
    parser.add_argument("--with-blender-zip", action="store_true",
                        help="Also verify the official Blender archive for installer tests")
    args = parser.parse_args()
    work = Path(matrix.FORK_DIR)
    if args.with_blender_zip:
        prepare_blender_archive(work, args.fetch)
    prepare(work, args.fetch)
