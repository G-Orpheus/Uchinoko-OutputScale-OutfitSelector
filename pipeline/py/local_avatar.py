"""Build UE4SS PAKs from completed Outfit Selector jobs.

Only a shared outfit may retain its original skeletal mesh path. Materials
and clothing layers stay private even when two sexes share a vanilla layer.
Never copy global textures, head parts, equipment tables or skeletons.
"""
import hashlib
import json
from pathlib import Path
import re
import struct
import tempfile

import avatar_assets
import boss_install
import boss_sway
import live_template as lt
import outfit_selection
import outfit_sway
import parse_uasset_header as header
import vp_core
import vp_pakwrite
from vp_refskel_extend import name_entry_bytes

BASE = "/Game/Pal/"
PRIVATE = outfit_sway.BODY + "Uchinoko/"
LOCAL = PRIVATE + "Local/"
EXTS = (".uasset", ".uexp")
RUNTIME = Path(__file__).resolve().parents[1] / "ue4ss" / "UchinokoLocal.lua"


def _object(package, suffix=""):
    return package + "." + package.rsplit("/", 1)[-1] + suffix


def _read(stream, entry):
    size = entry["size"]
    if not 0 < size <= 512 * 1024 * 1024 or entry["compression"] or entry["encrypted"]:
        raise ValueError("Expected plain Uchinoko package")
    stream.seek(entry["data_offset"])
    data = stream.read(size)
    if len(data) != size:
        raise ValueError("Truncated Uchinoko package")
    try:
        boss_install.read_entry(stream, entry, data)
    except ValueError as exc:
        raise ValueError("Invalid local PAK record") from exc
    return data


def _validate(ua, ue, package, expected):
    """Check every serial span and numbered export, e.g. Iron001_v02_2."""
    h, names, imports = avatar_assets._read_tables(ua)
    if header.parse_package_summary(ua)["package_name"] != package:
        raise ValueError("Wrong package: " + package)
    pos, assets, spans = h.export_offset, [], []
    for _ in range(h.export_count):
        entry, pos = header.parse_export_entry(ua, pos)
        spans.append((entry["serial_offset"], entry["serial_size"]))
        if entry["b_is_asset"]:
            index, number = entry["object_name"]
            assets.append((names[index], number))
    cursor = len(ua)
    for start, size in sorted(spans):
        if start != cursor or size < 0:
            raise ValueError("Invalid exports: " + package)
        cursor += size
    if (len(assets) != 1 or pos != h.depends_offset or cursor != len(ua) + len(ue) - 4
            or ue[-4:] != b"\xc1\x83\x2a\x9e"):
        raise ValueError("Invalid package layout: " + package)
    name, number = assets[0]
    suffix = "_" + str(number - 1) if number else ""
    if name + suffix != expected:
        raise ValueError("Unexpected primary object: " + package)
    return h, names, imports, name, suffix


def relocate(ua, ue, source, target, material=None):
    """Keep FName indices and export payloads. Move the package and its self-name.

    The class names of animation layers stay intact under a private package.
    Mesh names receive a distinctive prefix as well as a separate package path.
    """
    layer = material is None
    suffix = "_C" if layer else ""
    h, names, imports, name, number = _validate(
        ua, ue, source, source.rsplit("/", 1)[-1] + suffix)
    if not layer:
        materials = [avatar_assets._full_import_path(names, imports, -i-1)
                     for i, imp in enumerate(imports)
                     if names[imp["class_name_idx"]] in lt._MATERIAL_CLASS_NAMES]
        if not materials or set(materials) != {material}:
            raise ValueError("Mesh does not use the avatar's private material")
        if source == target:
            # A shared mesh already points at this avatar's private material.
            return ua, ue
    data, _, _ = lt._mic_clone_patch_package_name(ua, target)
    h = lt._parse_header_with_offsets(data)
    table = data[h.name_offset:h.import_offset]
    changes = {source.removesuffix(number): target.removesuffix(number)}
    if not layer:
        changes[name] = target.rsplit("/", 1)[-1].removesuffix(number)
    for before, after in changes.items():
        raw = name_entry_bytes(before)
        if table.count(raw) != 1 or after in names:
            raise ValueError("Ambiguous package name: " + before)
        table = table.replace(raw, name_entry_bytes(after))
    delta = h.name_offset + len(table) - h.import_offset
    data[h.name_offset:h.import_offset] = table
    lt._shift_package_offsets(data, h, delta, package_renamed=False)
    boss_sway.set_package_identity(data, h, target)
    # Converted SKs can retain the donor's old end-of-export offset.
    struct.pack_into("<q", data, h.bulk_data_start_offset_off, len(data) + len(ue) - 4)
    result = bytes(data)
    _validate(result, ue, target, target.rsplit("/", 1)[-1] + suffix)
    return result, ue


def _animations(saved, outfits, entries):
    """Resolve only the layers that were actually generated, including single bosses."""
    split = set(saved.get("_repack_inputs", {}).get("boss_split", ()))
    families = {outfit_sway.family(o) for o in outfits}
    if not split <= families & boss_sway.boss_ids().keys() or boss_sway.routes(split)[0]:
        raise ValueError("Stale boss selection")
    keys = {}
    for key in sorted(families):
        if key in split:
            src = boss_sway.PRIVATE
        elif key in boss_sway.boss_ids():
            src = key.replace("ABP_F_", "ABP_M_")
        else:
            src = key
        path = boss_sway.ABP + src
        if path + ".uasset" in entries:
            keys[key] = path
        elif key in split:
            raise ValueError("Missing private boss layer")
    actual = {k for k in entries if k.startswith(boss_sway.ABP)}
    if (actual != {k + ext for k in keys.values() for ext in EXTS}
            or (actual and not outfit_sway.enabled(saved))):
        raise ValueError("Unexpected animation layout")
    return keys


def _heads():
    manifest = json.loads(Path(outfit_selection.MANIFEST).read_text(encoding="utf-8"))
    paths = manifest["project"] + manifest["vanilla"] + manifest["optional_headgear"]
    return {_object(avatar_assets.GAME_PREFIX + rel[:-7]) for rel in paths
            if rel.startswith(("Player/Head/", "Player/Hair/", "Player/HeadEquip/"))
            and Path(rel).name.startswith("SK_") and rel.endswith(".uasset")}


def lua_source(routes, *, setup="", settings=None):
    # Never interpolate avatar display names, input paths or arbitrary strings.
    def quote(path):
        if not re.fullmatch(r"/Game/Pal/[a-zA-Z0-9_/]+\.[a-zA-Z0-9_]+", path):
            raise ValueError("Invalid local asset path")
        return '"' + path + '"'

    def options(key):
        if settings is None:
            return ""
        scale, flags = settings[key]
        if (type(scale) not in (float, int) or not 0.01 <= scale <= 100
                or any(type(v) is not bool for v in flags.values())):
            raise ValueError("Invalid avatar settings")
        fit = ", ".join(f"{k}={str(flags[k]).lower()}" for k in ("gliders", "weapons", "seats"))
        scope = ", others = true, pak = true" if flags["others"] else ""
        return scope + f", fit = {{scale={scale:.10g}, {fit}}}"

    lines = ["local outfits = {"]
    for original, (mesh, layer, material) in sorted(routes.items()):
        lines.append("    [" + quote(original) + "] = { mesh = " + quote(mesh)
                     + ", material = " + quote(material)
                     + (", layer = " + quote(layer) if layer else "") + options(original) + " },")
    lines += ["}", "local headParts = {"]
    lines.extend("    [" + quote(p) + "] = true," for p in sorted(_heads()))
    lines.append("}\n")
    source = "\n".join(lines) + setup + RUNTIME.read_text(encoding="utf-8")
    if settings is None:
        return source
    header = "local fitScale = 1\n"
    for key in ("gliders", "weapons", "seats"):
        enabled = any(flags[key] for _, flags in settings.values())
        header += f"local adjust{key.title()} = {str(enabled).lower()}\n"
    return insert_alignment(source, header)


def with_alignment(lua, scale, gliders, seats, weapons=False):
    """Only an explicitly requested single-avatar export uses this extension."""
    if type(scale) not in (int, float) or not 0.01 <= scale <= 100 or scale == 1:
        raise ValueError("Expected a non-default output scale in the build record")
    header = (f"local fitScale = {scale:.10g}\n"
              f"local adjustGliders = {str(bool(gliders)).lower()}\n"
              f"local adjustWeapons = {str(bool(weapons)).lower()}\n"
              f"local adjustSeats = {str(bool(seats)).lower()}\n")
    return insert_alignment(lua, header)


def insert_alignment(lua, header):
    marker = "-- Optional visual alignment is inserted here by the MO2 exporter."
    if lua.count(marker) != 1:
        raise ValueError("Wrong local runtime version")
    fit = RUNTIME.with_name("UchinokoFit.lua").read_text(encoding="utf-8")
    return lua.replace(marker, header + fit)


def _calm_head(ua, ue, layer):
    """Modify just the five head slots on a private layer, preserving template order."""
    import sway_abp_build
    import sway_abp_patcher

    specs = {Path(spec["target_abp"]).name: spec["root_bones"]
             for spec in sway_abp_build.load_template_manifest()}
    if layer == boss_sway.PRIVATE or layer in boss_sway.boss_ids():
        layer = boss_sway.SOURCE
    roots = specs[layer]
    head = {fmt.format(1) for fmt, _ in outfit_sway.SLOTS["head"]}
    if not head.issubset(roots):
        raise ValueError("Missing head slots: " + layer)
    params = dict(damping=0.30, stiffness=0.30, wdl=0.30, wdr=0.30, limit_angle=30)
    nodes = [dict(root_bone=root, params=params if root in head else {}) for root in roots]
    _, names, _ = avatar_assets._read_tables(ua)
    return sway_abp_patcher.patch_kawaii_physics_nodes(ue, names, nodes)


def _extract(path, routes, add, *, calm_hair=False, namespace=None, shared=False):
    saved = json.loads(path.with_name("job_snapshot.json").read_text(encoding="utf-8-sig"))
    paths = avatar_assets.package_paths(saved)
    if namespace is not None and namespace != paths["namespace"]:
        raise ValueError("Avatar identity changed during export")
    # Each independently mounted avatar owns its meshes and animation layers.
    # Keep the existing direct-install and standalone ZIP paths unchanged.
    local_root = LOCAL if namespace is None else LOCAL + namespace + "/"
    outfits = outfit_selection.selected(saved)
    mount, entries = vp_core.read_pak_entries(str(path))
    if mount == vp_pakwrite.DEFAULT_MOUNT:
        entries = {outfit_sway.BODY + k: e for k, e in entries.items()}
    elif mount != outfit_sway.COMMON:
        raise ValueError("Unknown source PAK mount")
    actual = {k for k in entries if k.startswith(outfit_sway.BODY + "Player/Outfit/")}
    if actual != {outfit_sway.BODY + k + ext for k in outfits for ext in EXTS}:
        raise ValueError("PAK differs from saved outfit selection")
    layers = _animations(saved, outfits, entries)
    with path.open("rb") as stream:
        def pair(rel):
            return tuple(_read(stream, entries[rel + ext]) for ext in EXTS)

        for key in ("mi", "base", "normal", "orm"):
            package = paths[key]
            rel = package.removeprefix(BASE)
            ua, ue = pair(rel)
            _validate(ua, ue, package, package.rsplit("/", 1)[-1])
            add(rel, (ua, ue))
        private_layers = {}
        for rel in sorted(set(layers.values())):
            dest = local_root + "Layers/" + rel.rsplit("/", 1)[-1]
            ua, ue = pair(rel)
            if calm_hair:
                ue = _calm_head(ua, ue, Path(rel).name)
            add(dest, relocate(ua, ue, BASE + rel, BASE + dest))
            private_layers[rel] = _object(BASE + dest, "_C")
        for outfit in sorted(outfits):
            source = outfit_sway.BODY + outfit
            dest = source if shared else local_root + "Meshes/SK_Uchi_" + Path(outfit).name.removeprefix("SK_")
            original = _object(BASE + source)
            if original in routes:
                raise ValueError("Overlapping outfit: " + original)
            add(dest, relocate(*pair(source), BASE + source, BASE + dest, paths["mi"]))
            layer = layers.get(outfit_sway.family(outfit))
            routes[original] = (_object(BASE + dest), private_layers.get(layer),
                                _object(paths["mi"]))


def build(sources, destination, *, calm_hair=False, namespace=None, plan=None,
          shared_outfits=None, conflicts=()):
    """Produce and re-read a single PAK. Shared private layers must be identical."""
    destination = Path(destination)
    routes, files, hashes = {}, [], {}
    if not sources or destination.exists():
        raise ValueError("Expected sources and a new output path")
    if shared_outfits is not None and (plan is not None or namespace is None or len(sources) != 1):
        raise ValueError("Shared outfits require one named avatar")
    catalog = set(outfit_selection.catalog())
    suppressed = {outfit_sway.BODY + key for key in conflicts}
    with tempfile.TemporaryDirectory(dir=destination.parent) as temp:
        overrides = set()

        def add(rel, pair):
            if rel in overrides:
                # Both profiles must still claim the outfit so the controller
                # suppresses a competing private route. Leave vanilla on disk.
                if rel in suppressed:
                    return
            elif not re.fullmatch(PRIVATE + r"[a-zA-Z0-9_/]+", rel):
                raise ValueError("Refusing global override: " + rel)
            for ext, data in zip(EXTS, pair):
                key = rel + ext
                digest = hashlib.sha256(data).digest()
                if key in hashes:
                    if hashes[key] != digest:
                        raise ValueError("Private package collision: " + key)
                    continue
                hashes[key] = digest
                file = Path(temp) / str(len(files))
                file.write_bytes(data)
                files.append((str(file), key))

        def extract(path, ns, calm, shared):
            overrides.clear()
            if shared is None:
                _extract(path, routes, add, calm_hair=calm, namespace=ns)
                return
            if not shared or not set(shared) <= catalog:
                raise ValueError("Invalid shared outfit selection")
            overrides.update(outfit_sway.BODY + key for key in shared)
            before = set(routes)
            _extract(path, routes, add, calm_hair=calm, namespace=ns, shared=True)
            if routes.keys() - before != {_object(BASE + rel) for rel in overrides}:
                raise ValueError("Shared outfit selection changed during export")

        settings = None
        if plan is None:
            for path in sources:
                extract(Path(path), namespace, calm_hair, shared_outfits)
        else:
            # One managed PAK, with the same per-avatar layer isolation as MO2.
            if namespace is not None or calm_hair or [row[0] for row in plan] != list(sources):
                raise ValueError("Expected matching direct-install sources")
            settings = {}
            for path, ns, saved, labels, flags in plan:
                before = set(routes)
                extract(path, ns, flags["calm"], labels if flags["others"] else None)
                added = routes.keys() - before
                if flags["calm"] and not any(routes[key][1] for key in added):
                    raise ValueError("No compatible physics layers")
                for key in added:
                    settings[key] = (saved.get("output_scale", 1), flags)
        if calm_hair and not any(layer for _, layer, _ in routes.values()):
            raise ValueError("No compatible physics layers")
        lua = lua_source(routes, settings=settings) if namespace is None else None
        with vp_pakwrite.pending_pak(str(destination)) as pending:
            vp_pakwrite.build_pak(files, pending, mount_point=outfit_sway.COMMON)
            mount, entries = vp_core.read_pak_entries(pending)
            if mount != outfit_sway.COMMON or set(entries) != set(hashes):
                raise ValueError("Local PAK index verification failed")
            with open(pending, "rb") as stream:
                for key, entry in entries.items():
                    if hashlib.sha256(_read(stream, entry)).digest() != hashes[key]:
                        raise ValueError("Local PAK content verification failed")
    return lua, routes
