# -*- coding: utf-8 -*-
"""実機での画像照合。fork はローカルで検査する。
判定できない画像は SKIP として記録し、見た目の不一致はレポートにも残す。"""
import glob
import os

import pytest

import gates
import matrix

pytestmark = pytest.mark.visual


def _find_latest_crop(shot_dir, avatar):
    pattern = os.path.join(shot_dir, avatar, "*_crop.png")
    hits = sorted(glob.glob(pattern), key=os.path.getmtime)
    return hits[-1] if hits else None


def _find_reference(avatar):
    p = os.path.join(gates.REPO_ROOT, "work", avatar, "converted", "preview_male_stand.png")
    return p if os.path.isfile(p) else None


def _require_external_review(request):
    if matrix.SUITE != "original" or not request.config.getoption("allow_external_visual"):
        pytest.skip("外部CLIによる画像照合には original と --allow-external-visual が必要です")


def test_gate_g_checker(avatar, shots_dir, recorder, request):
    crop = _find_latest_crop(shots_dir, avatar)
    if not crop:
        pytest.skip("ゲート実プレイのクロップSSが無い(ゲートF未実施)")
    if matrix.SUITE == "fork":
        from pilot_visual import check_missing_material
        check = gates.gate_g_checker(crop, checker_fn=check_missing_material)
    else:
        _require_external_review(request)
        check = gates.gate_g_checker(crop)
    gr = recorder.record(check, avatar=avatar, case="visual")
    if gr.status == "SKIP":
        pytest.skip(str(gr.detail))
    if not gr.ok:
        print("[advisory FAIL] G_checker: {}".format(gr.detail))


def test_gate_g_compare_avatar(avatar, shots_dir, recorder, request):
    crop = _find_latest_crop(shots_dir, avatar)
    if not crop:
        pytest.skip("ゲート実プレイのクロップSSが無い(ゲートF未実施)")
    if matrix.SUITE == "fork" and avatar in matrix.SPECIMENS:
        pak_for = request.getfixturevalue("pak_for")
        build = pak_for(avatar, request.getfixturevalue("job_path"))
        assert build.exit_code == 0 and build.pak_path
        preview = os.path.join(os.path.dirname(build.job_path), "converted", "preview_male_stand.png")
        ref = preview if os.path.isfile(preview) else None
    else:
        ref = _find_reference(avatar)
    if not crop or not ref:
        pytest.skip("クロップSS({})またはBlender参照({})が無い".format(bool(crop), bool(ref)))
    if matrix.SUITE == "fork" and avatar in ("fbx_blue", "fbx_red"):
        from pilot_visual import compare_pilot as compare
    elif matrix.SUITE == "fork":
        from pilot_visual import compare_review as compare
    else:
        _require_external_review(request)
        from compare_avatar import compare
    gr = recorder.record(gates.gate_g_compare(crop, ref, compare), avatar=avatar, case="visual")
    if gr.status == "SKIP":
        pytest.skip(str(gr.detail))
    if not gr.ok:
        print("[advisory FAIL] G_compare_avatar: {}".format(gr.detail))
