# 変換テストに使う検体の準備

テスト用データを配布ZIPやGitに入れないでください。検体はリンク先の利用条件を確認して手元で準備します。ここでのSHA-256はこのフォークで検査したファイルの照合用です。元の開発者の手元のファイルとのバイト単位の一致は未確認です。

## フォークの標準検査

`fork` が既定です。普段の検査に元の開発者のUnityプロジェクトや個人のVRMは要りません。[BUILD.md](../../BUILD.md#配布前の確認) のテスト用Pythonと、変換用のBlender 4.3.2、VRMアドオンを準備します。次のコマンドはリポジトリ直下で実行します。

Blender 4.3.2 がまだない場合は、次のコマンドでリポジトリ内の `assets/tools` に変換用のBlenderを準備できます。製品の初回セットアップと同じ処理です。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\pipeline\cli\ensure_blender.ps1 -AppRoot .
```

### 1. 検体を用意する

```powershell
.\work\test-venv\Scripts\python.exe .\devtools\prepare_fork.py --fetch
```

初回は下表の公開VRM 7体と [Modular Avatar 1.20.1](https://github.com/bdunderscore/modular-avatar/releases/tag/1.20.1)、[NDMF 1.15.4](https://github.com/bdunderscore/ndmf/releases/tag/1.15.4) の不足分をダウンロードし、[固定したSHA-256](fork_assets/sources.json) を照合します。ダウンロードを許可するのは `--fetch` を付けたときだけです。既存ファイルの内容が違う場合は上書きせずに止まります。

`test/vrm/` に公開VRM、`work/fork-qa/` に確認用のVRM、FBX、Unity用の素材を置きます。再確認には `--fetch` を外してください。BlenderでFBXを読み直し、ボーン、頂点の重み、UV、材質、衣装の形を調べます。テスト用素材を作り直す場合は既存の `work/fork-qa/` を別名で退避してから再実行します。配布ZIPとGitには含めません。

初回セットアップの展開検査も行う場合は、準備コマンドに `--with-blender-zip` を追加します。製品のインストーラーが指定する公式ZIP（約405 MB）とSHA-256を使用します。ダウンロード先は `work/fork-qa/downloads/` です。厳格検査では `devtools/test.ps1` がこのZIPを検出します。手元に同じZIPがある場合は `D2P_TEST_BLENDER_ZIP` にパスを指定しても構いません。

### 2. 検査を選ぶ

```powershell
# 普段の検査。新規の変換、Unity、Palworld の起動なし
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\devtools\test.ps1

# 不足している検体や Unity 2022.3 の検出失敗をエラーにする
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\devtools\test.ps1 tests --require-specimens -q -rs

# VRM と FBX を PAK まで変換する。内容の一致するキャッシュは再利用する
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\coverage\run_overnight.ps1

# 上記に Unity での合成と書き出しを追加する。認証済みの Editor が必要
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\coverage\run_overnight.ps1 -Unity
```

Unityでの実検査には Editor 2022.3、ライセンス、初回のUnityパッケージ解決が必要です。検査は画面を表示しないため、起動前に [Unity Hub のライセンス管理](https://docs.unity.com/en-us/hub/manage-license) から有効なライセンスを確認します。Editorの検出先は `D2P_UNITY_HUB_ROOT`、Hubの標準フォルダの順で確認します。どちらも利用できず環境変数が未指定なら、検出テストとフォークの実検査に限り `devtools/test.ps1` が `work/test-unity/2022.3.22f1/Editor/Unity.exe` などを探します。[Unity 2022.3.22f1 の配布元](https://unity.com/releases/editor/whats-new/2022.3.22f1) も参照してください。

配布前にファイル構造も詳しく見る場合は、次のコマンドが使えます。上の変換検査とキャッシュを共用します。2行目はインストール済みのPalworldのPAKを読み取ります。どちらもゲームを起動しません。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\devtools\test.ps1 tests/shipcheck/test_offline.py --avatars all --allow-convert --require-specimens -q -rxs
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\devtools\test.ps1 tests --require-specimens --allow-convert --allow-game-data -q -rxs
```

### 3. 何が通ったか確認する

一括実行では `work/u53_cov/reports/<時刻>/` に結果が残ります。`coverage.md` で検体セットとUnityの合成確認数、`tests.jsonl` で各テストの結果、`gates.jsonl` で個々の判定根拠を確認します。`SKIP` は未検証です。Unityを有効にした場合、合成確認数が **4 / 4** で、4件の変換と同名の2件の比較も通っていることを確認します。

| 対象 | 確認すること |
|---|---|
| 公開VRMと逆向きのVRM | VRM 1.0 の Seed-san を基に、形状、スキン、骨格を一緒に180度回転。変換前と変換後の男女それぞれで左右の足先の向きを比較。メッシュのない異常入力は想定した理由で止まることも確認 |
| 同名の `Pilot.fbx` 2件 | 青と赤で服の色、リボンの長さが異なるモデルをBlenderで作成。FBX、ボーン対応表、材質対応表、PNGを検査。PAK内のベーステクスチャが異なることも確認 |
| 設定の反映 | 描画に使われるメッシュと材質をたどり、名前やヘッダーの変更だけで合格にしない。影のみ更新とフル変換は同じアバター名で別々に実行し、材質のヘッダーとデータを照合 |
| Unity用の4プロジェクト | 通常時は装飾Prefab、モデル、生成スクリプト、パッケージの実ファイルを照合。実行時は `work/u53_cov/` 内で全身Prefabを組み立て、製品の書き出し処理でMAの合成、頭への装飾の取り付け、バインド行列の警告、外部コンポーネントの除去、同名の別モデルの独立性を確認 |

元のアバター特有の形状や、FaceEmoそのものとの共存は `fork` では未検証です。逆向きの検体は方向の取り違えを検出するための対照です。元の不具合ファイルと同一ではありません。Blenderが生成したFBXからUnityでのベイク成功を推定することもありません。

## 公開されているVRM

リンクは検査時のコミットに固定しています。ファイル本体を取得し、表のパスに保存します。HTMLやGit LFSのポインターを保存した場合はハッシュが一致しません。PowerShellでは `Get-FileHash -Algorithm SHA256 -LiteralPath 'test/vrm/Seed-san.vrm'` で確認できます。`D2P_TEST_VRM_DIR` を設定すると `test/vrm` の部分だけ置き換えられます。

| 検体と入手先 | 保存先 | 画像数 / マテリアル数 | SHA-256 |
|---|---|---:|---|
| [vrm_kate](https://github.com/PolygonalMind/100Avatars/blob/ff07c2ad0017819c4e5366656ee1e5bcc4029bd4/100Avatars_038/100Avatars_038_Kate.vrm) | `test/vrm/collected/100Avatars_038_Kate.vrm` | 1 / 1 | `d857bca56a26730b4f78872ffa322d11b6f427580e3224d1b1cd43368b50f9de` |
| [vrm_robothead](https://github.com/PolygonalMind/100Avatars/blob/ff07c2ad0017819c4e5366656ee1e5bcc4029bd4/100Avatars_017/100Avatars_017_Voxel/017_Robothead.vrm) | `test/vrm/collected/100Avatars_017_Voxel_Robothead.vrm` | 2 / 1 | `c0b3da64ca4b8f75a067909385c012764a4b78d1c95d88c495b0f2a2cd55e05a` |
| [vrm_alicia051](https://github.com/vrm-c/UniVRM/blob/0c9d3359e661af860938ec250eec79a0ac92df46/Tests/Models/Alicia_vrm-0.51/AliciaSolid_vrm-0.51.vrm) | `test/vrm/AliciaSolid_vrm-0.51.vrm` | 8 / 12 | `237bb02efadf8c13a114af91dd8e860173081457dee87017e51011c448d05dc2` |
| [vrm_no_texture](https://github.com/vrm-c/UniVRM/blob/0c9d3359e661af860938ec250eec79a0ac92df46/Tests/Models/Materials/EmissionMigration_v0.107.0.vrm) | `test/vrm/collected/EmissionMigration_v0.107.0.vrm` | 0 / 6 | `6c0b6e3ee314ad2c2b45d1b7dfa2e79f0e1403cbd013bd2729ba3e3b44374054` |
| [vrm_sample_b](https://github.com/madjin/vrm-samples/blob/e16eb187100149a315ad92c3c9968f1d5baa6c7d/vroid/stable/AvatarSample_B.vrm) | `test/vrm/collected/AvatarSample_B.vrm` | 30 / 19 | `4a271bd3b5a3d19e054fd113ee154635b72e7141f4a8ccbcdba3c7f9cea6ee8d` |
| [vrm_seed](https://github.com/vrm-c/vrm-specification/blob/94e82dd346fa6cf0337c4421728640e5252dd38e/samples/Seed-san/vrm/Seed-san.vrm) | `test/vrm/Seed-san.vrm` | 15 / 17 | `624d0d554bc205bbdc33e22a68a2c3c20edebb3e573011ead8878a65e5329b23` |
| [vrm_vita](https://github.com/1048Toppy-jpg/mixed-presence/blob/caa66c0518ca6b61bdf81d9140c0aea85a43dbe8/unity-client/Assets/VRM/Vita%20vrm1.0/Vita.vrm) | `test/vrm/VitaVRM1.0.vrm` | 28 / 15 | `f4b03bd8a9c2a3675a0b3c8e6844d0530a91923735f03ceac604c233dae58b60` |

- Robothead と Vita はリンク先のファイル名と保存名が異なります。Vita は VRoid Studio 1.20.2 から書き出された VRM 1.0 です。
- `vrm_no_texture` は変換を安全に停止することを調べる検体です。Kate と Robothead は単一テクスチャを使うためアトラス画像比較の対象外です。
- [AvatarSample の利用条件](https://vroid.pixiv.help/hc/ja/articles/4402394424089-AvatarSample-A-Z)と[Vita のモデル情報](https://hub.vroid.com/characters/4593660874193246717/models/7942721847119018516)も参照してください。

## 元の検体で比較したい場合のみ

`--specimen-set original`（一括実行では `-SpecimenSet original`）で元の検体表に切り替えます。元の6組が欠けている場合は `--require-specimens` で失敗します。代替ファイルへの自動切り替えはありません。`original` でUnityの実検査を行うと指定先プロジェクトへ書き込むため、専用のコピーを用意してください。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\devtools\test.ps1 tests/coverage/test_inputs.py tests/coverage/test_prefab.py tests/resolver --require-specimens --specimen-set original -q -rs
```

- `test/vrm/collected/AliciaSolid_vrm-1.00.vrm` は頂点の向きがVRM 0.51のままである既知の問題を含むVRM 1.0です。画像7枚、マテリアル12個です。修正済みの別版では同じ現象を再現できません。
- `work/flatVer2_export` または `D2P_TEST_FBX_DIR` に同じUnityエクスポートから得た `flatVer2.fbx`、`humanoid.json`、`material_map.json`、`unity_export.log` が必要です。
- `C:\UnityP` または `D2P_UNITY_PROJECTS_ROOT` の下に `apron`、`PanShata`、`Agyo`、`Jinbe` の各プロジェクトが必要です。[検体表](matrix.py)の `ORIGINAL_PREFABS` に対象のパスがあります。Prefabだけでなく、ProjectSettings と Modular Avatar、NDMF を含む Packages が必要です。Agyo と Jinbe は同名で中身の異なるPrefabを使います。
- `original` で実際にUnityを書き出しに使う場合はHub標準の場所または `D2P_UNITY_HUB_ROOT` を使用します。
