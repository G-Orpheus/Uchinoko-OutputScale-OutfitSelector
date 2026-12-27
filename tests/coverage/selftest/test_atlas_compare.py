"""A small damaged tile should fail even when overall similarity is high."""
import numpy as np
from PIL import Image

import atlas_compare
import probes


def test_atlas_rows_distinguish_partial_from_failed_sweep():
    one = {"seed": 5}
    assert probes.gate_atlas_rows({}).status == "SKIP"
    assert probes.gate_atlas_rows(one).status == "SKIP"
    assert probes.gate_atlas_rows(one, strict=True).status == "FAIL"
    assert probes.gate_atlas_rows({}, strict=True).status == "FAIL"
    assert probes.gate_atlas_rows({"a": 1, "b": 1, "c": 5}).status == "FAIL"
    assert probes.gate_atlas_rows({"a": 2, "b": 3, "c": 5}, strict=True).status == "PASS"


def test_partial_tile_and_mismatched_render(tmp_path):
    ref = tmp_path / "converted/preview_female_stand.png"
    out = tmp_path / "build/atlas/atlascheck_female.png"
    ref.parent.mkdir()
    out.parent.mkdir(parents=True)
    pixels = np.random.default_rng(21).integers(0, 256, (130, 130, 3), dtype=np.uint8)
    pixels[:64, :64] = 0
    Image.fromarray(pixels).save(ref)
    assert probes.gate_atlas_patch_ncc("test", tmp_path, None).status == "SKIP"
    Image.fromarray(pixels).save(out)
    assert probes.gate_atlas_patch_ncc("test", tmp_path, None).status == "PASS"
    pixels[128:, 128:] = 255 - pixels[128:, 128:]
    Image.fromarray(pixels).save(out)
    data = atlas_compare.compare(ref, out)
    assert data["global_ncc"] > 0.99 and data["tile_min_ncc"] < -0.99
    assert data["worst_tile"] == {"x": 128, "y": 128}
    assert probes.gate_atlas_patch_ncc("test", tmp_path, None).status == "FAIL"
    Image.fromarray(pixels[:-1]).save(out)
    assert probes.gate_atlas_patch_ncc("test", tmp_path, None).status == "FAIL"


def test_blank_render_cannot_pass(tmp_path):
    base = tmp_path / "converted/preview_male_stand.png"
    target = tmp_path / "build/atlas/atlascheck_male.png"
    for path in (base, target):
        path.parent.mkdir(parents=True)
        Image.new("RGB", (64, 64)).save(path)
    assert probes.gate_atlas_patch_ncc("test", tmp_path, None).status == "FAIL"


def test_grid_counts_actual_uv_rows_and_rejects_inconsistent_outputs(tmp_path):
    import json

    folder = tmp_path / "build" / "atlas"
    folder.mkdir(parents=True)
    (tmp_path / "converted").mkdir()
    slots = {str(i): {} for i in range(12)}
    (tmp_path / "converted" / "avatar_meta.json").write_text(
        json.dumps({"slots": slots}), encoding="utf-8")
    # Twelve material slots share a 2-row, 3-column image.
    transforms = {k: [1/3, 1/2, int(k) % 3 / 3, (int(k) // 3) % 2 / 2] for k in slots}
    file = folder / "slot_transform.json"
    file.write_text(json.dumps(transforms), encoding="utf-8")
    assert probes.gate_built_atlas_grid(tmp_path, "").status == "FAIL"
    Image.new("RGBA", (300, 200)).save(folder / "atlas_body.png")
    result = probes.gate_built_atlas_grid(tmp_path, "")
    assert result.status == "PASS"
    assert result.detail["rows_measured"] == 2 and result.detail["cols_measured"] == 3
    transforms["0"][1] = 1/3
    file.write_text(json.dumps(transforms), encoding="utf-8")
    assert probes.gate_built_atlas_grid(tmp_path, "").status == "FAIL"
    no_atlas = "\n".join("##ATLAS_VISUAL_CHECK## NOT_APPLICABLE gender=" + g +
                         " reason=no_atlas" for g in ("female", "male"))
    assert probes.gate_built_atlas_grid(tmp_path, no_atlas).status == "SKIP"
