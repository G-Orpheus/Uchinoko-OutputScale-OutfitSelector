# -*- coding: utf-8 -*-
"""U32: 出荷検査のデータ駆動テーブル(アバター表・設定フリップ表・プロファイル)。

出典: docs\\U23_SONNET_INSTRUCTIONS.md 5節(対象11体)・T1b(設定インベントリの
既知最低ライン)。ここは「機械が読むテーブル」であり、仕様の正本はU23指示書。
"""
import os

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

# docs\U23_SONNET_INSTRUCTIONS.md 5節の実施順そのまま。
# full プロファイルはこの11体(+prefab枠のtoto、smoke/corpusの基準体も兼ねる)。
FULL_AVATARS = [
    "heon", "toto", "comodo", "shata", "alicia", "higan",
    "kutari", "zizi", "flatif", "sherbi", "tatsunoko",
]

# smoke: 最速回帰用の1体。totoが実績最速・2マテリアル・最安定(U23 T1b基準体と同じ理由)。
SMOKE_AVATARS = ["toto"]

CORPUS_DIR = os.path.join(os.getenv("D2P_TEST_VRM_DIR") or os.path.join(REPO_ROOT, "test", "vrm"), "collected")


def corpus_vrm_files():
    """test\\vrm\\collected 配下の *.vrm を安定順(名前順)で列挙する(=U27統合分)。"""
    if not os.path.isdir(CORPUS_DIR):
        return []
    return sorted(
        f for f in os.listdir(CORPUS_DIR) if f.lower().endswith(".vrm")
    )


def corpus_case_name(vrm_filename):
    stem = os.path.splitext(vrm_filename)[0]
    safe = "".join(c if (c.isalnum() or c in "._-") else "_" for c in stem)
    return "corpus_" + safe


# --- 設定フリップ表(H1: 設定配線ゲート) ---------------------------------
# docs\U23_SONNET_INSTRUCTIONS.md T1b-1「既知の最低ライン」5項目そのまま。
# 新設定が追加された場合はここへの追記漏れが検査漏れになる(cases.py内で完結)。
# Compare only assets referenced by the rendered outfit. Some settings are
# already enabled in newer jobs. A flip must always use a different value.
SETTINGS_FLIPS = [
    {"name": "shoulder_offset_deg", "diff_kind": "mesh", "default": 0.0, "alternate": 20.0},
    {"name": "merge_fingers", "diff_kind": "mesh", "default": False, "alternate": True},
    {"name": "unlit", "diff_kind": "material", "default": False, "alternate": True},
    {"name": "shadow_lift", "diff_kind": "material", "default": 0.7, "alternate": 0.0},
    {"name": "force_two_sided", "diff_kind": "material", "default": True, "alternate": False},
]


def flipped_setting(job, case):
    name = case["name"]
    value = job.get(name, case["default"])
    return {name: case["default"] if value == case["alternate"] else case["alternate"]}


def fork_flip_case(overrides):
    """Use the same setting case as coverage. An unmatched setting must never use baseline."""
    import matrix

    matched = [flip["name"] for flip in matrix.SETTING_FLIPS if flip["overrides"] == overrides]
    if len(matched) != 1:
        raise ValueError("Expected exactly one matching setting: " + str(overrides))
    return "flip_" + matched[0]


# H1のベースライン体(U23 T1bと同じ選定理由: 最速・2マテリアル・安定実績)
SETTINGS_BASELINE_AVATAR = "toto"


# --- プロファイル定義(README記載内容の機械可読な写し) ---------------------
PROFILES = {
    "smoke": {
        "avatars": SMOKE_AVATARS,
        "gates": ["offline", "machine"],
        "settings": False,
    },
    "full": {
        "avatars": FULL_AVATARS,
        "gates": ["offline", "machine", "visual"],
        "settings": True,
    },
    "corpus": {
        "avatars": None,  # 実行時に corpus_vrm_files() から動的生成
        "gates": ["offline", "machine"],
        "settings": False,
    },
    "stats": {
        "avatars": None,  # 実行時に --avatars で指定
        "gates": ["machine"],
        "settings": False,
        "repeat": True,
    },
}
