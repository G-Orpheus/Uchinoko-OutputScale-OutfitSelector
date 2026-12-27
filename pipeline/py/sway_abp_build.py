"""Normal KawaiiPhysics preset adapted from pandrabox/Uchinoko v2.13.0 (MIT)."""
import json
from pathlib import Path

import sway_abp_patcher
import vp_core

TEMPLATES = Path(__file__).with_name("sway_abp_templates")


def load_template_manifest():
    for path in sorted((TEMPLATES / "specs").glob("*.json")):
        spec = json.loads(path.read_text(encoding="utf-8"))
        yield {"target_abp": spec["target_abp"],
               "root_bones": [n["root_bone"] for n in spec["nodes"]]}


def patch_template_bytes(template):
    name = Path(template["target_abp"]).name
    base = TEMPLATES / "cooked" / name
    ua = base.with_suffix(".uasset")
    ue = base.with_suffix(".uexp")
    params = dict(limit_angle=0, gravity_z=0.0, radius=6, damping=0.08,
                  stiffness=0.20, wdl=0.0, wdr=0.0)
    curves = {key: [[0, 1.0], [1, 1.0]]
              for key in ("stiffness", "wdl", "wdr", "limit_angle")}
    nodes = [dict(root_bone=root, params=params, curves=curves)
             for root in template["root_bones"]]
    patched = sway_abp_patcher.patch_kawaii_physics_nodes(
        ue.read_bytes(), vp_core.read_names(str(ua)), nodes)
    return ua.read_bytes(), patched
