# -*- coding: utf-8 -*-
r"""U53 カバレッジ検査: フィクスチャ・CLIオプション・無人運転のための記録。

安全設計(tests\shipcheck と同じ流儀):
  --allow-convert  … 指定時のみ実変換(convert.ps1)を実行する。既定は SKIP
  --allow-machine  … 指定時のみ Palworld 実機へ接触する。既定は SKIP
どちらも既定 OFF なので、素で `pytest tests\coverage` を叩いても
実変換も実機接触も一切起きない(構造的な保証)。

無人運転(一晩)の要件:
  * 結果は **1件ごとに即座にファイルへ追記**する(途中で電源が落ちても分かる)
  * 1件の FAIL で全体を止めない(pytest の既定挙動。-x を付けないこと)
  * 変換は mutex 衝突時に自動リトライ(probes.run_convert)
  * 変換は 1本 60分でタイムアウト(必ず朝までに終わる)
"""
import json
import os
import sys
import time

import pytest

HERE = os.path.dirname(os.path.abspath(__file__))
TESTS_DIR = os.path.dirname(HERE)
REPO_ROOT = os.path.dirname(TESTS_DIR)

for _p in (HERE, os.path.join(TESTS_DIR, "shipcheck"),
           os.path.join(REPO_ROOT, "devtools")):
    if _p not in sys.path:
        sys.path.insert(0, _p)

import probes  # noqa: E402
import matrix  # noqa: E402
import gates as shipcheck_gates  # noqa: E402

def pytest_addoption(parser):
    parser.addoption("--specimens", default="all",
                     help="入力形式軸で回す検体(all|fast|カンマ区切り名)")


def pytest_configure(config):
    matrix.select_suite(config.getoption("specimen_set"))
    config.addinivalue_line("markers", "machine: Palworld 実機への接触を伴う(既定で除外)")
    config.addinivalue_line("markers", "slow: 実変換を伴う(--allow-convert が要る)")
    config.addinivalue_line("markers",
                            "unity: Unity ヘッドレス起動を伴う(--allow-unity が要る)")

    run_dir = config.uchinoko_reports.get("coverage") or os.path.join(
        probes.REPORTS_DIR, time.strftime("%Y%m%d_%H%M%S"))
    os.makedirs(run_dir, exist_ok=True)
    _CURRENT["config"] = config
    config._u53_run_dir = run_dir
    config._u53_gate_rows = []
    config._u53_started = time.time()

    prov = shipcheck_gates.provenance_dict()
    prov["suite"] = "tests/coverage (U53)"
    prov["allow_convert"] = bool(config.getoption("allow_convert"))
    prov["allow_machine"] = bool(config.getoption("allow_machine"))
    prov["allow_unity"] = bool(config.getoption("allow_unity"))
    prov["specimen_set"] = matrix.SUITE
    prov["argv"] = list(sys.argv)
    with open(os.path.join(run_dir, "provenance.json"), "w", encoding="utf-8") as f:
        json.dump(prov, f, ensure_ascii=False, indent=2)
    _append_progress(config, "=== 開始 {} ===".format(
        time.strftime("%Y-%m-%d %H:%M:%S")))
    _append_progress(config, "run_dir: {}".format(run_dir))
    _append_progress(config, "specimen_set=" + matrix.SUITE)
    _append_progress(config, "allow_convert={} allow_machine={} allow_unity={}".format(
        prov["allow_convert"], prov["allow_machine"], prov["allow_unity"]))


def _append_progress(config, line):
    """進行中ログ。**1行ごとに flush + fsync** する(途中で落ちても朝に読める)。"""
    run_dir = getattr(config, "_u53_run_dir", None)
    if not run_dir:
        return
    path = os.path.join(run_dir, "progress.log")
    try:
        with open(path, "a", encoding="utf-8") as f:
            f.write(line + "\n")
            f.flush()
            os.fsync(f.fileno())
    except OSError:
        pass


def _append_jsonl(config, name, row):
    run_dir = getattr(config, "_u53_run_dir", None)
    if not run_dir:
        return
    try:
        with open(os.path.join(run_dir, name), "a", encoding="utf-8") as f:
            f.write(json.dumps(row, ensure_ascii=False, default=str) + "\n")
            f.flush()
            os.fsync(f.fileno())
    except OSError:
        pass


def pytest_runtest_logreport(report):
    """テスト1件が終わるたびに即記録する(セッション終了を待たない)。"""
    if "/coverage/" not in "/" + report.nodeid.replace("\\", "/"):
        return
    if report.when != "call" and not (report.when == "setup" and report.outcome != "passed"):
        return
    config = getattr(report, "_u53_config", None) or _CURRENT["config"]
    if config is None:
        return
    elapsed = time.time() - getattr(config, "_u53_started", time.time())
    line = "[{:>7.0f}s] {:<7} {}".format(elapsed, report.outcome.upper(), report.nodeid)
    if report.outcome == "skipped" and report.longrepr:
        try:
            line += "  ({})".format(str(report.longrepr[2])[:200])
        except Exception:
            pass
    _append_progress(config, line)
    _append_jsonl(config, "tests.jsonl", {
        "nodeid": report.nodeid, "when": report.when, "outcome": report.outcome,
        "duration_sec": round(report.duration, 2), "elapsed_sec": round(elapsed, 1),
        "longrepr": str(report.longrepr)[:4000] if report.outcome != "passed" else "",
    })


_CURRENT = {"config": None}


@pytest.hookimpl(tryfirst=True)
def pytest_sessionstart(session):
    _CURRENT["config"] = session.config


def pytest_sessionfinish(session, exitstatus):
    config = session.config
    run_dir = getattr(config, "_u53_run_dir", None)
    if not run_dir:
        return
    rows = getattr(config, "_u53_gate_rows", [])
    try:
        import cov_report
        cov_report.write_reports(run_dir, rows, exitstatus)
    except Exception as e:
        _append_progress(config, "[WARN] レポート生成に失敗: {!r}".format(e))
    _append_progress(config, "=== 終了 exitstatus={} {} ===".format(
        exitstatus, time.strftime("%Y-%m-%d %H:%M:%S")))


# --- 基本フィクスチャ ---------------------------------------------------------

@pytest.fixture(scope="session")
def allow_convert(request):
    return request.config.getoption("allow_convert")


@pytest.fixture(scope="session")
def allow_machine(request):
    return request.config.getoption("allow_machine")


@pytest.fixture(scope="session")
def allow_unity(request):
    return request.config.getoption("allow_unity")


@pytest.fixture(scope="session")
def world_name(request):
    return request.config.getoption("world")


@pytest.fixture(scope="session")
def unity_export(request):
    r"""(case_name, prefab_specimen_key) -> (rc, stdout, unity_log, out_dir)。

    Unity ヘッドレス起動は1体あたり数分〜十数分かかるので、
    **セッション内で同じケースを二度輸出しない**(build フィクスチャと同じ流儀)。

    出力先は `work\u53_cov\exports\<case_name>\` に固定する。
    通常の書き出し先にテストの生成物を残さない。
    """
    cache = {}

    def _export(case_name, specimen_key):
        if case_name in cache:
            return cache[case_name]
        if not request.config.getoption("allow_unity"):
            pytest.skip("Unityでの合成と書き出しには --allow-unity が必要です")
        spec = matrix.PREFAB_SPECIMENS[specimen_key]
        if not os.path.isfile(spec["path"]):
            if request.config.getoption("require_specimens"):
                pytest.fail("Missing prefab: " + spec["path"])
            pytest.skip("prefab 検体が無い: {}".format(spec["path"]))
        import tempfile
        from pathlib import Path
        prefab = Path(spec["path"])
        out_root = Path(probes.EXPORTS_DIR) / case_name
        out_root.mkdir(parents=True, exist_ok=True)
        if matrix.SUITE == "fork":
            import fork_assets
            import dep_resolver
            editor = dep_resolver.resolve_unity_editor(project_version=fork_assets.UNITY_VERSION).path
            scratch = Path(tempfile.mkdtemp(prefix="unity-", dir=probes.WORK_ROOT))
            _append_progress(request.config, "Unity project: " + str(scratch))
            prefab = fork_assets.build_avatar(prefab, matrix.FORK_CASES[spec["scenario"]],
                                              Path(matrix.FORK_DIR), editor, scratch)
        out_dir = tempfile.mkdtemp(prefix="run-", dir=out_root)
        _append_progress(request.config,
                         "    -> Unity 輸出開始 {} ({})".format(case_name, spec["path"]))
        t0 = time.time()
        rc, stdout, unity_log = probes.run_unity_export(str(prefab), out_dir)
        _append_progress(request.config, "    -> Unity 輸出終了 {} rc={} {:.0f}s".format(
            case_name, rc, time.time() - t0))
        if matrix.SUITE == "fork":
            if rc or not unity_log:
                pytest.fail("Unity export failed: {}\n{}".format(out_dir, stdout[-1400:]))
            fork_assets.check_export(out_dir, unity_log, spec["scenario"])
        cache[case_name] = (rc, stdout, unity_log, out_dir)
        return cache[case_name]

    return _export


@pytest.fixture(scope="session")
def run_dir(request):
    return request.config._u53_run_dir


class _Recorder:
    """ゲート判定を1件ずつ記録する。**判定と同時に**ファイルへ落とす。"""

    def __init__(self, config):
        self._config = config

    def record(self, gate_result, case=None, axis=None, extra=None):
        row = {
            "ts": time.strftime("%H:%M:%S"),
            "axis": axis,
            "case": case,
            "gate": gate_result.name,
            "status": gate_result.status,
            "detail": gate_result.detail,
        }
        if extra:
            row.update(extra)
        self._config._u53_gate_rows.append(row)
        _append_jsonl(self._config, "gates.jsonl", row)
        _append_progress(self._config, "    -> {:<5} {} [{}]".format(
            gate_result.status, gate_result.name, case or ""))
        return gate_result


@pytest.fixture(scope="session")
def recorder(request):
    return _Recorder(request.config)


@pytest.fixture(scope="session")
def require_specimen(request, recorder):
    """Missing external inputs are explicit gaps. A supplied but invalid fixture must still fail."""
    def check(path, case):
        if os.path.isfile(path):
            return
        strict = request.config.getoption("require_specimens")
        msg = "外部検体がありません: {}".format(path)
        recorder.record(probes._gate("FAIL" if strict else "SKIP", "external_input",
                                     path=path, note=msg), case=case, axis="入力形式")
        if strict:
            pytest.fail(msg)
        pytest.skip(msg)
    return check


@pytest.fixture(scope="session")
def gate(recorder):
    """ゲート結果を記録し、FAIL なら assert で落とす薄いヘルパ。

    SKIP は pytest.skip に落とす(判定不能を PASS と混ぜない)。
    """
    def _check(gate_result, case=None, axis=None, hard=True):
        recorder.record(gate_result, case=case, axis=axis)
        if gate_result.status == "SKIP":
            pytest.skip("{}: {}".format(gate_result.name,
                                        gate_result.detail.get("note", "判定不能")))
        if hard:
            assert gate_result.status == "PASS", "{} FAIL: {}".format(
                gate_result.name,
                json.dumps(gate_result.detail, ensure_ascii=False, default=str)[:2000])
        return gate_result
    return _check


# --- job.json の生成(検体 × override → 独立した作業域) ------------------------
# 本体は matrix.make_job(テストモジュールから安全に import できるようにするため)。
make_job = matrix.make_job


@pytest.fixture(scope="session")
def build(request):
    """(case_name, specimen_key, overrides) -> PakBuildResult。

    shipcheck.gates.build_or_get_cached を **そのまま再利用**する
    (キャッシュ鍵 = job内容 + TEMPLATE_BUILD_VERSION + git HEAD)。
    変換の実体だけ probes.run_convert(mutex リトライ + タイムアウト)へ差し替える。
    セッション内は同じケースを二度ビルドしない。
    """
    cache = {}

    request_strict = request.config.getoption("require_specimens")

    def _build(case_name, specimen_key, overrides=None, allow_convert=False,
               drop_ue_paths=False, extra_args=(),
               path_override=None, humanoid_override=None):
        key = (case_name, specimen_key, json.dumps(overrides or {}, sort_keys=True),
               drop_ue_paths, tuple(extra_args), path_override, humanoid_override)
        if key in cache:
            return cache[key]
        # prefab 検体は Unity 輸出で生えた FBX(path_override)が本体なので、
        # 検体表の path(=.prefab)の存在確認はそちらに委ねる。
        spec = matrix.SPECIMENS.get(specimen_key) or matrix.PREFAB_SPECIMENS[specimen_key]
        src = path_override or spec["path"]
        if not os.path.isfile(src):
            if request_strict and allow_convert:
                pytest.fail("Missing conversion source: " + src)
            pytest.skip("検体が無い: {}".format(src))
        job_path = make_job(case_name, specimen_key, overrides,
                            drop_ue_paths=drop_ue_paths,
                            path_override=path_override,
                            humanoid_override=humanoid_override)
        try:
            res = probes.build_case(case_name, job_path, allow_convert, extra_args)
        except shipcheck_gates.ConversionSkipped as e:
            pytest.skip(str(e))
        cache[key] = res
        return res

    return _build
