"""Shared options are registered once even when running all suites together."""
from pathlib import Path

import pytest


def pytest_addoption(parser):
    group = parser.getgroup("Uchinoko")
    group.addoption("--world", default="modtest", choices=["modtest"],
                    help="実機確認は専用テストワールドのみ")
    group.addoption("--allow-convert", action="store_true", help="実変換を許可")
    group.addoption("--allow-machine", action="store_true", help="Palworldの起動・操作を許可")
    group.addoption("--allow-game-data", action="store_true", help="インストール済みのPAKの読み取りを許可")
    group.addoption("--allow-unity", action="store_true", default=False,
                    help="Unityで合成と書き出しを実行。fork は作業用コピー、original は指定プロジェクトに書き込みます")
    group.addoption("--specimen-set", choices=("fork", "original"), default="fork",
                    help="fork は再生成できる検体、original はフォーク元の指定検体で検査")
    group.addoption("--require-specimens", action="store_true",
                    help="配布検査用。外部検体や対応Unityの不足をエラーにする")
    group.addoption("--run-dir", help="検査レポートの出力先（複数スイートではサブフォルダを使用）")


def pytest_collection_modifyitems(config, items):
    for item in items:
        if item.get_closest_marker("machine") and not config.getoption("allow_machine"):
            item.add_marker(pytest.mark.skip(reason="実機検査には --allow-machine が必要です"))
        if item.get_closest_marker("unity_editor") and not (
                config.getoption("require_specimens") or config.getoption("allow_unity", default=False)):
            item.add_marker(pytest.mark.skip(reason="Unity実機探索は --require-specimens で検査します"))


@pytest.hookimpl(tryfirst=True)
def pytest_configure(config):
    # A combined run must not overwrite two suites' identically named reports.
    base = config.getoption("run_dir")
    config.uchinoko_reports = {}
    if not base:
        return
    paths = [Path(str(arg).split("::", 1)[0]).resolve() for arg in config.args]
    suites = []
    for name in ("coverage", "shipcheck"):
        folder = Path(__file__).parent / name
        if any(folder == p or folder in p.parents or p in folder.parents for p in paths):
            suites.append(name)
    for name in suites:
        config.uchinoko_reports[name] = str(Path(base) / name) if len(suites) > 1 else base
