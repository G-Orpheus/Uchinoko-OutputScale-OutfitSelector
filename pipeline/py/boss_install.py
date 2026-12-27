"""Read-only install planning for standalone PAKs with individual boss slots.

Each such PAK has its own equipment table. All installed copies must contain
the same union, independent of load order. Emit one replacement UEXP and the
validated local-header offsets. The GUI only patches its temporary copies.
"""
import base64
from contextlib import redirect_stdout
import hashlib
import json
from pathlib import Path
import struct
import sys

import boss_sway as boss
import outfit_sway
import sway_abp_build
import vp_core


def read_entry(stream, entry, expected):
    """Require a plain local record in our own vp_pakwrite format."""
    offset = entry["offset"]
    digest = hashlib.sha1(expected).digest()
    head = struct.pack("<qqqI", offset, len(expected), len(expected), 0) + digest + bytes(5)
    stream.seek(offset)
    if (entry["size"] != len(expected) or entry["compression"] or entry["encrypted"]
            or entry["data_offset"] != offset + len(head) or stream.read(len(head)) != head
            or stream.read(len(expected)) != expected):
        raise ValueError("Stale or damaged boss outfit data")
    return offset, digest


def install_plan(table, mods):
    source = next(t for t in sway_abp_build.load_template_manifest()
                  if Path(t["target_abp"]).name == boss.SOURCE)
    private = boss.animation(boss.PRIVATE, sway_abp_build.patch_template_bytes(source))
    union = set()
    changes = []
    for path, keys in mods:
        if not keys or union.intersection(keys) or boss.routes(keys)[0]:
            raise ValueError("Invalid or overlapping individual boss slots")
        slots = boss.table_slots(table, keys)
        ua, ue = boss.redirect(table, slots, keys)
        mount, entries = vp_core.read_pak_entries(path)
        if mount != outfit_sway.COMMON:
            raise ValueError("Unexpected boss PAK mount")
        for key in keys:
            shared = key.replace("ABP_F_", "ABP_M_")
            opposite = key.replace("ABP_M_", "ABP_F_") if key == shared else shared
            for ext in boss.EXTS:
                if (outfit_sway.BODY + boss.boss_ids()[key] + ext not in entries
                        or outfit_sway.BODY + boss.boss_ids()[opposite] + ext in entries
                        or boss.ABP + shared + ext in entries):
                    raise ValueError("Mismatched boss selection")
        with open(path, "rb") as stream:
            for rel, expected in private.items():
                read_entry(stream, entries[rel], expected)
            read_entry(stream, entries[boss.TABLE + ".uasset"], ua)
            changes.append(read_entry(stream, entries[boss.TABLE + ".uexp"], ue))
        union.update(keys)
    slots = boss.table_slots(table, union)
    return boss.redirect(table, slots, union)[1], changes


def main(game, paths):
    mods = []
    for path in paths:
        snapshot = Path(path).with_name("job_snapshot.json")
        saved = json.loads(snapshot.read_text(encoding="utf-8-sig"))
        mods.append((path, set(saved["_repack_inputs"]["boss_split"])))
    with redirect_stdout(sys.stderr):
        data, changes = install_plan(boss.read_table(game), mods)
    print(base64.b64encode(data).decode("ascii"))
    for offset, digest in changes:
        print(offset, base64.b64encode(digest).decode("ascii"))


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2:])
