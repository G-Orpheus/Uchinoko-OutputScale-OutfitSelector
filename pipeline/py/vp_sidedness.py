"""Plan one atlas material plus any per-slot back faces before slots are merged."""
import json
import os


def plan(meta, force):
    """Return (two-sided MI, slots needing explicit backs). Never use both."""
    if not isinstance(force, bool):
        raise ValueError("force_two_sided は true または false で指定してください")
    slots = meta["slots"]
    if not slots:
        raise ValueError("両面表示を判定する材質スロットがありません")
    double = set()
    for name, info in slots.items():
        declared = info.get("double_sided")
        label = str(info.get("orig_name") or "").casefold()
        # An inverted, single-sided outline shell would cover the face from the front.
        outline = declared is False and ("outline" in label or "輪郭" in label)
        if declared is True or (force and not outline):
            double.add(name)
    if len(double) == len(slots):
        return True, set()
    return False, double


def for_atlas(folder, job):
    with open(os.path.join(folder, "avatar_meta.json"), encoding="utf-8-sig") as f:
        return plan(json.load(f), job.get("force_two_sided", True))


def back_face(vertices, cache, front):
    """Reverse winding and normal, keeping the tangent, UV, skin and material."""
    a, b, c, material = front
    back = []
    for index in (a, c, b):
        if index not in cache:
            v = vertices[index]
            cache[index] = len(vertices)
            vertices.append(dict(v, normal=[-x for x in v["normal"]],
                                 bitangent_sign=-v["bitangent_sign"]))
        back.append(cache[index])
    return back + [material]
