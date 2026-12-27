"""Workbench backface culling is global, so default to preserving two-sided materials."""
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "pipeline" / "blender"))
from preview_surface import cull_outline_backs


def test_cull_only_explicitly_single_sided_outline_models():
    outline = {"orig_name": "Mt_Test_Outline", "double_sided": False}
    normal = {"orig_name": "Dress", "double_sided": False}
    assert cull_outline_backs({"slots": {"shell": outline, "mesh": normal}})
    assert cull_outline_backs({"slots": {"shell": dict(outline, orig_name="輪郭線")}})
    assert not cull_outline_backs({"slots": {"mesh": normal}})
    assert not cull_outline_backs({})
    assert not cull_outline_backs({"slots": {"unnamed": dict(normal, orig_name=None)}})
    for hair in ({"double_sided": True}, {}, {"double_sided": None}):
        assert not cull_outline_backs({"slots": {"shell": outline, "hair": hair}})
