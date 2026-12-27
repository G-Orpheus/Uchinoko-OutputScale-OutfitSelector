"""Regression cases for wrapped hair UVs and shared atlas cells."""
from pathlib import Path
import sys

import numpy as np
import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "pipeline" / "py"))
import vp_atlas as atlas


@pytest.mark.parametrize("bounds", [
    (-0.22312921, 1.09592283, 0.0, 0.99429739),
    (0.54, 1.03459907, 0.0, 0.99182612),
    (-0.05, 1.0, -0.18, 1.07),
])
def test_wrapped_faces_keep_source_pixels_across_seams(bounds):
    # A non-square texture and different values in each row expose flipped V.
    image = np.arange(7 * 9 * 4, dtype=np.uint8).reshape(7, 9, 4)
    cell = atlas.cell_transform(2, 2, 2)
    window = atlas.repeat_windows({"m12": cell}, {"m12": bounds})["m12"]
    xf = atlas.window_transform(atlas.to_blender_transform(cell), window)
    blank = np.zeros_like(image)
    pixels, _, _, size = atlas.build_atlas_image(
        [blank, blank, image, blank], cell_size=512, windows={2: window})
    assert not pixels[:size].any() and not pixels[:, size:].any()
    u0, u1, v0, v1 = bounds
    for u in np.linspace(u0, u1, 39):
        for v in np.linspace(v0, v1, 23):
            a, b = atlas.apply_transform(u, v, xf)
            assert 0 < a < 0.5 and 0 < b < 0.5
            # The finite cell can round a sample either way on a texel edge.
            if min(abs(u * 9 - round(u * 9)), abs(v * 7 - round(v * 7))) < 0.02:
                continue
            src = image[int(((1 - v) % 1) * 7), int((u % 1) * 9)]
            assert np.array_equal(pixels[int((1 - b) * 2 * size), int(a * 2 * size)], src)


def test_shared_slots_and_genders_use_one_window_per_texture():
    plan, _ = atlas.plan_avatar({"slots": {
        "body": {"texture": "body.png"},
        "hair": {"texture": "hair.png"},
        "tips": {"texture": "hair.png"},
    }})
    slots = atlas.slot_transforms(plan)
    bounds = {"body": (0, 1, 0, 1), "hair": (0, 1, 0, 1), "tips": (0.6, 1.04, 0, 1)}
    windows = atlas.repeat_windows(slots, bounds)
    assert set(windows) == {"hair", "tips"}
    assert windows["hair"] == windows["tips"]
    report = {slot: {"applied": True, "repeat_window": windows.get(slot)} for slot in slots}
    reports = {"male": report, "female": dict(report)}
    assert atlas.cell_windows(plan["body"], reports) == {1: windows["hair"]}
    reports["female"]["tips"] = {"applied": True}
    with pytest.raises(ValueError, match="一致しません"):
        atlas.cell_windows(plan["body"], reports)


def test_normal_shift_clamp_and_large_tiling_keep_existing_policy():
    bounds = {"plain": (0, 1, 0, 1), "clamp": (-0.02, 0.8, 0, 1),
              "tile": (0, 3, 0, 1), "offset": (-1, 0, 0, 1)}
    shift = atlas.face_wrap_shift(*bounds["offset"][:2])
    assert shift == 1
    bounds["offset"] = (-1 + shift, shift, 0, 1)
    slots = {slot: atlas.cell_transform(i, 2, 2) for i, slot in enumerate(bounds)}
    assert atlas.repeat_windows(slots, bounds) == {}
    image = np.arange(16, dtype=np.uint8).reshape(2, 2, 4)
    ordinary = atlas.build_atlas_image([image] * 4, cell_size=8, windows={})[0]
    expected = np.tile(atlas.resize_nearest(image, 8, 8), (2, 2, 1))
    assert np.array_equal(ordinary, expected)
    with pytest.raises(ValueError, match="非有限"):
        atlas.repeat_windows(slots, {"plain": (0, float("inf"), 0, 1)})


@pytest.mark.parametrize("mode", ["MASK", "BLEND"])
@pytest.mark.parametrize("box", [
    (0.005, 0.995, 0.01, 0.992),
    (0.0, 1.006, 0.0, 0.993),
    (-0.006, 1.007, 0.0, 0.99),
    (0.1, 0.8, 0.002, 1.0),
])
def test_transparent_edges_have_a_guard_band_shared_by_all_users_of_the_cell(mode, box):
    # The original UV domain needs room for filtering on both sides, even
    # if a small overshoot would normally be clamped. V is up in Blender.
    cell = atlas.cell_transform(0, 1, 2)
    other = atlas.cell_transform(1, 1, 2)
    transforms = {"mask": cell, "shared": cell, "opaque": other}
    bounds = {"mask": box, "shared": (0.2, 0.6, 0.3, 0.8), "opaque": (0, 1, 0, 1)}
    slots = {"mask": {"alpha_mode": mode}, "opaque": {"alpha_mode": "OPAQUE"}}
    windows = atlas.repeat_windows(transforms, bounds, slots)
    assert set(windows) == {"mask", "shared"}
    assert windows["shared"] == windows["mask"]
    xf = atlas.window_transform(atlas.to_blender_transform(cell), windows["mask"])
    clear = np.zeros((5, 7, 4), dtype=np.uint8)
    clear[:, :, :3] = 255
    dark = np.full_like(clear, [0, 0, 0, 255])
    image, _, _, size = atlas.build_atlas_image(
        [clear, dark], cell_size=512, windows={0: windows["mask"]})
    for u in box[:2]:
        for v in box[2:]:
            x, y = atlas.apply_transform(u, v, xf)
            px, py = int(x * 2 * size), int((1 - y) * size)
            assert 2 <= px < size - 2 and 2 <= py < size - 2
            assert not image[py-2:py+3, px-2:px+3, 3].any()


def test_interiors_and_large_tiling_do_not_gain_alpha_padding():
    transforms = {"inner": (0.5, 1, 0, 0), "tile": (0.5, 1, 0.5, 0)}
    slots = {key: {"alpha_mode": "MASK"} for key in transforms}
    bounds = {"inner": (0.2, 0.9, 0.02, 0.97), "tile": (0, 4, 0, 1)}
    assert atlas.repeat_windows(transforms, bounds, slots) == {}
