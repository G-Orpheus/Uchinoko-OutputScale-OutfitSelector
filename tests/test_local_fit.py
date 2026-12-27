"""Optional fit is bound to the private avatar, never a global equipment patch."""
from pathlib import Path
import sys

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "pipeline" / "py"))
import local_avatar
import local_controller


ROUTE = {"/Game/Pal/A.A": ("/Game/Pal/B.B", None, "/Game/Pal/M.M")}


def test_fit_requires_a_valid_conversion_scale_and_matching_template():
    lua = local_avatar.lua_source(ROUTE)
    assert "SetRelativeScale3D" not in lua and "K2_SetRelativeLocation" not in lua
    for scale in (None, True, False, 0, -1, 1, 100.01, float("nan"), float("inf"), '0.5'):
        with pytest.raises(ValueError, match="scale"):
            local_avatar.with_alignment(lua, scale, True, False)
    with pytest.raises(ValueError, match="runtime"):
        local_avatar.with_alignment("unknown", 0.5, True, False)


@pytest.mark.parametrize("scale", [0.3, 0.5, 0.8, 1.25])
@pytest.mark.parametrize("gliders,seats,weapons", [
    (True, True, False), (True, False, False), (False, True, False),
    (False, False, True), (True, True, True),
])
def test_outfit_scoped_fit_in_lua(scale, gliders, seats, weapons):
    lua = pytest.importorskip("lupa.lua54")
    ctx = lua.LuaRuntime(unpack_returned_tuples=True)
    ctx.execute("\n".join(Path(__file__).with_name(n).read_text(encoding="utf-8")
                          for n in ("local_avatar_mock.lua", "local_fit_mock.lua")))
    source = local_avatar.with_alignment(local_avatar.lua_source(ROUTE), scale, gliders, seats, weapons)
    mesh, _, mat = next(iter(ROUTE.values()))
    ticks = ctx.globals().exerciseFit(source, scale, gliders, seats, next(iter(ROUTE)),
                                      mesh, mat, None, weapons)
    assert ticks > 210


def test_no_periodic_tasks_in_direct_or_mo2_exports():
    src = local_avatar.lua_source(ROUTE)
    for runtime in (src, local_avatar.with_alignment(src, 0.8, True, True, True),
                    local_controller.controller_lua()):
        assert "LoopInGameThreadWithDelay" not in runtime
        assert "LoopAsync" not in runtime
        assert "RegisterHook" in runtime
        assert "ExecuteInGameThreadWithDelay" in runtime
