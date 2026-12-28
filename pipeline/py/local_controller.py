"""MO2 controller and per-avatar data. Never load a script from an avatar ZIP."""
from pathlib import Path

import avatar_assets
import boss_sway
import local_avatar as avatar
import local_install
import outfit_selection
import outfit_sway


def _catalog():
    """Whitelist original outfits and the only layers that can belong to them."""
    result = {}
    for outfit in outfit_selection.catalog():
        key = Path(outfit).name
        family = outfit_sway.family(outfit)
        boss = family in boss_sway.boss_ids()
        if not family or key in result:
            raise ValueError("Invalid outfit catalog: " + key)
        layers = {"none": None, "default": family.replace("ABP_F_", "ABP_M_") if boss else family}
        if boss:
            layers["split"] = boss_sway.PRIVATE
        result[key] = (avatar._object(avatar_assets.GAME_PREFIX + outfit), layers)
    return result


def controller_lua():
    lines = ["local catalog = {"]
    for key, (original, layers) in sorted(_catalog().items()):
        values = [f'{mode}="{name}"' for mode, name in layers.items() if name]
        lines.append(f'    {key} = {{original="{original}", ' + ", ".join(values) + "},")
    lines.append("}\n")
    profiles = avatar.RUNTIME.with_name("UchinokoProfiles.lua").read_text(encoding="utf-8")
    source = avatar.lua_source({}, setup="\n".join(lines) + profiles + "\n")
    return avatar.insert_alignment(source, "")


def controller_files(stage, root_builder):
    folder = ("Root/Pal/" if root_builder else "") + "Binaries/Win64/ue4ss/Mods/" + local_install.MOD + "/"
    script = stage / "main.lua"
    script.write_bytes(controller_lua().encode("utf-8"))
    enabled = stage / "enabled.txt"
    enabled.touch()
    guide = avatar.RUNTIME.with_name("README_UchinokoController.txt")
    path = stage / guide.name
    text = guide.read_text(encoding="utf-8-sig").replace("@PATH@", folder.replace("/", "\\"))
    path.write_text(text, encoding="utf-8-sig", newline="\r\n")
    return {folder + local_install.SCRIPT: script, folder + local_install.ENABLED: enabled,
            guide.name: path}


def _profile_lines(saved, routes, calm, gliders, weapons, seats, others=False):
    """Write identifiers, never arbitrary paths or executable code."""
    paths = avatar_assets.package_paths(saved)
    ns = paths["namespace"]
    scale = saved.get("output_scale")
    if scale is None and not (gliders or weapons or seats):
        scale = 1
    if (type(scale) not in (int, float) or not 0.01 <= scale <= 100
            or (scale == 1 and (gliders or weapons or seats))):
        raise ValueError("Invalid conversion scale for alignment")
    if type(others) is not bool:
        raise ValueError("Invalid audience")
    lines = ["UchinokoAvatar/3" if others else "UchinokoAvatar/1", f"id={ns}", f"scale={scale:.10g}", f"gliders={int(gliders)}",
             f"weapons={int(weapons)}", f"seats={int(seats)}", f"hairCalm={int(calm)}"]
    if others:
        lines.extend(("others=1", "mesh=outfit"))
    catalog = _catalog()
    root = avatar.BASE + avatar.LOCAL + ns + "/"
    for source, (mesh, layer, material) in sorted(routes.items()):
        key = source.rsplit(".", 1)[-1]
        original, choices = catalog[key]
        mode = next((mode for mode, name in choices.items()
                     if layer == (avatar._object(root + "Layers/" + name, "_C") if name else None)), None)
        expected = original if others else avatar._object(root + "Meshes/SK_Uchi_" + key.removeprefix("SK_"))
        if (source != original or mode is None or material != avatar._object(paths["mi"])
                or mesh != expected):
            raise ValueError("Unexpected avatar path: " + source)
        lines.append(f"outfit={key} {mode}")
    if not routes:
        raise ValueError("Missing avatar routes")
    return lines


def avatar_files(stage, source, saved, *, calm, gliders, weapons, seats, others=False, conflicts=()):
    ns = avatar_assets.namespace_for_job(saved)
    stem = "[UE4SS]Uchi_" + ns + "_LocalOnly"
    # Only v3 replaces stock outfit paths. Use UE's first numbered patch
    # above the common unnumbered _P tier, leaving private assets alone.
    pak = stage / (stem + ("_1_P.pak" if others else "_P.pak"))
    profile = stage / (stem + ".uchinoko")
    options = dict(shared_outfits=outfit_selection.selected(saved), conflicts=conflicts) if others else {}
    _, routes = avatar.build([source], pak, calm_hair=calm, namespace=ns, **options)
    lines = _profile_lines(saved, routes, calm, gliders, weapons, seats, others)
    profile.write_bytes(("\n".join(lines) + "\n").encode("ascii"))
    guide = stage / ("README_Uchinoko_" + ns + ".txt")
    text = avatar.RUNTIME.with_name("README_UchinokoAvatar.txt").read_text(encoding="utf-8-sig")
    text = text.replace("@PAK@", pak.name).replace("@PROFILE@", profile.name)
    guide.write_text(text, encoding="utf-8-sig", newline="\r\n")
    return {"Content/Paks/" + pak.name: pak, "Content/Paks/" + profile.name: profile, guide.name: guide}
