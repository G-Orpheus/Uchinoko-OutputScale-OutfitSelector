Uchinoko for Palworld　共通制御MOD（UE4SS用）

【初回の準備】
1. ゲームを終了します。UE4SS本体は別途必要です。
2. 通常版PAK、旧版の自分専用ZIP、Uchinokoからの直接適用は外してください。
   旧版の自分専用ZIPには専用のmain.luaがあります。新しい共通制御MODとは併用できません。
3. この共通制御ZIPを1つだけ有効にします。アバターは入っていません。
   UE4SS版の一括ZIPには共通制御MODが入っているので、両方を有効にしないでください。

【MO2】
このZIP内の配置は以下のとおりです。
  @PATH@Scripts\main.lua
  @PATH@enabled.txt
Root Builder用は Root\Pal\Binaries を配置済みです。Root フォルダを残します。
Binaries を Pal\Binaries に直接反映できる環境なら、通常配置の共通制御ZIPを使います。
手動導入ならZIP内の Binaries フォルダを Palworld\Pal に入れます。

【アバターの追加と切り替え】
「MO2用ZIP出力…」で「アバターのみ」を選んで作ったZIPを別のMODとして入れます。
アバターZIPの Content はMOD直下に置きます。Root Builder用でも同じです。
共通制御MODと使いたいアバターを有効にしてMO2から起動してください。
ゲーム中は着ている防具で切り替わります。追加や変更はゲームを終了してから行います。
同じアバターの設定違いは1つだけ使ってください。

同じ性別の同じ防具に複数のアバターが重なると、その防具だけ元の姿を使います。
起動後に Palworld\Pal\Binaries\Win64\ue4ss\UE4SS.log を開き、
[UchinokoLocal] の Avatar（読込）、Outfit conflict（防具の重複）を確認してください。
重複した場合は片方を無効にするか、変換対象を分けてフル変換し直します。
