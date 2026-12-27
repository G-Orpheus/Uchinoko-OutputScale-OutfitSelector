"""Export a shared MO2 controller, one avatar, or a standalone ZIP. Never install."""
import argparse
import json
import os
from pathlib import Path
import tempfile
import zipfile

import local_controller
import local_install as install
import vp_core


def _archive(stage, files, *, compress=False):
    archive = stage / "mod.zip"
    compression = zipfile.ZIP_DEFLATED if compress else zipfile.ZIP_STORED
    with zipfile.ZipFile(archive, "x", compression=compression, compresslevel=3 if compress else None) as out:
        for name, file in files.items():
            out.write(file, name)
    with zipfile.ZipFile(archive) as check:
        if check.namelist() != list(files) or check.testzip() is not None:
            raise ValueError("ZIP verification failed")
    return archive


def export_controller(destination, *, root_builder=False):
    destination = install._regular(Path(destination))
    if destination.suffix.lower() != ".zip":
        raise ValueError("Invalid controller ZIP filename")
    with tempfile.TemporaryDirectory(dir=destination.parent) as tmp:
        stage = Path(tmp)
        files = local_controller.controller_files(stage, root_builder)
        os.replace(_archive(stage, files), destination)
    return destination


def export_zip(source, destination, mode, *, fit_gliders=False, fit_seats=False, fit_weapons=False):
    """Use only a completed build. The shared controller is exported separately."""
    source = install._regular(Path(source))
    destination = install._regular(Path(destination))
    suffix = "_PlayerSwap_P.pak"
    if not source.is_file() or not source.name.endswith(suffix):
        raise ValueError("Expected a Uchinoko PlayerSwap PAK")
    if mode not in ("normal", "local", "calm", "avatar", "avatar-calm") or destination.suffix.lower() != ".zip":
        raise ValueError("Invalid export mode or ZIP filename")
    incomplete = source.with_name(".noue-incomplete")
    snapshot = source.with_name("job_snapshot.json")
    if incomplete.exists() or (mode != "normal" and not snapshot.is_file()):
        raise ValueError("Run a full conversion before exporting")
    inputs = [source] if mode == "normal" else [source, snapshot]

    def state():
        return [(s.st_size, s.st_mtime_ns) for s in (path.stat() for path in inputs)]

    original = state()
    alignment = None
    if mode in ("avatar", "avatar-calm") or fit_gliders or fit_seats or fit_weapons:
        if mode == "normal":
            raise ValueError("Visual alignment requires UE4SS")
        saved = json.loads(snapshot.read_text(encoding="utf-8-sig"))
        alignment = (saved.get("output_scale"), fit_gliders, fit_seats, fit_weapons)
    with tempfile.TemporaryDirectory(dir=destination.parent) as tmp:
        stage = Path(tmp)
        if mode == "normal":
            _, entries = vp_core.read_pak_entries(str(source))
            if not entries:
                raise ValueError("Empty PAK")
            files = {"Content/Paks/" + source.name: source}
        elif mode in ("avatar", "avatar-calm"):
            files = local_controller.avatar_files(
                stage, source, saved, calm=mode == "avatar-calm", gliders=fit_gliders,
                weapons=fit_weapons, seats=fit_seats)
        else:
            avatar = source.name.removesuffix(suffix)
            pak_name = "[UE4SS]" + avatar + "_LocalOnly_P.pak"
            count = install._stage(stage, [source], pak_name, calm_hair=mode == "calm",
                                   alignment=alignment)
            pak, mod = stage / pak_name, stage / install.MOD
            if not count or not install._owned(pak, mod):
                raise ValueError("Invalid local-only package")
            files = {"Content/Paks/" + pak_name: pak}
            guide = Path(__file__).resolve().parents[1] / "ue4ss" / "README_UE4SS.txt"
            text = guide.read_text(encoding="utf-8-sig")
            text = text.replace("@MOD@", pak_name.removesuffix("_P.pak")).replace("@PAK@", pak_name)
            files[guide.name] = stage / guide.name
            files[guide.name].write_text(text, encoding="utf-8-sig", newline="\r\n")
            for name in (install.SCRIPT, install.ENABLED, install.RECEIPT):
                files[f"Binaries/Win64/ue4ss/Mods/{install.MOD}/{name}"] = mod / name
        archive = _archive(stage, files)
        if incomplete.exists() or state() != original:
            raise ValueError("Conversion changed during export")
        os.replace(archive, destination)
    return destination


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=["normal", "local", "calm", "avatar", "avatar-calm", "controller"])
    parser.add_argument("pak", type=Path, nargs="?")
    parser.add_argument("--root-builder", action="store_true")
    parser.add_argument("zip", type=Path)
    parser.add_argument("--fit-gliders", action="store_true")
    parser.add_argument("--fit-weapons", action="store_true")
    parser.add_argument("--fit-seats", action="store_true")
    args = parser.parse_args()
    if args.mode == "controller":
        if args.pak or args.fit_gliders or args.fit_weapons or args.fit_seats:
            parser.error("Controller does not take an avatar or fit options")
        export_controller(args.zip, root_builder=args.root_builder)
    else:
        if not args.pak or args.root_builder:
            parser.error("Expected a source PAK. --root-builder is for the controller only")
        export_zip(args.pak, args.zip, args.mode, fit_gliders=args.fit_gliders,
                   fit_seats=args.fit_seats, fit_weapons=args.fit_weapons)
