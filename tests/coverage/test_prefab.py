# -*- coding: utf-8 -*-
r"""カバレッジ軸: **入力形式 .prefab** と **MA(Modular Avatar)対応**。

DEV_NOTES(29)§5 で

    | **prefab** | **無し** | ✘ **検体が無い** |
    | **MA対応** | ベイク済み輸出物のみ | △ **部分。Unity実行が要る** |

と申告していた2行を埋めるためのモジュール(2026-07-26、責任者から検体4体を受領)。

------------------------------------------------------------------------
■ この軸だけ構造が違う

VRM / FBX 検体は「ファイル → convert.ps1 → pak」の1段だが、prefab は2段ある::

    .prefab ──(Unity ヘッドレス + NDMF ベイク)──> FBX + humanoid.json
            ──(convert.ps1)──> pak

前段で **MA が適用される**。したがって「MA 対応」の実体は前段にあり、
既存の `fbx_flat_ma` 検体は**その前段の出力を拾っているだけ**で、
前段自体は一度も自動検査されていなかった。

■ 安全弁が1つ多い(`--allow-unity`)

前段は Unity を起動する。しかも **他人の Unity プロジェクトへ書き込む**:
  * `Assets\Editor\DiveToPalworldExporter.cs` を複製する(冪等)
  * FBX Exporter 未導入なら `Packages\manifest.json` へ追記する
さらに **Unity でそのプロジェクトを開いていると起動できない**(二重起動禁止)。
検査が勝手にやってよい範囲を越えるので、既定 OFF の別スイッチにしてある。

■ 静的検査は常に走る

`--allow-unity` 無しでも、検体の実在・Unity プロジェクトの解決・NDMF の導入・
**同名衝突**は判定できる。ここを「検体が無いので SKIP」で流さないのが要点。
------------------------------------------------------------------------
"""
import os
from pathlib import Path
import subprocess

import fork_assets

import pytest

import matrix
import probes


def pytest_generate_tests(metafunc):
    if "prefab_specimen" in metafunc.fixturenames:
        names = list(matrix.PREFAB_SPECIMENS)
        metafunc.parametrize("prefab_specimen", names, ids=names)


# ---------------------------------------------------------------------------
# 静的検査(Unity 不要 = 既定モードでも走る)
# ---------------------------------------------------------------------------

def test_prefab_specimen_inventory(prefab_specimen, gate, require_specimen):
    """prefab 検体が実在し、Unity プロジェクトが逆算できること。

    `export_from_unity.ps1` は prefab から `Assets` の親を遡ってプロジェクトを
    決める。Assets 配下に無い prefab を渡すと輸出は必ず失敗するので、
    **Unity を起動する前に**ここで落とす。
    """
    spec = matrix.PREFAB_SPECIMENS[prefab_specimen]
    require_specimen(spec["path"], prefab_specimen)
    path = spec["path"]
    exists = os.path.isfile(path)
    proj = matrix.prefab_unity_project(path) if exists else None
    ver_file = os.path.join(proj, "ProjectSettings", "ProjectVersion.txt") if proj else None
    ver = None
    if ver_file and os.path.isfile(ver_file):
        with open(ver_file, encoding="utf-8", errors="replace") as f:
            for line in f:
                if "m_EditorVersion:" in line:
                    ver = line.split(":", 1)[1].strip()
                    break
    ok = bool(exists and proj and ver)
    if matrix.SUITE == "fork":
        name = matrix.FORK_CASES[spec["scenario"]]
        model = Path(matrix.FORK_DIR) / "models" / ("Red" if name == "Red" else "Blue")
        fork_assets.check_project(Path(path), name, model)
    gate(probes._gate("PASS" if ok else "FAIL", "prefab_specimen_exists",
                      path=path, exists=exists, unity_project=proj,
                      editor_version=ver, why=spec["why"],
                      note=("prefab が Assets 配下に無い、または "
                            "ProjectSettings\\ProjectVersion.txt が無い"
                            if not ok else "")),
         case=prefab_specimen, axis="入力形式:prefab")


def test_prefab_project_has_ma(prefab_specimen, gate, require_specimen):
    r"""検体の Unity プロジェクトに MA(と NDMF)が導入されていること。

    NDMF が無いと `DiveToPalworldExporter.BakeNdmf` は例外を投げず
    `D2P: NDMF未導入のためベイクをスキップ` と書いて素通りする。
    つまり **MA 検体のつもりで MA を通っていない**輸出物ができあがる。
    そのすり抜けを起こしうる構成かどうかを、起動前に静的に見る。
    """
    spec = matrix.PREFAB_SPECIMENS[prefab_specimen]
    require_specimen(spec["path"], prefab_specimen)
    proj = matrix.prefab_unity_project(spec["path"])
    if not proj:
        pytest.skip("Unity プロジェクトが解決できない(inventory 側で FAIL 済み)")
    pkg_dir = os.path.join(proj, "Packages")
    installed = sorted(os.listdir(pkg_dir)) if os.path.isdir(pkg_dir) else []
    need = ["nadena.dev.modular-avatar", "nadena.dev.ndmf"]
    missing = [n for n in need if n not in installed]
    if matrix.SUITE == "fork" and not missing:
        fork_assets.check_packages(Path(proj), Path(matrix.FORK_DIR) / "downloads")
    gate(probes._gate("PASS" if not missing else "FAIL", "prefab_project_has_ma",
                      unity_project=proj, missing=missing,
                      installed=[p for p in installed if not p.endswith(".json")],
                      expects_bake=spec.get("ma_expected", True)),
         case=prefab_specimen, axis="Unityパッケージの静的検査")


def test_prefab_name_collision(gate):
    """Use two different inputs with the same filename and keep fixtures isolated."""
    pair = [s["path"] for s in matrix.PREFAB_SPECIMENS.values() if s.get("collision_group")]
    assert len(pair) == 2 and len(set(map(os.path.basename, pair))) == 1
    assert len(set(map(os.path.abspath, pair))) == 2
    if matrix.SUITE == "fork" and all(os.path.isfile(p) for p in pair):
        assert len({fork_assets.digest(p) for p in pair}) == 2
        assert len({fork_assets.digest(Path(p).with_suffix(".fbx")) for p in pair}) == 2

    suite = Path(probes.EXPORTS_DIR).resolve()
    legacy = Path(matrix.FLAT_EXPORT_DIR).resolve()
    defaults = [Path(matrix.prefab_default_export_dir(p)).resolve() for p in pair]
    isolated = ((Path(matrix.REPO_ROOT) / "work" / "u53_cov").resolve() in suite.parents
                and all(suite != p and suite not in p.parents and p not in suite.parents
                        for p in defaults + [legacy]))
    gate(probes._gate("PASS" if isolated and legacy not in defaults else "FAIL",
                      "prefab_export_isolated_from_default",
                      suite_export_dir=str(suite), default_would_be=list(map(str, defaults)),
                      existing_specimen_dir=str(legacy)),
         case="prefab_collision", axis="入力形式:prefab(同名衝突)")


def test_prefab_collision_is_declared(gate):
    """A shared default export folder is now a failure."""
    outputs = {key: matrix.prefab_default_export_dir(spec["path"])
               for key, spec in matrix.PREFAB_SPECIMENS.items()}
    unique = len({os.path.normcase(p) for p in outputs.values()}) == len(outputs)
    gate(probes._gate("PASS" if unique else "FAIL", "prefab_default_out_collides",
                      outputs=outputs), case="prefab_collision", axis="入力形式:prefab(同名衝突)")


def test_prefab_export_folder_matches_gui_and_cli(tmp_path):
    """Check the real output paths without starting Unity or touching user projects."""
    csc = Path(os.environ.get("WINDIR", "")) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    if os.name != "nt" or not csc.is_file():
        pytest.skip("Requires Windows PowerShell and the .NET Framework C# compiler")
    root = Path(matrix.REPO_ROOT)
    runner = tmp_path / "Probe.cs"
    runner.write_text("""
using System;
using System.IO;
using System.Text;
using System.Runtime.Serialization;
namespace DiveToPalworld
{
    public partial class MainForm
    {
        public static void Probe(string[] args)
        {
            var form = (MainForm)FormatterServices.GetUninitializedObject(typeof(MainForm));
            form.workRoot = args[0];
            foreach (string path in new[] { args[1], args[2], args[1], args[2] })
            {
                string dir = PrefabExportFolder(form.workRoot, path);
                string fbx = Path.Combine(dir, "Pilot.fbx");
                string job = Path.Combine(form.workRoot, form.AvatarWorkName(fbx));
                Directory.CreateDirectory(job);
                File.WriteAllText(Path.Combine(job, "job.json"),
                    "{\\"vrm_path\\":\\"" + form.J(fbx) + "\\"}");
                Console.WriteLine(Path.GetFileName(dir) + "/" + Path.GetFileName(job));
            }
        }
    }
    class ProbeProgram { static void Main(string[] args) { MainForm.Probe(args); } }
}
""", encoding="utf-8")
    exe = tmp_path / "Probe.exe"
    subprocess.run([str(csc), "/nologo", "/codepage:65001", "/out:" + str(exe),
                    "/main:DiveToPalworld.ProbeProgram", "/r:System.Drawing.dll",
                    "/r:System.Windows.Forms.dll", str(root / "app/DiveToPalworld.cs"), str(runner)],
                   cwd=tmp_path, check=True, timeout=40)
    pair = [tmp_path / p / "Pilot.prefab" for p in ("青 [A]", "赤 B")]
    for path in pair:
        path.parent.mkdir()
        path.touch()
    workspace = tmp_path / "temporary work"
    result = subprocess.check_output([str(exe), str(workspace), *map(str, pair)],
                                     cwd=tmp_path, timeout=30).decode("ascii").splitlines()
    assert len(result) == 4 and result[:2] == result[2:]
    dirs, jobs = zip(*(line.split("/") for line in result[:2]))
    assert len(set(dirs)) == len(set(jobs)) == 2

    def resolve(path, *options):
        script = root / "pipeline/cli/export_from_unity.ps1"
        output = subprocess.check_output(["powershell.exe", "-NoProfile", "-ExecutionPolicy",
                                          "Bypass", "-File", str(script), "-Prefab", str(path),
                                          "-ResolveOutOnly", *options], cwd=tmp_path, timeout=30)
        folder, = [s.split("=", 1)[1] for s in output.decode("utf-8").splitlines()
                   if s.startswith("D2P_OUT=")]
        return Path(folder)

    for path, folder in zip(pair, dirs):
        expected = Path(matrix.prefab_default_export_dir(path))
        assert resolve(path) == expected == root / "work" / folder
    explicit = tmp_path / "custom [folder]"
    assert resolve(pair[0], "-Out", str(explicit)) == explicit
    assert not explicit.exists()


def test_prefab_path_wiring(gate):
    r"""GUI → export_from_unity.ps1 → Exporter の経路が存在すること。

    (旧 `test_inputs.py::test_prefab_path_static` をこちらへ移した。
    検体がある今も、**配線が消えていないこと**の退行検知としては有効。)
    """
    repo = matrix.REPO_ROOT
    parts = {
        "GUI が .prefab を受ける": (os.path.join(repo, "app", "DiveToPalworld.cs"), ".prefab"),
        "Unity ヘッドレス輸出スクリプト": (
            os.path.join(repo, "pipeline", "cli", "export_from_unity.ps1"), "-Prefab"),
        "Unity 側 Exporter": (
            os.path.join(repo, "unity", "DiveToPalworldExporter.cs"), "humanoid"),
        "Exporter が NDMF ベイクを呼ぶ": (
            os.path.join(repo, "unity", "DiveToPalworldExporter.cs"),
            "nadena.dev.ndmf.AvatarProcessor"),
    }
    missing = []
    for label, (path, needle) in parts.items():
        if not os.path.isfile(path):
            missing.append((label, "ファイルが無い", path))
            continue
        with open(path, encoding="utf-8", errors="replace") as f:
            if needle.lower() not in f.read().lower():
                missing.append((label, "目印 '{}' が無い".format(needle), path))
    gate(probes._gate("PASS" if not missing else "FAIL", "prefab_path_exists",
                      missing=missing, checked=sorted(parts)),
         case="prefab_static", axis="入力形式:prefab")


# ---------------------------------------------------------------------------
# 端から端まで(Unity 輸出 → 変換 → pak)。--allow-unity + --allow-convert が要る
# ---------------------------------------------------------------------------

@pytest.mark.unity
@pytest.mark.slow
def test_prefab_end_to_end(prefab_specimen, unity_export, build, allow_convert,
                           gate, recorder):
    r"""**prefab を投げたら pak が出る**ことを、1体まるごと通して確かめる。

    段:
      1. Unity ヘッドレス輸出(MA/NDMF ベイク込み)→ FBX + humanoid.json
      2. **ベイクが実際に走ったか**を unity_export.log の実行痕で判定
      3. その FBX を通常の変換へ投入 → ゲート A(exit0)/B(pak)/C(preflight)/D(UE非依存)

    2 を入れてあるのが肝。1 と 3 だけだと「MA が素通りしていても全部 PASS」になる
    ——DEV_NOTES(29)§4 で4件踏んだのと同じ形。
    """
    import gates as shipcheck_gates

    spec = matrix.PREFAB_SPECIMENS[prefab_specimen]
    case = prefab_specimen   # 検体キーがすでに prefab_ 始まり

    rc, stdout, unity_log, out_dir = unity_export(case, prefab_specimen)

    gate(probes.gate_unity_export("unity_export", rc, stdout, unity_log, out_dir),
         case=case, axis="入力形式:prefab")
    gate(probes.gate_ma_bake_executed("ma_bake_executed", unity_log,
                                      expected=spec.get("ma_expected", True)),
         case=case, axis="MA(Modular Avatar)対応")

    fbx = sorted(f for f in os.listdir(out_dir) if f.lower().endswith(".fbx"))
    fbx_path = os.path.join(out_dir, fbx[0])
    humanoid = os.path.join(out_dir, "humanoid.json")

    res = build(case, prefab_specimen, allow_convert=allow_convert,
                path_override=fbx_path, humanoid_override=humanoid)

    gate(shipcheck_gates.gate_a_convert_exit0(res), case=case, axis="入力形式:prefab")
    gate(shipcheck_gates.gate_b_pak_exists(res), case=case, axis="入力形式:prefab")
    gate(probes.gate_preflight("C_preflight", res.log_text), case=case,
         axis="入力形式:prefab")
    gate(shipcheck_gates.gate_d_noue_provenance(res.build_dir), case=case,
         axis="UE非依存")

    # アトラス化 前後の見た目(パッチ単位NCC、2026-07-26新設)。
    # 既知の限界: prefab_flatver2_agyo のような bindポーズ自体のズレは
    # パッキング前後で同じように壊れるため、このゲートでは検出できない。
    job_dir = os.path.dirname(res.job_path)
    if matrix.SUITE == "fork":
        import fork_assets
        fork_assets.check_pilot_arms(job_dir)
    blender_exe = (res.job_dict or {}).get("paths", {}).get("blender_exe")
    gate(probes.gate_atlas_patch_ncc("atlas_patch_ncc", job_dir, blender_exe),
         case=case, axis="入力形式:prefab")


@pytest.mark.unity
@pytest.mark.slow
def test_same_name_prefabs_produce_different_paks(build, allow_convert, gate, unity_export):
    r"""**同名 prefab 2体が、本当に別物として最後まで通ること。**

    同名の別モデルを個別に変換し、最終的なPAKでの取り違えを検出する。

    前段の輸出・変換は `test_prefab_end_to_end` が済ませているので、
    ここはキャッシュされたビルド結果を突き合わせるだけ(追加の Unity 起動なし)。
    """
    import hashlib

    group = [n for n, s in matrix.PREFAB_SPECIMENS.items()
             if s.get("collision_group")]
    assert len(group) == 2, "同名グループが2体そろっていない"

    paks = {}
    for name in group:
        case = name   # 検体キーがそのままケース名(end_to_end 側と一致させること)
        rc, _, log, out_dir = unity_export(case, name)
        assert rc == 0 and probes.gate_ma_bake_executed("bake", log).status == "PASS"
        fbx = sorted(f for f in os.listdir(out_dir) if f.lower().endswith(".fbx"))
        assert len(fbx) == 1, fbx
        res = build(case, name, allow_convert=allow_convert,
                    path_override=os.path.join(out_dir, fbx[0]),
                    humanoid_override=os.path.join(out_dir, "humanoid.json"))
        assert res.exit_code == 0 and res.pak_path and os.path.isfile(res.pak_path)
        with open(res.pak_path, "rb") as f:
            paks[name] = (hashlib.sha1(f.read()).hexdigest(), res.pak_path)

    if matrix.SUITE == "fork":
        gate(probes.distinct_base_textures({k: p[1] for k, p in paks.items()}),
             case="prefab_collision", axis="入力形式:prefab(同名衝突)")
    digests = {v[0] for v in paks.values()}
    gate(probes._gate("PASS" if len(digests) == len(paks) else "FAIL",
                      "same_name_prefabs_are_distinct",
                      paks={k: {"sha1": v[0], "path": v[1]} for k, v in paks.items()},
                      note=("pak が一致した場合、どこかがファイル名を鍵にして"
                            "成果物を共有している(片方が他方に化けている)")),
         case="prefab_collision", axis="入力形式:prefab(同名衝突)")
