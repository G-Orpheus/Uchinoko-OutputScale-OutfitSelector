"""Generated controls for the fork's offline visual checks."""
import hashlib
import json

import numpy as np
from PIL import Image
import pytest

import pilot_visual


def test_vrm_review_cannot_be_reused_for_new_images(tmp_path):
    shot, preview = tmp_path / "x_crop.png", tmp_path / "preview.png"
    shot.write_bytes(b"shot")
    preview.write_bytes(b"view")
    review = shot.with_suffix(".review.json")
    data = {"same_avatar": True, "looks_correct": False,
            "capture_sha256": hashlib.sha256(b"shot").hexdigest(),
            "reference_sha256": hashlib.sha256(b"view").hexdigest()}
    assert pilot_visual.compare_review(shot, preview)["same_avatar"] is None
    review.write_text(json.dumps(data))
    assert pilot_visual.compare_review(shot, preview) == data
    for key, value in (("looks_correct", "false"), ("capture_sha256", "old"),
                       ("reference_sha256", "old")):
        review.write_text(json.dumps({**data, key: value}))
        assert pilot_visual.compare_review(shot, preview)["same_avatar"] is None


@pytest.mark.parametrize("color", [(200, 10, 20), (177, 9, 210)])
def test_checker_and_solid_control(tmp_path, color):
    y, x = np.indices((120, 120))
    data = np.zeros((120, 120, 3), dtype=np.uint8)
    path = tmp_path / "controls.png"
    Image.fromarray(data).save(path)
    assert pilot_visual.check_missing_material(path)["checker_present"] is None
    data[(x // 10 + y // 10) % 2 == 0] = color
    Image.fromarray(data).save(path)
    assert pilot_visual.check_missing_material(path)["checker_present"]
    data[:, :60] = color
    data[:, 60:] = 0
    Image.fromarray(data).save(path)
    assert pilot_visual.check_missing_material(path)["checker_present"] is False


def test_pilot_rejects_wrong_costume_and_missing_head(tmp_path):
    def build(name, outfit, head=True):
        a = np.zeros((170, 80, 3), dtype=np.uint8)
        a[40:110, 20:60] = outfit
        if head:
            a[10:40, 25:55] = (220, 158, 80)
        a[110:145, 20:60] = (215, 142, 90)
        p = tmp_path / name
        Image.fromarray(a).save(p)
        return p

    a = build("blue.png", (10, 44, 213))
    assert pilot_visual.compare_pilot(a, a)["looks_correct"]
    assert not pilot_visual.compare_pilot(build("red.png", (251, 10, 40)), a)["same_avatar"]
    assert not pilot_visual.compare_pilot(build("bad.png", (15, 40, 190), False), a)["looks_correct"]
