"""Outfit-local KawaiiPhysics. Never replace the shared skeleton."""
import json
import math
from pathlib import Path
import re
import tempfile

import boss_sway
import vp_core as core
import vp_pakwrite

COMMON = "../../../Pal/Content/Pal/"
BODY = "Model/Character/"
ABP = boss_sway.ABP
SKELETON = "Pal/Content/Pal/Model/Character/Skeleton/Human/SK_PalHuman_Skeleton"
# The roots are shared by all 20 authored ABPs. Match the native skeleton's
# parent, never reparent a global bone (other avatar PAKs may be loaded).
SLOTS = {
    "head": [("HeadEquip046_hairA_{:02d}_l", 8), ("HeadEquip046_hairA_{:02d}_r", 8),
             ("NPC_GrassBoss001_Skin001_hat_cone_{:02d}", 8),
             ("HeadEquip062_ear_{:02d}_l", 4), ("HeadEquip062_ear_{:02d}_r", 4)],
    "pelvis": [("NPC_GrassBoss001_Skin001_tail_{:02d}", 5),
               ("NPC_SnowBoss_belt_{:02d}_l", 9), ("NPC_SnowBoss_belt_{:02d}_r", 9)],
    "spine_01": [("NPC_WorldTreeBoss001_skirtD_{:02d}_l", 10)],
}


def slot_parents():
    result = {}
    for anchor, slots in SLOTS.items():
        for fmt, count in slots:
            parent = anchor
            for i in range(1, count + 1):
                name = fmt.format(i)
                result[name] = parent
                parent = name
    return result


def enabled(job):
    return job.get("sway_intensity") == "normal"


def legacy_sway_options(job, meta):
    """Old job files must not bypass the VRM SpringBone check."""
    if str(job.get("vrm_path", "")).lower().endswith(".vrm") and not meta.get("spring_roots"):
        return False, []
    hair = bool(job.get("hair_sway", False)) and not enabled(job)
    return hair, job.get("sway_cloth_bones") or []


def allocate(chains):
    """Input is (anchor, source names, UE world points, weighted names)."""
    free = {k: list(v) for k, v in SLOTS.items()}
    mapping, heads = {}, {}
    for anchor, names, points, weighted in sorted(
            chains, key=lambda c: (-len(c[3]), -len(c[1]), c[1][0])):
        if not free.get(anchor) or not weighted or mapping.keys() & set(names):
            continue
        if len(names) < 2 or not weighted.intersection(names[1:]):
            continue
        fmt, capacity = free[anchor][0]
        count = min(capacity, len(names))
        indices = [round(i * (len(names)-1) / (count-1)) for i in range(count)]
        coords = [points[i] for i in indices]
        if any(not all(map(math.isfinite, v)) for v in coords) or any(
                math.dist(a, b) < 1e-4 for a, b in zip(coords, coords[1:])):
            continue
        targets = [fmt.format(i+1) for i in range(count)]
        # Preserve the endpoints and fold long chains onto adjacent joints.
        chosen = {n: targets[round(i*(count-1)/(len(names)-1))]
                  for i, n in enumerate(names)}
        if all(chosen[n] == targets[0] for n in weighted):
            continue
        mapping.update(chosen)
        heads.update(zip(targets, coords))
        free[anchor].pop(0)
    return mapping, heads


def _body_groups(chains, meshes):
    """Find declared body springs that deform a continuous piece of fabric."""
    owner = {name: names[0] for anchor, names, _, weighted in chains
             if anchor != "head" for name in weighted}
    parents = {root: root for root in owner.values()}
    if len(parents) < 2:
        return []

    def find(root):
        while root != parents[root]:
            parents[root] = parents[parents[root]]
            root = parents[root]
        return root

    def join(a, b):
        if a and b and a != b:
            parents[find(b)] = find(a)

    for obj in meshes:
        groups = {g.index: owner[g.name] for g in obj.vertex_groups if g.name in owner}
        if len(set(groups.values())) < 2 or len(obj.data.vertices) < 2:
            continue
        # Only join roots that influence a common vertex or opposite ends
        # of a mesh edge. Sharing an object or a parent is not enough.
        vertex_roots = []
        for vertex in obj.data.vertices:
            first = None
            for weight in vertex.groups:
                root = groups.get(weight.group)
                if root and weight.weight > 0:
                    join(first, root)
                    first = first or root
            vertex_roots.append(first)
        for edge in obj.data.edges:
            a, b = edge.vertices
            join(vertex_roots[a], vertex_roots[b])
    result = {}
    for root in parents:
        result.setdefault(find(root), set()).add(root)
    return [group for group in result.values() if len(group) > 1]


def _allocate_consistent(chains, meshes):
    """If a surface only partly fits, keep its original anchor for all panels."""
    groups = _body_groups(chains, meshes)
    while True:
        mapping, heads = allocate(chains)
        partial = [g for g in groups if g.intersection(mapping) and g.difference(mapping)]
        if not partial:
            return mapping, heads
        # Reclaim these slots for other independent springs. This also
        # handles a chain that cannot be mapped due to an invalid joint.
        skip = set().union(*partial)
        print(f"[sway] kept {len(skip)} connected body chains on their anchors "
              f"({len(partial)} incomplete groups)")
        chains = [chain for chain in chains if chain[1][0] not in skip]


def bind_springs(arm, meshes, meta, targets, dz):
    """Resolve VRM spring roots after the existing fit and before weight remap."""
    weighted = set()
    for obj in meshes:
        indices = {g.group for v in obj.data.vertices for g in v.groups if g.weight > 0}
        weighted.update(g.name for g in obj.vertex_groups if g.index in indices)
    protected = set(meta["pal_map"].values())
    roots = set(meta.get("spring_roots", []))
    chains = []
    for root in sorted(roots):
        bone = arm.pose.bones.get(root)
        anchor = targets.get(root)
        if bone is None or anchor not in SLOTS:
            continue
        names, points = [], []
        while bone and bone.name not in protected and targets.get(bone.name) == anchor:
            v = arm.matrix_world @ bone.head
            names.append(bone.name)
            points.append([v.x, -v.y, v.z + dz])
            children = [b for b in bone.children if b.name not in protected and b.name not in roots]
            if len(children) != 1:
                break
            bone = children[0]
        if names:
            chains.append((anchor, names, points, weighted.intersection(names)))
    mapping, heads = _allocate_consistent(chains, meshes)
    targets.update(mapping)
    print(f"[sway] spring roots={len(roots)}, mapped={len(mapping)}, joints={len(heads)}")
    return heads


def evaluate_springs(job, arm, meshes, meta, targets, dz):
    """Assess the exact conversion plan even when the VRM physics option is off."""
    if not str(job.get("vrm_path", "")).lower().endswith(".vrm"):
        return {}, "not-vrm"
    if "spring_roots" not in meta:
        return {}, "unknown"
    if not meta["spring_roots"]:
        return {}, "empty"
    # Never modify the actual remap or add donor joints for an off-state preview.
    active = enabled(job)
    try:
        heads = bind_springs(arm, meshes, meta, targets if active else targets.copy(), dz)
    except Exception as exc:
        if active:
            raise
        print(f"[step02][WARN] Cannot check SpringBone support: {type(exc).__name__}")
        return {}, "unknown"
    parents = slot_parents()
    chains = sum(parents[name] in SLOTS for name in heads)
    return (heads if active else {}), (str(chains) if chains else "incompatible")


def read_donors(pak):
    """Verify each parent link against this user's current SK_PalHuman_Skeleton."""
    import pak_live_extract
    paths = [SKELETON + ext for ext in (".uasset", ".uexp")]
    pair = pak_live_extract.extract_files(pak, paths)
    with tempfile.TemporaryDirectory() as folder:
        ua, ue = [Path(folder) / Path(p).name for p in paths]
        ua.write_bytes(pair[paths[0]])
        ue.write_bytes(pair[paths[1]])
        bones, poses, _ = core.find_refskeleton(
            str(ue), core.read_names(str(ua)), min_bones=1000, max_bones=6000)
    allowed = slot_parents()
    result = {}
    for (name, idx), pose in zip(bones, poses):
        if name in allowed and idx >= 0 and bones[idx][0] == allowed[name]:
            result[name] = dict(name=name, parent=allowed[name], quat=pose[:4],
                                pos=pose[4:7], scale=pose[7:])
    return result


def family(asset):
    """Logical sex-specific key. Boss slots are resolved together when packing."""
    m = re.match(r"SK_Player_(Male|Female)_Outfit_([A-Za-z0-9]+)", Path(asset).name)
    if not m:
        return None
    return f"ABP_{m[1][0]}_{m[2]}_Implimentation"


def plans(job, selected):
    if not enabled(job):
        return {}
    plans_by_family = {}
    for asset in sorted(selected):
        key = family(asset)
        if not key or key in plans_by_family:
            continue
        sex = "male" if "_Male_" in asset else "female"
        path = Path(job["job_dir"]) / "converted" / f"chibi_bone_world_head_{sex}.json"
        names = set(json.loads(path.read_text(encoding="utf-8"))) & slot_parents().keys()
        if names:
            plans_by_family[key] = names
    return plans_by_family


def built_head_sway(job):
    """Record only head springs actually used by the selected outfit families."""
    if not enabled(job):
        return False
    import outfit_selection
    active = plans(job, outfit_selection.selected(job))
    roots = {fmt.format(1) for fmt, _ in SLOTS["head"]}
    return any(roots.intersection(names) for names in active.values())


def extend(ua, ue, root, names, donors):
    import vp_refskel_extend
    native = core.load_refskel(ua)
    extra = []
    for name, parent in slot_parents().items():
        if name not in names:
            continue
        if name not in donors or (name in native and native[name]["parent"] != parent):
            raise ValueError("Incompatible sway donor: " + name)
        if name not in native:
            extra.append(donors[name])
    if not extra:
        return ua, ue
    out_ua, out_ue = str(Path(root) / Path(ua).name), str(Path(root) / Path(ue).name)
    vp_refskel_extend.extend_sk_refskeleton(ua, ue, extra, out_ua, out_ue)
    return out_ua, out_ue


def rigid_dump(dump):
    """Restore original anchors on meshes without an active chain."""
    anchors = slot_parents()
    for name, parent in anchors.items():
        anchors[name] = anchors.get(parent, parent)
    vertices = []
    for vertex in dump["vertices"]:
        weights = {}
        for name, w in vertex["weights"]:
            key = anchors.get(name, name)
            weights[key] = weights.get(key, 0.0) + w
        vertices.append(dict(vertex, weights=sorted(weights.items(), key=lambda x: -x[1])))
    return dict(dump, vertices=vertices)


def animations(active, game_pak=None):
    if not active:
        return {}
    import sway_abp_build as abp
    templates = {Path(t["target_abp"]).name: t for t in abp.load_template_manifest()}
    output = {}
    bosses = set(active).intersection(boss_sway.boss_ids())
    if bosses:
        source = templates[boss_sway.SOURCE]
        for key in bosses:
            roots = {n for n in active[key] if slot_parents()[n] in SLOTS}
            if not roots or not roots.issubset(source["root_bones"]):
                raise ValueError("ABP root mismatch: " + key)
        output.update(boss_sway.assets(active, game_pak, abp.patch_template_bytes(source)))
    for key, names in active.items():
        if key in bosses:
            continue
        spec = templates[key]
        if spec["target_abp"] != "/Game/Pal/" + ABP + key:
            raise ValueError("Unexpected ABP path: " + key)
        roots = {n for n in names if slot_parents()[n] in SLOTS}
        if not roots or not roots.issubset(spec["root_bones"]):
            raise ValueError("ABP root mismatch: " + key)
        ua, ue = abp.patch_template_bytes(spec)
        output[ABP + key + ".uasset"] = ua
        output[ABP + key + ".uexp"] = ue
    return output


def pack(files, out, job, selected, work):
    active = plans(job, selected)
    if not active:
        if enabled(job):
            print("##AVATAR_WARNING## 揺れに対応する防具とボーンの組み合わせがないため、揺れなしで出力します。")
        return vp_pakwrite.build_pak(files, out)
    items = [(src, BODY + rel) for src, rel in files]
    folder = Path(work) / "sway_abp"
    folder.mkdir(exist_ok=True, parents=True)
    payloads = animations(active, job.get("paths", {}).get("palworld_pak"))
    for rel, data in payloads.items():
        path = folder / Path(rel).name
        path.write_bytes(data)
        items.append((str(path), rel))
    count = sum(n.startswith(ABP) and n.endswith(".uasset") for n in payloads)
    pairs, singles = boss_sway.routes(active)
    print(f"[sway] {count} outfit animation blueprints, boss pairs={len(pairs)}, "
          f"individually routed slots={len(singles)}, shared skeleton unchanged")
    return vp_pakwrite.build_pak(items, out, mount_point=COMMON)


def body_entries(pak):
    mount, entries = core.read_pak_entries(pak)
    if mount == COMMON:
        return {k[len(BODY):]: v for k, v in entries.items() if k.startswith(BODY)}
    return entries


def check_animations(pak, mount, paths, active, game_pak=None):
    expected = animations(active, game_pak)
    if not expected:
        return mount == vp_pakwrite.DEFAULT_MOUNT
    if mount != COMMON or {p for p in paths if not p.startswith(BODY)} != set(expected):
        return False
    _, entries = core.read_pak_entries(pak)
    with open(pak, "rb") as f:
        for rel, payload in expected.items():
            e = entries[rel]
            f.seek(e["data_offset"])
            if e["compression"] or e["size"] != len(payload) or f.read(len(payload)) != payload:
                return False
    return True
