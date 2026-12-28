"""Explicit GUI apply/remove of one private PAK and the UchinokoLocal Lua mod.

Never install the loader, edit mods.txt, touch server settings or replace
unmanaged files. The normal PAK install/ledger is kept entirely separate.
"""
import hashlib
import json
import os
from pathlib import Path
import stat
import sys
import tempfile

import local_avatar

PAK = "Uchinoko_LocalOnly_P.pak"
MOD = "UchinokoLocal"
SCRIPT = "Scripts/main.lua"
RECEIPT = "uchinoko-local-v1.json"
ENABLED = "enabled.txt"


def digest(file):
    with file.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def _regular(path):
    if path.is_symlink() or (path.exists() and
            getattr(path.lstat(), "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT):
        raise ValueError("Unexpected link: " + str(path))
    return path


def _targets(paks):
    paks = Path(paks).absolute()
    if ([x.lower() for x in paks.parts[-3:]] != ["pal", "content", "paks"]
            or not (paks / "Pal-Windows.pak").is_file()):
        raise ValueError("Select Pal/Content/Paks")
    root = paks.parent.parent
    mods = root / "Binaries" / "Win64" / "ue4ss" / "Mods"
    for folder in (root, paks.parent, paks, mods.parents[2], mods.parents[1], mods.parent, mods):
        _regular(folder)
    return _regular(paks / PAK), _regular(mods / MOD)


def _owned(pak, mod):
    if not pak.exists() and not mod.exists():
        return False
    if not (pak.is_file() and mod.is_dir()):
        raise ValueError("Incomplete local install. Check " + PAK + " and " + MOD)
    if ({p.name for p in mod.iterdir()} != {"Scripts", RECEIPT, ENABLED}
            or {p.name for p in _regular(mod / "Scripts").iterdir()} != {"main.lua"}):
        raise ValueError("Unmanaged files in " + MOD)
    for name in (RECEIPT, SCRIPT, ENABLED):
        if not _regular(mod / name).is_file():
            raise ValueError("Invalid local file: " + name)
    record = json.loads((mod / RECEIPT).read_text(encoding="utf-8"))
    if record != {pak.name: digest(pak), SCRIPT: digest(mod / SCRIPT), ENABLED: digest(mod / ENABLED)}:
        raise ValueError("Modified local install. Files preserved")
    return True


def _require_loader(pak, mod):
    loader = mod.parent.parent
    dll = loader / "UE4SS.dll"
    helper = mod.parent / "shared" / "UEHelpers" / "UEHelpers.lua"
    api = dll.read_bytes() if dll.is_file() else b""
    if (not helper.is_file() or b"RegisterHook\x00" not in api
            or b"ExecuteInGameThreadWithDelay\x00" not in api):
        raise ValueError("UE4SS with RegisterHook, ExecuteInGameThreadWithDelay and UEHelpers is required")
    # Catch installations from a different copy/version of this GUI as well.
    for path in pak.parent.rglob("*.[pP][aA][kK]"):
        name = path.name.lower()
        if name.startswith("[ue4ss]") and name.endswith(("_localonly_p.pak", "_localonly_1_p.pak")):
            raise ValueError("Disable the exported local MOD first: " + path.name)
        if (name in ("uchinoko_p.pak", "divetopalworld_p.pak", "vrm2palworld_p.pak")
                or name.startswith("uchinoko_multi_") or name.endswith("_playerswap_p.pak")
                or (name == PAK.lower() and path != pak)):
            raise ValueError("Remove the global PAK first: " + path.name)


def _stage(tmp, sources, pak_name=PAK, *, calm_hair=False, alignment=None, plan=None):
    pak, mod = tmp / pak_name, tmp / MOD
    if plan is None:
        lua, routes = local_avatar.build(sources, pak, calm_hair=calm_hair)
    else:
        lua, routes = local_avatar.build(sources, pak, plan=plan)
    if alignment is not None:
        if len(sources) != 1:
            raise ValueError("Alignment requires one completed job")
        lua = local_avatar.with_alignment(lua, *alignment)
    (mod / "Scripts").mkdir(parents=True)
    (mod / SCRIPT).write_bytes(lua.encode("utf-8"))
    (mod / ENABLED).write_bytes(b"")
    (mod / RECEIPT).write_text(json.dumps({
        pak.name: digest(pak), SCRIPT: digest(mod / SCRIPT), ENABLED: digest(mod / ENABLED)
    }), encoding="utf-8")
    return len(routes)


def _swap(pak, mod, stage, replace):
    # Same-volume renames. Keep the backups outside the auto-cleaned staging
    # folder, even if permissions change during rollback.
    backup = Path(tempfile.mkdtemp(prefix="Uchinoko-backup-", dir=stage.parent))
    moved = []
    try:
        try:
            for target in (mod, pak):
                if replace:
                    target.rename(backup / target.name)
                    moved.append((backup / target.name, target))
            for target in (pak, mod):
                new = stage / target.name
                if new.exists():
                    new.rename(target)
                    moved.append((target, new))
        except BaseException:
            for current, old in reversed(moved):
                current.rename(old)
            raise
        if replace:
            old = backup / MOD
            for name in (SCRIPT, ENABLED, RECEIPT):
                (old / name).unlink()
            (old / "Scripts").rmdir()
            old.rmdir()
            (backup / PAK).unlink()
    finally:
        if not any(backup.iterdir()):
            backup.rmdir()
        else:
            print("Local install recovery folder:", backup, file=sys.stderr)


def apply_plan(paks, request):
    import local_bundle
    if not isinstance(request, dict) or request.get("mode") != "bundle":
        raise ValueError("Invalid direct-install request")
    plan, stamps = local_bundle._plan(request)
    return change(paks, [row[0] for row in plan], plan=plan, stamps=stamps)


def change(paks, sources=None, *, plan=None, stamps=None):
    """None means explicit removal. An empty list is never an uninstall."""
    pak, mod = _targets(paks)
    if sources is not None:
        _require_loader(pak, mod)
    with tempfile.TemporaryDirectory(prefix="Uchinoko-stage-", dir=pak.parent.parent.parent) as folder:
        stage = Path(folder)
        count = 0 if sources is None else _stage(stage, sources, plan=plan)
        if plan is not None:
            import local_bundle
            local_bundle.verify_sources(stamps)
        replace = _owned(pak, mod)
        if replace or sources is not None:
            _swap(pak, mod, stage, replace)
    return count


if __name__ == "__main__":
    action, folder, *paths = sys.argv[1:]
    if action == "apply" and paths:
        print(change(folder, paths))
    elif action == "apply-plan" and len(paths) == 1:
        data = _regular(Path(paths[0])).read_text(encoding="utf-8-sig")
        print(apply_plan(folder, json.loads(data)))
    elif action == "remove" and not paths:
        print(change(folder))
    else:
        raise ValueError("Expected apply <Paks> <job PAKs>, apply-plan <Paks> <JSON> or remove <Paks>")
