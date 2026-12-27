# -*- coding: utf-8 -*-
r"""カバレッジ軸: **入力形式**(.vrm / .fbx+humanoid.json / .prefab)と
**テクスチャ枚数**(アトラス行数)、**MA(Modular Avatar)対応**。

旧 `tests\shipcheck` はアバター11体を同じ経路で流すだけで、この軸が無かった。
"""
import os

import pytest

import matrix
import probes


fork_only = pytest.mark.skipif(matrix.SUITE != "fork", reason="フォーク専用検査")


def pytest_generate_tests(metafunc):
    if "specimen" in metafunc.fixturenames:
        spec = metafunc.config.getoption("specimens")
        if spec == "all":
            names = list(matrix.SPECIMENS)
        elif spec == "fast":
            # 1本だけ回して配線を見るとき用(rows=1 と rows=2、FBX と VRM を1つずつ)
            names = ["vrm_kate", matrix.FLIP_BASE]
        else:
            names = [s.strip() for s in spec.split(",") if s.strip()]
        metafunc.parametrize("specimen", names, ids=names)


# ---------------------------------------------------------------------------
# 静的検査(実変換なしで回る = 既定モードでも価値が出る)
# ---------------------------------------------------------------------------

def test_specimen_inventory(specimen, gate, recorder, require_specimen):
    """検体が実在すること。**無ければ『その軸はカバーされていない』**という事実。"""
    spec = matrix.SPECIMENS[specimen]
    require_specimen(spec["path"], specimen)
    import fork_assets
    if matrix.SUITE == "fork" and specimen in fork_assets.LOCK["vrm"]:
        fork_assets.verify(spec["path"], fork_assets.LOCK["vrm"][specimen]["sha256"])
    exists = os.path.isfile(spec["path"])
    res = probes._gate("PASS" if exists else "FAIL", "specimen_exists",
                       path=spec["path"], input_format=spec["input_format"],
                       why=spec["why"])
    gate(res, case=specimen, axis="入力形式:{}".format(
        "VRM" if spec["input_format"] == "vrm" else "FBX+humanoid.json"))


def test_texture_profile_matches_selection(specimen, gate):
    """検体表に書いたテクスチャ枚数が実物と合っていること。

    ここがズレていると「rows=3 を踏んだつもりで踏んでいない」という、
    カバレッジ表だけが正しい状態になる(今日の事故と同じ形)。
    """
    spec = matrix.SPECIMENS[specimen]
    if not os.path.isfile(spec["path"]):
        pytest.skip("検体が無い: {}".format(spec["path"]))
    if spec["input_format"] == "fbx" and matrix.SUITE == "fork":
        import fork_assets
        from pathlib import Path
        path = Path(spec["path"])
        fork_assets.check_fbx(path)
        mapping = fork_assets.load(path.parent / "material_map.json")
        slots = [entry for group in mapping["meshes"].values() for entry in group]
        prof = {"n_images": len({slot["texture"] for slot in slots}), "n_materials": len(slots)}
    elif spec["input_format"] == "vrm":
        prof = probes.avatar_texture_profile(spec["path"])
    else:
        pytest.skip("画像枚数が未定義のFBX")
    ok = (prof["n_images"] == spec["n_images"]
          and prof["n_materials"] == spec["n_materials"])
    res = probes._gate("PASS" if ok else "FAIL", "texture_profile_matches",
                       measured=prof, declared={"n_images": spec["n_images"],
                                                "n_materials": spec["n_materials"]})
    gate(res, case=specimen, axis="テクスチャ枚数(アトラス行数)")


def test_specimen_gaps_are_declared(gate, recorder, request):
    r"""**検体が無くて埋められない軸を、実行のたびに明示的に申告する。**

    「静かに PASS」は今日いちばん危険な状態(検査したつもりが検査していない)。
    したがって未カバーの軸は毎回 **SKIP として記録**され、report.md / coverage.md に
    「検体が無い」と出る。

    同時に、その申告が**実態と合っているか**も検査する。宣言と現実がズレたまま
    誰も気づかない、という腐り方を防ぐのが目的:
      * `covered: False` と宣言した軸に検体が現れていないか
      * 逆に、検体があると宣言した軸の検体が消えていないか
        (**2026-07-26 に prefab 検体4体が入ったので、後者が本番になった**)
    """
    declared_uncovered = [n for n, m in matrix.AXES.items() if m["covered"] is False]
    missing_prefabs = [(n, s["path"]) for n, s in matrix.PREFAB_SPECIMENS.items()
                       if not os.path.isfile(s["path"])]
    missing_vrm_fbx = [(n, s["path"]) for n, s in matrix.SPECIMENS.items()
                       if not os.path.isfile(s["path"])]

    recorder.record(probes._gate(
        "PASS" if not declared_uncovered else "SKIP", "uncovered_axes_declared",
        uncovered_axes=declared_uncovered,
        note=("`covered: False` の軸は無い(prefab は 2026-07-26 に検体を得て "
              "opt-in へ昇格した)" if not declared_uncovered
              else "検体が無いためこの軸は埋められない"),
    ), case="(検体なし)", axis="入力形式:prefab")

    res = probes._gate(
        "PASS" if not (missing_prefabs or missing_vrm_fbx) else (
            "FAIL" if request.config.getoption("require_specimens") else "SKIP"),
        "declared_specimens_exist",
        missing_prefab_specimens=missing_prefabs,
        missing_vrm_fbx_specimens=missing_vrm_fbx,
        note=("検体表に書いてあるのに実物が無いと、そのケースは静かに SKIP になり"
              "『検査したつもり』が生まれる。**検体はリポジトリ外にあるので"
              "移動・削除で簡単に消える**"))
    gate(res, case="(検体なし)", axis="入力形式:prefab")


# 入力形式 .prefab / MA(Modular Avatar)の軸は **test_prefab.py** が持つ
# (2026-07-26、責任者から検体4体を受領して独立モジュールへ分離)。
# ここに残っているのは、ベイク**済み**輸出物 flatVer2_export についての検査だけ。


def test_ma_export_artifacts(gate, require_specimen, unity_export):
    r"""ベイク済み輸出物(`fbx_flat_ma`)が、確かに Unity 輸出経路の産物であること。

    MA ベイクの**実行**を見るのは `test_prefab.py::test_prefab_end_to_end`
    (unity_export.log の実行痕で判定)。こちらは「手元の FBX 検体の出自」を
    確かめるだけの静的検査で、Unity を起動しない既定モードでも成立する。
    """
    if matrix.SUITE == "fork":
        # A Blender FBX is not evidence of an NDMF bake. Require a fresh Unity export.
        case = "prefab_blue"
        rc, text, log, folder = unity_export(case, case)
        gate(probes.gate_unity_export("unity_export", rc, text, log, folder),
             case=case, axis="入力形式:prefab")
        gate(probes.gate_ma_bake_executed("ma_bake_executed", log),
             case=case, axis="MA(Modular Avatar)対応")
        return
    spec = matrix.SPECIMENS["fbx_flat_ma"]
    require_specimen(spec["path"], "fbx_flat_ma")
    missing = [p for p in spec["ma_evidence"] if not os.path.isfile(p)]
    gate(probes._gate("PASS" if not missing else "FAIL", "ma_export_artifacts_present",
                      missing=missing, evidence=spec["ma_evidence"],
                      note=("この FBX 検体が Unity 輸出物であることの証拠。"
                            "**ベイクが走ったことの証拠ではない** "
                            "(それは test_prefab.py が unity_export.log で見る)")),
         case="ma_static", axis="MA(Modular Avatar)対応")


# ---------------------------------------------------------------------------

@fork_only
def test_fork_controls(require_specimen, gate):
    """Both hands, toe direction, sidecars and distinct geometry must survive generation."""
    from pathlib import Path
    import fork_assets as assets
    from fork_assets import direction

    for key, spec in matrix.SPECIMENS.items():
        require_specimen(spec["path"], key)
    seed = Path(matrix.SPECIMENS["vrm_seed"]["path"]).read_bytes()
    reversed_vrm = Path(matrix.SPECIMENS["vrm_reversed"]["path"]).read_bytes()
    assert reversed_vrm == direction.reverse(seed)
    forward, backward = direction.facing(seed), direction.facing(reversed_vrm)
    gate(probes._gate("PASS" if min(forward) > .1 and max(backward) < -.1 else "FAIL",
                      "vrm_direction_control", forward=forward, backward=backward),
         case="vrm_reversed", axis="入力形式:VRM")

    models = Path(matrix.FORK_DIR) / "models"
    stamp = assets.load(models.parent / "models.sha256.json")
    paths = [Path(matrix.SPECIMENS[key]["path"]) for key in ("fbx_blue", "fbx_red")]
    for fbx in paths:
        assets.check_fbx(fbx)
        for name in ("Pilot.fbx", "humanoid.json", "material_map.json", "Body.png",
                     "Boots.png", "Suit.png", "Ribbon.png"):
            file = fbx.parent / name
            assets.verify(file, stamp[file.relative_to(models).as_posix()])
    distinct = paths[0].name == paths[1].name and assets.digest(paths[0]) != assets.digest(paths[1])
    gate(probes._gate("PASS" if distinct else "FAIL", "same_name_inputs", paths=list(map(str, paths))),
         case="fbx_pair", axis="入力形式:FBX+humanoid.json")


def _check_converted_pose(job_dir, reversed_pose):
    from pathlib import Path
    import fork_assets as assets

    for gender in ("female", "male"):
        heads = assets.load(Path(job_dir) / "converted" / f"chibi_bone_world_head_{gender}.json")
        for side in ("l", "r"):
            # This pipeline stores forward along Y in the retargeted skeleton.
            forward = heads["ball_" + side][1] - heads["foot_" + side][1]
            assert forward * (-1 if reversed_pose else 1) > 5, (gender, side, forward)


@fork_only
@pytest.mark.slow
def test_fork_same_name_payloads(build, allow_convert, gate, request):
    """PAK names and paths alone can change the container digest. Check embedded textures."""
    selection = request.config.getoption("specimens")
    if selection != "all" and not {"fbx_blue", "fbx_red"} <= set(selection.split(",")):
        pytest.skip("同名のFBXが両方選択された場合のみ")
    results = {}
    for name in ("fbx_blue", "fbx_red"):
        result = build("input_" + name, name, allow_convert=allow_convert)
        assert result.exit_code == 0 and result.pak_path
        results[name] = result.pak_path
    gate(probes.distinct_base_textures(results), case="fbx_pair", axis="入力形式:FBX+humanoid.json")


# 実変換を伴う検査(--allow-convert が要る)
# ---------------------------------------------------------------------------

@pytest.mark.slow
def test_input_format(specimen, build, allow_convert, gate, recorder):
    r"""検体を1体フル変換し、A〜D + 入力形式 + アトラス行数まで見る。

    アトラスの行数は実際に生成したグリッドと画像比較が通った検体で集計する。
    DEV_NOTES(28)§1 の出荷ブロッカー(rows>=3 で FATAL)は
    `vrm_alicia051` / `vrm_vrm1` / `vrm_seed` / `vrm_sample_b` が踏む。
    """
    import gates as shipcheck_gates

    spec = matrix.SPECIMENS[specimen]
    axis = "入力形式:{}".format(
        "VRM" if spec["input_format"] == "vrm" else "FBX+humanoid.json")
    case = "input_{}".format(specimen)

    res = build(case, specimen, allow_convert=allow_convert)

    expected_failure = spec.get("expected_failure")
    if expected_failure:
        # **負の検体**: 通ることではなく「優雅に失敗すること」が期待値
        # (DEV_NOTES(29)§5)。正常系のゲートに掛けると FAIL が並び、
        # 本物の退行が埋もれる。ここで判定を打ち切る。
        marker = expected_failure["marker"]
        failed_as_expected = (res.exit_code != 0 and marker in (res.log_text or ""))
        gate(probes._gate("PASS" if failed_as_expected else "FAIL",
                          "graceful_failure_as_expected",
                          exit_code=res.exit_code, expected_marker=marker,
                          marker_found=marker in (res.log_text or ""),
                          why=expected_failure["why"],
                          note=("期待どおりの理由で止まること。exit 0 で通って"
                                "しまう場合も、別の理由で落ちる場合も FAIL"
                                "(前者は不正な成果物、後者は原因不明の退行)")),
             case=case, axis=axis)
        return

    gate(shipcheck_gates.gate_a_convert_exit0(res), case=case, axis=axis)
    gate(shipcheck_gates.gate_b_pak_exists(res), case=case, axis=axis)
    gate(probes.gate_preflight("C_preflight", res.log_text), case=case, axis=axis)
    gate(shipcheck_gates.gate_d_noue_provenance(res.build_dir), case=case, axis="UE非依存")
    gate(probes.gate_input_format_accepted("input_format_accepted", res.job_dict, res),
         case=case, axis=axis)

    # 複数スロットで1枚を共有することがあるため、焼き込み済みのUVとPNGで測る。
    job_dir = os.path.dirname(res.job_path)
    if matrix.SUITE == "fork" and specimen in ("vrm_seed", "vrm_reversed"):
        _check_converted_pose(job_dir, specimen == "vrm_reversed")
    grid = probes.gate_built_atlas_grid(job_dir, res.log_text)
    if matrix.SUITE == "fork" and grid.status == "SKIP" and grid.detail.get("no_atlas"):
        # No grid exists. Test the actual texture and keep it out of the row count.
        gate(probes.gate_direct_texture(job_dir, res.pak_path), case=case, axis=axis)
        return
    gate(grid, case=case, axis="テクスチャ枚数(アトラス行数)")

    # アトラス化 前後の見た目(パッチ単位NCC、2026-07-26新設)。
    # 「PASS 117」の裏で input_vrm_seed の胸ロゴが文字化けしていた事故を
    # 踏まえ、全体平均だけでなくパッチ最小NCCでも見た目の破損を検出する。
    # 既知の限界: パッキング前後比較なので、前後で同じ壊れ方をする破綻
    # (例: bindポーズ自体のズレ、カメラが正面を向いていない)は検出できない。
    blender_exe = (res.job_dict or {}).get("paths", {}).get("blender_exe")
    gate(probes.gate_atlas_patch_ncc("atlas_patch_ncc", job_dir, blender_exe),
         case=case, axis="テクスチャ枚数(アトラス行数)")
    MEASURED_ROWS[specimen] = grid.detail["rows_measured"]


# 実測したアトラス行数を集める(下の軸カバレッジ検査が読む)。
MEASURED_ROWS = {}


@pytest.mark.slow
def test_atlas_rows_coverage(gate, request):
    """**軸そのものの検査**: 今回の実行がアトラス行数を実際に振れたか。

    rows=1 しか踏んでいないなら「テクスチャ枚数の軸はカバーされていない」。
    DEV_NOTES(28)§1 の出荷ブロッカーは rows>=3 でしか出ないので、
    ここが 1〜2 で止まっているスイートには意味が無い。
    """
    strict = (request.config.getoption("require_specimens")
              and request.config.getoption("specimens") == "all"
              and (request.config.getoption("allow_convert") or bool(MEASURED_ROWS)))
    gate(probes.gate_atlas_rows(MEASURED_ROWS, strict=strict),
         case="(軸全体)", axis="テクスチャ枚数(アトラス行数)")
