Uchinoko for Palworld　自分だけに適用（UE4SS版）

先にPalworldを終了してください。対応するUE4SS本体は別途必要です。
このZIP内の Content と Binaries はセットです。PAKだけを入れても動きません。
以前の通常版（_PlayerSwap_P.pak）を無効にし、自分専用版は1つだけ有効にします。

【手動でゲームに入れる場合】
ZIPを展開して、Content と Binaries の両フォルダを Palworld\Pal に入れます。
Binaries の中身が既存の Palworld\Pal\Binaries に合流する形です。

  Palworld\Pal\Content\Paks\@PAK@
  Palworld\Pal\Binaries\Win64\ue4ss\Mods\UchinokoLocal\Scripts\main.lua

【MO2で使う場合】
MO2にこのZIPをインストールして、MODのフォルダを開きます。
以下は、MOD直下の Content がゲームの Pal\Content に反映される環境の例です。

■ Binaries も Pal\Binaries に反映される場合
  MOD直下に Content と Binaries を並べます。

■ Root Builder で Binaries を配置する場合
  MODフォルダの中に Root\Pal を作り、Binaries フォルダごとそこへ移動します。
  Content はこれまでどおりMOD直下です。配置例は次のとおりです。

  mods\@MOD@\Content\Paks\@PAK@
  mods\@MOD@\Root\Pal\Binaries\Win64\ue4ss\Mods\UchinokoLocal\Scripts\main.lua

  @MOD@ の部分は、MO2で付けたMOD名に読み替えてください。
  Root\Pal\Binaries\Binaries のように同じフォルダを二重にしないでください。

どの方法でも、main.lua だけを抜き出さず、UchinokoLocal 内の enabled.txt と
uchinoko-local-v1.json も一緒に置きます。この説明書はゲームに入れなくて大丈夫です。

【ZIP名の見方】
_Gliders はグライダーとウイングパック、_Weapons は武器をアバターと同じ倍率に
合わせる設定です。_Seat は椅子やベンチで腰の高さだけを滑らかに合わせます。
_HairCalm は髪や頭飾りの揺れ方が不自然なときに使います。揺れの追加はしません。
補正は試験中です。
「武器サイズ補正」をオフにすると武器は元のサイズのままなので、手や背中からずれて見えることがあります。

【動作確認】
MO2を使う場合はMO2から起動します。変換対象の防具を着てから、対象外の防具に
着替えてみてください。元の姿に戻れば切り替え成功です。反映されないときは
Palworld\Pal\Binaries\Win64\ue4ss\UE4SS.log で [UchinokoLocal] を検索してください。
