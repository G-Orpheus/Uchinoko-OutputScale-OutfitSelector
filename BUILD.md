# ビルド手順

この文書は、非公式改変版 `Uchinoko for Palworld v2.2.13.30 pw11_local_test` のソースから、一般ユーザー向け配布物を再作成する手順です。

## 必要環境

- Windows 10またはWindows 11（64-bit）
- .NET Framework 4.8
- Windows PowerShell 5.1以上、またはPowerShell 7
- ZIPを作成できる空き容量

追加のNuGetパッケージやVisual Studioプロジェクト生成は不要です。GUIはWindows付属の.NET Framework C#コンパイラでビルドします。配布に必要な `ooz.pyd`、`python3.dll`、`pyooz-*.dist-info` は `assets\blender_patch\` に収録されています。

## GUI実行ファイルだけをビルドする

ソースZIPを展開し、そのルートで次を実行します。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\app\build_app.ps1
```

成功すると、ソースルートに `Uchinoko.exe` が生成されます。

## 一般ユーザー向け配布ZIPを作る

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build\make_dist.ps1 `
  -Version v2.2.13.30 `
  -Suffix _pw11_local_test
```

生成先:

```text
dist\Uchinoko_for_Palworld_v2.2.13.30_full_pw11_local_test.zip
```

公開時は、このファイルを次の名前へ変更します。

```text
Uchinoko_for_Palworld_v2.2.13.30_pw11_local_test.zip
```

`make_dist.ps1` は、GUIを改めてコンパイルした後、実行時に必要なファイルだけをステージングし、テスト、開発ツール、キャッシュ、ログ、一時展開フォルダを除外してZIPを作成します。

## 問い合わせ・更新機能について

この版には、診断情報の外部送信機能、元作者側サービスへの送信処理、元作者側の更新確認、更新通知、自動更新は含まれていません。診断ログはクリップボードへコピーするだけです。

Blender未導入時の初回実行では、`pipeline\cli\ensure_blender.ps1` がBlender公式配布元からBlender 4.3.2を取得する場合があります。これはアプリの実行時セットアップであり、ソースや配布ZIPのビルドには不要です。

## ビルド後の最低限の確認

```powershell
.\Uchinoko.exe --check-i18n .\work\check-i18n
.\Uchinoko.exe --check-palworld-compat .\work\check-palworld-compat
.\Uchinoko.exe --check-apply-language .\work\check-apply-language
.\Uchinoko.exe --check-sanitize-clipboard .\work\check-sanitize
```

各コマンドの終了コードが `0` であることを確認してください。実ゲーム内確認には、利用者が権利を持つVRMとPalworldのインストールが別途必要です。

## VRMに埋め込まれた画像の検証

`python -m pytest tests/test_embedded_texture.py tests/test_alpha_pipeline.py -q` で、複製した画像の読み込み順、同名の外部ファイルとの区別、保存失敗時の既存ファイルの保持と後片付け、透明度の集計を検査します。実変換ではPNGとJPEGが混在するVRMを使い、各テクスチャのPNGヘッダー、縦横のサイズ、デコード後の画素を元の画像と照合してください。

## アトラスの境界をまたぐUVの検証

`python -m pytest tests/test_atlas_repeat.py tests/test_alpha_pipeline.py -q` で、画像の上下左右の繰り返し、透明度、同じ画像を使う複数の材質、男女で範囲が異なる場合の検出を確認します。既存のグリッドとUVのテストは `python pipeline/py/test_vp_atlas.py` で実行できます。

実変換では `build/atlas/uvbake_report_{female,male}.json` の対象スロットに `repeat_window` があり、`applied=true`、`out_of_cell=false` であることを確認します。男女とも `##ATLAS_VISUAL_CHECK##` のNCCが0.95以上で、PAKの事前検査にも合格することを確認してください。

## 単色メッシュの検査

`powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\devtools\test.ps1 tests/test_solid_uv.py --allow-convert --require-specimens -q` は、BlenderでUVのないテスト用メッシュを作り、単色だけの場合と複数の色を使う場合の座標、面数、法線、接線、ウェイトを検査します。外部モデルやゲームの起動は不要です。

## 配布前の確認

前版 v2.2.13.24 の[検証結果と実機での制限事項](docs/REPORT_PALWORLD_1_1_1_24.md)に、通常の検査で省略される項目の内訳も記載しています。

開発用の検査環境は本体ZIPに入りません。Windows の 64 ビット版 Python 3.12 で、初回だけ次の2行を実行します。

```powershell
python -m venv work\test-venv
.\work\test-venv\Scripts\python.exe -m pip install -r requirements-test.txt
```

通常の検査は次のコマンドで実行できます。実変換やゲーム起動は行いません。引数を省略すると全テストを対象にし、未実施の理由も表示します。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\devtools\test.ps1
.\work\test-venv\Scripts\python.exe -m pytest tests\shipcheck\selftest -q
```

フォーク用の検体を初めて準備するときは、Blender 4.3.2 を用意してから次を実行します。公開VRMとUnity用パッケージを取得し、SHA-256を照合して、このフォーク用の検体を作ります。再確認時は `--fetch` を外せます。

```powershell
.\work\test-venv\Scripts\python.exe .\devtools\prepare_fork.py --fetch
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\devtools\test.ps1 tests --require-specimens -q -rs
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\coverage\run_overnight.ps1
```

- `fork` が既定です。`--require-specimens` は対象の検体や対応Unityの検出失敗をエラーにします。`SKIP` は未検証です。元の開発者用の検体表は `--specimen-set original` で指定できます。
- 一括検査は実変換を行います。Unityでの合成と書き出しを含める場合は認証済みのEditorを用意し、`run_overnight.ps1` に `-Unity` を付けます。準備方法、検査の違い、素材の入手先は [検体の準備](tests/coverage/SPECIMENS.md) を参照してください。
- `--run-dir` で全体の保存先を指定すると、coverage と shipcheck の記録は別々のサブフォルダに入ります。出力先は毎回新しいフォルダを使います。
- `tests/shipcheck/test_shared_cache.py --allow-game-data` は実際のPAKを読み取り、一時フォルダで共有キャッシュを検査します。`D2P_TEST_PAK` でPAKを指定できます。Blenderの展開検査には `D2P_TEST_BLENDER_ZIP` で公式の4.3.2 Windows x64版ZIPを指定します。
- 同名Prefabの既定の書き出し先は入力の絶対パスで区別します。Windowsでは `tests/coverage/test_prefab.py::test_prefab_export_folder_matches_gui_and_cli` が、GUIとPowerShellの出力先、変換設定の使い分け、明示した `-Out` の維持を検査します。単独で調べる場合は `pipeline/cli/export_from_unity.ps1 -Prefab <入力ファイル> -ResolveOutOnly` でUnityを起動せずに出力先を確認できます。
- 実変換とUnityの書き出しはそれぞれ `--allow-convert` と `--allow-unity` で明示します。Unityプロジェクトへの書き込みがあるため専用のコピーを使います。元の開発環境で使っていたゲーム操作用の補助スクリプトはこのフォークに揃っていません。`--allow-machine` は通常の検査では指定しません。

配布前に、同じビルドの実行ファイルを梱包前に保存し、ZIP内のファイルと照合します。照合用のフォルダは毎回新しい名前にしてください。すでに存在するEXEは上書きしません。リポジトリ直下の `Uchinoko.exe` をそのまま使う従来の検査では `--built-exe` を省略できます。

```powershell
$check = New-Item -ItemType Directory -Path (Join-Path work ("zip-check-" + [guid]::NewGuid()))
$exe = Join-Path $check.FullName "Uchinoko.exe"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build\make_dist.ps1 -Version v2.2.13.30 -Suffix _pw11_local_test -CheckExeOut $exe
if ($LASTEXITCODE) { throw "ビルド失敗" }
.\work\test-venv\Scripts\python.exe devtools\release.py dist\Uchinoko_for_Palworld_v2.2.13.30_full_pw11_local_test.zip --out-dir $check.FullName --built-exe $exe
```

ZIP内のファイル一覧と内容、パイプラインの鮮度、固定素材のSHA256、DLLの依存先を検査します。公開・インストール・ゲームの起動は行いません。Blenderの展開後に確認するDLLは `dlls.json` の `deferred` に出ます。`devtools/runtime_attestation.json` は固定素材の照合用です。変更時は素材の出所と実際の差分を確認し、対象の項目だけを更新します。配布条件やゲーム内での動作は別に確認してください。

## MO2用ZIPとプレビューの検証

`python -m pytest tests/test_local_bundle.py tests/test_local_export.py tests/test_local_controller.py tests/test_local_fit.py tests/test_local_avatar.py tests/test_outfit_names.py tests/test_preview_surface.py -q` で、MO2用ZIPの通常版・UE4SS版とRoot Builderの有無、チェック対象・アバター別補正・重複防具の案内、ZIPの格納先、通常版とUE4SS版の分離、失敗時の既存ZIP保護、頭の揺れの変更範囲、変換時の対象防具、5言語の表示、輪郭メッシュの判定を確認できます。ゲームへの導入は行いません。

`lupa.lua54` がある環境では、出力したLuaでインベントリの所有者と撮影用モデルの照合、キャラ作成画面の除外、対象防具と対象外の切り替え、滑空装備・手持ち武器・背中の武器の独立した倍率設定と着脱、他プレイヤー、別の書き込み、地面座り、前後左右を動かさない着座と立ち上がり、インベントリを開いたままの部品取得と再検索の回数、回転した親に付くグライダーの展開時・滑空時の取っ手の位置、装備の取り付けが遅れた場合と展開中断時の処理を模擬します。制御用Luaの2通りの配置と、アバター別のファイル名、重複防具の除外、脱着をまたぐ補正の切り替えも検査します。ゲーム内ではインベントリの開閉と着替え、同じ服での滑空とウイングパック、武器の持ち替え・収納・発射位置、対象外への着替え、椅子と地面座り、立ち上がりの各動作を別途確認してください。

## 防具名の検証

`python -m pytest tests/test_outfit_names.py tests/test_outfit_selection.py -q` で、旧版58件と1.1.1の76件を検査します。WindowsのC#コンパイラがある場合、実際の選択画面の部品で5言語の表示名、日本語と旧IDでの検索、選択の復元、競合表示を確認します。削除の検査は一時フォルダの模擬MODで実施し、行選択とチェックの区別、キャンセル、複数件の削除、未選択のMODと元ファイルの保持を確認します。

表示名はSteam版1.1.1の `DT_CharacterCreationMeshPresetTable_Equipments` で各メッシュの装備を特定し、各言語の `DT_ItemNameText_Common` と照合しました。`Default_EquipBody` には「初期服（胴防具なし）」のように用途を示す表示名を付けています。耐熱精錬金属アーマーは女性用が `Iron001_v02_2`、男性用が `Iron001_v02` です。表示名だけを共通にし、保存と変換には元のIDを使います。

## VRMの揺れ対応表示の検証

`python -m pytest tests/test_sway_support.py tests/test_palworld_11.py -q` で、SpringBoneの有無、変換できる列数、物理揺れがオフの場合の出力、FBX入力、誤検出への対処を検査します。WindowsのC#コンパイラがある場合はテスト用にフォームを非表示で作り、5言語の表示、プレビューの更新、別入力への切り替えと作業名の衝突も確認します。

## UE4SS版の検証

`python -m pytest tests/test_local_controller.py tests/test_local_bundle.py -q` で、自分専用の旧形式（/1）、旧版の自他用（/2）、胴防具をPAKで置換する自他用（/3）の読み分けと、倍率に応じた着座・滑空補正を検査します。`tests/test_local_avatar.py` では、PAKに残す防具と除外する共通部品、インベントリでの表示復帰、マテリアル不一致時の処理も確認します。Luaの模擬環境で参加、一覧の順序変更、着替え、離脱、マップ移動を検査します。実際のマルチプレイの検証では、同じ防具の2人がいる状態で「自分だけ」と「自分と他人」を切り替え、対象外の服に戻した側だけが復元されるか確認します。

`python -m pytest tests/test_local_avatar.py -q` でPAK、適用・解除、復旧を検査します。任意の検証用依存 `lupa.lua54` が利用可能なら、同じ服の他プレイヤーを含むLuaの模擬テストも実行します。ユーザー向け配布物にこの依存は含めません。検証範囲とゲーム内での確認項目は [初版の試験記録](docs/REPORT_LOCAL_ONLY_2_2_13_4.md) と [1.1.1の実機記録](docs/REPORT_UE4SS_2_2_13_5.md) を参照してください。
