"""A direction-error control for the pinned Seed-san VRM 1.0 (local files only)."""
import json
import struct

import numpy as np


def read_glb(data):
    magic, version, length, size, kind = struct.unpack_from("<4sIII4s", data)
    if (magic, version, length, kind) != (b"glTF", 2, len(data), b"JSON"):
        raise ValueError("Expected a complete GLB")
    doc = json.loads(data[20:20 + size])
    size2, kind2 = struct.unpack_from("<I4s", data, 20 + size)
    if kind2 != b"BIN\0" or size2 + size + 28 != length:
        raise ValueError("Unexpected BIN chunk")
    return doc, bytearray(data[28 + size:])


def unpack(data):
    doc, binary = read_glb(data)
    if doc["extensions"]["VRMC_vrm"]["specVersion"] != "1.0":
        raise ValueError("Expected VRM 1.0")
    return doc, binary


def floats(doc, binary, index):
    acc = doc["accessors"][index]
    sparse = acc.get("sparse")
    if sparse and "bufferView" in acc:
        raise ValueError("Unexpected mixed sparse accessor")
    ref = sparse["values"] if sparse else acc
    count = sparse["count"] if sparse else acc["count"]
    view = doc["bufferViews"][ref["bufferView"]]
    if acc["componentType"] != 5126 or "byteStride" in view:
        raise ValueError("Unexpected accessor layout")
    size = {"VEC3": 3, "VEC4": 4, "MAT4": 16}[acc["type"]]
    offset = view.get("byteOffset", 0) + ref.get("byteOffset", 0)
    return np.frombuffer(binary, "<f4", size * count, offset).reshape(-1, size)


def reverse(data):
    """Rotate the rest geometry and skeleton by pi about Y. Keep the VRM version."""
    doc, binary = unpack(data)
    if doc.get("animations"):
        raise ValueError("Expected a rest pose")
    attributes = set()
    for mesh in doc["meshes"]:
        for primitive in mesh["primitives"]:
            for attrs in [primitive["attributes"], *primitive.get("targets", [])]:
                attributes.update(attrs[k] for k in ("POSITION", "NORMAL", "TANGENT") if k in attrs)
    for i in attributes:
        array = floats(doc, binary, i)
        array[:, [0, 2]] *= -1
        acc = doc["accessors"][i]
        if "min" in acc or "max" in acc:
            # Sparse morph deltas also contain implicit zeros.
            for axis in (0, 2):
                acc["min"][axis], acc["max"][axis] = -acc["max"][axis], -acc["min"][axis]

    # glTF uses column-major inverse bind matrices. Multiply each one on
    # the right by the inverse rotation so that the bind pose stays neutral.
    for i in {skin["inverseBindMatrices"] for skin in doc["skins"]}:
        matrices = floats(doc, binary, i).reshape(-1, 4, 4)
        matrices[:, [0, 2], :] *= -1
    root = doc["extensions"]["VRMC_vrm"]["humanoid"]["humanBones"]["hips"]["node"]
    if root not in doc["scenes"][0]["nodes"]:
        raise ValueError("Expected Seed-san with root hips")
    hips = doc["nodes"][root]
    x, y, z, w = hips["rotation"]
    hips["rotation"] = [z, w, -x, -y]
    x, y, z = hips["translation"]
    hips["translation"] = [-x, y, -z]
    body = json.dumps(doc, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    body += b" " * (-len(body) % 4)
    return (struct.pack("<4sIII4s", b"glTF", 2, 28 + len(body) + len(binary), len(body), b"JSON")
            + body + struct.pack("<I4s", len(binary), b"BIN\0") + binary)


def facing(data):
    """Independent observation of forward in the world-space bone hierarchy."""
    doc, _ = unpack(data)
    nodes = doc["nodes"]
    parent = {c: i for i, n in enumerate(nodes) for c in n.get("children", [])}
    human = doc["extensions"]["VRMC_vrm"]["humanoid"]["humanBones"]

    def point(bone):
        i = human[bone]["node"]
        v = np.zeros(3)
        while i is not None:
            n = nodes[i]
            q = np.array(n.get("rotation", (0, 0, 0, 1)))
            v *= n.get("scale", (1, 1, 1))
            v += 2 * np.cross(q[:3], np.cross(q[:3], v) + q[3] * v)
            v += n.get("translation", (0, 0, 0))
            i = parent.get(i)
        return v

    return [float((point(s + "Toes") - point(s + "Foot"))[2]) for s in ("left", "right")]
