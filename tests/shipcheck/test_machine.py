# -*- coding: utf-8 -*-
"""実機で起動を確認し、テスト専用ワールドのキャラクターを撮影する。
--allow-machine の明示と、テスト環境用の操作スクリプトが必要。
"""
import os

import pytest

import gates

pytestmark = pytest.mark.machine

ASSETS_TMPL = os.path.join(gates.DEVTOOLS_DIR, "assets_tmpl")
WORLD_TEMPLATES = {
    "modtest": os.path.join(ASSETS_TMPL, "row_modtest.png"),
}


@pytest.fixture
def built_pak(pak_for, avatar, job_path):
    result = pak_for(avatar, job_path)
    return gates.require_machine_pak(result)


def test_gate_e_crash(built_pak, game, avatar, recorder):
    import crash_test as ct
    import apply_test_pak as atp
    with game(built_pak):
        gr = gates.gate_e_crash(ct, built_pak, atp.default_paks_dir())  # WP16: 自動探索
    recorder.record(gr, avatar=avatar, case="machine")
    if gr.status == "SKIP":
        pytest.skip(str(gr.detail))
    assert gr.ok, gr.detail


def test_gate_f_play_start(built_pak, game, avatar, recorder, repeat_count, world_name,
                            shots_dir):
    import play_start_test as pst
    world_template = WORLD_TEMPLATES.get(world_name)
    # A dedicated test world can be localised differently on a fork tester's PC.
    if world_name == "modtest":
        world_template = os.environ.get("UCHINOKO_TEST_WORLD_ROW") or world_template
    if not world_template or not os.path.isfile(world_template):
        pytest.skip("ワールド行テンプレートが無い: {} ({})".format(world_name, world_template))
    avatar_shot_dir = os.path.join(shots_dir, avatar)
    os.makedirs(avatar_shot_dir, exist_ok=True)
    with game(built_pak):
        gr = gates.gate_f_playstart(pst, built_pak, repeat=repeat_count,
                                    world_template=world_template, shot_dir=avatar_shot_dir)
    recorder.record(gr, avatar=avatar, case="machine")
    if gr.status == "SKIP":
        pytest.skip(str(gr.detail))
    assert gr.ok, gr.detail
