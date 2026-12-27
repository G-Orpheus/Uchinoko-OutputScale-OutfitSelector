"""Compare existing reference renders. No Blender session or re-render needed."""
from pathlib import Path

import numpy as np
from PIL import Image


def ncc_flat(left, right):
    """Same RGB flattening as convert_noue._render_atlas_visual_check."""
    a = left.astype(np.float64).ravel()
    b = right.astype(np.float64).ravel()
    a -= a.mean()
    b -= b.mean()
    denom = float((a ** 2).sum() ** 0.5 * (b ** 2).sum() ** 0.5)
    return float((a * b).sum() / denom) if denom else 0.0


def compare(base_path, test_path, patch=64):
    if patch < 1:
        raise ValueError("patch must be positive")
    try:
        with Image.open(base_path) as base, Image.open(test_path) as test:
            if base.size != test.size:
                return {"comparable": False, "reason": "size mismatch"}
            left = np.asarray(base.convert("RGB"))
            right = np.asarray(test.convert("RGB"))
    except (OSError, ValueError) as exc:
        return {"comparable": False, "reason": str(exc)}
    h, w, _ = left.shape
    scores = []
    for y in range(0, h, patch):
        for x in range(0, w, patch):
            a = left[y:y+patch, x:x+patch]
            b = right[y:y+patch, x:x+patch]
            # Constant transparent background has no variance. An unchanged
            # tile cannot be evidence of damage, but a newly flat one can.
            score = 1.0 if np.array_equal(a, b) else ncc_flat(a, b)
            scores.append((score, x, y))
    worst, x, y = min(scores)
    return dict(comparable=True, global_ncc=ncc_flat(left, right),
                tile_min_ncc=worst, worst_tile=dict(x=x, y=y))


def compare_case(job_dir, blender_exe=None, patch=64):
    root = Path(job_dir)
    result = {}
    for gender in ("female", "male"):
        before = root / "converted" / f"preview_{gender}_stand.png"
        after = root / "build" / "atlas" / f"atlascheck_{gender}.png"
        if not after.exists() and not after.with_suffix(".log").exists():
            result[gender] = dict(comparable=False, skipped="No atlas render")
        else:
            result[gender] = compare(before, after, patch=patch)
    return {"genders": result}
