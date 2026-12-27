"""Palworld 1.1 boss outfits share the male clothing layer between TypeA and TypeB.

Both sides active: replace that one layer. One side active: redirect just its
soft class reference to an authored private layer. Never patch the original
shared layer in that case. No game table or game blueprint ships with the tool.
"""
from functools import lru_cache
import json
from pathlib import Path
import re
import struct
import uuid

import live_template as lt
import parse_uasset_header as header
import vp_matparam
import vp_refskel_extend as skel

ABP = "Blueprint/Character/Player/Imp_Cloth/"
TABLE = "DataTable/CharacteCreation/DT_CharacterCreationMeshPresetTable_Equipments"
SOURCE = "ABP_M_OldCloth001_Implimentation"
PRIVATE = "ABP_Uchinoko_Boss_Implimentation"
EXTS = (".uasset", ".uexp")
PRIVATE_PATHS = {ABP + PRIVATE + ext for ext in EXTS}


@lru_cache(maxsize=1)
def boss_ids():
    """Map logical, sex-specific animation keys to exact outfit IDs."""
    manifest = Path(__file__).with_name("noue_template_manifest.json")
    paths = json.loads(manifest.read_text(encoding="utf-8"))["optional_outfits"]
    result = {}
    for path in paths:
        m = re.fullmatch(r"SK_Player_(Female|Male)_Outfit_([A-Za-z0-9]+Boss001)",
                         Path(path).stem)
        if m:
            result[f"ABP_{m[1][0]}_{m[2]}_Implimentation"] = path[:-7]
    return result


def routes(active):
    """Return shared replacements and individual DT redirects, never both per boss."""
    keys = set(active).intersection(boss_ids())
    pairs = {key for key in keys if key.startswith("ABP_M_")
             and key.replace("ABP_M_", "ABP_F_") in keys}
    singles = keys - pairs - {key.replace("ABP_M_", "ABP_F_") for key in pairs}
    return pairs, singles


def read_table(game_pak):
    import pak_live_extract
    paths = ["Pal/Content/Pal/" + TABLE + ext for ext in EXTS]
    files = pak_live_extract.extract_files(game_pak, paths)
    return tuple(files[path] for path in paths)


def _row(names, family):
    """Match the complete pair of type->mesh and type->class maps, not a row ID
    alone. WorldTreeBoss001 also appears as a reference inside a headgear row.
    """
    def fname(s):
        return struct.pack("<II", names.index(s), 0)

    def entry(body, package, obj):
        return fname(body) + fname(package) + fname(obj) + bytes(4)

    prefix = fname("Player_Outfit_" + family) + bytes.fromhex("80 13 e4 01 00 00 00 00")
    meshes = bytearray(struct.pack("<I", 2))
    classes = bytearray(struct.pack("<II", 0, 2))
    shared = f"ABP_M_{family}_Implimentation"
    for body, gender in (("TypeA", "Female"), ("TypeB", "Male")):
        sk = f"SK_Player_{gender}_Outfit_{family}"
        meshes.extend(entry(body, f"/Game/Pal/Model/Character/Player/Outfit/{sk}/{sk}", sk))
        classes.extend(entry(body, "/Game/Pal/" + ABP + shared, shared + "_C"))
    return prefix + meshes + classes


def table_slots(table, keys):
    ua, ue = table
    h = lt._parse_header_with_offsets(ua)
    names, end = lt._read_name_table(ua, h.name_offset, h.name_count)
    export, _ = header.parse_export_entry(ua, h.export_offset)
    if (end != h.import_offset or h.export_count != 1
            or header.parse_package_summary(ua)["package_name"] != "/Game/Pal/" + TABLE
            or export["serial_offset"] != len(ua) or export["serial_size"] != len(ue) - 4
            or h.bulk_data_start_offset != len(ua) + len(ue) - 4):
        raise ValueError("Unsupported equipment table layout")
    slots = {}
    for key in sorted(keys):
        if key not in boss_ids():
            raise ValueError("Unknown boss slot: " + key)
        side, family = key.split("_")[1:3]
        row = _row(names, family)
        if ue.count(row) != 1:
            raise ValueError("Unexpected equipment animation mapping: " + family)
        # Each entry starts with the TypeA/B FName followed by the soft class.
        slots[key] = ue.index(row) + len(row) - (48 if side == "F" else 20)
    return slots


def redirect(table, slots, singles):
    """Append two names. All original indices stay valid. Change 2 FNames per slot."""
    ua, ue = table
    h = lt._parse_header_with_offsets(ua)
    extra = ["/Game/Pal/" + ABP + PRIVATE, PRIVATE + "_C"]
    if any(name.encode("ascii") in ua for name in extra):
        raise ValueError("Private animation name already in use")
    new_ua = vp_matparam._patch_uasset_for_names(
        ua, h, extra, 0, encode_name=skel.name_entry_bytes)
    nh = lt._parse_header_with_offsets(new_ua)
    names, end = lt._read_name_table(new_ua, nh.name_offset, nh.name_count)
    if (names[-2:] != extra or end != nh.import_offset
            or struct.unpack_from("<i", new_ua, nh.preload_dependency_offset_off + 4)[0]
            != nh.name_count):
        raise ValueError("Equipment name table expansion failed")
    result = bytearray(ue)
    for key in singles:
        struct.pack_into("<IIII", result, slots[key], h.name_count, 0, h.name_count + 1, 0)
    return new_ua, bytes(result)


def set_package_identity(data, h, package):
    """Assign a distinct GUID and the UE 5.1 PackageSource of the new basename."""
    key = package.rsplit("/", 1)[-1]
    guid = h.thumbnail_table_offset_off + 4
    data[guid:guid + 16] = uuid.uuid5(uuid.NAMESPACE_URL, package).bytes_le
    crc = 0xffffffff
    for ch in key.upper().encode("utf-16-le"):
        crc = ((crc << 8) & 0xffffffff) ^ skel._CRC_DEP_TABLE[((crc >> 24) ^ ch) & 255]
    struct.pack_into("<I", data, h.asset_registry_data_offset_off - 8, (~crc) & 0xffffffff)


def _rename_animation(data, key):
    """Retarget the fork's cooked template without changing its graph or FName indices."""
    package = "/Game/Pal/" + ABP + key
    data, old, _ = lt._mic_clone_patch_package_name(data, package)
    h = lt._parse_header_with_offsets(data)
    names, end = lt._read_name_table(data, h.name_offset, h.name_count)
    own = [name for name in names if SOURCE in name]
    if (old != "/Game/Pal/" + ABP + SOURCE or end != h.import_offset or
            set(own) != {old, "ExecuteUbergraph_" + SOURCE, SOURCE + "_C",
                         "Default__" + SOURCE + "_C"}):
        raise ValueError("Unexpected boss animation template")
    table = data[h.name_offset:end]
    for name in own:
        before = skel.name_entry_bytes(name)
        if table.count(before) != 1:
            raise ValueError("Unexpected animation name: " + name)
        table = table.replace(before, skel.name_entry_bytes(name.replace(SOURCE, key)))
    delta = h.name_offset + len(table) - end
    data[h.name_offset:end] = table
    lt._shift_package_offsets(data, h, delta, package_renamed=False)

    set_package_identity(data, h, package)
    if SOURCE.encode("ascii") in data:
        raise ValueError("Unresolved source animation reference")
    return bytes(data)


def _validate_animation(ua, ue, key):
    h = lt._parse_header_with_offsets(ua)
    names, end = lt._read_name_table(ua, h.name_offset, h.name_count)
    pos = h.export_offset
    sections, objects = [], set()
    for _ in range(h.export_count):
        entry, pos = header.parse_export_entry(ua, pos)
        sections.append((entry["serial_offset"], entry["serial_size"]))
        objects.add(names[entry["object_name"][0]])
    cursor = len(ua)
    for start, size in sorted(sections):
        if start != cursor:
            raise ValueError("Bad boss animation export offset")
        cursor += size
    if (end != h.import_offset or pos != h.depends_offset or key + "_C" not in objects
            or header.parse_package_summary(ua)["package_name"] != "/Game/Pal/" + ABP + key
            or cursor != h.bulk_data_start_offset or cursor != len(ua) + len(ue) - 4
            or SOURCE.encode("ascii") in ue):
        raise ValueError("Bad boss animation: " + key)


def animation(key, source_pair):
    ua, ue = source_pair
    ua = _rename_animation(ua, key)
    _validate_animation(ua, ue, key)
    return {ABP + key + ".uasset": ua, ABP + key + ".uexp": ue}


def assets(active, game_pak, source_pair):
    pairs, singles = routes(active)
    table = read_table(game_pak)
    slots = table_slots(table, set(active).intersection(boss_ids()))
    output = {}
    for key in sorted(pairs):
        output.update(animation(key, source_pair))
    if singles:
        output.update(animation(PRIVATE, source_pair))
        for ext, payload in zip(EXTS, redirect(table, slots, singles)):
            output[TABLE + ext] = payload
    return output
