"""Export one MO2 mod for the selected ZIP mode. Never install any files."""
import argparse
from collections import Counter, defaultdict
import hashlib
import json
import os
from pathlib import Path
import tempfile

import avatar_assets
import local_controller
import local_export
import local_install
import outfit_selection
import vp_core


def _flag(obj, key):
    value = obj.get(key, False)
    if type(value) is not bool:
        raise ValueError("Invalid option: " + key)
    return value


def _state(path):
    info = path.stat()
    return info.st_size, info.st_mtime_ns


def _sources(request):
    items = request["items"]
    if not isinstance(items, list) or not items:
        raise ValueError("Check at least one avatar")
    for item in items:
        pak = local_install._regular(Path(item["pak"]))
        if (not pak.name.endswith("_PlayerSwap_P.pak") or not pak.is_file()
                or pak.with_name(".noue-incomplete").exists()):
            raise ValueError("Run a full conversion before exporting: " + pak.name)
        yield item, pak


def _normal_files(request):
    """Keep legacy PAK-only builds usable even without a snapshot."""
    files, stamps, names, targets = {}, {}, set(), set()
    for _, pak in _sources(request):
        if pak.name.casefold() in names:
            raise ValueError("Duplicate PAK name: " + pak.name)
        names.add(pak.name.casefold())
        stamps[pak] = _state(pak)
        _, entries = vp_core.read_pak_entries(str(pak))
        if not entries:
            raise ValueError("Empty PAK: " + pak.name)
        outfits = {Path(k).name.casefold() for k in entries
                   if "player/outfit/" in k.casefold() and k.casefold().endswith(".uasset")}
        if targets.intersection(outfits):
            raise ValueError("Conflicting normal outfits: " + pak.name)
        targets.update(outfits)
        files["Content/Paks/" + pak.name] = pak
    return files, stamps


def _plan(request):
    seen, plan, stamps = set(), [], {}
    for item, pak in _sources(request):
        snapshot = local_install._regular(pak.with_name("job_snapshot.json"))
        if not snapshot.is_file():
            raise ValueError("Run a full conversion before exporting: " + pak.name)
        stamps[pak], stamps[snapshot] = _state(pak), _state(snapshot)
        data = snapshot.read_bytes()
        if hashlib.sha256(data).hexdigest() != item["snapshot"].lower():
            raise ValueError("Build changed while editing options: " + pak.name)
        saved = json.loads(data.decode("utf-8-sig"))
        ns = avatar_assets.namespace_for_job(saved)
        if ns in seen:
            raise ValueError("Duplicate avatar: " + ns)
        seen.add(ns)
        labels = item["outfits"]
        if (not isinstance(labels, dict) or not saved.get("selected_outfits")
                or set(labels) != outfit_selection.selected(saved)
                or any(not isinstance(label, str) or not label or not label.replace("　", " ").isprintable()
                       or "\\" in label or ":" in label for label in labels.values())):
            raise ValueError("Invalid build outfit list: " + pak.name)
        flags = {k: _flag(item, k) for k in ("calm", "gliders", "weapons", "seats", "others")}
        # New requests omit these two controls. Honour explicit legacy exports.
        scale = saved.get("output_scale")
        for key in ("gliders", "seats"):
            if key not in item:
                flags[key] = type(scale) in (float, int) and 0.01 <= scale <= 100 and scale != 1
        if flags["calm"] and (saved.get("sway_intensity") != "normal"
                              or not saved.get("_built_head_sway", True)):
            raise ValueError("No compatible physics layers: " + pak.name)
        plan.append((pak, ns, saved, labels, flags))
    return plan, stamps


def _instructions(plan, root_builder, with_controller):
    guide = Path(__file__).resolve().parents[1] / "ue4ss" / "README_UchinokoBundle.txt"
    text = guide.read_text(encoding="utf-8-sig")
    if with_controller:
        layout = ("共通制御MODは同梱済みです。ほかの共通制御MODを無効にしてください。\n"
                  "The controller is included. Disable any duplicate controller.")
        if root_builder:
            layout += "\nMO2 + Root Builder 用です。Root\\Pal\\Binaries は配置済みです。Root を残します。"
            layout += "\nRequires Root Builder. Keep the Root folder in place."
        else:
            layout += "\n通常配置用です。手動なら Binaries と Content を Palworld\\Pal に入れます。"
            layout += "\nStandard layout. For manual installation, put Binaries and Content in Palworld\\Pal."
    else:
        layout = ("アバターの追加用です。共通制御MODは別途1つだけ有効にしてください。\n"
                  "手動なら Content を Palworld\\Pal に入れます。\n"
                  "Avatars only. Enable one shared controller separately. For manual installation, put Content in Palworld\\Pal.")
    rows, owners = [], defaultdict(list)
    for pak, ns, saved, labels, flags in plan:
        name = pak.name.removesuffix("_PlayerSwap_P.pak")
        rows.append(name + "  (" + ns + ")")
        rows.append("  " + ("自分と他人 / Me and others" if flags["others"] else "自分だけ / Me only"))
        state = ["{}={}".format(k, "ON" if value else "OFF")
                 for k, value in flags.items() if k != "others"]
        rows.append("  " + str(saved.get("output_scale") or 1) + "x  " + "  ".join(state))
        for outfit, label in sorted(labels.items()):
            rows.append("  " + label)
            owners[outfit].append((name, label))
        rows.append("")
    overlaps = [values[0][1] + "  " + " / ".join(name for name, _ in values)
                for values in owners.values() if len(values) > 1]
    if overlaps:
        rows.append("防具の重複 / Conflicting outfits")
        rows.append("同時に有効にすると、以下の防具は元の姿になります。")
        rows.append("Conflicting outfits keep their original appearance.")
        rows.extend(overlaps)
    return text.replace("@LAYOUT@", layout).replace("@AVATARS@", "\n".join(rows))


def _local_files(stage, request, with_controller, root_builder):
    plan, stamps = _plan(request)
    files, seen = {}, set()

    def add(entries):
        for name, path in entries.items():
            # One guide for the whole ZIP, including the list of checked outfits.
            if name.startswith("README_"):
                continue
            if name.casefold() in seen:
                raise ValueError("Overlapping files: " + name)
            seen.add(name.casefold())
            files[name] = path

    if with_controller:
        add(local_controller.controller_files(stage, root_builder))
    counts = Counter(key for _, _, _, labels, _ in plan for key in labels)
    conflicts = {key for key, count in counts.items() if count > 1}
    for pak, _, saved, _, flags in plan:
        add(local_controller.avatar_files(stage, pak, saved, conflicts=conflicts, **flags))
    # Add-ons should not replace the base mod's install guide or another add-on's guide.
    guide = stage / ("README_Uchinoko.txt" if with_controller else "README_Uchinoko_" + plan[0][1] + ".txt")
    guide.write_text(_instructions(plan, root_builder, with_controller), encoding="utf-8-sig", newline="\r\n")
    files[guide.name] = guide
    return files, stamps


def verify_sources(stamps):
    if any(path.with_name(".noue-incomplete").exists() or _state(path) != stamp
           for path, stamp in stamps.items()):
        raise ValueError("Conversion changed during export")


def export_bundle(request, destination):
    destination = local_install._regular(Path(destination))
    if destination.suffix.lower() != ".zip":
        raise ValueError("Expected ZIP destination")
    mode = request.get("mode", "bundle")
    if mode not in ("bundle", "avatar", "controller", "normal") or _flag(request, "separate"):
        raise ValueError("Unsupported ZIP mode")
    root_builder = _flag(request, "root_builder")
    if mode == "controller":
        if request.get("items"):
            raise ValueError("Unexpected avatars for a controller-only ZIP")
        return local_export.export_controller(destination, root_builder=root_builder)
    with tempfile.TemporaryDirectory(dir=destination.parent) as tmp:
        stage = Path(tmp)
        if mode == "normal":
            files, stamps = _normal_files(request)
        else:
            files, stamps = _local_files(stage, request, mode == "bundle", root_builder)
        archive = local_export._archive(stage, files, compress=True)
        verify_sources(stamps)
        os.replace(archive, destination)
    return destination


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("request", type=Path)
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    export_bundle(json.loads(args.request.read_text(encoding="utf-8-sig")), args.destination)
