Uchinoko for Palworld　UE4SS版 / Local avatars

【導入 / Installation】
Palworldを終了し、UE4SS本体を別途準備してください。受け取った人はUchinokoで変換する必要はありません。
通常の置き換えPAK、以前の自分専用ZIP、直接適用、同じアバターの旧版を外してください。
Close Palworld. UE4SS is required separately. No conversion is needed.
Disable normal replacements, obsolete standalone versions, direct installs and duplicate avatars.

@LAYOUT@

「自分と他人」の _1_P.pak は、選んだ性別・防具の胴を通常の _P.pak より優先します。
同じ優先度以上の衣装MODには負けることがあります。更新時はMO2で「置き換え」を選び、旧PAKを残さないでください。
For “Me and others”, _1_P.pak takes priority over ordinary _P.pak files for the selected outfits.
Other patches of equal or higher priority may still win. Use Replace in MO2 so older PAKs are removed.

このZIPをMO2で1つのMODとしてインストールし、有効にします。ゲーム内で防具を着替えると姿が変わります。
制御用のLuaも入っています。UE4SS版のZIPは1つだけ有効にしてください。
Install this ZIP as a single MO2 mod. Switch avatars by changing outfits in game.
The control script is included. Keep only one UE4SS avatar bundle active.

【対象防具 / Avatars and outfits】
calm は髪と頭飾りの揺れ抑制、gliders は滑空装備の倍率、weapons は武器サイズ補正、
seats は椅子やベンチでの腰の高さ補正です。
「自分だけ」は自分のキャラクターが対象です。「自分と他人」は同じ性別・防具のほかの人も対象です。
表示が変わるのは自分の画面だけです。相手にモデルは送信されません。
「自分と他人」はPAKで胴を置き換え、UE4SSで元の頭・髪・頭装備を隠します。
元の頭が重なる場合は、UE4SSが動作しているか、制御用Luaと設定が同じ版か確認してください。
「自分と他人」は試験機能です。マルチプレイでは参加先のルールを確認してください。
倍率は変換時の設定です。PAKと .uchinoko ファイルは名前を変えずセットで使います。
滑空装備や武器の大きさと着座位置の補正は試験版です。
「武器サイズ補正」をオフにすると武器は元のサイズのままなので、手や背中からずれて見えることがあります。
Keep each .pak and .uchinoko pair together.
“Me only” changes your character. “Me and others” also changes players in matching outfits.
Changes are visible on your screen only. Models are not sent to other players.
For “Me and others” the PAK replaces the outfit. UE4SS hides the original head, hair and headgear.
If two heads appear, check that UE4SS is running and the controller and profiles are from the same version.
Multiplayer support is experimental. Check server rules before playing.

@AVATARS@
【確認 / Troubleshooting】
変更はゲームの次回起動から反映されます。UE4SS.log の [UchinokoLocal] を確認してください。
Restart the game after changes. Look for [UchinokoLocal] in UE4SS.log.
