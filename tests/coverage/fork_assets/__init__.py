"""Inputs for the fork's regression tests. No downloads or editor launches on import."""
import hashlib
import json
import math
from pathlib import Path
import shutil
import subprocess
import zipfile

from PIL import Image

HERE = Path(__file__).resolve().parent
LOCK = json.loads((HERE / "sources.json").read_text(encoding="utf-8"))
UNITY_VERSION = "2022.3.22f1"
DEPENDENCIES = {
    "com.unity.formats.fbx": "4.2.1",
    "com.unity.nuget.newtonsoft-json": "3.2.1",
    "com.unity.modules.animation": "1.0.0",
    "com.unity.modules.imageconversion": "1.0.0",
    "com.unity.modules.physics": "1.0.0",
    "com.unity.modules.jsonserialize": "1.0.0",
    "com.unity.modules.audio": "1.0.0",
    "com.unity.modules.cloth": "1.0.0",
    "com.unity.modules.particlesystem": "1.0.0",
    "com.unity.modules.ui": "1.0.0",
    "com.unity.modules.uielements": "1.0.0",
    "com.unity.modules.unitywebrequest": "1.0.0",
}
SCRIPTS = ("Editor/ForkFixture.cs", "Editor/ForkCheck.cs", "ForkForeignTag.cs")


def require(condition, message):
    if not condition:
        raise ValueError(message)


def digest(path):
    hasher = hashlib.sha256()
    with Path(path).open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            hasher.update(chunk)
    return hasher.hexdigest()


def verify(path, expected):
    require(digest(path) == expected, "SHA-256 mismatch: {}".format(path))


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def check_fbx(path):
    """No log masquerading as Unity evidence: these inputs are built by Blender."""
    path = Path(path)
    folder = path.parent
    with path.open("rb") as handle:
        require(handle.read(23) == b"Kaydara FBX Binary  \x00\x1a\x00", "Not binary FBX")
    require(path.stat().st_size > 10_000, "Truncated FBX")
    human = load(folder / "humanoid.json")
    require(human["format"] == "divetopalworld-humanoid-1", "Humanoid format")
    bones = human["humanoid"]
    expected = {"Head", "Neck", "Hips", "Spine", "Chest"}
    for side in ("Left", "Right"):
        expected.update(side + part for part in ("UpperLeg", "LowerLeg", "Foot", "Toes",
                                                  "Shoulder", "UpperArm", "LowerArm", "Hand"))
        expected.update(f"{side} {digit} {segment}" for digit in ("Thumb", "Index", "Middle", "Ring", "Little")
                        for segment in ("Proximal", "Intermediate", "Distal"))
    require(bones == {name: name.replace(" ", "") for name in expected}, "Humanoid bone mismatch")
    mapping = load(folder / "material_map.json")
    require(mapping["format"] == "divetopalworld-materials-1" and mapping["fbx"] == path.name,
            "Map references another FBX")
    require(set(mapping["meshes"]) == {"Body", "Suit", "Boots", "Ribbon"}, "Mesh mismatch")
    for part, slots in mapping["meshes"].items():
        require(len(slots) == 1 and slots[0]["material_name"] == part
                and slots[0]["texture"] == part + ".png", "Material mismatch: " + part)
        with Image.open(folder / (part + ".png")) as image:
            require(image.format == "PNG" and image.size == (128, 128), "Invalid texture: " + part)
            image.load()
            if part == "Suit":
                r, _, b = image.convert("RGB").getpixel((90, 75))
                require((b > r if folder.name == "Blue" else r > b), "Swapped suits")


def accessory(project):
    width = {"Blue": "0.34", "Red": "0.43", "Posed": "0.31", "Plugin": "0.37"}[project]
    return (HERE / "accessory.yaml").read_text(encoding="utf-8").replace(
        "CASE", project).replace("WIDTH", width)


def write_project(folder, name, model, archives):
    """Author a wearable prefab. The editor builds the complete avatar on a scratch copy."""
    (folder / "ProjectSettings").mkdir(parents=True)
    (folder / "ProjectSettings/ProjectVersion.txt").write_text(
        "m_EditorVersion: " + UNITY_VERSION + "\n", encoding="utf-8")
    (folder / "scenario.txt").write_text(name, encoding="utf-8")
    assets = folder / "Assets"
    (assets / "Editor").mkdir(parents=True)
    for script in SCRIPTS:
        shutil.copyfile(HERE / Path(script).name, assets / script)
    for path in model.iterdir():
        if path.suffix in (".fbx", ".png"):
            shutil.copyfile(path, assets / path.name)
    filename = "Pilot" if name in ("Blue", "Red") else name
    (assets / (filename + ".prefab")).write_text(accessory(name), encoding="utf-8")
    packages = folder / "Packages"
    packages.mkdir()
    (packages / "manifest.json").write_text(json.dumps({"dependencies": DEPENDENCIES}, indent=2),
                                             encoding="utf-8")
    for package, archive in archives.items():
        # Only the two pinned releases, checked before extraction.
        verify(archive, LOCK["packages"][package]["sha256"])
        with zipfile.ZipFile(archive) as z:
            z.extractall(packages / package)


def check_project(prefab, project, model):
    prefab = Path(prefab)
    folder = prefab.parents[1]
    require((folder / "scenario.txt").read_text(encoding="utf-8") == project, "Wrong scenario")
    require((folder / "ProjectSettings/ProjectVersion.txt").read_text(encoding="utf-8").strip()
            == "m_EditorVersion: " + UNITY_VERSION, "Unity version mismatch")
    require(prefab.read_text(encoding="utf-8") == accessory(project), "Wrong wearable or MA component")
    for script in SCRIPTS:
        verify(folder / "Assets" / script, digest(HERE / Path(script).name))
    for file in ("Pilot.fbx", "Body.png", "Suit.png", "Boots.png", "Ribbon.png"):
        verify(folder / "Assets" / file, digest(model / file))


def check_packages(folder, downloads):
    packages = Path(folder) / "Packages"
    require(load(packages / "manifest.json")["dependencies"] == DEPENDENCIES, "Manifest mismatch")
    for name, lock in LOCK["packages"].items():
        archive = downloads / lock["file"]
        verify(archive, lock["sha256"])
        dest = packages / name
        require(load(dest / "package.json")["name"] == name, "Wrong package: " + name)
        with zipfile.ZipFile(archive) as z:
            for member in z.infolist():
                if not member.is_dir():
                    file = dest / member.filename
                    require(file.read_bytes() == z.read(member), "Changed package file: " + str(file))


def _check_arms(job, expected, label):
    for gender in ("female", "male"):
        heads = load(Path(job) / "converted" / f"chibi_bone_world_head_{gender}.json")
        for (start, end, side), target in expected.items():
            length = math.dist(heads[f"{start}_{side}"], heads[f"{end}_{side}"])
            require(abs(length - target) < 0.5,
                    f"{label} {gender} {start}_{side} length {length:.2f} cm, expected {target:.2f} cm")


def check_pilot_arms(job):
    """Fork pilot only. A displaced bind joint looks fine in a T-pose."""
    expected = {(start, end, side): length for side in ("l", "r") for start, end, length in
                (("upperarm", "lowerarm", 25.60), ("lowerarm", "hand", 22.57))}
    _check_arms(job, expected, "Pilot")


def check_vrm_arms(job, source):
    """Use the pinned VRM's bind pose, independent of the converted joint positions."""
    import numpy as np
    from .direction import read_glb

    doc, binary = read_glb(Path(source).read_bytes())
    extensions = doc["extensions"]
    if "VRM" in extensions:
        nodes = {b["bone"]: b["node"] for b in extensions["VRM"]["humanoid"]["humanBones"]}
    else:
        human = extensions["VRMC_vrm"]["humanoid"]["humanBones"]
        nodes = {name: b["node"] for name, b in human.items()}
    points = {}
    for skin in doc["skins"]:
        if "inverseBindMatrices" not in skin:
            continue
        acc = doc["accessors"][skin["inverseBindMatrices"]]
        view = doc["bufferViews"][acc["bufferView"]]
        require(acc["type"] == "MAT4" and acc["componentType"] == 5126
                and acc["count"] == len(skin["joints"]) and "sparse" not in acc
                and view.get("byteStride", 64) == 64, "Unexpected bind pose format")
        offset = view.get("byteOffset", 0) + acc.get("byteOffset", 0)
        matrices = np.frombuffer(binary, "<f4", acc["count"] * 16, offset).reshape(-1, 4, 4)
        # glTF stores matrices column-first. Invert the transposes to recover rest positions.
        for node, position in zip(skin["joints"], np.linalg.inv(matrices)[:, 3, :3]):
            require(np.allclose(points.setdefault(node, position), position), "Inconsistent binds")

    def distance(a, b):
        return math.dist(points[nodes[a]], points[nodes[b]])

    # Pelvis-to-head distance in both Palworld 1.1.1 reference skeletons, before fitting.
    scale = 51.20846 / distance("hips", "head")
    expected = {}
    for side, prefix in (("l", "left"), ("r", "right")):
        expected["upperarm", "lowerarm", side] = scale * distance(prefix + "UpperArm", prefix + "LowerArm")
        expected["lowerarm", "hand", side] = scale * distance(prefix + "LowerArm", prefix + "Hand")
    _check_arms(job, expected, "VRM")


def check_export(folder, log, scenario):
    """Check the real plugin's post-bake observation and serialized output together."""
    folder = Path(folder)
    require("D2P_EXPORT_DONE " in log and "FORK_MA_HEAD_OK" in log, "Missing MA head attachment")
    if scenario == "plugin":
        require("[PreBakeサニタイズ] 除去: ForkForeignTag" in log, "Foreign component not stripped")
    if scenario == "posed":
        require("バインド行列が不一致" in log, "Bind mismatch control did not fire")
        require("関節位置を復元: RightLowerArm" in log, "Displaced joint not restored")
    else:
        require("関節位置を復元:" not in log, "Normal joints unexpectedly changed")
    files = list(folder.glob("*.fbx"))
    require(len(files) == 1 and files[0].stat().st_size > 10_000, "Missing or ambiguous FBX")
    human = load(folder / "humanoid.json")
    require(human["d2p_flattened"] and {"Hips", "Head", "LeftFoot", "RightFoot"} <= human["humanoid"].keys(),
            "Humanoid evidence missing")
    mapping = load(folder / "material_map.json")
    require(mapping["fbx"] == files[0].name and "ForkHat" in mapping["meshes"], "Accessory not exported")
    for slots in mapping["meshes"].values():
        for slot in slots:
            name = slot["texture"]
            require(name and Path(name).name == name and (folder / name).is_file(), "Missing exported texture")


def build_avatar(prefab, project, work, editor, scratch):
    """Only execute generated sources in a fresh private project. Never open the template."""
    model = work / "models" / ("Red" if project == "Red" else "Blue")
    check_project(prefab, project, model)
    check_packages(prefab.parents[1], work / "downloads")
    archives = {name: work / "downloads" / rec["file"] for name, rec in LOCK["packages"].items()}
    write_project(scratch, project, model, archives)
    # This isolated project has no VRChat SDK. Unity ignores folders ending
    # in "~", so expose the plugin dependencies shipped in the verified NDMF release.
    packages = scratch / "Packages"
    ndmf = packages / "nadena.dev.ndmf"
    shutil.copytree(ndmf / "Dependencies~", scratch / "Assets/NDMFDependencies")
    deps = {**DEPENDENCIES, **load(ndmf / "package.json")["dependencies"]}
    (packages / "manifest.json").write_text(json.dumps({"dependencies": deps}, indent=2),
                                              encoding="utf-8")
    log = scratch / "prepare.log"
    result = subprocess.run([editor, "-batchmode", "-nographics", "-projectPath", str(scratch),
                             "-executeMethod", "ForkFixture.Build", "-quit", "-logFile", str(log)],
                            stdout=subprocess.DEVNULL, timeout=1200)
    full = scratch / "Assets/Generated" / prefab.name
    require(result.returncode == 0 and full.is_file()
            and "FORK_READY " + project in log.read_text(encoding="utf-8", errors="replace"),
            "Unity project build failed. See " + str(log))
    return full
