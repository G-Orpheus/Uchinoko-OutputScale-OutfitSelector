# -*- coding: utf-8 -*-
r"""Palworld 実機で起動とワールドへの入場を検査し、確認用の画像を残す。

tests/conftest.py は --allow-machine を明示しない限り machine をスキップする。
ゲーム操作用の補助スクリプトと専用のテスト環境は別途必要。BUILD.md を参照。

基準のFBXでは起動の安定性とワールドへの入場を検査する。さらに、変換できる
VRMとFBXの全件、--allow-unity 指定時にはPrefabも実機へ持ち込む。
fork の場合は撮影前に左右の腕の長さを検査する。VRMは各入力のバインド時の
比率、FBXとPrefabは検体の設計値が基準。撮影結果は run_dir/shots で確認する。
意図的に後ろを向いた検体も含む。撮影の成功だけでは見た目の合否は決まらない。

--specimens でVRMとFBXを絞り込める。入力検査と同じケース名を使い、同じ
変換条件の成果物を再利用する。新たな変換には --allow-convert が必要。
"""
import contextlib
import os

import pytest

import matrix

pytestmark = pytest.mark.machine


@pytest.fixture
def paks_dir(allow_machine):
    """Palworld の Paks ディレクトリ。--allow-machine が無ければ触らない。"""
    if not allow_machine:
        pytest.skip("実機接触には --allow-machine が要る(既定は禁止)")
    import apply_test_pak as atp
    return atp.DEFAULT_PAKS_DIR


@pytest.fixture
def pak_removed_after(allow_machine, paks_dir):
    """検査後に必ず MOD pak を撤去する(例外時も)。

    pak の適用そのものは crash_test / play_start_test が内部で行うので、
    ここでは**後片付けだけ**を保証する(二重適用を避ける)。
    """
    import apply_test_pak as atp

    @contextlib.contextmanager
    def _cm():
        try:
            yield
        finally:
            atp.cmd_remove(paks_dir)

    return _cm


@pytest.mark.slow
def test_machine_crash_and_play_start(build, allow_convert, allow_machine, gate,
                                      paks_dir, pak_removed_after, run_dir):
    """基準体の pak で、起動してクラッシュしないこと・プレイ開始まで届くこと。"""
    import gates as shipcheck_gates
    import crash_test as ct
    import play_start_test as pst

    res = build("machine_base", matrix.FLIP_BASE, overrides={"shadow_lift": 0.7},
                allow_convert=allow_convert)
    shipcheck_gates.require_machine_pak(res)

    shots = os.path.join(run_dir, "shots")
    os.makedirs(shots, exist_ok=True)

    with pak_removed_after():
        gate(shipcheck_gates.gate_e_crash(ct, res.pak_path, paks_dir,
                                          wait_seconds=40),
             case="machine_base", axis="実機:クラッシュ/プレイ開始/見た目")
        gate(shipcheck_gates.gate_f_playstart(pst, res.pak_path, repeat=1,
                                              shot_dir=shots),
             case="machine_base", axis="実機:クラッシュ/プレイ開始/見た目")


# ---------------------------------------------------------------------------
# 全検体 実機正面撮影(2026-07-26 追加。モジュール冒頭docstring参照)
# ---------------------------------------------------------------------------
_MACHINE_VRM_FBX_ORDER = [key for key, spec in matrix.SPECIMENS.items()
                          if not spec.get("expected_failure")]
_MACHINE_PREFAB_ORDER = list(matrix.PREFAB_SPECIMENS)


def pytest_generate_tests(metafunc):
    # test_inputs.py と同じ --specimens (all|fast|カンマ区切り) を共有する。
    # prefab 側は現状4体のみなので絞り込みオプションは設けない。
    if "machine_vrm_fbx_specimen" in metafunc.fixturenames:
        spec = metafunc.config.getoption("specimens")
        if spec == "all":
            names = list(_MACHINE_VRM_FBX_ORDER)
        elif spec == "fast":
            names = ["vrm_kate", matrix.FLIP_BASE]
        else:
            wanted = {s.strip() for s in spec.split(",") if s.strip()}
            names = [n for n in _MACHINE_VRM_FBX_ORDER if n in wanted]
        metafunc.parametrize("machine_vrm_fbx_specimen", names, ids=names)
    if "machine_prefab_specimen" in metafunc.fixturenames:
        metafunc.parametrize("machine_prefab_specimen", _MACHINE_PREFAB_ORDER,
                             ids=_MACHINE_PREFAB_ORDER)


@pytest.mark.slow
def test_machine_visual_vrm_fbx(machine_vrm_fbx_specimen, build, allow_convert,
                                allow_machine, gate, paks_dir, pak_removed_after,
                                run_dir):
    """VRM/FBX全検体を実機に立たせて正面SSを残す(見た目そのものの合否は人間が見る)。

    ケース名 `input_<specimen>` は test_inputs.py::test_input_format と
    意図的に同一(build() のディスクキャッシュを再利用するため、モジュール
    docstring参照)。
    """
    import gates as shipcheck_gates
    import play_start_test as pst

    specimen = machine_vrm_fbx_specimen
    case = "input_{}".format(specimen)
    res = build(case, specimen, allow_convert=allow_convert)
    shipcheck_gates.require_machine_pak(res)

    if matrix.SUITE == "fork":
        import fork_assets
        spec = matrix.SPECIMENS[specimen]
        if spec["input_format"] == "vrm":
            fork_assets.check_vrm_arms(os.path.dirname(res.job_path), spec["path"])
        else:
            fork_assets.check_pilot_arms(os.path.dirname(res.job_path))

    shots = os.path.join(run_dir, "shots")
    os.makedirs(shots, exist_ok=True)
    with pak_removed_after():
        gate(shipcheck_gates.gate_f_playstart(pst, res.pak_path, repeat=1,
                                              shot_dir=shots),
             case=case, axis="実機:クラッシュ/プレイ開始/見た目")


@pytest.mark.unity
@pytest.mark.slow
def test_machine_visual_prefab(machine_prefab_specimen, unity_export, build,
                               allow_convert, allow_machine, gate, paks_dir,
                               pak_removed_after, run_dir):
    """prefab全検体(Unity輸出込み)を実機に立たせて正面SSを残す。

    --allow-unity が必要。fork では作業用プロジェクトを毎回生成する。
    ケース名は test_prefab.py::
    test_prefab_end_to_end と同一(= specimen キーそのまま)にして build() の
    ディスクキャッシュを共有する。
    """
    import gates as shipcheck_gates
    import play_start_test as pst

    specimen = machine_prefab_specimen
    case = specimen
    rc, stdout, unity_log, out_dir = unity_export(case, specimen)
    fbx = sorted(f for f in os.listdir(out_dir) if f.lower().endswith(".fbx")) \
        if os.path.isdir(out_dir) else []
    if not fbx:
        pytest.fail("Unity 輸出物(FBX)が無い: {}".format(out_dir))
    fbx_path = os.path.join(out_dir, fbx[0])
    humanoid = os.path.join(out_dir, "humanoid.json")

    res = build(case, specimen, allow_convert=allow_convert,
               path_override=fbx_path, humanoid_override=humanoid)
    shipcheck_gates.require_machine_pak(res)

    if matrix.SUITE == "fork":
        import fork_assets
        fork_assets.check_pilot_arms(os.path.dirname(res.job_path))

    shots = os.path.join(run_dir, "shots")
    os.makedirs(shots, exist_ok=True)
    with pak_removed_after():
        gate(shipcheck_gates.gate_f_playstart(pst, res.pak_path, repeat=1,
                                              shot_dir=shots),
             case=case, axis="実機:クラッシュ/プレイ開始/見た目")
