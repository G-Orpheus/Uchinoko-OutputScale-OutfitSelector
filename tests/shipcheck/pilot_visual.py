"""Offline visual gates for the fork.

Only use these masks on the known Pilot colour layout. Other avatars keep
the normal screenshot review path. No game images leave the machine.
"""
import hashlib
import json
from pathlib import Path

import numpy as np
from PIL import Image


def _rgb(path):
    with Image.open(path) as source:
        return np.asarray(source.convert("RGB"), dtype=np.int16)


def check_missing_material(path):
    """Look for alternating red/black or magenta/black squares at several scales."""
    rgb = _rgb(path)
    height, width = rgb.shape[:2]
    if min(width, height) < 32 or int(rgb.max() - rgb.min()) < 60:
        return {"checker_present": None, "error": "Empty or unreadable capture"}
    r, g, b = rgb.transpose(2, 0, 1)
    alert = (r > 90) & (r > g * 1.65) & ((b < r * .56) | (b > g * 1.75))
    dark = rgb.max(axis=2) < 85
    for d in range(3, min(60, width // 3, height // 3) + 1):
        # A full 3 by 3 neighbourhood must alternate, including its centre.
        h, w = height - 2 * d, width - 2 * d
        for phase in (0, 1):
            mask = np.ones((h, w), dtype=bool)
            for i in range(3):
                for j in range(3):
                    region = alert if (i + j) % 2 == phase else dark
                    mask &= region[i*d:i*d+h, j*d:j*d+w]
            if mask.sum() >= max(4, d*d*.08):
                return {"checker_present": True, "step": d, "samples": int(mask.sum())}
    return {"checker_present": False, "notes": "No repeated missing-material pattern"}


def _pilot(path):
    """Measure the generated mannequin's head, suit and lower legs by colour."""
    rgb = _rgb(path)
    r, g, b = rgb.transpose(2, 0, 1)
    skin = (r > 80) & (r > g * 1.09) & (g > b * 1.16) & (g > r * .42)
    blue = (b > 76) & (b > r * 1.55) & (b > g * 1.22)
    red = (r > 100) & (r > g * 2.3) & (r > b * 1.8)
    suit = blue if blue.sum() > red.sum() else red
    mask = suit | skin
    y, x = np.where(mask)
    if len(y) < mask.size * .055:
        return None
    top, bottom = np.percentile(y, (1, 99)).astype(int)
    if bottom - top < mask.shape[0] * .48:
        return None
    result = {"suit": "blue" if suit is blue else "red"}
    for key, low, high, part in (("head", 0, .14, skin), ("chest", .23, .39, suit),
                                  ("thighs", .56, .70, suit), ("calves", .84, .97, skin)):
        a = top + int(low * (bottom-top))
        z = top + int(high * (bottom-top))
        result[key] = round(float(part[a:z].sum()) / max(1, int(mask[a:z].sum())), 3)
    return result


def compare_pilot(crop, reference):
    actual, ref = _pilot(crop), _pilot(reference)
    same = bool(actual and ref and actual["suit"] == ref["suit"])
    correct = same and all(
        min(actual[k], ref[k]) > .24 and abs(actual[k] - ref[k]) < .43
        for k in ("head", "chest", "thighs", "calves"))
    return {"same_avatar": same, "looks_correct": correct,
            "capture": actual, "reference": ref}


def compare_review(crop, reference):
    """A VRM needs a visual review tied to both images, not a Pilot colour test."""
    crop, reference = Path(crop), Path(reference)
    record = crop.with_suffix(".review.json")
    try:
        data = json.loads(record.read_text(encoding="utf-8-sig"))
        if not isinstance(data, dict) or any(
                type(data.get(key)) is not bool for key in ("same_avatar", "looks_correct")):
            raise ValueError("Expected two boolean verdicts")
        for key, path in (("capture_sha256", crop), ("reference_sha256", reference)):
            if data.get(key) != hashlib.sha256(path.read_bytes()).hexdigest():
                raise ValueError("Review does not match " + path.name)
    except (ValueError, OSError) as error:
        return {"same_avatar": None, "error": str(error)}
    return data
