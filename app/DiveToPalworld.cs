// DiveToPalworld GUI (.NET Framework 4.8 / WinForms / C#5互換)
// ビルド: app\build_app.ps1 (Windows同梱csc.exeを使用、追加ランタイム不要)
//
// ふつうの使い方は3手: VRMを入れる(プレビュー自動生成) → フル変換 → Palworldに適用。
// 肩・影・削除ボーン等は「こだわり設定」を開いた時だけ表示される。
// アバター規約の確認はフル変換時にアバターごとに1回だけ聞く(記憶される)。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace DiveToPalworld
{
    internal enum Lang { Ja = 0, En = 1, Ko = 2, ZhTW = 3, ZhCN = 4 }

    // dev#29(2026-07-29): GUI多言語化(ja/en/ko/zh-TW/zh-CN、オーナー裁定2026-07-29)。
    // ファイル内蔵の文字列テーブル方式(work\rd_29_i18n\PROPOSAL.md の設計に基づく。
    // csc.exe直コンパイル=.resx不可のため)。対象は画面のUI文字列(ボタン・ラベル・
    // ツールチップ・MessageBox・タイトル)を対象とする。
    // 診断ログ本文(AppendLog/BuildDiagnosticsText経由でlogBox・sessionLogへ
    // 流れる文字列)は意図的に対象外。
    // キーの完全性(5言語とも非空)は `Uchinoko.exe --check-i18n <outDir>` で機械検査
    // できる(MainForm.CheckDictionaryCompleteness/CheckI18nCli参照)。
    internal static class Strings
    {
        internal static Lang Current = Lang.Ja;

        internal static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]> {
            // 2026-07-30 オーナー裁定: 言語選択ラベルは言語によらず英語"Language"に統一
            { "LabelLanguage", new[] { "Language", "Language", "Language", "Language", "Language" } },
            { "TipLanguageSwitch", new[] { "表示言語を切り替えます(すぐに反映されます)", "Switch the display language (applies immediately)", "표시 언어를 전환합니다(즉시 적용됩니다)", "切換顯示語言(立即套用)", "切换显示语言(立即生效)" } },
            { "TitleSubtitle", new[] { "あなたのアバターをパルワールドへ", "Bring your avatar into Palworld", "당신의 아바타를 팰월드로", "讓你的角色模型登入幻獸帕魯", "让你的角色模型登入幻兽帕鲁" } },
            { "LabelAvatar", new[] { "アバター:", "Avatar:", "아바타:", "角色模型:", "角色模型:" } },
            { "BtnBrowse", new[] { "参照...", "Browse...", "찾아보기...", "瀏覽...", "浏览..." } },
            { "FileFilterAvatar", new[] { "アバター (*.vrm;*.fbx;*.prefab)|*.vrm;*.fbx;*.prefab", "Avatar (*.vrm;*.fbx;*.prefab)|*.vrm;*.fbx;*.prefab", "아바타 (*.vrm;*.fbx;*.prefab)|*.vrm;*.fbx;*.prefab", "角色模型 (*.vrm;*.fbx;*.prefab)|*.vrm;*.fbx;*.prefab", "角色模型 (*.vrm;*.fbx;*.prefab)|*.vrm;*.fbx;*.prefab" } },
            { "DlgTitleChooseAvatarFile", new[] { "アバターのファイルを選んでください", "Select an avatar file", "아바타 파일을 선택하세요", "請選擇角色模型檔案", "请选择角色模型文件" } },
            { "HintDragDrop", new[] { "(D&DでもOK)", "(drag & drop OK)", "(드래그 앤 드롭 가능)", "(可拖放檔案)", "(可拖放文件)" } },
            { "BtnFullConvert", new[] { "フル変換(MOD作成)", "Full Convert (Create MOD)", "전체 변환(모드 생성)", "完整轉換(建立 MOD)", "完整转换(创建 MOD)" } },
            { "BtnCancelConvert", new[] { "変換を中止", "Cancel Conversion", "변환 중지", "中止轉換", "中止转换" } },
            { "TitleConfirm", new[] { "確認", "Confirm", "확인", "確認", "确认" } },
            { "ConfirmCancelConvertBody", new[] { "実行中の変換を中止しますか?", "Cancel the running conversion?", "실행 중인 변환을 중지하시겠습니까?", "要中止正在執行的轉換嗎?", "要中止正在进行的转换吗?" } },
            { "StatusPromptVrm", new[] { "VRMファイルを入れてください", "Please add a VRM file", "VRM 파일을 넣어주세요", "請放入 VRM 檔案", "请放入 VRM 文件" } },
            { "BtnBlenderRetry", new[] { "Blenderを再取得", "Retry Blender Setup", "Blender 다시 받기", "重新取得 Blender", "重新获取 Blender" } },
            { "TipBlenderRetry", new[] { "Blenderの初回セットアップをもう一度試みます", "Retries the first-time Blender setup", "Blender 초기 설정을 다시 시도합니다", "重新嘗試 Blender 的首次設定", "重新尝试 Blender 的首次设置" } },
            { "LabelKodawari", new[] { "こだわり設定", "Advanced Settings", "세부 설정", "進階設定", "高级设置" } },
            // Palworld 1.1.1 equipment rows and item names. Keys use exact mesh variants.
            { "OutfitFemale", new[] { "女性用", "Female", "여성용", "女性用", "女性用" } },
            { "OutfitMale", new[] { "男性用", "Male", "남성용", "男性用", "男性用" } },
            { "Outfit.Ancient001", new[] { "エンシェントアーマー", "Ancient Armor", "고대 갑옷", "遠古盔甲", "远古盔甲" } },
            { "Outfit.Ancient001_v02", new[] { "耐熱エンシェントアーマー", "Heat Resistant Ancient Armor", "내열 고대 갑옷", "耐熱遠古盔甲", "耐热远古盔甲" } },
            { "Outfit.Ancient001_v03", new[] { "耐寒エンシェントアーマー", "Cold Resistant Ancient Armor", "내한 고대 갑옷", "耐寒遠古盔甲", "耐寒远古盔甲" } },
            { "Outfit.Ancient001_v04", new[] { "軽量エンシェントアーマー", "Lightweight Ancient Armor", "경량 고대 갑옷", "輕便遠古盔甲", "轻便远古盔甲" } },
            { "Outfit.Bronze001", new[] { "金属アーマー", "Metal Armor", "금속 갑옷", "金屬盔甲", "金属盔甲" } },
            { "Outfit.Bronze001_v02", new[] { "耐熱金属アーマー", "Heat Resistant Metal Armor", "내열 금속 갑옷", "耐熱金屬盔甲", "耐热金属盔甲" } },
            { "Outfit.Bronze001_v03", new[] { "耐寒金属アーマー", "Cold Resistant Metal Armor", "내한 금속 갑옷", "耐寒金屬盔甲", "耐寒金属盔甲" } },
            { "Outfit.Cloth001", new[] { "布の服", "Cloth Outfit", "천 옷", "布衣", "布衣服" } },
            { "Outfit.Cloth001_v02", new[] { "熱帯地の民族服", "Tropical Outfit", "열대 지방 민속 의상", "熱帶地區民族服裝", "热带地区民族服饰" } },
            { "Outfit.Cloth001_v03", new[] { "寒冷地の民族服", "Tundra Outfit", "한랭 지방 민속 의상", "寒冷地區民族服裝", "寒冷地区民族服饰" } },
            { "Outfit.DesertBoss001", new[] { "マーカスのなりきり衣装", "Marcus Outfit", "마커스 흉내 의상", "馬庫斯的服裝", "马库斯的服装" } },
            { "Outfit.ElectricBoss001", new[] { "アクセルのなりきり衣装", "Axel Outfit", "액슬 흉내 의상", "阿克塞爾的服裝", "阿克塞尔的服装" } },
            { "Outfit.ForestBoss001", new[] { "リリィのなりきり衣装", "Lily Outfit", "릴리 흉내 의상", "莉莉的服裝", "莉莉的服装" } },
            { "Outfit.GrassBoss001", new[] { "ゾーイのなりきり衣装", "Zoe Outfit", "조이 흉내 의상", "佐伊的服裝", "佐伊的服装" } },
            { "Outfit.Hunter001", new[] { "毛皮アーマー", "Pelt Armor", "가죽 갑옷", "毛皮盔甲", "毛皮盔甲" } },
            { "Outfit.Hunter001_v02", new[] { "耐熱毛皮アーマー", "Heat Resistant Pelt Armor", "내열 모피 갑옷", "耐熱毛皮盔甲", "耐热毛皮盔甲" } },
            { "Outfit.Hunter001_v03", new[] { "耐寒毛皮アーマー", "Cold Resistant Pelt Armor", "내한 모피 갑옷", "耐寒毛皮盔甲", "耐寒毛皮盔甲" } },
            { "Outfit.Iron001", new[] { "精錬金属アーマー", "Refined Metal Armor", "제련 금속 갑옷", "精煉金屬盔甲", "精炼金属盔甲" } },
            { "Outfit.Iron001_v02", new[] { "耐熱精錬金属アーマー", "Heat Resistant Refined Metal Armor", "내열 제련 금속 갑옷", "耐熱精煉金屬盔甲", "耐热精炼金属盔甲" } },
            { "Outfit.Iron001_v03", new[] { "耐寒精錬金属アーマー", "Cold Resistant Refined Metal Armor", "내한 제련 금속 갑옷", "耐寒精煉金屬盔甲", "耐寒精炼金属盔甲" } },
            { "Outfit.Kigurumi001", new[] { "なりきりンダコアラアーマー", "Depresso Armor", "뚱코알라 흉내 갑옷", "瞅什魔玩偶裝", "瞅什魔玩偶装" } },
            { "Outfit.OldCloth001", new[] { "初期服（胴防具なし）", "Default clothes (no armor)", "기본 복장 (갑옷 없음)", "初始服裝（未裝備盔甲）", "初始服装（未装备盔甲）" } },
            { "Outfit.Plastic001_v01", new[] { "プラスチールアーマー", "Plasteel Armor", "플라스틸 갑옷", "塑鋼盔甲", "塑钢盔甲" } },
            { "Outfit.Plastic001_v02", new[] { "耐熱プラスチールアーマー", "Heat Resistant Plasteel Armor", "내열 플라스틸 갑옷", "耐熱塑鋼盔甲", "耐热塑钢盔甲" } },
            { "Outfit.Plastic001_v03", new[] { "耐寒プラスチールアーマー", "Cold Resistant Plasteel Armor", "내한 플라스틸 갑옷", "耐寒塑鋼盔甲", "耐寒塑钢盔甲" } },
            { "Outfit.Plastic001_v04", new[] { "軽量プラスチールアーマー", "Lightweight Plasteel Armor", "경량 플라스틸 갑옷", "輕便塑鋼盔甲", "轻便塑钢盔甲" } },
            { "Outfit.Plastic002_v01", new[] { "ヘクソライトアーマー", "Hexolite Armor", "헥소라이트 갑옷", "六稜晶盔甲", "六棱晶盔甲" } },
            { "Outfit.Plastic002_v02", new[] { "耐熱ヘクソライトアーマー", "Heat Resistant Hexolite Armor", "내열 헥소라이트 갑옷", "耐熱六稜晶盔甲", "耐热六棱晶盔甲" } },
            { "Outfit.Plastic002_v03", new[] { "耐寒ヘクソライトアーマー", "Cold Resistant Hexolite Armor", "내한 헥소라이트 갑옷", "耐寒六稜晶盔甲", "耐寒六棱晶盔甲" } },
            { "Outfit.Plastic002_v04", new[] { "軽量ヘクソライトアーマー", "Lightweight Hexolite Armor", "경량 헥소라이트 갑옷", "輕便六稜晶盔甲", "轻便六棱晶盔甲" } },
            { "Outfit.Platinum001", new[] { "パルメタルアーマー", "Pal Metal Armor", "팰 금속 갑옷", "帕魯金屬盔甲", "帕鲁金属盔甲" } },
            { "Outfit.Platinum001_v02", new[] { "耐熱パルメタルアーマー", "Heat Resistant Pal Metal Armor", "내열 팰 금속 갑옷", "耐熱帕魯金屬盔甲", "耐热帕鲁金属盔甲" } },
            { "Outfit.Platinum001_v03", new[] { "耐寒パルメタルアーマー", "Cold Resistant Pal Metal Armor", "내한 팰 금속 갑옷", "耐寒帕魯金屬盔甲", "耐寒帕鲁金属盔甲" } },
            { "Outfit.SakurajimaBoss001", new[] { "サヤのなりきり衣装", "Saya Outfit", "사야 흉내 의상", "紗夜的服裝", "纱夜的服装" } },
            { "Outfit.SnowBoss001", new[] { "ヴィクターのなりきり衣装", "Victor Outfit", "빅터 흉내 의상", "維克托的服裝", "维克托的服装" } },
            { "Outfit.SorajimaBoss001", new[] { "アウリのなりきり衣装", "Auri Outfit", "아우리 흉내 의상", "蒼璃的服裝", "苍璃的服装" } },
            { "Outfit.VikingBoss001", new[] { "ビョルンのなりきり衣装", "Bjorn Outfit", "비에른 흉내 의상", "比約恩的服裝", "比约恩的服装" } },
            { "Outfit.WorldTreeBoss001", new[] { "ゼナーラのなりきり衣装", "Zenara Outfit", "제날라 흉내 의상", "澤娜拉的服裝", "泽娜拉的服装" } },
            { "GroupSelected", new[] { "選択中の行", "Selected row", "선택한 행", "選取的列", "选中的行" } },
            { "GroupInstall", new[] { "チェックしたMODを直接適用", "Install checked MODs", "체크한 MOD 직접 적용", "直接套用勾選的 MOD", "直接应用勾选的 MOD" } },
            { "DeleteCountFormat", new[] { "{0}件を削除", "Delete ({0})", "{0}개 삭제", "刪除 {0} 個", "删除 {0} 个" } },
            { "DeleteUnsafe", new[] { "削除範囲を確認できません。一覧を更新し、作業フォルダに別のMODや元ファイルが入っていないか確認してください。", "Cannot verify deletion scope. Refresh the list and check the work folders for other MODs or source files.", "삭제 범위를 확인할 수 없습니다. 목록을 새로 고치고 작업 폴더에 다른 MOD나 원본이 있는지 확인하세요.", "無法確認刪除範圍。請重新整理清單，檢查工作資料夾是否含有其他 MOD 或原始檔。", "无法确认删除范围。请刷新列表，检查工作文件夹中是否有其他 MOD 或原始文件。" } },
            { "BtnOpenOutput", new[] { "出力フォルダを開く", "Open output folder", "출력 폴더 열기", "開啟輸出資料夾", "打开输出文件夹" } },
            { "TipOpenOutput", new[] { "選択したMODの通常PAKがあるフォルダを開きます。", "Open the folder containing the selected MOD's normal PAK.", "선택한 MOD의 일반 PAK가 있는 폴더를 엽니다.", "開啟所選 MOD 的一般 PAK 所在資料夾。", "打开所选 MOD 的普通 PAK 所在文件夹。" } },
            { "ColTargets", new[] { "対象防具", "Target outfits", "대상 방어구", "目標防具", "目标防具" } },
            { "BtnOutfitDetails", new[] { "対象防具を確認", "View outfits", "대상 방어구 확인", "查看目標防具", "查看目标防具" } },
            { "UnknownTargets", new[] { "記録なし（旧版）", "No record (legacy)", "기록 없음 (이전 버전)", "無記錄（舊版）", "无记录（旧版）" } },
            { "OutfitSummary", new[] { "{0}件（{1} ほか）", "{0} incl. {1}", "{0}개 ({1} 등)", "{0} 件（{1} 等）", "{0} 件（{1} 等）" } },
            { "AllTargets", new[] { "全防具（{0}件）", "All outfits ({0})", "모든 방어구 ({0}개)", "全部防具（{0} 件）", "全部防具（{0} 件）" } },
            { "BundleHelp", new[] { "着座時の腰の高さと滑空装備は倍率に合わせて自動補正します。武器と髪の揺れ抑制は列名のクリックで一括切り替えできます。\n髪や頭飾りの動きが不自然なときは「髪の揺れ抑制」をオンにしてください。灰色の項目は使えません。", "Seat height and gliding gear adjust automatically to scale. Click a checkbox heading to toggle the column.\nUse Dampen hair if hair or head accessories move unnaturally. Grey cells are unavailable.", "배율에 따라 착석 높이와 활공 장비가 자동 조정됩니다. 체크 열 제목을 누르면 일괄 전환됩니다.\n머리카락이나 머리 장식이 부자연스럽게 움직이면 흔들림 억제를 켜세요. 회색 항목은 사용할 수 없습니다.", "依倍率自動調整坐姿高度與滑翔裝備。按核取方塊的欄名可切換整欄。\n若頭髮或頭飾擺動不自然，請開啟減少擺動。灰色項目無法使用。", "按倍率自动调整坐姿高度和滑翔装备。点击复选框列名可切换整列。\n若头发或头饰摆动不自然，请开启减小摆动。灰色项目不可用。" } },
            { "Audience", new[] { "適用先", "Apply to", "적용 대상", "套用對象", "应用对象" } },
            { "SelfOnly", new[] { "自分だけ", "Me only", "나만", "僅自己", "仅自己" } },
            { "BothPlayers", new[] { "自分と他人", "Me and others", "나와 다른 플레이어", "自己和其他玩家", "自己和其他玩家" } },
            { "ApplyUE", new[] { "ゲームに適用", "Apply to game", "게임에 적용", "套用至遊戲", "应用到游戏" } },
            { "BundleScale", new[] { "倍率", "Scale", "배율", "倍率", "倍率" } },
            { "BundleWeapons", new[] { "武器", "Weapons", "무기", "武器", "武器" } },
            { "BundleHair", new[] { "髪の揺れ抑制", "Dampen hair", "머리카락 보정", "減少頭髮擺動", "减小头发摆动" } },
            { "BundleRoot", new[] { "Root Builder用に配置する（使わない場合はオフ）", "Use the Root Builder layout (uncheck for standard installation)", "Root Builder용으로 배치 (사용하지 않으면 해제)", "使用 Root Builder 配置（不使用時取消勾選）", "使用 Root Builder 布局（不使用时取消勾选）" } },
            { "BundleOverlap", new[] { "同じ性別・防具が重複しています。重複した防具では元の姿に戻ります。", "Overlapping outfits keep their original appearance.", "성별과 방어구가 겹치는 경우 해당 방어구는 원래 모습으로 표시됩니다.", "性別和防具重複時，該防具會維持原貌。", "性别和防具重复时，该防具会保持原貌。" } },
            { "BundleShowOverlap", new[] { "重複を確認…", "View overlaps…", "중복 확인…", "檢查重複…", "检查重复…" } },
            { "BtnZipExport", new[] { "MO2用ZIP出力…", "Export ZIP for MO2…", "MO2용 ZIP 내보내기…", "匯出 MO2 用 ZIP…", "导出 MO2 用 ZIP…" } },
            { "TipZipExport", new[] { "左端でチェックしたアバターをまとめて1つのZIPに出力します。", "Check avatars on the left to export them in a single ZIP.", "왼쪽에서 체크한 아바타를 ZIP 하나로 내보냅니다.", "將左側勾選的虛擬形象匯出為一個 ZIP。", "将左侧勾选的虚拟形象导出为一个 ZIP。" } },
            { "ZipContent", new[] { "出力内容", "Contents", "내보낼 항목", "匯出內容", "导出内容" } },
            { "ZipSet", new[] { "UE4SS版", "UE4SS", "UE4SS 버전", "UE4SS 版", "UE4SS 版" } },
            { "ZipSetHelp", new[] { "対象外の防具では頭が残ります。「自分と他人」なら同じ防具の他のプレイヤーも自分の画面だけで変わります。", "Heads stay visible in other outfits. “Me and others” also changes players in matching outfits on your screen only.", "다른 방어구에서도 머리가 보입니다. ‘나와 다른 플레이어’는 같은 방어구를 입은 플레이어도 내 화면에서만 바꿉니다.", "穿其他防具時頭部仍會顯示。「自己和其他玩家」僅在你的畫面上也改變穿相同防具的玩家。", "穿其他防具时头部仍会显示。“自己和其他玩家”仅在你的画面上也改变穿相同防具的玩家。" } },
            { "ZipNeedsUE", new[] { "UE4SS本体が必要です。", "Requires UE4SS.", "UE4SS 본체가 필요합니다.", "需要 UE4SS 本體。", "需要 UE4SS 本体。" } },
            { "ZipInstall", new[] { "チェックしたアバターと共通制御MODが入っています。UE4SS本体を別途用意し、このZIPをMO2に導入してください。", "Includes the checked avatars and controller. Install UE4SS separately and add this ZIP to MO2.", "체크한 아바타와 공통 제어 MOD가 포함되어 있습니다. UE4SS를 별도로 준비하고 ZIP을 MO2에 설치하세요.", "包含勾選的虛擬形象及共用控制 MOD。請另備 UE4SS 並將 ZIP 安裝到 MO2。", "包含勾选的虚拟形象及共用控制 MOD。请另备 UE4SS 并将 ZIP 安装到 MO2。" } },
            { "ZipChecked", new[] { "チェックしたアバター　{0}件", "Checked avatars　{0}", "체크한 아바타 {0}개", "已勾選 {0} 個虛擬形象", "已勾选 {0} 个虚拟形象" } },
            { "ZipNoChecks", new[] { "アバターを含めるには、一覧に戻って左端のチェックを入れてください。", "To include avatars, return to the list and check the boxes on the left.", "아바타를 포함하려면 목록으로 돌아가 왼쪽 상자를 체크하세요.", "要包含虛擬形象，請回到清單勾選左側方框。", "要包含虚拟形象，请返回列表勾选左侧方框。" } },
            { "ZipShare", new[] { "配布前にモデルの利用条件を確認してください。", "Before sharing, check the models’ terms of use.", "배포 전에 모델 이용 조건을 확인하세요.", "分享前請確認模型的使用條款。", "分享前请确认模型的使用条款。" } },
            { "GroupExport", new[] { "チェックしたMODを出力", "Export checked MODs", "체크한 MOD 내보내기", "匯出勾選的 MOD", "导出勾选的 MOD" } },
            { "ZipNoInstall", new[] { "左端で対象をチェック", "Check avatars on the left", "왼쪽에서 대상 선택", "請勾選左側的目標", "请勾选左侧的目标" } },
            { "CountMods", new[] { "チェック中　{0} / {1} 件", "Checked　{0} / {1}", "체크됨　{0} / {1}개", "已勾選　{0} / {1} 個", "已勾选　{0} / {1} 个" } },
            { "ZipNormal", new[] { "通常版", "Standard", "일반 버전", "一般版", "普通版" } },
            { "ZipNormalHelp", new[] { "対象防具以外では頭部が消え、同じ防具を装備したすべてのプレイヤーの見た目が変わります。", "Heads disappear in other outfits. Everyone wearing the target outfit changes appearance on your screen.", "대상 외 방어구에서는 머리가 사라지며, 같은 방어구를 착용한 모든 플레이어의 모습이 바뀝니다.", "穿其他防具時頭部會消失，穿著相同目標防具的所有玩家都會改變外觀。", "穿其他防具时头部会消失，穿着相同目标防具的所有玩家都会改变外观。" } },
            { "FitWeapons", new[] { "手に持つ武器・背中の武器をアバターと同じ倍率に合わせる（試験版）", "Match held and back-mounted weapons to the avatar's scale (experimental)", "손에 들거나 등에 멘 무기를 아바타와 같은 배율로 조정 (실험 기능)", "將手持與背上的武器調整為與虛擬形象相同的倍率（試驗版）", "将手持和背上的武器调整为与虚拟形象相同的倍率（试验版）" } },
            { "FitWeaponNote", new[] { "武器の種類によっては、手の位置や発射位置、エフェクトがずれることがあります。", "Some weapons may show misaligned grips, firing positions or effects.", "무기에 따라 손 위치, 발사 위치 또는 효과가 어긋날 수 있습니다.", "部分武器的握持位置、發射位置或特效可能偏移。", "部分武器的握持位置、发射位置或特效可能偏移。" } },
            { "FitUnavailable", new[] { "等倍で変換したMODや、変換時の倍率が不明なMODでは補正できません。", "Adjustments are unavailable at normal size or when the saved scale is unknown.", "원래 크기이거나 변환 배율을 알 수 없는 MOD는 조정할 수 없습니다.", "原始大小或無法確認轉換倍率的 MOD 無法調整。", "原始大小或无法确认转换倍率的 MOD 无法调整。" } },
            { "ZipCalm", new[] { "髪や頭飾りの揺れを抑える（揺れ方が不自然なときに使用・頭部の揺れあり限定・試験版）", "Reduce unnatural hair or head accessory movement (requires head physics, experimental)", "머리카락이나 머리 장식이 부자연스럽게 흔들릴 때 줄이기 (머리 물리 효과 필요, 실험 기능)", "頭髮或頭飾擺動不自然時，減少擺動（需有頭部物理擺動，試驗版）", "头发或头饰摆动不自然时，减小摆动（需有头部物理摆动，试验版）" } },
            { "ZipLegacy", new[] { "UE4SS版に必要な変換記録がありません。使うにはフル変換をやり直してください。", "No build record for UE4SS mode. Run a full conversion to enable it.", "UE4SS 모드용 변환 기록이 없습니다. 전체 변환을 다시 실행하세요.", "缺少UE4SS 版所需的轉換記錄。請重新完整轉換。", "缺少UE4SS 版所需的转换记录。请重新完整转换。" } },
            { "ZipSave", new[] { "保存先を選ぶ…", "Save as…", "저장 위치 선택…", "另存新檔…", "另存为…" } },
            { "BtnDialogCancel", new[] { "キャンセル", "Cancel", "취소", "取消", "取消" } },
            { "ZipDone", new[] { "ZIPを保存しました。ゲームには適用していません。", "ZIP saved. It has not been installed.", "ZIP을 저장했습니다. 게임에 적용되지 않았습니다.", "ZIP 已儲存，尚未套用至遊戲。", "ZIP 已保存，尚未应用到游戏。" } },
            { "ZipError", new[] { "ZIPを作成できませんでした。保存先の空き容量と変換結果を確認してください。\n古いMODはフル変換をやり直してください。詳しくはログを確認してください。", "Unable to create ZIP. Check disk space and the build. Reconvert legacy MODs. See the log for details.", "ZIP을 만들 수 없습니다. 저장 공간과 변환 결과를 확인하세요. 이전 MOD는 다시 전체 변환하세요. 자세한 내용은 로그를 확인하세요.", "無法建立 ZIP。請檢查磁碟空間與轉換結果。舊版 MOD 請重新完整轉換。詳見記錄。", "无法创建 ZIP。请检查磁盘空间与转换结果。旧版 MOD 请重新完整转换。详见日志。" } },
            { "ZipNoPhysics", new[] { "このPAKには揺れのデータがありません。「髪や頭飾りの揺れを抑える」をオフにしてください。", "No physics data in this PAK. Turn off gentler hair and head accessories.", "이 PAK에는 물리 데이터가 없습니다. 머리카락 흔들림 줄이기를 끄세요.", "此 PAK 沒有物理資料。請取消減少頭髮與頭飾擺動。", "此 PAK 没有物理数据。请取消减小头发与头饰摆动。" } },
            { "TwoSidedOption", new[] { "両面表示（裏からも見せる）", "Show back faces", "뒷면도 표시", "也顯示背面", "也显示背面" } },
            { "TwoSidedTip", new[] {
                "髪や服が裏から透けるときにオンにします。片面の輪郭用素材は除きます。\nオフではモデルの材質ごとの設定に従います。変更後はフル変換してください。",
                "Enable if hair or clothing disappears from behind. Single-sided outline shells are excluded.\nOff uses each source material's setting. Run a full conversion after changing this.",
                "머리카락이나 옷이 뒤에서 보이지 않을 때 켜세요. 단면 윤곽선은 제외됩니다.\n끄면 원본 재질별 설정을 따릅니다. 변경 후 전체 변환을 실행하세요.",
                "從背面看不見頭髮或衣服時開啟，單面輪廓材質除外。\n關閉時沿用模型各材質的設定。變更後請重新完整轉換。",
                "从背面看不见头发或衣服时开启，单面轮廓材质除外。\n关闭时沿用模型各材质的设置。更改后请重新完整转换。" } },
            { "SwayOption", new[] { "物理揺れ（VRM・試験版）", "Physics (VRM, experimental)", "물리 효과 (VRM, 실험 기능)", "物理擺動（VRM，實驗功能）", "物理摆动（VRM，实验功能）" } },
            { "SwayTip", new[] { "対応する髪・尻尾などのSpringBoneを変換します。ボス衣装の片側選択時は装備テーブルを使用します。変更後はフル変換が必要です。", "Converts compatible hair and tail SpringBones. Selecting only one side of a boss outfit uses the equipment table. Run Full Convert after changes.", "머리카락과 꼬리 등의 SpringBone을 변환합니다. 보스 의상을 한쪽만 선택하면 장비 테이블을 사용합니다. 변경 후 전체 변환이 필요합니다.", "轉換相容的頭髮與尾巴等 SpringBone。首領服裝只選一方時會使用裝備表。更改後需完整轉換。", "转换兼容的头发和尾巴等 SpringBone。首领服装只选一方时会使用装备表。更改后需完整转换。" } },
            { "SwayChecking", new[] { "物理揺れを確認中…", "Checking physics support…", "물리 효과 지원 확인 중…", "正在檢查物理擺動支援…", "正在检查物理摆动支持…" } },
            { "SwayUnknown", new[] { "物理揺れは未確認です。プレビューを更新してください", "Physics not checked. Refresh the preview.", "물리 효과 미확인. 미리보기를 갱신하세요.", "尚未確認物理擺動。請更新預覽。", "尚未确认物理摆动。请更新预览。" } },
            { "SwayEmpty", new[] { "物理揺れ未対応（SpringBoneの設定なし）", "Physics unsupported (no SpringBones found)", "물리 효과 미지원 (SpringBone 설정 없음)", "不支援物理擺動（未設定 SpringBone）", "不支持物理摆动（未设置 SpringBone）" } },
            { "SwayIncompatible", new[] { "物理揺れ未対応（SpringBoneはありますが、変換できるボーン列がありません）", "Physics unsupported (SpringBones found, no compatible chains)", "물리 효과 미지원 (SpringBone은 있으나 변환 가능한 본 체인 없음)", "不支援物理擺動（有 SpringBone，但無可轉換的骨骼鏈）", "不支持物理摆动（有 SpringBone，但没有可转换的骨骼链）" } },
            { "SwaySupportedOffFormat", new[] { "物理揺れ対応（{0}列）　こだわり設定でオンにできます", "Physics supported. Found {0} compatible chain(s). Enable in Advanced Settings.", "물리 효과 지원 ({0}개 체인). 세부 설정에서 켤 수 있습니다.", "支援物理擺動（{0} 條骨骼鏈）。可在進階設定開啟。", "支持物理摆动（{0} 条骨骼链）。可在高级设置中开启。" } },
            { "SwaySupportedOnFormat", new[] { "物理揺れ対応（{0}列）　設定はオンです", "Physics supported. Found {0} compatible chain(s). Option enabled.", "물리 효과 지원 ({0}개 체인). 설정 켜짐.", "支援物理擺動（{0} 條骨骼鏈）。設定已開啟。", "支持物理摆动（{0} 条骨骼链）。设置已开启。" } },
            { "SwayNotVrm", new[] { "物理揺れの対象外（VRMのみ対応）", "Physics requires a VRM file.", "물리 효과는 VRM만 지원합니다.", "僅 VRM 支援物理擺動。", "仅 VRM 支持物理摆动。" } },
            { "MsgBossTableFailure", new[] { "ボス衣装の装備テーブルを確認できません。適用を中止しました。ログを確認し、現在のゲームでフル変換してください。", "Could not verify the boss equipment table. Installation stopped. Check the log and run Full Convert with the current game.", "보스 의상 장비 테이블을 확인할 수 없어 적용을 중지했습니다. 로그를 확인하고 현재 게임으로 전체 변환하세요.", "無法確認首領服裝的裝備表，已停止套用。請查看記錄並使用目前的遊戲完整轉換。", "无法确认首领服装的装备表，已停止应用。请查看日志并使用当前游戏完整转换。" } },
            { "HintFullBuildChanged", new[] { "設定変更後はフル変換が必要です", "Run Full Convert after settings change", "설정 변경 후 전체 변환 필요", "更改設定後需完整轉換", "更改设置后需完整转换" } },
            { "LabelShadowStrength", new[] { "影の濃さ:", "Shadow Strength:", "그림자 농도:", "陰影濃度:", "阴影浓度:" } },
            { "TipShadowBar", new[] { "100%=ふつうの影 / 下げるほど影の中でも明るく見えます(既定30%)。\n反映は「フル変換」または「影のみ更新」の後、ゲーム内で確認できます", "100% = normal shadow / the lower the value, the brighter shadows appear (default 30%).\nCheck the result in-game after \"Full Convert\" or \"Update Shadow Only\".", "100%=일반 그림자 / 낮출수록 그림자 안도 밝게 보입니다(기본값 30%).\n적용 결과는 「전체 변환」 또는 「그림자만 업데이트」 후 게임에서 확인할 수 있습니다", "100%=一般陰影 / 數值越低,陰影內也會顯示得越亮(預設 30%)。\n套用後請在「完整轉換」或「僅更新陰影」執行後於遊戲內確認", "100%=一般阴影 / 数值越低,阴影内也会显示得越亮(默认 30%)。\n应用后请在「完整转换」或「仅更新阴影」执行后在游戏内确认" } },
            { "BtnMatsOnly", new[] { "影のみ更新(高速)", "Update Shadow Only (Fast)", "그림자만 업데이트(빠름)", "僅更新陰影(快速)", "仅更新阴影(快速)" } },
            { "TipMatsButton", new[] { "影の濃さだけを変えてMODを作り直します(1分ほど。フル変換は6分ほど)。\nこのアバターを一度「フル変換」してあることが前提です(していないと押せません)。\n影の濃さ以外(削除ボーンなど)を変えた場合は反映できないので「フル変換」を押してください", "Rebuilds the MOD changing only shadow strength (about 1 minute; Full Convert takes about 6 minutes).\nRequires that this avatar has already been through \"Full Convert\" once (otherwise this button is disabled).\nIf you changed anything other than shadow strength (e.g. drop bones), use \"Full Convert\" instead.", "그림자 농도만 변경하여 모드를 다시 만듭니다(약 1분. 전체 변환은 약 6분).\n이 아바타를 한 번 「전체 변환」한 것이 전제입니다(하지 않았으면 누를 수 없습니다).\n그림자 농도 이외(삭제 본 등)를 변경한 경우에는 반영되지 않으므로 「전체 변환」을 눌러주세요", "僅變更陰影濃度並重新建立 MOD(約 1 分鐘。完整轉換約需 6 分鐘)。\n前提是這個角色模型已經執行過一次「完整轉換」(未執行過則無法按下此按鈕)。\n若變更了陰影濃度以外的設定(如刪除骨骼等),請改按「完整轉換」", "仅更改阴影浓度并重新生成 MOD(约 1 分钟。完整转换约需 6 分钟)。\n前提是该角色模型已执行过一次「完整转换」(未执行则无法点击此按钮)。\n如果更改了阴影浓度以外的设置(如删除骨骼等),请改为点击「完整转换」" } },
            { "LabelDropBones", new[] { "削除ボーン(上級):", "Drop Bones (Advanced):", "삭제할 본(고급):", "刪除骨骼(進階):", "删除骨骼(高级):" } },
            { "TipDropBones", new[] { "カンマ区切りでボーン名を指定すると、そのボーン(と子孫)に付いたパーツを削除します。\nボーン名の一覧はプレビュー生成後の work\\<名前>\\converted\\avatar_meta.json の \"bones\" を参照", "Enter bone names separated by commas to remove parts attached to those bones (and their descendants).\nSee the \"bones\" list in work\\<name>\\converted\\avatar_meta.json after a preview has been generated.", "쉼표로 구분하여 본 이름을 지정하면 해당 본(및 자식)에 붙은 파츠를 삭제합니다.\n본 이름 목록은 미리보기 생성 후 work\\<이름>\\converted\\avatar_meta.json의 \"bones\"를 참조하세요", "以逗號分隔輸入骨骼名稱,即可刪除附加在該骨骼(及其子代)上的部件。\n骨骼名稱清單請參閱產生預覽後的 work\\<名稱>\\converted\\avatar_meta.json 中的 \"bones\"", "以逗号分隔输入骨骼名称,即可删除附加在该骨骼(及其子级)上的部件。\n骨骼名称列表请参见生成预览后的 work\\<名称>\\converted\\avatar_meta.json 中的 \"bones\"" } },
            { "HintDropBonesEmpty", new[] { "(通常は空欄でOK)", "(usually fine to leave blank)", "(보통 비워둬도 됩니다)", "(通常留空即可)", "(通常留空即可)" } },
            { "BtnPreviewUpdate", new[] { "プレビュー更新", "Update Preview", "미리보기 업데이트", "更新預覽", "更新预览" } },
            { "TipPreviewButton", new[] { "プレビュー画像を再生成します(削除ボーン設定の反映)", "Regenerates the preview image (reflects drop bone settings)", "미리보기 이미지를 다시 생성합니다(삭제 본 설정 반영)", "重新產生預覽圖(套用刪除骨骼設定)", "重新生成预览图(应用删除骨骼设置)" } },
            { "LabelPakList", new[] { "作成済みMOD一覧", "Created MODs", "생성된 MOD 목록", "已建立的 MOD 清單", "已创建的 MOD 列表" } },
            { "AppliedStatusChecking", new[] { "直接適用を確認中", "Checking direct installs", "직접 적용 확인 중", "檢查直接套用狀態", "检查直接应用状态" } },
            { "AppliedStatusNoPaksDir", new[] { "直接適用先が未設定", "No Paks folder set", "직접 적용 경로 미설정", "未設定直接套用路徑", "未设置直接应用路径" } },
            { "AppliedStatusNone", new[] { "直接適用なし", "No direct installs", "직접 적용 없음", "未直接套用", "未直接应用" } },
            { "AppliedStatusUnknownMod", new[] { "適用中: 内容不明のMODが入っています", "Applied: an unknown MOD is installed", "적용 중: 알 수 없는 모드가 설치되어 있습니다", "套用中: 已安裝內容不明的 MOD", "应用中: 已安装内容不明的 MOD" } },
            { "AppliedStatusCheckFailed", new[] { "適用中: (確認できませんでした)", "Applied: (could not verify)", "적용 중: (확인할 수 없었습니다)", "套用中: (無法確認)", "应用中: (无法确认)" } },
            { "AppliedStatusNamedFormat", new[] { "適用中: {0}", "Applied: {0}", "적용 중: {0}", "套用中: {0}", "应用中: {0}" } },
            { "AppliedStatusCountFormat", new[] { "直接適用中 {0}件", "Direct installs ({0})", "직접 적용 {0}개", "直接套用 {0} 個", "直接应用 {0} 个" } },
            { "ColAvatar", new[] { "アバター", "Avatar", "아바타", "角色模型", "角色模型" } },
            { "ColFile", new[] { "ファイル", "File", "파일", "檔案", "文件" } },
            { "ColSize", new[] { "サイズ", "Size", "크기", "大小", "大小" } },
            { "TipPakOrder", new[] { "列名をクリックで並べ替え、もう一度クリックで逆順。行をドラッグして好きな順に変更できます。", "Click a column to sort, click again to reverse. Drag rows to set a custom order.", "열 제목을 클릭하면 정렬되고 다시 클릭하면 역순이 됩니다. 행을 드래그해 순서를 바꿀 수 있습니다.", "點選欄名排序，再點一次反向排序。拖曳各列可自訂順序。", "点击列名排序，再次点击反向排序。拖动行可自定义顺序。" } },
            { "ColCreatedAt", new[] { "作成日時", "Created", "생성 일시", "建立時間", "创建时间" } },
            { "BtnApply", new[] { "通常適用（同じ服の全員）", "Normal (all wearers)", "일반 적용 (같은 옷 모두)", "一般套用（同裝玩家）", "普通应用（同装玩家）" } },
            { "BtnLocal", new[] { "UE4SSで適用…", "Apply with UE4SS…", "UE4SS로 적용…", "使用 UE4SS 套用…", "使用 UE4SS 应用…" } },
            { "TipLocal", new[] { "アバターごとに適用先を選んでゲームに配置します。通常版との併用はできません。", "Choose who to change per avatar. Remove normal installs first.", "아바타별로 적용 대상을 선택합니다. 일반 버전과 함께 사용할 수 없습니다.", "依虛擬形象選擇套用對象，無法與一般版共用。", "按虚拟形象选择应用对象，无法与常规版共用。" } },
            { "LocalConfirm", new[] { "選択したMODでUE4SS版のPAKとLuaをゲームに配置し、前のセットを置き換えます。\n試験版です。まずソロで確認し、マルチではサーバーのルールに従ってください。", "Install the selected PAK and Lua files, replacing the previous UE4SS set.\nExperimental. Test solo first and follow server rules in multiplayer.", "선택한 MOD의 PAK와 Lua로 이전 UE4SS 세트를 교체합니다.\n시험판입니다. 먼저 솔로로 테스트하고 멀티플레이에서는 서버 규칙을 지키세요.", "安裝所選的 PAK 與 Lua，取代既有的 UE4SS 組合。\n試驗版。請先在單人模式測試，連線時請遵守伺服器規則。", "安装所选的 PAK 和 Lua，替换现有的 UE4SS 组合。\n试验版。请先在单人模式测试，联机时请遵守服务器规则。" } },
            { "LocalConflict", new[] { "適用方法を切り替えるときは、先に「直接適用をすべて解除」を押してください。", "Use “Clear direct installs” before switching modes.", "모드를 전환하기 전에 「직접 적용 모두 해제」를 누르세요.", "切換前請先按「解除所有直接套用」。", "切换前请先按“解除所有直接应用”。" } },
            { "LocalError", new[] { "UE4SS版の処理に失敗しました。ログで原因を確認してください。適用には対応するUE4SSと通常版PAKの解除が必要です。", "UE4SS operation failed. Check the log. Applying requires a compatible UE4SS and removal of global PAKs.", "UE4SS 작업 실패. 로그를 확인하세요. 적용하려면 호환되는 UE4SS가 필요하며 일반 PAK를 해제해야 합니다.", "UE4SS 模式操作失敗，請查看記錄。套用需要相容的 UE4SS，並先解除一般 PAK。", "UE4SS 模式操作失败，请查看日志。应用需要兼容的 UE4SS，并先解除常规 PAK。" } },
            { "LocalInstalled", new[] { "UE4SS版の防具{0}件を配置しました。ゲーム内でご確認ください。", "Installed {0} UE4SS outfits. Check in game.", "UE4SS 방어구 {0}개를 설치했습니다. 게임에서 확인하세요.", "已安裝 {0} 件UE4SS 防具。請在遊戲內確認。", "已安装 {0} 件UE4SS 防具。请在游戏内确认。" } },
            { "LocalStatus", new[] { "適用ファイルあり（UE4SS）", "Local files (UE4SS)", "UE4SS 파일 있음 (UE4SS)", "已有UE4SS 檔案 (UE4SS)", "已有UE4SS 文件 (UE4SS)" } },
            { "LocalDelete", new[] { "UE4SS版の適用セットは残ります。解除には「直接適用をすべて解除」を使ってください。", "The UE4SS set stays installed. Use “Clear direct installs” to remove it.", "UE4SS 세트는 유지됩니다. 「직접 적용 모두 해제」로 제거하세요.", "UE4SS 套用組合會保留。請用「解除所有直接套用」移除。", "UE4SS 应用组合会保留。请用“解除所有直接应用”移除。" } },
            { "BtnRemoveMod", new[] { "直接適用をすべて解除", "Clear direct installs", "직접 적용 모두 해제", "解除所有直接套用", "解除所有直接应用" } },
            { "BtnCheckAllMods", new[] { "すべてチェック", "Check all", "모두 체크", "全部勾選", "全部勾选" } },
            { "BtnClearModChecks", new[] { "チェックを全解除", "Clear checks", "체크 모두 해제", "取消全部勾選", "取消全部勾选" } },
            { "BtnRefreshList", new[] { "一覧を更新", "Refresh List", "목록 새로고침", "重新整理清單", "刷新列表" } },
            { "BtnDeleteResult", new[] { "チェックしたMODを削除…", "Delete checked MODs…", "체크한 MOD 삭제…", "刪除勾選的 MOD…", "删除勾选的 MOD…" } },
            { "BtnCopyLogManually", new[] { "診断ログをコピー", "Copy Diagnostic Log", "진단 로그 복사", "複製診斷紀錄", "复制诊断日志" } },
            { "TipApply", new[] { "チェックしたMODをまとめて適用します。同じ防具を上書きするMODは同時に使用できません。対象外の防具では頭部が表示されません。", "Applies all checked MODs. MODs that replace the same outfit cannot be used together. The head is hidden for outfits not assigned to a checked MOD.", "체크한 MOD를 함께 적용합니다. 같은 방어구를 덮어쓰는 MOD는 동시에 사용할 수 없습니다. 대상 외 방어구에서는 머리가 표시되지 않습니다.", "同時套用所有勾選的 MOD。替換相同防具的 MOD 不能同時使用。未分配的防具不會顯示頭部。", "同时应用所有勾选的 MOD。替换相同防具的 MOD 不能同时使用。未分配的防具不会显示头部。" } },
            { "TipRemove", new[] { "Uchinokoで直接適用したMODをすべて解除します。MO2のMODはそのままです。", "Clear all direct Uchinoko installs. MO2 mods are left intact.", "Uchinoko에서 직접 적용한 MOD를 모두 해제합니다. MO2의 MOD는 유지됩니다.", "解除所有由 Uchinoko 直接套用的 MOD。MO2 的 MOD 不受影響。", "解除所有由 Uchinoko 直接应用的 MOD。MO2 的 MOD 不受影响。" } },
            { "TipDelete", new[] { "チェックしたMODの変換結果を作業フォルダごと削除します。削除前に対象を確認できます。", "Delete the work folders of checked MODs. You can review the list first.", "체크한 MOD의 작업 폴더를 삭제합니다. 삭제 전에 목록을 확인할 수 있습니다.", "刪除勾選 MOD 的工作資料夾。可先確認清單。", "删除勾选 MOD 的工作文件夹。可先确认列表。" } },
            { "TipCopyLog", new[] { "診断ログをクリップボードへコピーします", "Copies the diagnostic log to the clipboard", "진단 로그를 클립보드에 복사합니다", "將診斷紀錄複製到剪貼簿", "将诊断日志复制到剪贴板" } },
            { "ConfirmExitWhileRunningBody", new[] { "変換が実行中です。中止して閉じますか?", "A conversion is running. Cancel it and close?", "변환이 실행 중입니다. 중지하고 닫으시겠습니까?", "轉換正在執行中。要中止並關閉嗎?", "转换正在进行中。要中止并关闭吗?" } },
            { "WhatAvatarLoad", new[] { "アバターの読み込み", "Avatar loading", "아바타 불러오기", "讀取角色模型", "读取角色模型" } },
            { "WhatScreenUpdate", new[] { "画面の更新", "Screen update", "화면 업데이트", "更新畫面", "更新画面" } },
            { "WhatPalworldVersionCheck", new[] { "パルワールドのバージョン確認", "Palworld version check", "팰월드 버전 확인", "確認幻獸帕魯版本", "确认幻兽帕鲁版本" } },
            { "WhatAppliedModCheck", new[] { "適用中のMODの確認", "Applied MOD check", "적용 중인 모드 확인", "確認目前套用的 MOD", "确认目前应用的 MOD" } },
            { "ErrFailedFormat", new[] { "{0}に失敗しました: {1}", "{0} failed: {1}", "{0}에 실패했습니다: {1}", "{0}失敗: {1}", "{0}失败: {1}" } },
            { "MsgDropVrmOrPrefab", new[] { ".vrm / .prefab ファイルをドロップしてください", "Please drop a .vrm or .prefab file", ".vrm / .prefab 파일을 놓아주세요", "請拖放 .vrm 或 .prefab 檔案", "请拖放 .vrm 或 .prefab 文件" } },
            // dev#236(2026-07-30): 「初回セットアップが必要です」Yes/No確認モーダル
            // (MsgBlenderSetupNeededBody/TitleBlenderSetupNeeded)と、その案内文が
            // 参照していた手動配置ヒント(HintBlenderManualSetup)はここに置いていたが、
            // モーダル自体を撤去したため削除した。手動配置の案内は
            // pipeline\cli\ensure_blender.ps1 の Show-D2PFailureGuidance が自動取得
            // 失敗時に出す(そちらは元々ローカライズ対象外の診断文で、常設statusLabelに
            // そのまま出る。差し替え不要)。
            { "MsgHumanoidJsonNeededBody", new[] { "FBXを使うには、ボーン対応表(humanoid.json)がFBXと同じフォルダに必要です。\n\n作り方:\n1. ツールの unity\\HumanoidMapExporter.cs を\n   Unityプロジェクトの Assets\\Editor\\ に入れる\n2. アバターを選択して メニュー Tools > DiveToPalworld >\n   Export Humanoid Map を実行\n3. 出てきた humanoid.json をFBXと同じフォルダに置く", "To use an FBX file, a bone mapping file (humanoid.json) is required in the same folder as the FBX.\n\nHow to create it:\n1. Put the tool's unity\\HumanoidMapExporter.cs into\n   Assets\\Editor\\ in your Unity project\n2. Select the avatar and run menu Tools > DiveToPalworld >\n   Export Humanoid Map\n3. Place the resulting humanoid.json in the same folder as the FBX", "FBX를 사용하려면 본 대응표(humanoid.json)가 FBX와 같은 폴더에 있어야 합니다.\n\n만드는 방법:\n1. 툴의 unity\\HumanoidMapExporter.cs를\n   Unity 프로젝트의 Assets\\Editor\\ 에 넣기\n2. 아바타를 선택하고 메뉴 Tools > DiveToPalworld >\n   Export Humanoid Map 실행\n3. 생성된 humanoid.json을 FBX와 같은 폴더에 배치", "若要使用 FBX,需要在與 FBX 相同的資料夾中放置骨骼對應表(humanoid.json)。\n\n製作方式:\n1. 將工具內的 unity\\HumanoidMapExporter.cs\n   放入 Unity 專案的 Assets\\Editor\\ 中\n2. 選取角色模型後執行選單 Tools > DiveToPalworld >\n   Export Humanoid Map\n3. 將產生的 humanoid.json 放到與 FBX 相同的資料夾", "若要使用 FBX,需要在与 FBX 相同的文件夹中放置骨骼对应表(humanoid.json)。\n\n制作方式:\n1. 将工具内的 unity\\HumanoidMapExporter.cs\n   放入 Unity 工程的 Assets\\Editor\\ 中\n2. 选中角色模型后执行菜单 Tools > DiveToPalworld >\n   Export Humanoid Map\n3. 将生成的 humanoid.json 放到与 FBX 相同的文件夹" } },
            { "TitleHumanoidJsonNeeded", new[] { "humanoid.json が必要です", "humanoid.json Required", "humanoid.json이 필요합니다", "需要 humanoid.json", "需要 humanoid.json" } },
            { "DlgDescPaksFolder", new[] { "PalworldのPaksフォルダを選んでください (<Palworld>\\Pal\\Content\\Paks)", "Select Palworld's Paks folder (<Palworld>\\Pal\\Content\\Paks)", "팰월드의 Paks 폴더를 선택하세요 (<Palworld>\\Pal\\Content\\Paks)", "請選擇幻獸帕魯的 Paks 資料夾 (<Palworld>\\Pal\\Content\\Paks)", "请选择幻兽帕鲁的 Paks 文件夹 (<Palworld>\\Pal\\Content\\Paks)" } },
            { "MsgPaksNotFoundFormat", new[] { "選んだフォルダに {0} が見つかりません:\n{1}\n\n正しい Paks フォルダ(<Palworld>\\Pal\\Content\\Paks)を選び直してください。", "{0} was not found in the selected folder:\n{1}\n\nPlease select the correct Paks folder (<Palworld>\\Pal\\Content\\Paks) again.", "선택한 폴더에서 {0}을(를) 찾을 수 없습니다:\n{1}\n\n올바른 Paks 폴더(<Palworld>\\Pal\\Content\\Paks)를 다시 선택해주세요.", "在選取的資料夾中找不到 {0}:\n{1}\n\n請重新選擇正確的 Paks 資料夾(<Palworld>\\Pal\\Content\\Paks)。", "在选中的文件夹中找不到 {0}:\n{1}\n\n请重新选择正确的 Paks 文件夹(<Palworld>\\Pal\\Content\\Paks)。" } },
            { "TitlePalworldNotFound", new[] { "Palworldが見つかりません", "Palworld Not Found", "팰월드를 찾을 수 없습니다", "找不到幻獸帕魯", "找不到幻兽帕鲁" } },
            { "TitlePalworldVersionCheck", new[] { "パルワールドのバージョン確認", "Palworld Version Check", "팰월드 버전 확인", "幻獸帕魯版本確認", "幻兽帕鲁版本确认" } },
            // dev#103(裁定2026-07-29「他MOD共存は一切対応しない/検出した時点でNG」): 起動時に
            // Paksフォルダへ自分以外の.pakを検出したら警告のみ表示(ブロックはしない)
            { "TitleOtherModsDetected", new[] { "他のMODを検出しました", "Other Mods Detected", "다른 모드를 감지했습니다", "偵測到其他 MOD", "检测到其他 MOD" } },
            { "MsgOtherModsDetectedFormat", new[] {
                "Paksフォルダに、このツール以外の.pakファイルが {0} 件見つかりました。\n\nUchinoko for Palworldは他のMODとの併用に対応していません。\n見た目が崩れる・MODが反映されない等の問題が起きることがあります。\n問題が起きた場合は他のMODを一旦外してからお試しください。",
                "Found {0} other .pak file(s) in the Paks folder besides this tool's own.\n\nUchinoko for Palworld does not support running alongside other mods.\nThis can cause broken appearance, the MOD not applying, and similar issues.\nIf you run into problems, please remove the other mods and try again.",
                "Paks 폴더에서 이 도구 외의 .pak 파일 {0}개를 발견했습니다.\n\nUchinoko for Palworld는 다른 모드와의 병용을 지원하지 않습니다.\n외형이 깨지거나 모드가 반영되지 않는 등의 문제가 발생할 수 있습니다.\n문제가 발생하면 다른 모드를 제거한 후 다시 시도해주세요.",
                "在 Paks 資料夾中發現除本工具外的 {0} 個 .pak 檔案。\n\nUchinoko for Palworld 不支援與其他 MOD 併用。\n可能發生外觀損壞、MOD 未套用等問題。\n若發生問題,請先移除其他 MOD 後再試一次。",
                "在 Paks 文件夹中发现除本工具外的 {0} 个 .pak 文件。\n\nUchinoko for Palworld 不支持与其他 MOD 并用。\n可能发生外观损坏、MOD 未生效等问题。\n若发生问题,请先移除其他 MOD 后再试一次。"
            } },
            { "MsgPalworldVersionMismatchFormat", new[] { "お使いのパルワールドは、このツールが動作確認したバージョンと異なります。\n  動作確認済み: {0}\n  お使いのもの: {1}\n\nそのまま使えることも多いですが、パルワールドの更新後は変換したMODが\nうまく動かない場合があります。おかしくなったら「MODを解除」してください。", "Your Palworld version differs from the ones this tool was verified against.\n  Verified: {0}\n  Yours: {1}\n\nIt often still works, but after a Palworld update the converted MOD\nmay not work correctly. If something looks wrong, use \"Remove MOD\".", "사용 중인 팰월드가 이 도구가 동작 확인한 버전과 다릅니다.\n  동작 확인 완료: {0}\n  사용 중인 버전: {1}\n\n그대로 사용할 수 있는 경우도 많지만, 팰월드 업데이트 후에는 변환한 모드가\n제대로 작동하지 않을 수 있습니다. 이상이 있으면 「모드 해제」를 눌러주세요.", "您使用的幻獸帕魯版本,與本工具已驗證的版本不同。\n  已驗證: {0}\n  您使用的版本: {1}\n\n多數情況下仍可正常使用,但幻獸帕魯更新後,轉換出的 MOD\n可能無法正常運作。若出現異常,請按「解除 MOD」。", "您使用的幻兽帕鲁版本,与本工具已验证的版本不同。\n  已验证: {0}\n  您使用的版本: {1}\n\n多数情况下仍可正常使用,但幻兽帕鲁更新后,转换出的 MOD\n可能无法正常运作。若出现异常,请点击「解除 MOD」。" } },
            { "CauseNoWritePermission", new[] { "書き込み権限がありません", "No write permission", "쓰기 권한이 없습니다", "沒有寫入權限", "没有写入权限" } },
            { "ActionNoWritePermission", new[] { "Palworldを終了してから再試行するか、Uchinoko.exeを右クリック→「管理者として実行」でお試しください", "Close Palworld and try again, or right-click Uchinoko.exe and choose \"Run as administrator\"", "팰월드를 종료한 후 다시 시도하거나, Uchinoko.exe를 우클릭하여 「관리자 권한으로 실행」을 시도해보세요", "請先關閉幻獸帕魯後再試一次,或在 Uchinoko.exe 上按右鍵選擇「以系統管理員身分執行」", "请先关闭幻兽帕鲁后再试一次,或在 Uchinoko.exe 上单击右键选择「以管理员身份运行」" } },
            { "CauseDiskFull", new[] { "ディスクの空き容量が不足しています", "Not enough free disk space", "디스크 여유 공간이 부족합니다", "磁碟可用空間不足", "磁盘可用空间不足" } },
            { "ActionDiskFull", new[] { "適用先ドライブの空き容量を確保してから再試行してください", "Free up space on the target drive and try again", "적용 대상 드라이브의 여유 공간을 확보한 후 다시 시도해주세요", "請先確保目標磁碟有足夠可用空間後再試一次", "请先确保目标磁盘有足够可用空间后再试一次" } },
            { "CauseFileInUse", new[] { "ファイルが他のプログラムに使われている可能性があります", "The file may be in use by another program", "파일이 다른 프로그램에서 사용 중일 수 있습니다", "檔案可能正被其他程式使用", "文件可能正被其他程序占用" } },
            { "ActionFileInUse", new[] { "Palworldやウイルス対策ソフトを終了/一時停止してから再試行してください", "Close Palworld or pause your antivirus software, then try again", "팰월드나 백신 프로그램을 종료/일시중지한 후 다시 시도해주세요", "請結束幻獸帕魯或暫停防毒軟體後再試一次", "请关闭幻兽帕鲁或暂停杀毒软件后再试一次" } },
            { "CauseTargetFolderNotFound", new[] { "適用先フォルダが見つかりません(Palworldの場所の設定が古い可能性)", "The target folder could not be found (the saved Palworld location may be outdated)", "적용 대상 폴더를 찾을 수 없습니다(팰월드 위치 설정이 오래되었을 수 있습니다)", "找不到目標資料夾(幻獸帕魯的位置設定可能已過期)", "找不到目标文件夹(幻兽帕鲁的位置设置可能已过期)" } },
            { "ActionTargetFolderNotFound", new[] { "「こだわり設定」でPaksフォルダの場所を設定し直してください", "Reset the Paks folder location in \"Advanced Settings\"", "「세부 설정」에서 Paks 폴더 위치를 다시 설정해주세요", "請在「進階設定」中重新設定 Paks 資料夾位置", "请在「高级设置」中重新设置 Paks 文件夹位置" } },
            { "CauseUnexpected", new[] { "予期しないエラーです", "An unexpected error occurred", "예기치 않은 오류입니다", "發生非預期的錯誤", "发生非预期的错误" } },
            { "ActionUnexpected", new[] { "診断ログをコピーし、改変版GitHub Issuesへ報告してください", "Copy the diagnostic log and report the issue on the modified edition's GitHub Issues page", "진단 로그를 복사하여 수정판 GitHub Issues에 보고해 주세요", "請複製診斷紀錄並回報至改版 GitHub Issues", "请复制诊断日志并报告到改版 GitHub Issues" } },
            { "LabelApply", new[] { "適用", "Apply", "적용", "套用", "应用" } },
            { "LabelRemove", new[] { "解除", "Remove", "해제", "解除", "解除" } },
            { "MsgApplyFailureBodyFormat", new[] { "{0}に失敗しました。\n\n原因: {1}\n対処: {2}\n\n適用先: {3}\n詳しい内容は右のログ欄から確認できます。", "{0} failed.\n\nCause: {1}\nWhat to do: {2}\n\nTarget: {3}\nSee the log panel on the right for details.", "{0}에 실패했습니다.\n\n원인: {1}\n대처: {2}\n\n대상: {3}\n자세한 내용은 오른쪽 로그란에서 확인할 수 있습니다.", "{0}失敗。\n\n原因: {1}\n處理方式: {2}\n\n目標位置: {3}\n詳細內容請參閱右側的紀錄欄。", "{0}失败。\n\n原因: {1}\n处理方式: {2}\n\n目标位置: {3}\n详细内容请参见右侧的日志栏。" } },
            { "MsgApplyFailureTitleFormat", new[] { "{0}エラー", "{0} Error", "{0} 오류", "{0}錯誤", "{0}错误" } },
            { "MsgSelectModFromList", new[] { "適用するMODにチェックを入れてください", "Check the MODs to apply", "적용할 MOD를 체크해주세요", "請勾選要套用的 MOD", "请勾选要应用的 MOD" } },
            { "MsgNoCheckedOrAppliedMods", new[] { "適用するMODにチェックを入れてください。", "Check one or more MODs to apply.", "적용할 MOD를 하나 이상 체크해주세요.", "請勾選一個或多個要套用的 MOD。", "请勾选一个或多个要应用的 MOD。" } },
            { "MsgOutfitConflictHeader", new[] { "同じ防具を上書きするMODが複数選択されています。競合するMODのチェックを外してください。", "Multiple checked MODs replace the same outfit. Clear one of the conflicting checks.", "같은 방어구를 덮어쓰는 MOD가 여러 개 선택되었습니다. 충돌하는 MOD의 체크를 해제하세요.", "多個已勾選的 MOD 會替換相同防具。請取消其中一個。", "多个已勾选的 MOD 会替换相同防具。请取消其中一个。" } },
            { "TitleOutfitConflict", new[] { "MODの防具競合", "MOD outfit conflict", "MOD 방어구 충돌", "MOD 防具衝突", "MOD 防具冲突" } },
            { "MsgGameRunningApply", new[] { "パルワールドが起動中です。ゲームを終了してから適用してください。", "Palworld is currently running. Please close the game before applying.", "팰월드가 실행 중입니다. 게임을 종료한 후 적용해주세요.", "幻獸帕魯正在執行中。請先結束遊戲後再套用。", "幻兽帕鲁正在运行中。请先关闭游戏后再应用。" } },
            { "MsgModFileNotFoundFormat", new[] { "MODファイルが見つかりません: {0}", "MOD file not found: {0}", "모드 파일을 찾을 수 없습니다: {0}", "找不到 MOD 檔案: {0}", "找不到 MOD 文件: {0}" } },
            { "StatusAppliedFormat", new[] { "適用しました: {0}", "Applied: {0}", "적용했습니다: {0}", "已套用: {0}", "已应用: {0}" } },
            { "StatusAppliedCountFormat", new[] { "{0}件のMODを適用しました", "Applied {0} MOD(s)", "MOD {0}개를 적용했습니다", "已套用 {0} 個 MOD", "已应用 {0} 个 MOD" } },
            { "MsgApplySuccessCountFormat", new[] { "{0}件のMODを適用しました。\nゲームを起動して確認してください。", "Applied {0} MOD(s).\nStart the game to check the result.", "MOD {0}개를 적용했습니다.\n게임을 실행하여 확인하세요.", "已套用 {0} 個 MOD。\n請啟動遊戲確認。", "已应用 {0} 个 MOD。\n请启动游戏确认。" } },
            { "ConfirmDeleteAppliedMod", new[] { "下記の直接適用中のPAKも削除されます。", "Also removes the directly installed PAKs listed below.", "아래 직접 적용된 PAK도 삭제됩니다.", "也會刪除以下直接安裝的 PAK。", "也会删除以下直接安装的 PAK。" } },
            { "HeadMeshWarning", new[] { "通常版は対象外の防具でも頭が消えます。UE4SS版は選んだ防具だけが対象です。", "Normal mode hides heads even in unselected outfits. UE4SS only affects selected outfits.", "일반 적용 시 선택하지 않은 방어구에서도 머리가 사라집니다. UE4SS는 선택한 방어구만 대상으로 합니다.", "一般套用也會隱藏未選防具的頭部。UE4SS 版僅影響所選防具。", "常规应用也会隐藏未选防具的头部。UE4SS 版仅影响所选防具。" } },
            { "TitleApplySuccess", new[] { "適用完了", "Applied Successfully", "적용 완료", "套用完成", "应用完成" } },
            { "ConfirmDeleteHeaderFormat", new[] { "チェックした {0} 件の変換結果を削除しますか？", "Delete the conversion results for {0} checked MOD(s)?", "체크한 MOD {0}개의 변환 결과를 삭제할까요?", "刪除已勾選的 {0} 個 MOD 轉換結果？", "删除已勾选的 {0} 个 MOD 转换结果？" } },
            { "LineModFileFormat", new[] { "・MODファイル: {0}", "- MOD file: {0}", "· 모드 파일: {0}", "‧MOD 檔案: {0}", "‧MOD 文件: {0}" } },
            { "LineWorkFolderFormat", new[] { "・設定・プレビュー等の作業フォルダ: {0}", "- Work folder (settings, previews, etc.): {0}", "· 설정·미리보기 등의 작업 폴더: {0}", "‧設定、預覽等工作資料夾: {0}", "‧设置、预览等工作文件夹: {0}" } },
            { "LineUeProjectFormat", new[] { "・変換用UEプロジェクト: {0}", "- Conversion UE project: {0}", "· 변환용 UE 프로젝트: {0}", "‧轉換用 UE 專案: {0}", "‧转换用 UE 工程: {0}" } },
            { "NoteVrmNotDeleted", new[] { "元のVRM、MO2に導入したMOD、作業フォルダの外に保存したZIPは残ります。", "Original VRMs, MO2 installations and ZIPs outside these folders are kept.", "원본 VRM, MO2에 설치한 MOD와 작업 폴더 밖의 ZIP은 유지됩니다.", "保留原始 VRM、MO2 安裝的 MOD 及工作資料夾以外的 ZIP。", "保留原始 VRM、MO2 安装的 MOD 及工作文件夹以外的 ZIP。" } },
            { "NoteReloadVrmToRedo", new[] { "一覧の作業フォルダ内をすべて削除します。PAK、設定、プレビュー、ここに保存したZIPも消えます。", "Deletes everything in the listed work folders, including PAKs, settings, previews and ZIPs saved there.", "아래 작업 폴더의 PAK, 설정, 미리보기, 저장한 ZIP을 포함하여 모두 삭제합니다.", "會刪除以下工作資料夾的所有內容，包含 PAK、設定、預覽及其中的 ZIP。", "会删除以下工作文件夹内的所有内容，包括 PAK、设置、预览和其中的 ZIP。" } },
            { "TitleConfirmDelete", new[] { "削除の確認", "Confirm Deletion", "삭제 확인", "確認刪除", "确认删除" } },
            { "MsgDeleteFailedFormat", new[] { "削除に失敗しました:\n{0}\n(変換が実行中でないか、エクスプローラ等で開いていないか確認してください)", "Deletion failed:\n{0}\n(Check that a conversion isn't running and that the folder isn't open in Explorer or elsewhere)", "삭제에 실패했습니다:\n{0}\n(변환이 실행 중이지 않은지, 탐색기 등에서 열려 있지 않은지 확인해주세요)", "刪除失敗:\n{0}\n(請確認轉換是否正在執行,或該資料夾是否在檔案總管等程式中開啟)", "删除失败:\n{0}\n(请确认转换是否正在进行,或该文件夹是否在资源管理器等程序中打开)" } },
            { "StatusDeletedFormat", new[] { "{0}件の変換結果を削除しました", "Deleted {0} conversion(s)", "변환 결과 {0}개 삭제됨", "已刪除 {0} 個轉換結果", "已删除 {0} 个转换结果" } },
            { "MsgLogCopiedBody", new[] { "ログをコピーしました。\n必要な場所に貼り付けてください。\n\nログにはファイルパスなど個人情報が含まれていることがあります。送付・公開前によく確認してください", "The log has been copied.\nPaste it wherever needed.\n\nThe log may contain personal information such as file paths. Please review it carefully before sending or posting it publicly.", "로그를 복사했습니다.\n필요한 곳에 붙여넣어 주세요.\n\n로그에는 파일 경로 등 개인정보가 포함될 수 있습니다. 전송·공개 전에 잘 확인해주세요", "已複製紀錄。\n請貼到需要的地方。\n\n紀錄中可能包含檔案路徑等個人資訊。傳送或公開前請務必仔細確認", "已复制日志。\n请粘贴到需要的地方。\n\n日志中可能包含文件路径等个人信息。发送或公开前请务必仔细确认" } },
            { "TitleLogCopied", new[] { "ログをコピー", "Log Copied", "로그 복사", "複製紀錄", "复制日志" } },
            { "MsgCopyFailedFormat", new[] { "コピーに失敗しました: {0}", "Copy failed: {0}", "복사에 실패했습니다: {0}", "複製失敗: {0}", "复制失败: {0}" } },
            { "MsgGameRunningRemove", new[] { "パルワールドが起動中です。ゲームを終了してから解除してください。", "Palworld is currently running. Please close the game before removing it.", "팰월드가 실행 중입니다. 게임을 종료한 후 해제해주세요.", "幻獸帕魯正在執行中。請先結束遊戲後再解除。", "幻兽帕鲁正在运行中。请先关闭游戏后再解除。" } },
            { "StatusNoModApplied", new[] { "MODは入っていません(すでに元の状態)", "No MOD is applied (already in original state)", "모드가 설치되어 있지 않습니다(이미 원본 상태)", "未套用任何 MOD(已是原始狀態)", "未应用任何 MOD(已是原始状态)" } },
            { "StatusModRemoved", new[] { "MODを解除しました(元のパルワールドに戻りました)", "MOD removed (restored to original Palworld)", "모드를 해제했습니다(원본 팰월드로 되돌아갔습니다)", "已解除 MOD(已還原成原版幻獸帕魯)", "已解除 MOD(已还原为原版幻兽帕鲁)" } },
            { "MsgAlreadyRunning", new[] { "実行中です", "Already running", "실행 중입니다", "執行中", "正在运行" } },
            { "MsgSpecifyVrmFile", new[] { "VRMファイルを指定してください", "Please specify a VRM file", "VRM 파일을 지정해주세요", "請指定 VRM 檔案", "请指定 VRM 文件" } },
            { "StatusPreviewGenerating", new[] { "プレビュー生成中...", "Generating preview...", "미리보기 생성 중...", "產生預覽中...", "生成预览中..." } },
            { "StatusMaterialsApplying", new[] { "影の濃さを反映中(1分ほど)...", "Applying shadow strength (about 1 minute)...", "그림자 농도 적용 중(약 1분)...", "套用陰影濃度中(約 1 分鐘)...", "应用阴影浓度中(约 1 分钟)..." } },
            { "StatusFullConverting", new[] { "フル変換中(時間がかかります)...", "Full conversion in progress (this takes a while)...", "전체 변환 중(시간이 걸립니다)...", "完整轉換中(需要一些時間)...", "完整转换中(需要一些时间)..." } },
            { "MsgOtherProcessRunning", new[] { "他の処理を実行中です。完了してからもう一度お試しください。", "Another process is running. Please try again once it finishes.", "다른 작업이 실행 중입니다. 완료 후 다시 시도해주세요.", "有其他作業正在執行中。請等待完成後再試一次。", "有其他操作正在进行中。请等待完成后再试一次。" } },
            { "MsgSpecifyPrefabFile", new[] { ".prefab ファイルを指定してください", "Please specify a .prefab file", ".prefab 파일을 지정해주세요", "請指定 .prefab 檔案", "请指定 .prefab 文件" } },
            { "MsgExportScriptNotFoundFormat", new[] { "エクスポートスクリプトが見つかりません:\n{0}", "Export script not found:\n{0}", "내보내기 스크립트를 찾을 수 없습니다:\n{0}", "找不到匯出腳本:\n{0}", "找不到导出脚本:\n{0}" } },
            { "StatusUnityExporting", new[] { "Unityプロジェクトからエクスポート中(数十秒〜。初回はパッケージ導入で数分かかることがあります)...", "Exporting from the Unity project (tens of seconds or more; the first time may take a few minutes for package setup)...", "Unity 프로젝트에서 내보내는 중(수십 초~. 처음에는 패키지 설치로 몇 분 걸릴 수 있습니다)...", "正在從 Unity 專案匯出中(數十秒以上;首次執行可能因套件安裝需數分鐘)...", "正在从 Unity 工程导出中(数十秒以上;首次执行可能因包安装需数分钟)..." } },
            { "StatusUnityExportFailed", new[] { "Unityエクスポートに失敗しました(右のログ参照)", "Unity export failed (see the log on the right)", "Unity 내보내기에 실패했습니다(오른쪽 로그 참조)", "Unity 匯出失敗(請參閱右側紀錄)", "Unity 导出失败(请参见右侧日志)" } },
            { "MsgUnityExportErrorBody", new[] { "Unityプロジェクトからのエクスポートに失敗しました。\n\nよくある原因:\n・指定したのがAssets配下のprefabではない\n・そのUnityプロジェクトが今Unity Editorで開かれている\n  (Unity Editorを閉じてからもう一度お試しください)\n・プロジェクトに合うバージョンのUnity Editorが見つからない\n\n詳しい内容は右のログ欄から確認できます。\n解決しない場合は、Unityのメニュー Tools > DiveToPalworld > Export Avatar で\n手動エクスポートし、出てきたFBXをこの画面へD&Dしてください。", "Export from the Unity project failed.\n\nCommon causes:\n- The file specified is not a prefab under Assets\n- The Unity project is currently open in Unity Editor\n  (close Unity Editor and try again)\n- No matching version of Unity Editor could be found for the project\n\nSee the log panel on the right for details.\nIf the problem persists, use the Unity menu Tools > DiveToPalworld > Export Avatar to\nexport manually, then drag & drop the resulting FBX onto this window.", "Unity 프로젝트에서 내보내기에 실패했습니다.\n\n일반적인 원인:\n· 지정한 것이 Assets 아래의 prefab이 아님\n· 해당 Unity 프로젝트가 현재 Unity Editor에서 열려 있음\n  (Unity Editor를 닫은 후 다시 시도해주세요)\n· 프로젝트에 맞는 버전의 Unity Editor를 찾을 수 없음\n\n자세한 내용은 오른쪽 로그란에서 확인할 수 있습니다.\n해결되지 않으면 Unity 메뉴 Tools > DiveToPalworld > Export Avatar에서\n수동으로 내보낸 후, 생성된 FBX를 이 화면으로 드래그 앤 드롭 해주세요.", "從 Unity 專案匯出失敗。\n\n常見原因:\n‧指定的檔案並非 Assets 底下的 prefab\n‧該 Unity 專案目前正在 Unity Editor 中開啟\n  (請先關閉 Unity Editor 後再試一次)\n‧找不到符合該專案的 Unity Editor 版本\n\n詳細內容請參閱右側的紀錄欄。\n若問題持續發生,請透過 Unity 選單 Tools > DiveToPalworld > Export Avatar\n手動匯出,再將產生的 FBX 拖放到此畫面。", "从 Unity 工程导出失败。\n\n常见原因:\n‧指定的文件并非 Assets 下的 prefab\n‧该 Unity 工程目前正在 Unity Editor 中打开\n  (请先关闭 Unity Editor 后再试一次)\n‧找不到符合该工程的 Unity Editor 版本\n\n详细内容请参见右侧的日志栏。\n若问题持续存在,请通过 Unity 菜单 Tools > DiveToPalworld > Export Avatar\n手动导出,再将生成的 FBX 拖放到此界面。" } },
            { "TitleUnityExportError", new[] { "Unityエクスポートエラー", "Unity Export Error", "Unity 내보내기 오류", "Unity 匯出錯誤", "Unity 导出错误" } },
            { "StatusUnityExportNoFbx", new[] { "エクスポートは完了しましたがFBXが見つかりませんでした", "Export finished but no FBX file was found", "내보내기는 완료되었지만 FBX 파일을 찾을 수 없습니다", "匯出已完成,但找不到 FBX 檔案", "导出已完成,但找不到 FBX 文件" } },
            { "MsgUnityExportNoFbxFormat", new[] { "Unityからのエクスポートは完了しましたが、出力フォルダにFBXが見つかりませんでした:\n{0}", "Export from Unity finished, but no FBX file was found in the output folder:\n{0}", "Unity에서의 내보내기는 완료되었지만, 출력 폴더에서 FBX 파일을 찾을 수 없습니다:\n{0}", "已從 Unity 完成匯出,但在輸出資料夾中找不到 FBX 檔案:\n{0}", "已从 Unity 完成导出,但在输出文件夹中找不到 FBX 文件:\n{0}" } },
            { "TitleUnityExport", new[] { "Unityエクスポート", "Unity Export", "Unity 내보내기", "Unity 匯出", "Unity 导出" } },
            { "StatusUnityExportDone", new[] { "Unityエクスポートが完了しました。アバターを取り込みます...", "Unity export finished. Loading the avatar...", "Unity 내보내기가 완료되었습니다. 아바타를 불러오는 중...", "Unity 匯出已完成,正在載入角色模型...", "Unity 导出已完成,正在加载角色模型..." } },
            { "StatusFailedOrCancelled", new[] { "失敗または中止されました(右のログ参照)", "Failed or cancelled (see the log on the right)", "실패했거나 중지되었습니다(오른쪽 로그 참조)", "已失敗或已中止(請參閱右側紀錄)", "已失败或已中止(请参见右侧日志)" } },
            { "MsgConvertDoneWithWarningsFormat", new[] { "変換は完了しましたが、注意事項があります:\n\n{0}", "Conversion finished, but there are some notes:\n\n{0}", "변환은 완료되었지만, 주의 사항이 있습니다:\n\n{0}", "轉換已完成,但有以下注意事項:\n\n{0}", "转换已完成,但有以下注意事项:\n\n{0}" } },
            { "TitleConvertDoneWithWarnings", new[] { "変換完了(注意事項あり)", "Conversion Complete (with Notes)", "변환 완료(주의 사항 있음)", "轉換完成(有注意事項)", "转换完成(有注意事项)" } },
            { "StatusPreviewDone", new[] { "プレビュー更新完了。フル変換できます", "Preview updated. Ready for full conversion", "미리보기 업데이트 완료. 전체 변환이 가능합니다", "預覽更新完成,可以進行完整轉換", "预览更新完成,可以进行完整转换" } },
            { "MsgPreviewDoneBody", new[] { "プレビューを更新しました。\n見た目(特に腕まわり)を確認して、問題なければ「フル変換」へ進んでください。", "The preview has been updated.\nCheck the appearance (especially around the arms), and if it looks fine, proceed to \"Full Convert\".", "미리보기를 업데이트했습니다.\n외형(특히 팔 주변)을 확인하고, 문제가 없으면 「전체 변환」으로 진행해주세요.", "已更新預覽。\n請確認外觀(尤其是手臂周圍),若沒問題請繼續進行「完整轉換」。", "已更新预览。\n请确认外观(尤其是手臂周围),若没问题请继续进行「完整转换」。" } },
            { "TitlePreviewDone", new[] { "プレビュー完了", "Preview Complete", "미리보기 완료", "預覽完成", "预览完成" } },
            { "StatusConvertDone", new[] { "変換完了!", "Conversion complete!", "변환 완료!", "轉換完成!", "转换完成!" } },
            { "MsgConvertDoneBody", new[] { "MODが完成しました。まだゲームには適用されていません。\n\nMO2を使う場合は、作成済みMOD一覧でアバターにチェックを入れ、「MO2用ZIP出力…」を押します。初めて使うときは「UE4SS版」を選びます。\n\n直接適用する場合は、ゲームを閉じてMODにチェックを入れます。ほかの防具で頭が消えるのを防ぐには「UE4SSで適用…」を使ってください。", "MOD created. It has not been installed.\n\nFor MO2, check the avatars in Created MODs and click Export ZIP for MO2. Choose UE4SS for a first install.\n\nFor direct installation, close Palworld and check the MOD. Use Apply with UE4SS… to keep heads visible in other outfits.", "MOD가 완성되었습니다. 아직 게임에 적용되지 않았습니다.\n\nMO2를 사용하려면 목록에서 아바타를 체크하고 MO2용 ZIP 내보내기를 누르세요. 처음에는 UE4SS 버전를 선택하세요.\n\n직접 적용하려면 게임을 종료하고 MOD에 체크하세요. 다른 방어구에서 머리가 사라지지 않게 하려면 UE4SS로 적용…을 사용하세요.", "MOD 已完成，尚未套用至遊戲。\n\n使用 MO2 時，請在清單勾選虛擬形象後按「匯出 MO2 用 ZIP」。首次使用請選「UE4SS 版」。\n\n直接安裝時請關閉遊戲並勾選 MOD。若要避免其他防具隱藏頭部，請使用「使用 UE4SS 套用…」。", "MOD 已完成，尚未应用到游戏。\n\n使用 MO2 时，请在列表勾选虚拟形象后点击“导出 MO2 用 ZIP”。首次使用请选择“UE4SS 版”。\n\n直接安装时请关闭游戏并勾选 MOD。若要避免其他防具隐藏头部，请使用“使用 UE4SS 应用…”。" } },
            { "TitleConvertDone", new[] { "変換完了", "Conversion Complete", "변환 완료", "轉換完成", "转换完成" } },
            { "StatusAvatarLoading", new[] { "アバターを読み込み中...", "Loading avatar...", "아바타 불러오는 중...", "正在載入角色模型...", "正在加载角色模型..." } },
            { "StatusPromptVrmDnd", new[] { "VRMファイルを入れてください(D&DでOK)", "Please add a VRM file (drag & drop OK)", "VRM 파일을 넣어주세요(드래그 앤 드롭 가능)", "請放入 VRM 檔案(可拖放)", "请放入 VRM 文件(可拖放)" } },
            { "StatusPreviewStale", new[] { "プレビューが古い状態です。「プレビュー更新」を押すか、VRMを入れ直してください(反映後にフル変換が押せます)", "The preview is out of date. Press \"Update Preview\" or re-add the VRM (Full Convert will be enabled once updated)", "미리보기가 오래된 상태입니다. 「미리보기 업데이트」를 누르거나 VRM을 다시 넣어주세요(반영 후 전체 변환이 가능합니다)", "預覽已過期。請按「更新預覽」或重新放入 VRM(套用後即可進行完整轉換)", "预览已过期。请点击「更新预览」或重新放入 VRM(应用后即可进行完整转换)" } },
            { "StatusReadyToConvert", new[] { "フル変換できます", "Ready for full conversion", "전체 변환이 가능합니다", "可以進行完整轉換", "可以进行完整转换" } },
            { "StatusBlenderSetupNeeded", new[] { "Blenderのセットアップが必要です(「Blenderを再取得」を押してください)", "Blender setup is required (press \"Retry Blender Setup\")", "Blender 설정이 필요합니다(「Blender 다시 받기」를 눌러주세요)", "需要設定 Blender(請按「重新取得 Blender」)", "需要设置 Blender(请点击「重新获取 Blender」)" } },
            { "HintNeedFullConvertFirst", new[] { "(先に「フル変換」が必要です)", "(requires \"Full Convert\" first)", "(먼저 「전체 변환」이 필요합니다)", "(需先執行「完整轉換」)", "(需先执行「完整转换」)" } },
            { "MsgLicenseConfirmBody", new[] { "このアバターの利用規約は確認しましたか?\n\n・改変してよいこと\n・ゲーム内(MOD)で使用してよいこと\n\n確認と遵守は利用者の責任です。確認済みなら「はい」を押してください。\n(このアバターについて次回からは聞きません)\n\n---\n\nまた、Palworld側の利用条件についてもご確認ください。\n\n通常の適用はシングルプレイ専用です。「自分だけに適用」は試験版です。マルチプレイでの動作確認は一部の環境に限られます。ゲームの利用条件と参加先のルールを確認し、許可された環境に限って使用してください。セーブデータをバックアップし、自己責任でご利用ください。\n\n上記すべてに同意し、確認済みなら「はい」を押してください。", "Have you checked this avatar's terms of use?\n\n- That modification is allowed\n- That in-game (MOD) use is allowed\n\nChecking and complying with them is the user's responsibility. If you have confirmed this, press \"Yes\".\n(You won't be asked again for this avatar.)\n\n---\n\nPlease also check Palworld's own terms of use.\n\nNormal mode is for single player only. Local mode is experimental. Multiplayer testing has been limited. Check game terms and server rules, use only where permitted, back up your save and proceed at your own risk.\n\nIf you agree to all of the above and have confirmed it, press \"Yes\".", "이 아바타의 이용약관을 확인하셨습니까?\n\n· 개조해도 되는지\n· 게임 내(모드)에서 사용해도 되는지\n\n확인과 준수는 이용자의 책임입니다. 확인했다면 「예」를 눌러주세요.\n(이 아바타에 대해서는 다음부터 묻지 않습니다)\n\n---\n\n또한 팰월드 측의 이용 조건도 확인해주세요.\n\n일반 적용은 싱글 전용입니다. 전용 모드는 시험판이며 멀티플레이는 일부 환경에서만 확인했습니다. 게임 약관과 서버 규칙을 확인하고 허용된 환경에서만 사용하세요. 저장 데이터를 백업하고 본인 책임하에 사용하세요.\n\n위 사항 모두에 동의하고 확인했다면 「예」를 눌러주세요.", "您是否已確認過這個角色模型的使用條款?\n\n‧是否允許進行改造\n‧是否允許在遊戲內(MOD)使用\n\n確認與遵守是使用者的責任。若已確認,請按「是」。\n(關於這個角色模型,下次將不會再次詢問)\n\n---\n\n此外,也請確認幻獸帕魯本身的使用條件。\n\n一般套用僅限單人。個人模式為試驗版，多人模式僅在部分環境中測試過。請確認遊戲條款與伺服器規則，僅在允許的環境使用，備份存檔並自行承擔風險。\n\n若同意以上所有內容且已確認,請按「是」。", "您是否已确认过这个角色模型的使用条款?\n\n‧是否允许进行改造\n‧是否允许在游戏内(MOD)使用\n\n确认与遵守是用户的责任。若已确认,请点击「是」。\n(关于这个角色模型,下次将不再询问)\n\n---\n\n此外,也请确认幻兽帕鲁本身的使用条件。\n\n常规应用仅限单人。个人模式为试验版，多人模式仅在部分环境中测试过。请确认游戏条款与服务器规则，仅在允许的环境中使用，备份存档并自行承担风险。\n\n若同意以上所有内容且已确认,请点击「是」。" } },
            { "TitleLicenseConfirm", new[] { "利用規約・使用条件の確認", "Confirm Terms of Use", "이용약관·사용 조건 확인", "確認使用條款與條件", "确认使用条款与条件" } },
            { "ErrBlenderSetupStartFailedFormat", new[] { "Blenderセットアップの起動に失敗しました: {0}", "Failed to start Blender setup: {0}", "Blender 설정 시작에 실패했습니다: {0}", "啟動 Blender 設定失敗: {0}", "启动 Blender 设置失败: {0}" } },
            { "MsgBlenderNotFoundDevFormat", new[] { "Blenderが見つかりません({0})。開発環境の場合は tools\\ の配置を確認してください。", "Blender was not found ({0}). If this is a development environment, check the layout under tools\\.", "Blender를 찾을 수 없습니다({0}). 개발 환경인 경우 tools\\ 배치를 확인해주세요.", "找不到 Blender({0})。若為開發環境,請確認 tools\\ 目錄的配置。", "找不到 Blender({0})。若为开发环境,请确认 tools\\ 目录的配置。" } },
            // dev#236: 旧「セットアップがキャンセルされました」(モーダルのキャンセル
            // ボタン専用文言)から、キャンセルUI廃止に伴い一般化した「失敗しました」へ改称
            { "MsgBlenderSetupFailedShort", new[] { "Blenderのセットアップに失敗しました(「Blenderを再取得」を押すとやり直せます)", "Blender setup failed (press \"Retry Blender Setup\" to try again)", "Blender 설정에 실패했습니다(「Blender 다시 받기」를 누르면 다시 시도할 수 있습니다)", "Blender 設定失敗(按「重新取得 Blender」可再試一次)", "Blender 设置失败(点击「重新获取 Blender」可再试一次)" } },
            // dev#236: 起動時バックグラウンドチェック中(通常は一瞬)に出す控えめな文言
            { "StatusBlenderChecking", new[] { "Blenderの状態を確認しています…", "Checking Blender setup...", "Blender 상태를 확인하고 있습니다…", "正在確認 Blender 狀態…", "正在确认 Blender 状态…" } },
            // dev#236: フル取得(ダウンロード+パッチ)進行中の進捗表示。{0}=工程名 {1}=進捗%
            { "StatusBlenderSettingUpFormat", new[] { "Blenderを準備中: {0} ({1}%)", "Setting up Blender: {0} ({1}%)", "Blender 준비 중: {0} ({1}%)", "正在準備 Blender: {0} ({1}%)", "正在准备 Blender: {0} ({1}%)" } },
            // dev#236: RunBackground()のwhat引数(失敗時ログの「〜に失敗しました」に使う)
            { "WhatBlenderSetup", new[] { "Blenderのセットアップ", "Blender setup", "Blender 설정", "Blender 設定", "Blender 设置" } },
            // dev#134(rd_125第14案 → 2026-07-29ぱん裁定でボタン案を却下、自動診断案へ転換):
            // 「インストール/作業先パスの健全性」(非ASCII/UNC/OneDrive配下/パス長。
            // convert.ps1のGet-PathFactsと同じ観点)を起動時に自動チェックし、リスクが
            // あれば具体的な次アクション付きで警告する。他の診断要素(Blender検出=
            // EnsureBlenderReadyOnStartup、Palworld版判定=CheckPalworldVersionOnce、
            // 他MOD検出=CheckOtherModsOnce)は既に同じ「起動時自動+ログに残る+必要なら
            // 警告」を満たしているため重複させない(PathHealthCheckOnStartup参照)。
            // 原因/対処の提示は既存のCause/Actionペア方式(ShowApplyFailure/
            // MsgApplyFailureBodyFormatと同じ型、実質dev#138が求める方向性そのもの)を
            // そのまま踏襲する。
            { "TitlePathHealthWarning", new[] { "環境チェック: 注意", "Environment Check: Warning", "환경 점검: 주의", "環境檢查: 注意", "环境检查: 注意" } },
            { "MsgPathHealthRiskFormat", new[] {
                "インストール先または作業先のフォルダに、変換が失敗しやすくなる要因が見つかりました。\n\n{0}\n\n詳細(サポートへの問い合わせ時にも記録されます):\n{1}",
                "Found factor(s) in the install or work folder that can make conversion more likely to fail.\n\n{0}\n\nDetails (also included in the diagnostic log):\n{1}",
                "설치 위치 또는 작업 폴더에서 변환이 실패하기 쉬워지는 요인을 발견했습니다.\n\n{0}\n\n상세 내용(문의 시에도 기록됩니다):\n{1}",
                "在安裝位置或工作資料夾中,發現可能導致轉換容易失敗的因素。\n\n{0}\n\n詳細內容(問題回報時也會一併記錄):\n{1}",
                "在安装位置或工作文件夹中,发现可能导致转换容易失败的因素。\n\n{0}\n\n详细内容(问题反馈时也会一并记录):\n{1}"
            } },
            { "CausePathTooLong", new[] { "インストール先または作業先のパスが長すぎます(Windowsの制限に近づいています)", "The install or work location's path is too long (close to Windows' path length limit)", "설치 위치 또는 작업 위치의 경로가 너무 깁니다(Windows 제한에 근접)", "安裝位置或工作資料夾的路徑過長(接近 Windows 的限制)", "安装位置或工作文件夹的路径过长(接近 Windows 的限制)" } },
            { "ActionPathTooLong", new[] { "より短いパス(例: C:\\Uchinoko)へ移動してください", "Move it to a shorter path (e.g. C:\\Uchinoko)", "더 짧은 경로(예: C:\\Uchinoko)로 이동해주세요", "請移動到較短的路徑(例如 C:\\Uchinoko)", "请移动到较短的路径(例如 C:\\Uchinoko)" } },
            { "CausePathUnc", new[] { "インストール先または作業先がネットワークパス(UNC)です", "The install or work location is a network (UNC) path", "설치 위치 또는 작업 위치가 네트워크 경로(UNC)입니다", "安裝位置或工作資料夾為網路路徑(UNC)", "安装位置或工作文件夹为网络路径(UNC)" } },
            { "ActionPathUnc", new[] { "ローカルドライブへコピーしてから使ってください", "Copy it to a local drive before using it", "로컬 드라이브로 복사한 후 사용해주세요", "請先複製到本機磁碟後再使用", "请先复制到本机磁盘后再使用" } },
            { "CausePathOneDrive", new[] { "インストール先または作業先がOneDriveの同期フォルダ内です", "The install or work location is inside a OneDrive-synced folder", "설치 위치 또는 작업 위치가 OneDrive 동기화 폴더 안에 있습니다", "安裝位置或工作資料夾位於 OneDrive 同步資料夾內", "安装位置或工作文件夹位于 OneDrive 同步文件夹内" } },
            { "ActionPathOneDrive", new[] { "OneDriveの同期を一時停止するか、OneDrive外へ移動してください", "Pause OneDrive sync, or move it outside the OneDrive folder", "OneDrive 동기화를 일시중지하거나 OneDrive 밖으로 이동해주세요", "請暫停 OneDrive 同步,或移動到 OneDrive 資料夾外", "请暂停 OneDrive 同步,或移动到 OneDrive 文件夹外" } },
            // dev#298: 実報告R7GJY5W3(C:\Program Files\配下インストールで作業フォルダの
            // 作成がUnauthorizedAccessExceptionで失敗)。通常はappRoot\workが書き込めない場合
            // %LOCALAPPDATA%\Uchinoko\workへ自動フォールバックするため無言で解決するが、
            // そちらも書き込めない(稀。プロファイル破損等)場合だけこのエラーを出す。
            { "TitleWorkRootUnwritable", new[] { "作業フォルダを作成できません", "Cannot create a work folder", "작업 폴더를 만들 수 없습니다", "無法建立工作資料夾", "无法创建工作文件夹" } },
            { "MsgWorkRootUnwritableFormat", new[] {
                "作業用フォルダをどこにも作成できませんでした。\n\n試した場所:\n・{0}\n・{1}\n\nどちらも書き込み権限がないようです。管理者権限が必要な場所(C:\\Program Files 等)にインストールされている場合は、C:\\Uchinoko のような書き込み可能な場所へ移動して再度お試しください。",
                "Could not create a work folder anywhere.\n\nLocations tried:\n- {0}\n- {1}\n\nNeither location appears to be writable. If installed under a location that requires administrator rights (e.g. C:\\Program Files), please move it to a writable location such as C:\\Uchinoko and try again.",
                "작업 폴더를 어디에도 만들 수 없었습니다.\n\n시도한 위치:\n· {0}\n· {1}\n\n두 위치 모두 쓰기 권한이 없는 것 같습니다. 관리자 권한이 필요한 위치(C:\\Program Files 등)에 설치된 경우, C:\\Uchinoko 같은 쓰기 가능한 위치로 이동한 후 다시 시도해주세요.",
                "無法在任何位置建立工作資料夾。\n\n已嘗試的位置:\n‧{0}\n‧{1}\n\n這兩個位置似乎都沒有寫入權限。如果安裝在需要管理員權限的位置(例如 C:\\Program Files),請移動到可寫入的位置(例如 C:\\Uchinoko)後再試一次。",
                "无法在任何位置创建工作文件夹。\n\n已尝试的位置:\n‧{0}\n‧{1}\n\n这两个位置似乎都没有写入权限。如果安装在需要管理员权限的位置(例如 C:\\Program Files),请移动到可写入的位置(例如 C:\\Uchinoko)后再试一次。"
            } },
        };

        /// <summary>キーの文字列(現在の言語)を返す。未知キー/データ欠落時も
        /// 例外を投げず可視マーカーを返す(画面が固まるより手がかりが残る方を選ぶ)。</summary>
        internal static string S(string key)
        {
            return S(key, Current);
        }

        /// <summary>キーの文字列を、Current(現在表示中の言語)ではなく指定した言語で
        /// 返す(dev#150系の実機テストで発覚: 言語切替直後の案内メッセージが
        /// 「切替前の言語」で出ると、英語を選んだ人に日本語のメッセージが出て読めない。
        /// これから有効になる言語=ユーザーが今まさに選んだ言語で見せるための経路)。</summary>
        internal static string S(string key, Lang lang)
        {
            string[] arr;
            if (!Table.TryGetValue(key, out arr) || arr == null)
                return "??" + key + "??";
            string picked = PickFromArray(arr, lang);
            return picked ?? ("??" + key + "??");
        }

        internal static string F(string key, params object[] args)
        {
            return string.Format(S(key), args);
        }

        /// <summary>5言語配列から指定言語を選ぶ共通ロジック(S(key,lang)と
        /// TranslateProgressLabelで共有)。指定言語が範囲外/空なら索引0(ja)へ、
        /// それも空ならnullを返す(呼び出し側がキー無しマーカーか原文フォールバックか
        /// を選べるように、ここでは「??」を作らない)。</summary>
        private static string PickFromArray(string[] arr, Lang lang)
        {
            int idx = (int)lang;
            if (idx < 0 || idx >= arr.Length || string.IsNullOrEmpty(arr[idx]))
                return arr.Length > 0 && !string.IsNullOrEmpty(arr[0]) ? arr[0] : null;
            return arr[idx];
        }

        // ---------------- dev#304 裁定A(2026-07-30): 進捗ラベル(##PROGRESS##由来、
        // AppendLog内でstatusLabel.Textへ整形される文言)の辞書化 ----------------
        // 設計: work\speed_mission\ux\PROPOSAL.md §3提案4・§4。
        // キーはconvert.ps1(Progress関数呼び出し)が出す生の英語ラベル文字列そのもの
        // (Tableとは別辞書にして名前空間を分離する。UI部品のキー体系とは無関係)。
        // 「辞書にあれば翻訳、無ければ原文表示」のブラックリスト方式(ホワイトリストで
        // 未知ラベル=無表示を作らない、PROPOSAL.md §3提案4のリスク欄)。
        // 英語(index 1)は原文と同一の文字列にしてある: convert.ps1の生文字列を変える
        // 改修ではないため、英語UIでの見た目は従来と不変(dev#288 WP-UXIMPL由来の
        // 既存試験 RunProgressRelayChecks の期待文字列が変わらない設計上の理由でもある)。
        internal static readonly Dictionary<string, string[]> ProgressLabels = new Dictionary<string, string[]> {
            { "Preparing", new[] { "準備中", "Preparing", "준비 중", "準備中", "准备中" } },
            { "Fetching game data", new[] { "ゲームデータを取得中", "Fetching game data", "게임 데이터 가져오는 중", "正在取得遊戲資料", "正在获取游戏数据" } },
            { "Loading avatar", new[] { "アバターを読み込み中", "Loading avatar", "아바타 불러오는 중", "正在載入角色模型", "正在加载角色模型" } },
            { "Retargeting skeleton", new[] { "スケルトンをリターゲット中", "Retargeting skeleton", "스켈레톤 리타겟 중", "正在重新定位骨架", "正在重新定位骨架" } },
            { "Generating preview image", new[] { "プレビュー画像を生成中", "Generating preview image", "미리보기 이미지 생성 중", "正在產生預覽圖", "正在生成预览图" } },
            { "Skeleton + preview complete (parallel)", new[] { "スケルトン+プレビュー完了(並列)", "Skeleton + preview complete (parallel)", "스켈레톤+미리보기 완료(병렬)", "骨架+預覽完成(平行)", "骨架+预览完成(并行)" } },
            { "Generating MOD files", new[] { "MODファイルを生成中", "Generating MOD files", "모드 파일 생성 중", "正在產生 MOD 檔案", "正在生成 MOD 文件" } },
            { "Packaging complete, verifying result", new[] { "パッケージ化完了、結果を確認中", "Packaging complete, verifying result", "패키징 완료, 결과 확인 중", "封裝完成,正在確認結果", "打包完成,正在确认结果" } },
            { "Done", new[] { "完了", "Done", "완료", "完成", "完成" } },
            { "Checking previous conversion results", new[] { "前回の変換結果を確認中", "Checking previous conversion results", "이전 변환 결과 확인 중", "正在確認先前的轉換結果", "正在确认先前的转换结果" } },
            { "Final check", new[] { "最終確認中", "Final check", "최종 확인 중", "最終確認中", "最终确认中" } },
            // PR#307(dev#288 WP-UXIMPL提案1)の新中間マーカー8件
            { "Preparing template assets", new[] { "テンプレート素材を準備中", "Preparing template assets", "템플릿 자산 준비 중", "正在準備範本素材", "正在准备模板素材" } },
            { "Baking texture atlas", new[] { "テクスチャアトラスを生成中", "Baking texture atlas", "텍스처 아틀라스 생성 중", "正在產生紋理圖集", "正在生成纹理图集" } },
            { "Preparing material overrides", new[] { "マテリアルの上書きを準備中", "Preparing material overrides", "머티리얼 오버라이드 준비 중", "正在準備材質覆寫", "正在准备材质覆盖" } },
            { "Reading avatar data", new[] { "アバターデータを読み込み中", "Reading avatar data", "아바타 데이터 읽는 중", "正在讀取角色模型資料", "正在读取角色模型数据" } },
            { "Injecting avatar into outfit items", new[] { "アバターを衣装アイテムへ組み込み中", "Injecting avatar into outfit items", "아바타를 의상 아이템에 적용 중", "正在將角色模型套用到服裝項目", "正在将角色模型应用到服装项目" } },
            { "Compressing textures", new[] { "テクスチャを圧縮中", "Compressing textures", "텍스처 압축 중", "正在壓縮紋理", "正在压缩纹理" } },
            { "Building pak file", new[] { "pakファイルを構築中", "Building pak file", "pak 파일 빌드 중", "正在建立 pak 檔案", "正在构建 pak 文件" } },
            { "Running preflight checks", new[] { "事前検査を実行中", "Running preflight checks", "사전 점검 실행 중", "正在執行預檢", "正在执行预检查" } },
        };

        /// <summary>性別名など可変部を含む進捗ラベルのテンプレート。Patternは生ラベル
        /// 全体に一致する正規表現(先頭^末尾$固定)で、グループ1が可変部。可変部
        /// (convert.ps1の$Genders値、例: "Male"/"Female"/"Male, Female")自体は
        /// 翻訳しない(固有の内部識別子として扱う。日英中韓のどれでも同じ表記)。</summary>
        internal sealed class ProgressLabelTemplate
        {
            internal readonly Regex Pattern;
            internal readonly string[] Format;
            internal ProgressLabelTemplate(string pattern, string[] format)
            {
                Pattern = new Regex(pattern);
                Format = format;
            }
        }

        internal static readonly ProgressLabelTemplate[] ProgressLabelTemplates = new[] {
            new ProgressLabelTemplate(
                "^Retargeting skeleton \\+ preview \\(parallel: (.+)\\)$",
                new[] { "スケルトン+プレビューをリターゲット中(並列: {0})", "Retargeting skeleton + preview (parallel: {0})", "스켈레톤+미리보기 리타겟 중(병렬: {0})", "正在重新定位骨架+預覽(平行: {0})", "正在重新定位骨架+预览(并行: {0})" }),
            new ProgressLabelTemplate(
                "^Retargeting skeleton \\((.+)\\)$",
                new[] { "スケルトンをリターゲット中({0})", "Retargeting skeleton ({0})", "스켈레톤 리타겟 중({0})", "正在重新定位骨架({0})", "正在重新定位骨架({0})" }),
            new ProgressLabelTemplate(
                "^Generating preview image \\((.+)\\)$",
                new[] { "プレビュー画像を生成中({0})", "Generating preview image ({0})", "미리보기 이미지 생성 중({0})", "正在產生預覽圖({0})", "正在生成预览图({0})" }),
        };

        /// <summary>##PROGRESS##マーカーのラベル文字列(convert.ps1の生英語文字列)を
        /// 現在の表示言語(Strings.Current)へ翻訳する。辞書に無いラベルは原文のまま
        /// 返す(未知ラベル=無表示を作らないブラックリスト方式)。</summary>
        internal static string TranslateProgressLabel(string raw)
        {
            return TranslateProgressLabel(raw, Current);
        }

        /// <summary>テスト容易性のため、実際に使う辞書(ProgressLabels/
        /// ProgressLabelTemplates)を明示的に渡せる版。本番経路は下のオーバーロード
        /// (2引数)からこちらを呼ぶ。テストは意図的に壊した小さな辞書を渡して、
        /// フォールバックが原文を返すこと(無表示にならないこと)を確認できる。</summary>
        internal static string TranslateProgressLabel(string raw, Lang lang)
        {
            return TranslateProgressLabelFrom(raw, lang, ProgressLabels, ProgressLabelTemplates);
        }

        internal static string TranslateProgressLabelFrom(string raw, Lang lang,
            Dictionary<string, string[]> table, ProgressLabelTemplate[] templates)
        {
            if (string.IsNullOrEmpty(raw)) return raw;
            string[] arr;
            if (table.TryGetValue(raw, out arr) && arr != null)
            {
                string picked = PickFromArray(arr, lang);
                return picked ?? raw;   // 辞書エントリが壊れていても原文へフォールバック
            }
            if (templates != null)
            {
                for (int i = 0; i < templates.Length; i++)
                {
                    Match m = templates[i].Pattern.Match(raw);
                    if (!m.Success) continue;
                    string fmt = PickFromArray(templates[i].Format, lang);
                    if (fmt == null) return raw;
                    try { return string.Format(fmt, m.Groups[1].Value); }
                    catch (FormatException) { return raw; }
                }
            }
            return raw;   // 辞書に無いラベル(未知/新規追加分)は原文のまま表示
        }
    }


    public partial class MainForm : Form
    {
        TextBox vrmBox;
        TrackBar shoulderBar;
        Label shoulderLabel;
        TrackBar shadowBar;
        Label shadowLabel;
        Button outfitDetailsButton;
        Button zipExportButton;
        Label checkedModCount;
        CheckBox swayCheck;
        Label swayStatusLabel;
        NumericUpDown outputScaleBox;
        Button outfitSelectButton;
        Label outfitCountLabel;
        List<string> outfitCatalog = new List<string>();
        HashSet<string> selectedOutfits = new HashSet<string>(StringComparer.Ordinal);
        sealed class OutfitListItem
        {
            public string Id;
            public string Text;
            public override string ToString() { return Text; }
        }
        CheckBox mergeFingersCheck;
        CheckBox unlitCheck;
        CheckBox twoSidedCheck;
        TextBox dropBonesBox;
        Button convertButton;
        Button matsButton;
        Label matsHintLabel;    // U51: 無効なボタンはツールチップが出ないので理由をここに出す
        Button previewButton;
        Button cancelButton;
        Button applyButton;
        Button localButton;
        Button removeButton;
        Button checkAllModsButton;
        Button clearModChecksButton;
        Button openOutputButton;
        Button deleteButton;
        Button kodawariToggle;
        Panel kodawariPanel;
        Button copyLogButton;
        PictureBox previewFront;
        PictureBox previewSide;
        TextBox logBox;
        Label statusLabel;
        ProgressBar busyBar;
        // u54(2026-07-27): 配布物はBlender本体を同梱しない。起動時にFindBlender()の
        // 結果が実在しなければバックグラウンドでensure_blender.ps1を実行し、
        // ここに結果を持つ(失敗・キャンセル時はconvertButton等を無効化し続ける)。
        // dev#236(2026-07-30): 以前はここでモーダルダイアログ(BlenderSetupDialog)を
        // 出してUIをブロックしていたが、初回セットアップ中にポップアップ・モーダルを
        // 出さない裁定に伴い撤去した。blenderReadyの初期値をfalse(未確定)にし、
        // 既存のボタン無効化ゲート(UpdateButtonStates)がそのまま「準備完了まで
        // 変換を始めさせない」役を果たす。進捗は常設のstatusLabel/busyBarへ出す。
        bool blenderReady;
        string blenderSetupMessage;
        // dev#236: 起動時チェック/取得と「Blenderを再取得」ボタンの二重起動を防ぐ
        bool blenderSetupRunning;
        // dev#236: アプリ終了時にセットアップ用サブプロセスを孤児化させないための追跡
        // (marker検証はensure_blender.ps1側にあるので、途中終了しても次回起動時に
        // 自己修復される。PR #231の自己修復動作はそのまま)
        Process blenderSetupProc;
        // dev#236: Blender未セットアップのままD&Dされたファイルを、セットアップ完了後に
        // 自動で続行するためのキュー(ユーザーに聞き直さない。1件のみ、後勝ち)
        Action pendingBlenderReadyAction;
        Button blenderRetryButton;
        Process runningProc;
        bool licenseConfirmed;   // このアバターの規約確認(job.jsonに記憶)
        bool silentPreview;      // 自動プレビュー時は完了ダイアログを出さない
        // dev#288 WP-UXIMPL(2026-07-30、提案2): フル変換パスでもPhase1完了
        // (Progress 39%到達)時点でプレビュー画像を再読込する。従来は
        // OnPipelineDone(プロセス終了=全工程完了後)でしかLoadPreviews()が
        // 呼ばれず、設定変更後に直接「フル変換」した場合、新しい設定を反映した
        // 新プレビューが39%時点で既に書き終わっているのに画面には96〜100%まで
        // 古い画像が表示され続けていた(PROPOSAL.md 2.2節)。
        // currentPipelineJobDir: RunPipeline開始時のjobDirをAppendLog(進捗行を
        // 処理する側)へ届けるためのフィールド(AppendLogはRunPipelineのローカル
        // 変数を直接参照できないため)。
        // earlyPreviewLoadedThisRun: 1回だけ呼ぶためのフラグ(RunPipeline開始時に
        // falseへリセット)。39%以降のマーカーが何度来ても再読込は1回に留める。
        string currentPipelineJobDir;
        bool earlyPreviewLoadedThisRun;

        // ---- バックグラウンド作業(ディスク読み込みだけ)の管理 ----
        // runningProc(変換プロセス)とは**完全に別系統**にしてある。ここで走るのは
        // ファイル読み込みとハッシュ計算だけで、「変換を中止」ボタン・終了時の確認
        // ダイアログ・進捗バーには一切関与しない(ユーザーの変換を裏の処理が殺す・
        // 裏の処理のせいで終了時に確認が出る、といった事故を構造的に起こさないため)。
        // 世代番号は「古い処理の結果が新しい選択を上書きする」事故を防ぐためのもの。
        // これらのフィールドはUIスレッドからのみ読み書きすること。
        int avatarLoadGen;       // アバター読み込みの世代(これと違う結果は捨てる)
        bool avatarLoading;      // 読み込み中(設定が画面に載る前に変換させない)
        bool refreshingPakList;  // 一覧再構築中のItemChecked保存を抑止
        string backgroundError;  // 直近のバックグラウンド失敗(次の操作時に見せる)
        // 2026-07-26追加: パイプライン(convert_noue.py等)が##AVATAR_WARNING##
        // マーカーで出す「ビルドは通ったが見た目が崩れる可能性がある」警告
        // (UVタイル境界をまたぐ面の除外等)。ログ欄に流れるだけだと見落とされる
        // ため、変換完了時にダイアログでも明示提示する(AppendLog/OnPipelineDone参照)。
        List<string> pipelineWarnings = new List<string>();

        // 2026-07-26 LX追加: 「ログをコピー」が不具合報告として役に立つためのセッション全体ログ。
        // logBoxは工程(RunPipeline/RunUnityExport)ごとにClear()されるため、
        // Unity輸出→変換のように工程をまたぐと直前の工程の記録が消えてしまっていた
        // (実例: shapell_Osakiの帽子が原点に落ちる不具合で、送られてきたログが
        //  Unity輸出だけで終わり、原因のある変換工程の記録が入っていなかった)。
        // このバッファは「同じアバターを触っている一連の作業」の間はクリアされない。
        // クリアされるのは新しいアバターを選び直した時だけ(SetVrm(path, newSession:true)。
        // Unity輸出からの続きの取り込み(OnUnityExportDone→SetVrm(fbx, false))はクリアしない)。
        StringBuilder sessionLog = new StringBuilder();
        // BOOTHのメッセージ欄に非エンジニアが貼れる分量の上限(文字数)。
        // 通常の「フル変換」1回のログだけで実測5万〜9万文字程度あるため
        // (work\配下の実ログで確認済み)、それを潰さない程度に余裕を持たせつつ、
        // 同一セッション内で何度も変換をやり直した場合の際限ない肥大は止める。
        // 上限に達したら「直近の症状」を優先し、古い方(先頭)から切り捨てる
        // (ユーザーが今困っている操作は大抵そのセッションの最後の工程のため)。
        const int SessionLogCapChars = 500000;

        // ---------------- ログ欄フォントの安全な選定(2026-07-27 LX追加) ----------------
        // 発端: オーナーがWindows Sandbox(まっさらなWindows 11)で試したところ、
        // ログ欄の日本語が全部□(欠字)になった。ウィンドウタイトルやボタンの日本語は
        // 正常に出ていたので、システム全体が日本語を描けないのではなく、ログ欄に
        // 明示指定していた"Consolas"(ラテン専用の等幅フォント、日本語グリフを持たない)
        // 固有の問題だった。通常のWindowsではGDIのフォントリンクによる代替が効いて
        // 気づかなかったが、Sandboxの最小構成ではそれが効かなかった。
        //
        // 再発防止の方針: 「このフォントなら大丈夫だろう」という決め打ちを二度としない。
        // 候補フォントを複数用意し、実行時に実機へGDI直接問い合わせ(GetGlyphIndicesW)で
        // 「代表的な日本語1文字(あ)のグリフを本当に持っているか」を確認してから採用する。
        // 名前が一致してもGDI+がフォントを黙って別物に差し替えることがある
        // (Font.Nameが要求と違う値になる)ため、まずその名前一致も確認する。
        // 等幅を優先するが(ログは桁揃えが読みやすさに効く)、
        // どの候補も使えない場合はタイトルバー/ボタンと同じデフォルトUIフォントへ委ねる
        // (等幅よりも「確実に読めること」を優先する)。

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        static extern uint GetGlyphIndicesW(IntPtr hdc, string lpstr, int c,
            [Out] ushort[] pgi, uint fl);
        [DllImport("gdi32.dll")]
        static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);
        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr hObject);
        const uint GGI_MARK_NONEXISTING_GLYPHS = 1;
        const uint GDI_ERROR = 0xFFFFFFFF;
        const ushort MissingGlyphMarker = 0xFFFF;

        // 「あ」(代表的な日本語文字)のグリフをこのフォントが実際に持っているかを、
        // GDIへ直接問い合わせて確認する。Graphics.DrawString等の高レベルAPIは
        // Uniscribe/DirectWrite側で別フォントへのフォールバック描画を行うことがあり
        // 「本当にこのフォントが持っているか」の判定に使えないため、
        // 低レベルのGetGlyphIndicesW(フォールバックなし)で直接確認する。
        static bool FontHasJapaneseGlyph(Font f)
        {
            try
            {
                using (var bmp = new Bitmap(1, 1))
                using (var g = Graphics.FromImage(bmp))
                {
                    IntPtr hdc = g.GetHdc();
                    try
                    {
                        IntPtr hFont = f.ToHfont();
                        IntPtr old = SelectObject(hdc, hFont);
                        try
                        {
                            var buf = new ushort[1];
                            uint ret = GetGlyphIndicesW(hdc, "あ", 1, buf, GGI_MARK_NONEXISTING_GLYPHS);
                            return ret != GDI_ERROR && buf[0] != MissingGlyphMarker;
                        }
                        finally
                        {
                            SelectObject(hdc, old);
                            DeleteObject(hFont);
                        }
                    }
                    finally { g.ReleaseHdc(hdc); }
                }
            }
            catch (Exception) { return false; }
            // ここに来る例外(GDIハンドル不足等)は「安全側」に倒し、
            // 「このフォントは使えない」= 次の候補へ、として扱う
        }

        // 候補名で実際にFontを作り、(1)要求どおりの名前で解決できたか
        // (GDI+の黙った差し替えを検出)、(2)日本語グリフを本当に持っているか、
        // の両方を確認してから採用する。どちらか一方でも満たさなければ次点へ回す
        static bool TryResolveJapaneseFont(string name, float size, out Font font)
        {
            font = null;
            try
            {
                var f = new Font(name, size);
                if (!string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    f.Dispose();
                    return false;
                }
                if (!FontHasJapaneseGlyph(f))
                {
                    f.Dispose();
                    return false;
                }
                font = f;
                return true;
            }
            catch (Exception) { return false; }
        }

        static Font ResolveLogFont()
        {
            // 等幅(桁揃え)を優先する順。ローカライズ済みWindowsではFontFamily名が
            // 日本語表記(例:「ＭＳ ゴシック」)で登録されていることがあるため、
            // 英語名・日本語名の両方を候補に入れておく
            string[] candidates =
            {
                "MS Gothic", "ＭＳ ゴシック",         // 日本語固定ピッチ(第一候補、等幅を保てる)
                "MS UI Gothic", "ＭＳ Ｐゴシック",
                "Yu Gothic UI", "游ゴシック UI",       // 比較的新しい環境の既定に近い(可変幅)
                "Meiryo UI", "メイリオ",               // 古めの環境でも広く入っている(可変幅)
                "BIZ UDゴシック",                      // Windows 11 22H2以降の同梱UDフォント
            };
            foreach (string name in candidates)
            {
                Font f;
                if (TryResolveJapaneseFont(name, 9f, out f)) return f;
            }
            // どの候補も実在しない/日本語グリフを持たない場合の最終手段。
            // タイトルバーやボタンと同じデフォルトUIフォントへ委ねる
            // (このフォントはOSが動的に解決するため、このプロセスが起動できている
            //  時点で日本語含め確実に描画できる。等幅は失うが読めない等幅よりまし)
            return (Font)SystemFonts.DefaultFont.Clone();
        }

        // dev#106(rd_93緊急修正B): 英語UIでボタン文字があふれる問題(cancelButton幅100に
        // "Cancel Conversion"17字等)の是正。値をそれっぽく決め打ちしない(CLAUDE.md
        // 「値を寄せる修正は却下」)ため、ボタンが実際に使うのと同じフォント
        // (SystemFonts.DefaultFont、このフォームはFontを明示上書きしていない)で
        // 5言語すべての文言をGDI実測し、最長のものが収まる幅を返す。paddingは
        // WinFormsテーマ付きボタンの内側余白の実測余裕分(既定8.25ptフォントで
        // 概ね20px前後必要という経験則+安全マージン)
        static int MeasureButtonWidth(string i18nKey, int minWidth)
        {
            int max = minWidth;
            string[] variants;
            if (!Strings.Table.TryGetValue(i18nKey, out variants) || variants == null) return minWidth;
            foreach (string s in variants)
            {
                if (string.IsNullOrEmpty(s)) continue;
                Size sz = TextRenderer.MeasureText(s, SystemFonts.DefaultFont);
                int need = sz.Width + 28;   // 左右パディング+安全マージン
                if (need > max) max = need;
            }
            return max;
        }

        // dev#133(i18n_overflow_lint.py検出): 英語lblDrop("Drop Bones (Advanced):"
        // 23字)が固定Width=110からあふれる(実測117px、余白差引後108pxで9pxオーバー)。
        // MeasureButtonWidth(dev#106)と同じ考え方で、Labelが実際に使うのと同じ
        // フォント(SystemFonts.DefaultFont)で5言語すべてを実測して最長幅を返す。
        // paddingはi18n_overflow_lint.pyのPADDING_PX["Label"]=2に合わせつつ、
        // TextRenderer.MeasureTextとlinter側のGetTextExtentPoint32W実測の差を
        // 吸収する安全マージンを加える(値を寄せるのではなく両実測系の差の吸収)。
        static int MeasureLabelWidth(string i18nKey, int minWidth)
        {
            int max = minWidth;
            string[] variants;
            if (!Strings.Table.TryGetValue(i18nKey, out variants) || variants == null) return minWidth;
            foreach (string s in variants)
            {
                if (string.IsNullOrEmpty(s)) continue;
                Size sz = TextRenderer.MeasureText(s, SystemFonts.DefaultFont);
                int need = sz.Width + 6;   // Label余白2px相当+安全マージン
                if (need > max) max = need;
            }
            return max;
        }

        string appRoot;      // 配布ルート(exeの場所)
        string workRoot;
        // dev#298: workRoot決定の経緯(3点セット: 自動→フォールバック→ログ)。
        // C:\Program Files\配下等、標準ユーザーが書き込めない場所へインストールされた
        // 環境でNew-Item/Directory.CreateDirectoryがUnauthorizedAccessExceptionで
        // 落ちる不具合(実報告R7GJY5W3)への対応。WorkRootResolveLogic.Resolve()
        // (この直後のstatic classの純粋ロジック)がappRoot\workの書き込み可否を
        // ProbeWorkRootWritable()(実I/O)で試し、不可なら%LOCALAPPDATA%\Uchinoko\work
        // (ユーザー書き込み可能領域、TryGetShortBlenderPathの%LOCALAPPDATA%\Uchinoko\...
        // と同じ置き場の流儀)へフォールバックする。結果はここに保存し、
        // logBox生成後(CheckPathHealthOnStartup/LogPathHealthForThisRun)に必ずログへ出す。
        bool workRootUsedFallback;
        bool workRootFailed;      // 両方とも書き込めない(稀。ログ+明示エラーで案内、変換系ボタンは無効化)
        string workRootPrimaryPath;
        string workRootFallbackPath;
        string workRootPrimaryError;
        string workRootFallbackError;
        string paksDirCache;

        // 旧版が使っていた固定名。複数適用版では新規作成しないが、
        // 過去にUchinokoが適用したPAKだけを安全に移行・解除するため識別子を残す。
        const string InstallName = "Uchinoko_P.pak";
        // 旧名の残骸も適用/解除の対象にする(v1.x DiveToPalworld時代 / さらに前のvrm2palworld時代)。
        // 旧版で入れたMODを新版で確実に解除できるよう、両方とも対象に残す
        static readonly string[] LegacyInstallNames = { "DiveToPalworld_P.pak", "VRM2Palworld_P.pak" };
        const string ManagedPakPrefix = "Uchinoko_Multi_";
        const string ToolVersion = "v2.2.13.27";

        sealed class AppliedModRecord
        {
            public string Avatar;
            public string SourcePakName;
            public string InstalledPakName;
        }

        // 2026-07-29 WP-ico: タイトルバーアイコンの共通ヘルパー。ビルド時に
        // build_app.ps1 が /win32icon: で埋め込んだアイコンを、実行中のexe自身から
        // 逆に取り出して各Formへ設定する(ico\の画像を直接読み込まないのは、配布物が
        // exe単体になっても崩れないようにするため)。csc.exeでのコンパイル自体は
        // アイコン未埋め込み(ビルド後のexeを実行して初めて有効)なので、
        // ExtractAssociatedIconが失敗する状況(開発中の別経路実行等)を想定してnull安全にする。
        // このアプリが開くすべてのFormで
        // このヘルパーを使うこと(個別にICO読み込みを書かない)。
        // dev#236: BlenderSetupDialog(旧ネストクラス)はモーダル撤去に伴い削除した。
        static Icon TryGetAppIcon()
        {
            try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (Exception) { return null; }
        }

        // ---------------- dev#29: GUI多言語化(言語決定・永続化) ----------------
        // 短縮ヘルパー。Strings.S/Strings.Fを呼ぶだけだが、~150箇所の置換を
        // "T(...)"/"TF(...)" で済ませるために用意する(既存コードの流儀
        // (WhatToDo系の短いstaticヘルパー)に合わせる)
        static string T(string key) { return Strings.S(key); }
        static string TF(string key, params object[] args) { return Strings.F(key, args); }

        /// <summary>純関数。CultureInfo名から表示言語を判定する(テスト容易性のため
        /// 文字列入力のみに依存し、実際のCultureInfo取得はDetermineInitialLang側で行う)。
        /// ja→Ja / ko→Ko / zh-Hant系(zh-TW/zh-HK/zh-MO/Hant)→ZhTW /
        /// zh(その他、Hans系含む)→ZhCN / それ以外・null・不正→En。
        /// 単体表(7ケース)は Uchinoko.exe --check-i18n で機械検査できる(CheckI18nCli参照)。</summary>
        internal static Lang DetectLangFromCulture(string cultureName)
        {
            if (string.IsNullOrEmpty(cultureName)) return Lang.En;
            string n = cultureName.ToLowerInvariant();
            if (n.StartsWith("ja")) return Lang.Ja;
            if (n.StartsWith("ko")) return Lang.Ko;
            if (n.StartsWith("zh"))
            {
                if (n.Contains("hant") || n.Contains("-tw") || n.Contains("-hk") || n.Contains("-mo"))
                    return Lang.ZhTW;
                return Lang.ZhCN;   // Hans系、またはバリアント無しの単なる"zh"
            }
            return Lang.En;
        }

        // settings_language.txt に保存する短いコード("ja"/"en"/"ko"/"zh-TW"/"zh-CN")。
        // 既存のsettings_*.txt(lastvrm/paksdir等)と同じ「appRoot直下に平テキスト」
        // の流儀に合わせる
        static string LangToCode(Lang lang)
        {
            switch (lang)
            {
                case Lang.Ja: return "ja";
                case Lang.Ko: return "ko";
                case Lang.ZhTW: return "zh-TW";
                case Lang.ZhCN: return "zh-CN";
                default: return "en";
            }
        }

        static bool TryParseLangCode(string code, out Lang lang)
        {
            switch ((code ?? "").Trim())
            {
                case "ja": lang = Lang.Ja; return true;
                case "en": lang = Lang.En; return true;
                case "ko": lang = Lang.Ko; return true;
                case "zh-TW": lang = Lang.ZhTW; return true;
                case "zh-CN": lang = Lang.ZhCN; return true;
                default: lang = Lang.En; return false;
            }
        }

        static string LanguageSettingFile(string appRootPath)
        {
            return Path.Combine(appRootPath, "settings_language.txt");
        }

        // 既定言語の決定: settings_language.txt があればそれを最優先。
        // 無い/読めない/不正な内容なら CultureInfo.CurrentUICulture から判定する
        // (初回起動時、日本語OSならja、それ以外は既定でen等になる)
        static Lang DetermineInitialLang(string appRootPath)
        {
            try
            {
                string f = LanguageSettingFile(appRootPath);
                if (File.Exists(f))
                {
                    string v = File.ReadAllText(f, Encoding.UTF8).Trim();
                    Lang parsed;
                    if (TryParseLangCode(v, out parsed)) return parsed;
                }
            }
            catch (Exception) { }
            return DetectLangFromCulture(CultureInfo.CurrentUICulture.Name);
        }

        void SaveLanguageSetting(Lang lang)
        {
            try { File.WriteAllText(LanguageSettingFile(appRoot), LangToCode(lang), new UTF8Encoding(false)); }
            catch (Exception) { }
        }

        // ---------------- dev#173: 言語切替の即時反映(ApplyLanguage) ----------------
        // 以前は「保存だけ行い、実際の表示切替は次回起動時」という仕様だった
        // (Strings.Currentは次回起動まで更新しない設計で、切替直後の確認メッセージだけは
        // dev#150系の実機テストを受けて選択直後の言語で見せる対処療法を入れていた)。
        // ここでは選択した瞬間に画面そのものを差し替える。
        //
        // 生成時に Text = T("Key") / ツールチップを設定したコントロールは、宣言の
        // 直後に RegisterI18nText/RegisterI18nTip を1行足して (Control, Key) を憶えて
        // おく。devtools\i18n_overflow_lint.py は "name = new ControlType { ... Text =
        // T(\"Key\") ... }" というソース上のリテラル形をそのままパースする契約なので、
        // 宣言行自体は一切ラップしない(ラップするとリンターの走査対象からコントロールが
        // 消え、オーバーフロー検出が静かに効かなくなる)。
        ToolTip tip;
        List<KeyValuePair<Control, string>> i18nTextControls = new List<KeyValuePair<Control, string>>();
        List<KeyValuePair<Control, string>> i18nTooltipControls = new List<KeyValuePair<Control, string>>();

        void RegisterI18nText(Control c, string key)
        {
            i18nTextControls.Add(new KeyValuePair<Control, string>(c, key));
        }

        void RegisterI18nTip(Control c, string key)
        {
            i18nTooltipControls.Add(new KeyValuePair<Control, string>(c, key));
            tip.SetToolTip(c, T(key));
        }

        // langCombo選択時に呼ぶ。5言語共通の1経路(言語ごとの分岐は書かない)。
        //   1) Strings.Current切替+設定ファイル保存
        //   2) ウィンドウタイトル・登録済みの静的Text/Tooltipを再適用
        //   3) ListViewの列見出しを再設定
        //   4) 状態に依存する表示(statusLabel/matsHintLabel/appliedLabel/kodawariToggle)は、
        //      実際にその表示を決めている既存メソッドを呼び直して
        //      再計算させる(表示を決める判定ロジックをここへ二重化しない)
        void ApplyLanguage(Lang newLang)
        {
            Strings.Current = newLang;
            SaveLanguageSetting(newLang);

            Text = "Uchinoko for Palworld " + ToolVersion + " - " + T("TitleSubtitle");

            foreach (KeyValuePair<Control, string> kv in i18nTextControls)
                kv.Key.Text = T(kv.Value);
            foreach (KeyValuePair<Control, string> kv in i18nTooltipControls)
                tip.SetToolTip(kv.Key, T(kv.Value));

            if (pakList != null && pakList.Columns.Count == 5)
            {
                foreach (ListViewItem item in pakList.Items) DescribeBuiltMod(item);
                if (pakSortColumn >= 0) SortPakList(null);
                else ShowPakSort();
            }

            kodawariToggle.Text = (kodawariPanel.Visible ? "▲" : "▼") + " " + T("LabelKodawari");

            UpdateAppliedStatus();
            UpdateButtonStates();
        }

        public MainForm()
        {
            appRoot = Path.GetDirectoryName(Application.ExecutablePath);
            // 開発中はリポジトリ直下から実行される想定(app\..)
            if (!Directory.Exists(Path.Combine(appRoot, "pipeline")))
            {
                string parent = Path.GetDirectoryName(appRoot);
                if (parent != null && Directory.Exists(Path.Combine(parent, "pipeline")))
                    appRoot = parent;
            }
            {
                // dev#298: 自動発見(appRoot\work)→書き込み不可なら手動指定を待たず
                // 自動フォールバック(%LOCALAPPDATA%\Uchinoko\work、ユーザー書き込み可能領域)
                // →判定結果は必ずログへ(外部依存パスの原則の三点セット。フォールバックは
                // 「壊れないための唯一の選択」なのでUI確認は不要、CLAUDE.md「曖昧なら聞く」の
                // 対象外)。両方とも書けない場合だけはユーザー操作が要るので明示的に警告する
                // (workRootFailed、CheckPathHealthOnStartupで判定・案内)。
                string primaryWork = Path.Combine(appRoot, "work");
                string fallbackWork = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Uchinoko", "work");
                var res = WorkRootResolveLogic.Resolve(primaryWork, fallbackWork, ProbeWorkRootWritable);
                workRoot = res.Path;
                workRootUsedFallback = res.UsedFallback;
                workRootFailed = res.Failed;
                workRootPrimaryPath = res.PrimaryPath;
                workRootFallbackPath = res.FallbackPath;
                workRootPrimaryError = res.PrimaryError;
                workRootFallbackError = res.FallbackError;
            }
            // dev#29: UI文字列の言語をここで確定する(以降の全コントロール生成が
            // Strings.Current を参照するため、他のどの処理より先に決める必要がある)
            Strings.Current = DetermineInitialLang(appRoot);
            LoadOutfitCatalog();

            // dev#42 item5: ウィンドウタイトルにツール版を連結する。ToolVersion自体の値は
            // devtools\release.py がリリース時にスタンプするので、ここでは連結するだけ。
            // "Uchinoko for Palworld"(製品名)とToolVersionは全言語共通(翻訳しない)
            Text = "Uchinoko for Palworld " + ToolVersion + " - " + T("TitleSubtitle");
            // dev#216 WP1: 更新ボタン/ステータス/プログレスバーの新設行(Top=848)を
            // 確保するため900→930へ拡張(既存コントロールは全てTop基準の絶対配置
            // なので、この変更で他要素の位置は一切動かない)
            Width = 1100; Height = 930;
            Icon = TryGetAppIcon();
            AllowDrop = true;
            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;

            tip = new ToolTip();

            // ---- 1行目: VRM ----
            var lblVrm = new Label { Left = 12, Top = 15, Width = 70, Text = T("LabelAvatar") };
            RegisterI18nText(lblVrm, "LabelAvatar");
            vrmBox = new TextBox { Left = 80, Top = 12, Width = 650, Name = "vrmBox" };
            var browse = new Button { Left = 738, Top = 10, Width = 90, Text = T("BtnBrowse"), Name = "browse" };
            RegisterI18nText(browse, "BtnBrowse");
            browse.Click += delegate
            {
                using (var dlg = new OpenFileDialog
                {
                    Filter = T("FileFilterAvatar"),
                    Title = T("DlgTitleChooseAvatarFile")
                })
                {
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    string f = dlg.FileName.ToLower();
                    if (f.EndsWith(".prefab"))
                        RunUnityExport(dlg.FileName);
                    else
                        SetVrm(dlg.FileName);
                }
            };
            // dev#42 item6: Labelの既定UseMnemonic=trueだと単独の"&"がニーモニック
            // (次の1文字を加速キー扱いにして下線・"&"自体を消す)として解釈され、
            // "(D&DでもOK)" が "(DDでもOK)" に化けて見える。この画面のLabelに
            // アクセラレータキーは不要なので、方式をUseMnemonic=falseに統一する
            // (statusLabelの「D&DでOK」も同じ理由で同じ方式を採る)
            var dropHint = new Label { Left = 900, Top = 15, Width = 176, Text = T("HintDragDrop"), UseMnemonic = false };
            RegisterI18nText(dropHint, "HintDragDrop");

            // ---- 2行目: メイン操作 ----
            // dev#106: 以前はconvertButton(12,幅200)/cancelButton(220,幅100)/
            // status系(330〜1070固定)という決め打ちレイアウトだったが、英語UIで
            // BtnCancelConvert("Cancel Conversion"17字)が幅100に収まらず文字が
            // あふれていた。ここから右は「必要な分だけ広げ、その分だけ隣を押し出す」
            // 連鎖レイアウトに変更(既存の右端1070=330+740は変えず、その中で吸収する)
            const int mainRowRight = 1070;   // status/busyBarの従来の右端(330+740)を維持
            int convertWidth = MeasureButtonWidth("BtnFullConvert", 200);
            convertButton = new Button { Left = 12, Top = 44, Width = convertWidth, Height = 36, Text = T("BtnFullConvert"), Name = "convertButton" };
            RegisterI18nText(convertButton, "BtnFullConvert");
            convertButton.Click += delegate { RunPipeline(false, false, false); };
            int cancelWidth = MeasureButtonWidth("BtnCancelConvert", 100);
            int cancelLeft = convertButton.Right + 8;   // 元の12+200=212→220と同じ8pxの間隔を踏襲
            cancelButton = new Button { Left = cancelLeft, Top = 44, Width = cancelWidth, Height = 36, Text = T("BtnCancelConvert"), Enabled = false, Name = "cancelButton" };
            RegisterI18nText(cancelButton, "BtnCancelConvert");
            cancelButton.Click += delegate
            {
                if (runningProc == null) return;
                if (MessageBox.Show(T("ConfirmCancelConvertBody"), T("TitleConfirm"),
                        MessageBoxButtons.YesNo) == DialogResult.Yes)
                    KillConversion();
            };
            int statusLeft = cancelButton.Right + 10;   // 元の320→330と同じ10pxの間隔を踏襲
            int statusWidth = mainRowRight - statusLeft;
            // 実進捗バー: convert.ps1が出す ##PROGRESS## マーカー(工程の区間割当+
            // クック工程はUEログの実測)で0〜100%を刻む
            busyBar = new ProgressBar
            {
                Left = statusLeft, Top = 46, Width = statusWidth, Height = 12,
                Style = ProgressBarStyle.Continuous, Minimum = 0, Maximum = 100,
                Visible = false
            };
            // UseMnemonic=false: dropHintと同じ理由(このLabelに動的に代入する
            // 「VRMファイルを入れてください(D&DでOK)」の"&"がニーモニックとして
            // 消費されるのを防ぐ。コントロール作成時に一度設定すれば以降のText代入
            // すべてに効くので、代入箇所ごとに"&&"エスケープを散らす必要がない
            statusLabel = new Label { Left = statusLeft, Top = 62, Width = statusWidth, Text = T("StatusPromptVrm"), UseMnemonic = false };
            // u54: Blenderセットアップの失敗/キャンセル時だけ表示する再試行ボタン
            // (アプリを再起動しなくても取得をやり直せるようにする)。dev#106: 表示位置は
            // busyBar/statusLabelと同じ帯(cancelButtonの右隣)なので、固定値330ではなく
            // statusLeftに追従させる(cancelButtonが英語UIで広がった時に重なるのを防ぐ)
            blenderRetryButton = new Button
            {
                Left = statusLeft, Top = 44, Width = MeasureButtonWidth("BtnBlenderRetry", 160), Height = 36,
                Text = T("BtnBlenderRetry"), Visible = false
            };
            RegisterI18nText(blenderRetryButton, "BtnBlenderRetry");
            blenderRetryButton.Click += delegate { EnsureBlenderReadyOnStartup(); UpdateButtonStates(); };
            RegisterI18nTip(blenderRetryButton, "TipBlenderRetry");

            // ---- 3行目: こだわり設定(普段は畳んである) ----
            kodawariToggle = new Button { Left = 12, Top = 88, Width = 150, Height = 26, Text = "▼ " + T("LabelKodawari"), Name = "kodawariToggle" };
            swayStatusLabel = new Label
            {
                Name = "swayStatusLabel", Left = 176, Top = 88, Width = 635, Height = 26,
                TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false
            };
            kodawariToggle.Click += delegate
            {
                kodawariPanel.Visible = !kodawariPanel.Visible;
                kodawariToggle.Text = (kodawariPanel.Visible ? "▲" : "▼") + " " + T("LabelKodawari");
                LayoutContentArea();
            };

            // 内部互換性のためにフィールドを初期化（UIには表示しない）
            shoulderBar = new TrackBar { Minimum = -20, Maximum = 20, Value = 0 };
            shoulderLabel = new Label { Text = "0" };
            mergeFingersCheck = new CheckBox { Checked = false, Name = "mergeFingersCheck" };
            unlitCheck = new CheckBox { Checked = false, Name = "unlitCheck" };

            kodawariPanel = new Panel
            {
                Left = 12, Top = 118, Width = 1058, Height = 116,
                BorderStyle = BorderStyle.FixedSingle, Visible = false
            };
            var lblShadow = new Label { Left = 8, Top = 12, Width = 110, Text = T("LabelShadowStrength") };
            RegisterI18nText(lblShadow, "LabelShadowStrength");
            shadowBar = new TrackBar
            {
                Left = 120, Top = 6, Width = 300, Minimum = 0, Maximum = 100,
                Value = 30, TickStyle = TickStyle.None, AutoSize = false, Height = 28
            };
            shadowLabel = new Label { Left = 430, Top = 12, Width = 50, Text = "30%" };
            shadowBar.ValueChanged += delegate { shadowLabel.Text = shadowBar.Value + "%"; };
            RegisterI18nTip(shadowBar, "TipShadowBar");

            // dev#106: BtnMatsOnly英語("Update Shadow Only (Fast)"25字)は幅180だと
            // あふれる。実測幅で広げ、右隣のmatsHintLabelをその分押し出す
            // (パネル内の従来の右端1050=690+360は維持)
            int matsButtonWidth = MeasureButtonWidth("BtnMatsOnly", 180);
            matsButton = new Button { Left = 500, Top = 6, Width = matsButtonWidth, Height = 30, Text = T("BtnMatsOnly"), Name = "matsButton" };
            RegisterI18nText(matsButton, "BtnMatsOnly");
            matsButton.Click += delegate { RunPipeline(false, true, false); };
            // U51: noueでも押せるようになった(devtools\fast_repack.py が前回の中間成果を
            // 再利用してMODだけ作り直す)。2026-07-25 実測(Seed-san / 742MBのpak):
            //   「影のみ更新」50〜55秒(pak書き出し約35秒 + 最終チェック約17秒)
            //   「フル変換」 364秒
            // 数字は必ず実測に合わせること(古い「約1分/UEモード専用」はUE時代の値だった。
            // 数字はTipMatsButtonキー内に埋め込み済み、5言語とも同じ実測値を使うこと)
            RegisterI18nTip(matsButton, "TipMatsButton");
            const int matsRowRight = 1050;   // パネル内の従来の右端(690+360)を維持
            int matsHintLeft = Math.Max(690, matsButton.Right + 10);
            matsHintLabel = new Label { Left = matsHintLeft, Top = 12, Width = matsRowRight - matsHintLeft, Text = "" };

            int lblDropWidth = MeasureLabelWidth("LabelDropBones", 110);
            int lblDropDelta = lblDropWidth - 110;   // 右隣のコントロール群を同じ分だけ押し出す(dev#106 matsButtonと同じ手法)
            var lblDrop = new Label { Left = 8, Top = 48, Width = lblDropWidth, Text = T("LabelDropBones") };
            RegisterI18nText(lblDrop, "LabelDropBones");
            dropBonesBox = new TextBox { Left = 120 + lblDropDelta, Top = 44, Width = 400, Name = "dropBonesBox" };
            RegisterI18nTip(dropBonesBox, "TipDropBones");
            var lblDropHint = new Label { Left = 530 + lblDropDelta, Top = 48, Width = 190, Text = T("HintDropBonesEmpty") };
            RegisterI18nText(lblDropHint, "HintDropBonesEmpty");
            // 固定幅だとDPIやフォント差で末尾が欠けるためAutoSizeにし、右端を
            // NumericUpDownの8px手前へ常に揃える。SizeChangedはDPI変更後にも効く。
            var lblOutputScale = new Label
            {
                Top = 48, AutoSize = true, Text = "出力倍率:", Name = "lblOutputScale"
            };
            outputScaleBox = new NumericUpDown
            {
                Left = 808, Top = 44, Width = 82, Height = 28,
                DecimalPlaces = 2, Increment = 0.05M, Minimum = 0.01M, Maximum = 100.00M,
                Value = 1.00M, TextAlign = HorizontalAlignment.Right, Name = "outputScaleBox"
            };
            Action layoutOutputScaleLabel = delegate
            {
                lblOutputScale.Left = outputScaleBox.Left - lblOutputScale.Width - 8;
                // 左隣の補足ラベルも、倍率ラベルへ重ならない範囲に収める。
                lblDropHint.Width = Math.Max(0, lblOutputScale.Left - lblDropHint.Left - 10);
            };
            lblOutputScale.SizeChanged += delegate { layoutOutputScaleLabel(); };
            layoutOutputScaleLabel();
            tip.SetToolTip(outputScaleBox,
                "ゲーム内でのアバター全体の大きさを調整します。\n" +
                "1.00=標準 / 0.50=半分 / 2.00=2倍。変更後はフル変換が必要です");
            previewButton = new Button { Left = 900, Top = 44, Width = 145, Height = 28, Text = T("BtnPreviewUpdate"), Name = "previewButton" };
            RegisterI18nText(previewButton, "BtnPreviewUpdate");
            previewButton.Click += delegate { RunPipeline(true, false, false); };
            RegisterI18nTip(previewButton, "TipPreviewButton");
            var lblOutfits = new Label { Left = 8, Top = 84, Width = 110, Text = "上書きする防具:" };
            outfitSelectButton = new Button { Left = 120, Top = 78, Width = 180, Height = 28, Text = "防具を選択...", Name = "outfitSelectButton" };
            outfitSelectButton.Click += delegate { ShowOutfitSelectionDialog(); };
            RegisterI18nTip(outfitSelectButton, "HeadMeshWarning");
            outfitCountLabel = new Label { Left = 310, Top = 84, Width = 220 };
            swayCheck = new CheckBox { Left = 535, Top = 81, AutoSize = true,
                Checked = true, Name = "swayCheck", Text = T("SwayOption") };
            RegisterI18nText(swayCheck, "SwayOption");
            RegisterI18nTip(swayCheck, "SwayTip");
            twoSidedCheck = new CheckBox { Left = 805, Top = 81, AutoSize = true,
                Checked = true, Name = "twoSidedCheck", Text = T("TwoSidedOption") };
            RegisterI18nText(twoSidedCheck, "TwoSidedOption");
            RegisterI18nTip(twoSidedCheck, "TwoSidedTip");
            twoSidedCheck.CheckedChanged += delegate { UpdateButtonStates(); };
            outputScaleBox.ValueChanged += delegate { UpdateButtonStates(); };
            swayCheck.CheckedChanged += delegate { UpdateButtonStates(); };
            UpdateOutfitCount();
            kodawariPanel.Controls.AddRange(new Control[] {
                lblShadow, shadowBar, shadowLabel, matsButton, matsHintLabel,
                lblDrop, dropBonesBox, lblDropHint, lblOutputScale, outputScaleBox, previewButton,
                lblOutfits, outfitSelectButton, outfitCountLabel, swayCheck, twoSidedCheck });

            // ---- プレビュー+ログ(こだわり設定の開閉で上端が動く) ----
            previewFront = new PictureBox { Left = 12, Width = 380, SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle };
            previewSide = new PictureBox { Left = 400, Width = 380, SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle };
            logBox = new TextBox
            {
                Left = 790, Width = 280,
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                Font = ResolveLogFont()
            };

            // ---- 作成済みMODの一覧と適用/解除 ----
            var lblPaks = new Label { Left = 12, Top = 578, Width = 149, Height = 26, Name = "lblPaks",
                Text = T("LabelPakList"), TextAlign = ContentAlignment.MiddleLeft };
            RegisterI18nText(lblPaks, "LabelPakList");
            RegisterI18nTip(lblPaks, "TipPakOrder");
            checkedModCount = new Label { Left = 342, Top = 578, Width = 274, Height = 26, Name = "checkedModCount",
                TextAlign = ContentAlignment.MiddleRight, ForeColor = Color.DarkSlateBlue };
            var refreshButton = new Button { Left = 164, Top = 578, Width = 112, Height = 26,
                Text = T("BtnRefreshList"), Name = "refreshButton" };
            RegisterI18nText(refreshButton, "BtnRefreshList");
            refreshButton.Click += delegate { RefreshPakList(); };
            checkAllModsButton = new Button { Left = 630, Top = 578, Width = 120, Height = 26,
                Text = T("BtnCheckAllMods"), Name = "checkAllModsButton" };
            RegisterI18nText(checkAllModsButton, "BtnCheckAllMods");
            checkAllModsButton.Click += delegate { SetAllModChecks(true); };
            clearModChecksButton = new Button { Left = 758, Top = 578, Width = 124, Height = 26,
                Text = T("BtnClearModChecks"), Name = "clearModChecksButton" };
            RegisterI18nText(clearModChecksButton, "BtnClearModChecks");
            clearModChecksButton.Click += delegate { SetAllModChecks(false); };
            deleteButton = new Button { Left = 693, Top = 796, Width = 189, Height = 28,
                Text = T("BtnDeleteResult"), Name = "deleteButton", ForeColor = Color.DarkRed, Enabled = false };
            RegisterI18nText(deleteButton, "BtnDeleteResult");
            RegisterI18nTip(deleteButton, "TipDelete");
            deleteButton.Click += delegate { DeleteCheckedMods(); };
            copyLogButton = new Button { Left = 790, Top = 544, Width = 280, Height = 26,
                Text = T("BtnCopyLogManually"), Name = "copyLogButton" };
            RegisterI18nText(copyLogButton, "BtnCopyLogManually");
            RegisterI18nTip(copyLogButton, "TipCopyLog");
            copyLogButton.Click += delegate { CopyLogToClipboard(); };

            pakList = new ListView
            {
                Left = 12, Top = 610, Width = 870, Height = 178,
                View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false,
                CheckBoxes = true, ShowItemToolTips = true
            };
            pakList.Columns.Add(T("ColAvatar"), 154);
            pakList.Columns.Add(T("ColTargets"), 257);
            pakList.Columns.Add(T("ColFile"), 222);
            pakList.Columns.Add(T("ColSize"), 78);
            pakList.Columns.Add(T("ColCreatedAt"), 137);
            EnablePakOrdering();
            pakList.SelectedIndexChanged += delegate
            {
                if (pakList.SelectedItems.Count == 0) return;
                // 一覧から選ぶのも「今のアバターを切り替える」操作なので、
                // 走っているアバター読み込み(SetVrm)の結果は捨てる。
                // 捨てないと、後から届いた古い結果がこの選択を上書きしてしまう
                CancelAvatarLoad();
                string pak = (string)pakList.SelectedItems[0].Tag;
                string jd = Path.GetDirectoryName(Path.GetDirectoryName(pak));
                LoadPreviews(jd);
                RestoreSettings(Path.Combine(jd, "job.json"), true);
            };
            pakList.ItemChecked += delegate(object sender, ItemCheckedEventArgs e)
            {
                if (refreshingPakList) return;
                SaveCheckedModsFromList();
                UpdateButtonStates();
            };

            var exportGroup = new GroupBox { Left = 890, Top = 575, Width = 180, Height = 86,
                Text = T("GroupExport"), Name = "exportGroup" };
            RegisterI18nText(exportGroup, "GroupExport");
            zipExportButton = new Button { Left = 7, Top = 18, Width = 166, Height = 34,
                Text = T("BtnZipExport"), Name = "zipExportButton" };
            RegisterI18nText(zipExportButton, "BtnZipExport");
            RegisterI18nTip(zipExportButton, "TipZipExport");
            zipExportButton.Click += delegate { ExportCheckedZip(); };

            var zipNote = new Label { Left = 5, Top = 55, Width = 170, Height = 22,
                Text = T("ZipNoInstall"), TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.DarkSlateBlue };
            RegisterI18nText(zipNote, "ZipNoInstall");
            exportGroup.Controls.AddRange(new Control[] { zipExportButton, zipNote });

            // Only these two actions use the highlighted row.
            var selectedGroup = new Panel { Left = 12, Top = 796, Width = 604, Height = 28, Name = "selectedGroup" };
            var selectedTitle = new Label { Left = 0, Top = 0, Width = 111, Height = 28,
                Text = T("GroupSelected"), TextAlign = ContentAlignment.MiddleLeft };
            RegisterI18nText(selectedTitle, "GroupSelected");
            outfitDetailsButton = new Button { Left = 116, Top = 0, Width = 152, Height = 28,
                Text = T("BtnOutfitDetails"), Name = "outfitDetailsButton" };
            RegisterI18nText(outfitDetailsButton, "BtnOutfitDetails");
            outfitDetailsButton.Click += delegate { ShowBuiltOutfits(); };
            openOutputButton = new Button { Left = 276, Top = 0, Width = 174, Height = 28,
                Text = T("BtnOpenOutput"), Name = "openOutputButton" };
            RegisterI18nText(openOutputButton, "BtnOpenOutput");
            RegisterI18nTip(openOutputButton, "TipOpenOutput");
            openOutputButton.Click += delegate { OpenSelectedOutputFolder(); };
            selectedGroup.Controls.AddRange(new Control[] { selectedTitle, outfitDetailsButton, openOutputButton });

            var installGroup = new GroupBox { Left = 890, Top = 669, Width = 180, Height = 155,
                Text = T("GroupInstall"), Name = "installGroup" };
            RegisterI18nText(installGroup, "GroupInstall");
            localButton = new Button { Left = 7, Top = 18, Width = 166, Height = 29,
                Text = T("BtnLocal"), Name = "localButton" };
            RegisterI18nText(localButton, "BtnLocal");
            RegisterI18nTip(localButton, "TipLocal");
            localButton.Click += delegate { ApplySelected(true); };
            applyButton = new Button { Left = 7, Top = 51, Width = 166, Height = 29,
                Text = T("BtnApply"), Name = "applyButton" };
            RegisterI18nText(applyButton, "BtnApply");
            RegisterI18nTip(applyButton, "TipApply");
            applyButton.Click += delegate { ApplySelected(); };
            appliedLabel = new Label { Left = 4, Top = 85, Width = 172, Height = 28,
                AutoEllipsis = true, TextAlign = ContentAlignment.MiddleCenter, Text = T("AppliedStatusChecking") };
            removeButton = new Button { Left = 7, Top = 118, Width = 166, Height = 29,
                Text = T("BtnRemoveMod"), Enabled = false, Name = "removeButton" };
            RegisterI18nText(removeButton, "BtnRemoveMod");
            RegisterI18nTip(removeButton, "TipRemove");
            removeButton.Click += delegate { RemoveApplied(); };
            installGroup.Controls.AddRange(new Control[] { localButton, applyButton, appliedLabel, removeButton });

            // dev#173: 言語切替(小さなラベル+コンボボックス)。kodawariToggleと同じ行
            // (Top=88〜114)の右側、ボタン列と同じ右端1070に揃える。切替は即座に画面へ
            // 反映する(選択変更時にApplyLanguage()を呼ぶ。以前の「反映は次回起動時」
            // 仕様はdev#173で廃止)
            // "Language"は固定60pxだと末尾が欠ける環境がある。AutoSizeで実測幅を
            // 使い、右隣ComboBoxとの間隔をDPI/フォント変更後も8pxに保つ。
            var lblLang = new Label
            {
                Top = 94, AutoSize = true, Text = T("LabelLanguage"), Name = "lblLang"
            };
            RegisterI18nText(lblLang, "LabelLanguage");
            langCombo = new ComboBox
            {
                Left = 914, Top = 90, Width = 156, Height = 24,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Name = "langCombo"
            };
            Action layoutLanguageLabel = delegate
            {
                lblLang.Left = langCombo.Left - lblLang.Width - 8;
            };
            lblLang.SizeChanged += delegate { layoutLanguageLabel(); };
            layoutLanguageLabel();
            // 言語名の自称(「日本語」「English」等)は各言語の話者が自分の言語を
            // 見分けるための固有名詞であり、UI言語に応じて訳し分けるものではないため
            // 翻訳テーブルを介さない(5言語とも常に同じ並びで出す)
            langCombo.Items.AddRange(new object[] { "日本語", "English", "한국어", "繁體中文", "简体中文" });
            langCombo.SelectedIndex = (int)Strings.Current;
            RegisterI18nTip(langCombo, "TipLanguageSwitch");
            langCombo.SelectedIndexChanged += delegate
            {
                // dev#173: 選択した瞬間に画面全体を新しい言語へ切り替える(ApplyLanguage、
                // 保存も内部で行う)。
                // dev#218: 確認MessageBox(「言語を切り替えました」)は、切替が即時反映に
                // なった(dev#173)ことで自明になったため廃止した。画面自体が選んだ言語へ
                // 変わるので、追加の案内は不要という2026-07-29ぱん指摘の裁定。
                Lang selectedLang = (Lang)langCombo.SelectedIndex;
                ApplyLanguage(selectedLang);
            };

            Controls.AddRange(new Control[] {
                lblVrm, vrmBox, browse, dropHint,
                convertButton, cancelButton, busyBar, statusLabel, blenderRetryButton,
                kodawariToggle, swayStatusLabel, kodawariPanel, lblLang, langCombo,
                previewFront, previewSide, logBox,
                lblPaks, checkedModCount, refreshButton, checkAllModsButton, clearModChecksButton, deleteButton, copyLogButton,
                pakList, selectedGroup, exportGroup, installGroup,
                /* v2.2.13: "Update Now" is intentionally not shown */ });
            LayoutContentArea();

            // 押せない操作はボタン自体を無効化する(理由はステータス行に表示)
            vrmBox.TextChanged += delegate
            {
                // Never carry consent or an earlier avatar's options over to a new input.
                licenseConfirmed = false;
                swayCheck.Checked = DefaultSwayForInput();
                twoSidedCheck.Checked = true;
                UpdateButtonStates();
            };
            dropBonesBox.TextChanged += delegate { UpdateButtonStates(); };
            pakList.SelectedIndexChanged += delegate { UpdateButtonStates(); };
            Shown += delegate
            {
                RefreshPakList();
                // 最後に開いていたVRMを復帰(設定・プレビューも一緒に戻る)
                try
                {
                    string f = LastVrmFile();
                    if (File.Exists(f))
                    {
                        string last = File.ReadAllText(f, Encoding.UTF8).Trim();
                        if (File.Exists(last)) SetVrm(last);
                    }
                }
                catch (Exception) { }
                // u54/dev#236: 配布物はBlender本体を同梱しない。無ければここで初回取得する
                // (バックグラウンド実行、UIはブロックしない)。WarmSharedCacheOnStartup()は
                // blenderReadyがtrueになった時点(DoEnsureBlenderReady側のPostToUi)で
                // 呼ぶよう移動した——ここで無条件に呼ぶと、まだ非同期チェック中で
                // blenderReadyが確定していない間は必ずno-opになってしまうため
                EnsureBlenderReadyOnStartup();
                UpdateButtonStates();
                CheckPalworldVersionOnce();   // 版が違えば警告のみ(ブロックしない)
                CheckOtherModsOnce();         // dev#103: 他MOD検出時も警告のみ(ブロックしない)
                CheckPathHealthOnStartup();   // dev#134(ぱん裁定でボタン案→自動診断へ転換): インストール/作業先パスの健全性
                // FIX38(2026-07-31): dev#216 WP2で置いていた「起動確認シグナル」削除
                // (ClearVerifyPendingSignal)とTier2「前のバージョンに戻す」ボタンの表示
                // 切替(RefreshUpdateRevertButtonVisibility)は、どちらもランチャー側の
                // 適用エンジン(ランチャー廃止で配布物から除去済み)を前提にした処理で、
                // 適用エンジンが存在しない現在は何もしない不活性コードだった。除去した
                // (不活性経路は縮小する方針)
            };

            // ×で閉じる時: 変換が走っていたら確認してプロセスツリーごと中止する
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                // dev#236: Blenderのバックグラウンド取得が進行中でも孤児化させない。
                // ユーザーには一切聞かない(モーダルの確認ボタンと違い、これは
                // ユーザーが明示的に始めた作業ではなく裏方の準備作業のため)。
                // 途中終了しても次回起動時のマーカー検証で自己修復される(PR #231踏襲)。
                KillBlenderSetupProcess();
                if (runningProc == null) return;
                var r = MessageBox.Show(
                    T("ConfirmExitWhileRunningBody"),
                    T("TitleConfirm"), MessageBoxButtons.YesNo);
                if (r == DialogResult.No) { e.Cancel = true; return; }
                KillConversion();
            };
        }

        ListView pakList;
        Label appliedLabel;
        ComboBox langCombo;   // dev#29/dev#173: 表示言語切替(settings_language.txtへ永続化、反映は即時)

        void LayoutContentArea()
        {
            int top = kodawariPanel.Visible ? 244 : 118;
            previewFront.Top = previewSide.Top = logBox.Top = top;
            previewFront.Height = previewSide.Height = 570 - top;
            logBox.Height = 538 - top;
        }

        void KillConversion()
        {
            var proc = runningProc;
            if (proc == null) return;
            try
            {
                // .NET Framework 4.8にはKill(entireProcessTree)が無いのでtaskkillで木ごと停止
                var psi = new ProcessStartInfo("taskkill", "/T /F /PID " + proc.Id)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                Process.Start(psi).WaitForExit(5000);
            }
            catch (Exception) { }
        }

        // dev#236: 旧BlenderSetupDialog.RequestCancel()相当。アプリ終了時に
        // ensure_blender.ps1のサブプロセスツリーを孤児化させないためだけに使う
        // (ユーザー起因のキャンセルUIは持たない、4.のFormClosingコメント参照)。
        void KillBlenderSetupProcess()
        {
            var proc = blenderSetupProc;
            if (proc == null) return;
            try
            {
                var psi = new ProcessStartInfo("taskkill", "/T /F /PID " + proc.Id)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                Process.Start(psi).WaitForExit(5000);
            }
            catch (Exception) { }
        }

        // ---------------- バックグラウンド作業の土台 ----------------
        // 方針: UIスレッドでは「ディスクを待つ処理」を一切しない。
        //   ・重いのは pak(数百MB)のSHA1と、job.json/プレビューPNGの読み込み
        //   ・結果の反映は必ず PostToUi 経由(Controlはこのスレッドからしか触れない)
        //   ・失敗は握りつぶさず backgroundError に残し、ステータス行とログに出す
        //     (ユーザーが次に画面を見た/操作した時点で必ず気づける)

        /// <summary>ワーカースレッドで実行する。例外はステータス行とログに出す。</summary>
        void RunBackground(string what, Action work)
        {
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try { work(); }
                catch (Exception ex)
                {
                    PostToUi(delegate { SetBackgroundError(what, ex); UpdateButtonStates(); });
                }
            });
        }

        /// <summary>UIスレッドへ処理を戻す。フォームが既に閉じていればfalse。</summary>
        bool PostToUi(Action action)
        {
            try
            {
                if (IsDisposed || !IsHandleCreated) return false;
                BeginInvoke((Action)delegate
                {
                    try { action(); }
                    catch (Exception ex) { SetBackgroundError(T("WhatScreenUpdate"), ex); }
                });
                return true;
            }
            catch (Exception) { return false; }   // 閉じる途中などは何もしない
        }

        // UIスレッドから呼ぶこと
        void SetBackgroundError(string what, Exception ex)
        {
            backgroundError = TF("ErrFailedFormat", what, ex.Message);
            AppendLog("[エラー] " + backgroundError);
            statusLabel.Text = backgroundError;
        }

        // ---------------- VRM選択と設定の記憶・復元 ----------------

        void OnDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
        }

        void OnDragDrop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            string path = files != null && files.Length > 0 ? files[0] : "";
            string f = path.ToLower();
            if (!(f.EndsWith(".vrm") || f.EndsWith(".fbx") || f.EndsWith(".prefab")))
            {
                MessageBox.Show(T("MsgDropVrmOrPrefab"));
                return;
            }
            bool isPrefab = f.EndsWith(".prefab");
            Action proceed = delegate
            {
                if (isPrefab) RunUnityExport(path);
                else SetVrm(path);
            };
            // dev#53/dev#236: Blender未セットアップ(初回取得の失敗/キャンセル含む)のまま
            // D&Dを受け付けると、後段(convert.ps1)がBlenderを探しに行って生のPowerShell
            // エラーで止まる。以前はここでYes/No確認モーダルを出して聞いていたが、初回
            // セットアップ中にポップアップを出さない裁定に伴い撤去した。ユーザーには
            // 聞かず自動でバックグラウンドのセットアップを進め、このファイルは
            // pendingBlenderReadyActionへ積んでおいて完了後に自動で続行する
            // (ユーザー操作はドロップ1回で済む)。
            if (!EnsureBlenderReadyForConversion(proceed)) return;
            proceed();
        }

        // dev#53/dev#236: blenderReadyがtrueならそのまま続行を許可(trueを返す)。
        // falseならモーダルで聞かず、バックグラウンドのセットアップを(未着手/失敗後の
        // 場合のみ)開始し、渡されたcontinuationをpendingBlenderReadyActionへ積んで
        // falseを返す。continuationはセットアップが成功した時点で自動的に実行される
        // (DoEnsureBlenderReady参照)。呼び出し元はfalseの間は何もしなくてよい
        // (常設UIのstatusLabelが「準備中」を示し続ける)。
        bool EnsureBlenderReadyForConversion(Action continuation)
        {
            if (blenderReady) return true;
            pendingBlenderReadyAction = continuation;
            EnsureBlenderReadyOnStartup();
            UpdateButtonStates();
            return false;
        }

        void BrowseVrm()
        {
            using (var dlg = new OpenFileDialog { Filter = T("FileFilterAvatar") })
            {
                if (dlg.ShowDialog() == DialogResult.OK) SetVrm(dlg.FileName);
            }
        }

        bool HasHumanoidJson(string fbxPath)
        {
            string stem = Path.Combine(Path.GetDirectoryName(fbxPath),
                Path.GetFileNameWithoutExtension(fbxPath));
            return File.Exists(stem + ".humanoid.json")
                || File.Exists(Path.Combine(Path.GetDirectoryName(fbxPath), "humanoid.json"));
        }

        string LastVrmFile() { return Path.Combine(appRoot, "settings_lastvrm.txt"); }

        // SetVrmがバックグラウンドで集める材料。ワーカースレッドはここへ詰めるだけで、
        // Control(vrmBox等)には絶対に触らない
        class AvatarLoad
        {
            public string Path;
            public string JobDir;
            public string JobText;          // job.jsonの中身(無い/読めない時はnull)
            public Image Front;             // プレビュー(無ければnull)
            public Image Side;
            public bool NeedHumanoidJson;   // FBXなのにボーン対応表が無い
        }

        // アバターを取り込む。ディスク待ち(job.json・プレビューPNGの読み込み、
        // 「最後に開いたVRM」の保存)はワーカースレッドへ出すので、この呼び出し自体は
        // すぐ返る。ドロップ元のエクスプローラも画面も固まらない。
        // 反映の順序・内容は従来と同一で、変わるのは「いつ返るか」だけ。
        // newSession: 2026-07-26 LX追加。true(既定)なら「ユーザーが新しいアバターを
        // 選び直した」とみなしてセッションログ(sessionLog)をリセットする。
        // OnUnityExportDoneからの呼び出し(Unity輸出の続き)だけはfalseを渡し、
        // 直前に積んだUnity輸出の記録を消さずに変換工程を同じセッションへ積み増す。
        void SetVrm(string path, bool newSession = true)
        {
            if (newSession) sessionLog.Clear();
            pendingBlenderReadyAction = null;
            vrmBox.Text = path;
            licenseConfirmed = false;
            backgroundError = null;
            // 同じアバターを前に触っていたら、その時の設定を復元する(規約確認の記憶含む)
            string jobJson = Path.Combine(workRoot, AvatarWorkName(path), "job.json");
            int gen = ++avatarLoadGen;   // これより古い読み込みの結果は捨てられる
            avatarLoading = true;
            UpdateButtonStates();
            RunBackground(T("WhatAvatarLoad"), delegate
            {
                AvatarLoad loaded;
                try { loaded = ReadAvatarFiles(path, jobJson); }
                catch (Exception ex)
                {
                    PostToUi(delegate
                    {
                        if (gen != avatarLoadGen) return;
                        avatarLoading = false;
                        SetBackgroundError(T("WhatAvatarLoad"), ex);
                        UpdateButtonStates();
                    });
                    return;
                }
                bool posted = PostToUi(delegate
                {
                    // 読んでいる間に別のアバターへ切り替わっていたら、この結果は捨てる
                    // (古い結果が新しい選択を上書きする事故の防止)
                    if (gen != avatarLoadGen) { DisposeLoad(loaded); return; }
                    ApplyAvatarLoad(loaded);
                });
                if (!posted) DisposeLoad(loaded);
            });
        }

        // ワーカースレッド側。Controlに触らないこと
        AvatarLoad ReadAvatarFiles(string path, string jobJson)
        {
            var r = new AvatarLoad { Path = path, JobDir = Path.GetDirectoryName(jobJson) };
            // FBX入力はボーン対応表(humanoid.json)が必要
            r.NeedHumanoidJson = path.ToLower().EndsWith(".fbx") && !HasHumanoidJson(path);
            if (File.Exists(jobJson))
            {
                // 読めない場合は従来のRestoreSettingsと同じく「復元しない」で進む
                try { r.JobText = File.ReadAllText(jobJson, Encoding.UTF8); }
                catch (Exception) { r.JobText = null; }
            }
            // サムネイルは他の処理を待たせず、読めた時点で出す。
            // (従来もjob.jsonが在る時だけ読んでいた。無い時に前のアバターの絵が
            //  残るのは従来どおりの挙動)
            if (r.JobText != null)
            {
                r.Front = TryLoadImage(Path.Combine(r.JobDir, "converted", "preview_male_stand.png"));
                r.Side = TryLoadImage(Path.Combine(r.JobDir, "converted", "preview_male_stand_side.png"));
            }
            return r;
        }

        // UIスレッド側。従来のSetVrmの「反映」部分をそのままの順序で行う
        void ApplyAvatarLoad(AvatarLoad r)
        {
            avatarLoading = false;
            // 読み込みを始めた時のアバターと、今画面にあるアバターが同じかを確認する。
            // 世代番号で拾えない経路(アバター欄への直接入力)への最後の砦。
            // 違っていれば何も反映しない(古い内容で新しい選択を上書きしない)
            if (vrmBox.Text != r.Path) { DisposeLoad(r); UpdateButtonStates(); return; }
            // 次回起動時に自動で開く。書くのはUIスレッド(数十バイト)。
            // 裏で書くと、続けて2体入れられた時に書き込み順が逆転しうる
            try { File.WriteAllText(LastVrmFile(), r.Path, new UTF8Encoding(false)); }
            catch (Exception) { }
            if (r.JobText != null)
                ApplyRestoredSettings(r.JobText, r.JobDir, false, true, r.Front, r.Side);
            if (r.NeedHumanoidJson)
            {
                MessageBox.Show(T("MsgHumanoidJsonNeededBody"), T("TitleHumanoidJsonNeeded"));
                UpdateButtonStates();
                return;
            }
            if (File.Exists(r.Path) && !IsPreviewFresh() && runningProc == null)
            {
                if (blenderReady) RunPipeline(true, false, true);
                else if (r.Path.EndsWith(".vrm", StringComparison.OrdinalIgnoreCase)
                    && pendingBlenderReadyAction == null)
                {
                    // An initial restore can finish before Blender setup. A newer drop wins.
                    int gen = avatarLoadGen;
                    string input = r.Path;
                    pendingBlenderReadyAction = delegate
                    {
                        if (gen == avatarLoadGen && vrmBox.Text == input && File.Exists(input)
                            && runningProc == null && !IsPreviewFresh())
                            RunPipeline(true, false, true);
                    };
                }
            }
            UpdateButtonStates();
        }

        // 新しいユーザー操作が始まった: 走っているアバター読み込みの結果は捨てる
        void CancelAvatarLoad()
        {
            avatarLoadGen++;
            avatarLoading = false;
        }

        void DisposeLoad(AvatarLoad r)
        {
            if (r == null) return;
            try { if (r.Front != null) r.Front.Dispose(); } catch (Exception) { }
            try { if (r.Side != null) r.Side.Dispose(); } catch (Exception) { }
        }

        Image TryLoadImage(string path)
        {
            try { return File.Exists(path) ? LoadImageNoLock(path) : null; }
            catch (Exception) { return null; }
        }

        bool DefaultSwayForInput()
        {
            string input = vrmBox.Text.Trim();
            return input.Length == 0 || input.EndsWith(".vrm", StringComparison.OrdinalIgnoreCase);
        }

        void RestoreSettings(string jobJson, bool setVrmPath)
        {
            if (!File.Exists(jobJson)) return;
            string json;
            try { json = File.ReadAllText(jobJson, Encoding.UTF8); }
            catch (Exception) { return; }
            ApplyRestoredSettings(json, Path.GetDirectoryName(jobJson), setVrmPath, false, null, null);
        }

        // job.jsonの中身を画面へ反映する(UIスレッド専用)。
        // imagesReady=true なら、既にバックグラウンドで読み終えたプレビュー画像を使う
        // (=ここでディスクを待たない)。false なら従来どおりこの場で読む
        void ApplyRestoredSettings(string json, string jobDir, bool setVrmPath,
                                   bool imagesReady, Image front, Image side)
        {
            try
            {
                if (setVrmPath)
                {
                    string vrm = JsonStr(json, "vrm_path");
                    if (vrm != null) vrmBox.Text = vrm;
                }
                double sh = JsonNum(json, "shoulder_offset_deg", shoulderBar.Value);
                shoulderBar.Value = Math.Max(shoulderBar.Minimum,
                    Math.Min(shoulderBar.Maximum, (int)Math.Round(sh)));
                double lift = JsonNum(json, "shadow_lift", -1);
                if (lift >= 0)
                    shadowBar.Value = Math.Max(0, Math.Min(100, (int)Math.Round(100 - lift * 100)));
                decimal scale = (decimal)JsonNum(json, "output_scale", 1.0);
                outputScaleBox.Value = Math.Max(outputScaleBox.Minimum,
                    Math.Min(outputScaleBox.Maximum, scale));
                // Work folders use the file stem. Different paths may share that stem.
                bool sameAvatar = string.Equals(vrmBox.Text.Trim(), JsonStr(json, "vrm_path"),
                    StringComparison.OrdinalIgnoreCase);
                string savedSway = sameAvatar ? JsonStr(json, "sway_intensity") : null;
                swayCheck.Checked = savedSway == null ? DefaultSwayForInput() : savedSway == "normal";
                mergeFingersCheck.Checked = JsonBool(json, "merge_fingers", mergeFingersCheck.Checked);
                unlitCheck.Checked = JsonBool(json, "unlit", unlitCheck.Checked);
                twoSidedCheck.Checked = !sameAvatar || JsonBool(json, "force_two_sided", true);
                licenseConfirmed = sameAvatar && JsonBool(json, "license_confirmed", false);
                var drops = JsonStrArray(json, "drop_bones");
                if (drops != null) dropBonesBox.Text = string.Join(", ", drops.ToArray());
                var savedOutfits = JsonStrArray(json, "selected_outfits");
                selectedOutfits.Clear();
                if (savedOutfits == null)
                    foreach (string id in outfitCatalog) selectedOutfits.Add(id);
                else
                    foreach (string id in savedOutfits)
                    {
                        string normalized = NormalizeOutfitId(id);
                        if (outfitCatalog.Contains(normalized)) selectedOutfits.Add(normalized);
                    }
                UpdateOutfitCount();
                if (imagesReady)
                {
                    if (front != null) previewFront.Image = front;
                    if (side != null) previewSide.Image = side;
                }
                else LoadPreviews(jobDir);
            }
            catch (Exception) { }
        }

        // --- 最小限のJSON読み取り(自前生成のjob.json限定なのでregexで足りる) ---
        // known_good_palworld.jsonの読み取りでも
        // 再利用するためstaticにした(挙動は不変。`this`を参照していなかったため安全)。
        // PalworldCompat.cs的な独立クラスに切り出すのが理想だが、build_app.ps1が
        // DiveToPalworld.cs単一ファイルしかコンパイルしないため、同一ファイル内に留める。
        internal static string JsonStr(string json, string key)
        {
            var m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            if (!m.Success) return null;
            return m.Groups[1].Value.Replace("\\\\", "\\").Replace("\\\"", "\"");
        }

        internal static double JsonNum(string json, string key, double def)
        {
            var m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*(-?[0-9.]+)");
            if (!m.Success) return def;
            double v;
            return double.TryParse(m.Groups[1].Value, NumberStyles.Float,
                CultureInfo.InvariantCulture, out v) ? v : def;
        }

        internal static bool JsonBool(string json, string key, bool def)
        {
            var m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*(true|false)");
            return m.Success ? m.Groups[1].Value == "true" : def;
        }

        internal static List<string> JsonStrArray(string json, string key)
        {
            var m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*\\[([^\\]]*)\\]");
            if (!m.Success) return null;
            var result = new List<string>();
            foreach (Match s in Regex.Matches(m.Groups[1].Value, "\"((?:[^\"\\\\]|\\\\.)*)\""))
                result.Add(s.Groups[1].Value.Replace("\\\\", "\\").Replace("\\\"", "\""));
            return result;
        }
        // ---------------- job.json生成 ----------------

        // ASCII conversion can reduce distinct Japanese names to the same stem.
        // Keep a matching legacy job, and never borrow another input's settings.
        string AvatarWorkName(string input)
        {
            string name = SanitizeName(Path.GetFileNameWithoutExtension(input));
            string folder = Path.Combine(workRoot, name);
            if (JobBelongsTo(folder, input)) return name;

            string alternate = name + "X" + ShortHash(input.ToUpperInvariant());
            for (int i = 0; ; i++)
            {
                string candidate = alternate + (i == 0 ? "" : "X" + i.ToString(CultureInfo.InvariantCulture));
                string other = Path.Combine(workRoot, candidate);
                if (JobBelongsTo(other, input)) return candidate;
                if (Directory.Exists(other) || File.Exists(other)) continue;
                return Directory.Exists(folder) || File.Exists(folder) ? candidate : name;
            }
        }

        static bool JobBelongsTo(string folder, string input)
        {
            string job = Path.Combine(folder, "job.json");
            if (!File.Exists(job)) return false;
            try
            {
                return string.Equals(JsonStr(File.ReadAllText(job, Encoding.UTF8), "vrm_path"),
                    input, StringComparison.OrdinalIgnoreCase);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        string SanitizeName(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s)
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                    sb.Append(c);
            if (sb.Length == 0) sb.Append("Avatar");
            return sb.ToString();
        }

        string J(string s) { return s.Replace("\\", "\\\\"); }

        string NormalizeOutfitId(string s)
        {
            s = (s ?? "").Replace('\\', '/').Trim().Trim('/');
            if (s.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 7);
            if (s.EndsWith(".uexp", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 5);
            return s;
        }

        void LoadOutfitCatalog()
        {
            outfitCatalog.Clear();
            string path = Path.Combine(appRoot, "pipeline", "py", "noue_template_manifest.json");
            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                var assets = JsonStrArray(json, "vanilla") ?? new List<string>();
                var detected = DetectPalworldVersion();
                bool legacy = LoadKnownGood().Versions.Exists(v =>
                    v.PakSize == detected.PakSize && v.Label.StartsWith("1.0.", StringComparison.Ordinal));
                if (!legacy)
                    assets.AddRange(JsonStrArray(json, "optional_outfits") ?? new List<string>());
                foreach (string rel in assets)
                {
                    if (!rel.StartsWith("Player/Outfit/", StringComparison.Ordinal)
                        || !rel.EndsWith(".uasset", StringComparison.Ordinal)) continue;
                    string id = NormalizeOutfitId(rel);
                    string name = Path.GetFileName(id);
                    if (name.StartsWith("SK_") && id.IndexOf("Yakushima", StringComparison.Ordinal) < 0
                            && id.IndexOf("Octavia", StringComparison.Ordinal) < 0
                            && !outfitCatalog.Contains(id))
                        outfitCatalog.Add(id);
                }
                outfitCatalog.Sort(StringComparer.Ordinal);
            }
            catch (Exception e)
            {
                backgroundError = "防具一覧を読み込めません: " + e.Message;
            }
            foreach (string id in outfitCatalog) selectedOutfits.Add(id);
        }

        string OutfitDisplayName(string id)
        {
            string name = Path.GetFileName(NormalizeOutfitId(id));
            const string female = "SK_Player_Female_Outfit_";
            const string male = "SK_Player_Male_Outfit_";
            bool isFemale = name.StartsWith(female, StringComparison.Ordinal);
            if (!isFemale && !name.StartsWith(male, StringComparison.Ordinal)) return name;
            string code = name.Substring(isFemale ? female.Length : male.Length);
            // The female heat-resistant mesh has an extra suffix. Its saved ID stays intact.
            string key = "Outfit." + (isFemale && code == "Iron001_v02_2" ? "Iron001_v02" : code);
            string label = Strings.Table.ContainsKey(key) ? T(key) : code;
            return T(isFemale ? "OutfitFemale" : "OutfitMale") + " / " + label;
        }

        static bool MatchesOutfit(string id, string label, string[] terms)
        {
            foreach (string term in terms)
            {
                // "Male" is also a substring of "Female". Match the whole ID segment.
                if (term.Equals("Male", StringComparison.OrdinalIgnoreCase)
                    || term.Equals("Female", StringComparison.OrdinalIgnoreCase))
                {
                    if (id.IndexOf("_" + term + "_", StringComparison.OrdinalIgnoreCase) < 0)
                        return false;
                }
                else if (label.IndexOf(term, StringComparison.CurrentCultureIgnoreCase) < 0
                    && id.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0)
                    return false;
            }
            return true;
        }

        void UpdateOutfitCount()
        {
            if (outfitCountLabel != null)
                outfitCountLabel.Text = string.Format("選択中 {0} / {1}", selectedOutfits.Count, outfitCatalog.Count);
        }

        Form CreateOutfitSelectionDialog(HashSet<string> pending)
        {
            var dlg = new Form();
            dlg.Text = "上書きする防具を選択";
            dlg.Width = 620; dlg.Height = 650;
            dlg.MinimumSize = new Size(460, 420);
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.Icon = TryGetAppIcon();
            var search = new TextBox { Left = 12, Top = 12, Width = 570, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            var all = new Button { Left = 12, Top = 44, Width = 110, Text = "すべて選択" };
            var none = new Button { Left = 130, Top = 44, Width = 110, Text = "すべて解除" };
            var warning = new Label
            {
                Left = 12, Top = 76, Width = 570, Height = 32,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                ForeColor = Color.DarkRed, Text = T("HeadMeshWarning")
            };
            var list = new CheckedListBox
            {
                Left = 12, Top = 110, Width = 570, Height = 448,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                CheckOnClick = true, IntegralHeight = false
            };
            var count = new Label { Left = 12, Top = 570, Width = 220, Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            var ok = new Button { Left = 390, Top = 566, Width = 90, Text = "OK", DialogResult = DialogResult.OK,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
            var cancel = new Button { Left = 492, Top = 566, Width = 90, Text = "キャンセル", DialogResult = DialogResult.Cancel,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
            bool rebuildingList = false;
            Action rebuild = delegate
            {
                rebuildingList = true;
                try
                {
                    string[] terms = search.Text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    list.Items.Clear();
                    foreach (string id in outfitCatalog)
                    {
                        string text = OutfitDisplayName(id);
                        if (MatchesOutfit(id, text, terms))
                            list.Items.Add(new OutfitListItem { Id = id, Text = text },
                                pending.Contains(id));
                    }
                }
                finally
                {
                    rebuildingList = false;
                }
                count.Text = string.Format("選択中 {0} / {1}",
                    pending.Count, outfitCatalog.Count);
            };
            list.ItemCheck += delegate(object sender, ItemCheckEventArgs e)
            {
                // Items.Add(item, true)や検索による再構築中にもItemCheckは発火する。
                // この時点ではダイアログ/CheckedListBoxのHandleがまだ無いことが
                // あるため、初期化中のイベントは選択集合へ反映しない。
                if (rebuildingList) return;
                string id = ((OutfitListItem)list.Items[e.Index]).Id;
                if (e.NewValue == CheckState.Checked) pending.Add(id); else pending.Remove(id);
                // ItemCheckEventArgs.NewValueを使ってpendingを先に更新しているので、
                // BeginInvokeでチェック状態の確定を待つ必要はない。
                count.Text = string.Format("選択中 {0} / {1}",
                    pending.Count, outfitCatalog.Count);
            };
            search.TextChanged += delegate { rebuild(); };
            all.Click += delegate { foreach (string id in outfitCatalog) pending.Add(id); rebuild(); };
            none.Click += delegate { pending.Clear(); rebuild(); };
            dlg.Controls.AddRange(new Control[] { search, all, none, warning, list, count, ok, cancel });
            dlg.AcceptButton = ok; dlg.CancelButton = cancel;
            rebuild();
            return dlg;
        }

        void ShowOutfitSelectionDialog()
        {
            var pending = new HashSet<string>(selectedOutfits, StringComparer.Ordinal);
            using (var dlg = CreateOutfitSelectionDialog(pending))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    if (pending.Count == 0)
                    {
                        MessageBox.Show("上書きする防具を1件以上選択してください。", "防具が未選択です",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    selectedOutfits = pending;
                    UpdateOutfitCount();
                    UpdateButtonStates();
                }
            }
        }

        // U44: 配布zipのルート簡素化でthird_party\/tools\をassets\配下へ集約した。
        // 開発チェックアウト(リポジトリ直下にthird_party\/tools\がある)では
        // 従来どおり直下を見るフォールバックにして、開発実行・配布zip実行の
        // どちらでも動くようにする(pipeline\/research\/unity\は他コード
        // (テストハーネス・export_from_unity.ps1・pipeline\pyのREPO_DIR相対解決)
        // が直下前提で固定のため移動していない。詳細はdocs\REPORT_U44_2026-07-25.md)
        string AssetSubDir(string name)
        {
            string dist = Path.Combine(appRoot, "assets", name);
            if (Directory.Exists(dist)) return dist;
            return Path.Combine(appRoot, name);
        }

        string JsonNameList(string commaSeparated)
        {
            var items = new List<string>();
            foreach (string raw in commaSeparated.Split(','))
            {
                string t = raw.Trim();
                if (t.Length > 0)
                    items.Add("\"" + t.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"");
            }
            return string.Join(", ", items.ToArray());
        }

        string WriteJob()
        {
            string vrm = vrmBox.Text.Trim();
            string name = AvatarWorkName(vrm);
            string jobDir = Path.Combine(workRoot, name);
            Directory.CreateDirectory(jobDir);
            string blender = FindBlender();
            string addonZip = FindFirst(AssetSubDir("third_party"), "VRM_Addon_for_Blender-Extension*.zip");

            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.AppendFormat("  \"vrm_path\": \"{0}\",\n", J(vrm));
            sb.AppendFormat("  \"avatar_name\": \"{0}\",\n", name);
            sb.AppendFormat("  \"shoulder_offset_deg\": {0},\n", shoulderBar.Value);
            sb.AppendFormat("  \"merge_fingers\": {0},\n", mergeFingersCheck.Checked ? "true" : "false");
            sb.AppendFormat("  \"unlit\": {0},\n", unlitCheck.Checked ? "true" : "false");
            sb.AppendFormat("  \"force_two_sided\": {0},\n", twoSidedCheck.Checked ? "true" : "false");
            sb.AppendFormat(CultureInfo.InvariantCulture,
                "  \"shadow_lift\": {0:0.###},\n", (100 - shadowBar.Value) / 100.0);
            sb.AppendFormat(CultureInfo.InvariantCulture,
                "  \"output_scale\": {0:0.00},\n", outputScaleBox.Value);
            sb.AppendFormat("  \"sway_intensity\": \"{0}\",\n", swayCheck.Checked ? "normal" : "none");
            sb.AppendFormat("  \"drop_bones\": [{0}],\n", JsonNameList(dropBonesBox.Text));
            sb.Append("  \"selected_outfits\": [");
            for (int i = 0; i < outfitCatalog.Count; i++)
            {
                string id = outfitCatalog[i];
                if (!selectedOutfits.Contains(id)) continue;
                if (sb[sb.Length - 1] != '[') sb.Append(", ");
                sb.Append("\"").Append(J(id)).Append("\"");
            }
            sb.Append("],\n");
            sb.AppendFormat("  \"license_confirmed\": {0},\n", licenseConfirmed ? "true" : "false");
            sb.Append("  \"paths\": {\n");
            sb.AppendFormat("    \"blender_exe\": \"{0}\",\n", J(blender));
            // WP16(公開issue #8): 「Palworldに適用」で使うPaksフォルダの解決結果
            // (レジストリ/vdf自動探索+ダイアログ済み)を、バニラ抽出用の
            // paths.palworld_pakにもそのまま流用する。従来はこの配線が無く、
            // GUIが解決できてもextract_vanilla.py側は決め打ちの既定パスしか
            // 見ていなかった(=変換前に失敗する不具合の直接原因)。
            // PaksDir()は自動探索/ダイアログにより時間がかかることがあるため
            // ここではダイアログを出さないPaksDirQuiet()を使う(WriteJob()は
            // 変換開始のたびに呼ばれるため、毎回ダイアログを出すのは不適切。
            // 未解決ならpaths.palworld_pakを省略し、pipeline\py側の
            // palworld_locate.pyによる既定探索+明確なエラーに委ねる)。
            string paksDirForJob = PaksDirQuiet();
            string palworldPakLine = null;
            if (paksDirForJob != null)
            {
                string palworldPak = Path.Combine(paksDirForJob, PalWindowsPakName);
                palworldPakLine = string.Format("    \"palworld_pak\": \"{0}\"\n", J(palworldPak));
            }
            sb.AppendFormat("    \"vrm_addon_zip\": \"{0}\"{1}\n", J(addonZip), palworldPakLine != null ? "," : "");
            if (palworldPakLine != null) sb.Append(palworldPakLine);
            sb.Append("  }\n}\n");
            string jobJson = Path.Combine(jobDir, "job.json");
            File.WriteAllText(jobJson, sb.ToString(), new UTF8Encoding(false));
            return jobJson;
        }

        // WP11(2026-07-27追加): convert.ps1の起動先パス解決・引数組み立てを、実行
        // (RunPipeline)とヘッドレス配線契約検査(--emit-wiring起動、EmitWiring参照)の
        // 両方から同じメソッドで呼べるよう切り出した。ロジック自体はRunPipelineに
        // 元々あったものをそのまま移しただけで、戻り値・動作は変えていない
        // (tests\shipcheck\gui_wiring_check.py がこの2メソッドの結果を検査する)。
        string BuildConvertScriptPath()
        {
            return Path.Combine(appRoot, "pipeline", "cli", "convert.ps1");
        }

        string BuildConvertArgs(string script, string jobJson, bool previewOnly, bool materialsOnly)
        {
            return string.Format("-NoProfile -ExecutionPolicy Bypass -File \"{0}\" -Job \"{1}\"{2}{3}",
                script, jobJson, previewOnly ? " -PreviewOnly" : "",
                materialsOnly ? " -MaterialsOnly" : "");
        }

        string FindBlender()
        {
            string[] candidates = {
                FindFirst(AssetSubDir("tools"), "blender-*-windows-x64"),
                @"C:\P\Work\PalMod\tools\blender-4.3.2-windows-x64"
            };
            foreach (string c in candidates)
            {
                if (c != null && File.Exists(Path.Combine(c, "blender.exe")))
                {
                    // dev#149対策: 実体(c)はそのまま(手動配置案内・監査ツールが
                    // 前提にしている場所を変えない)。深いインストール先
                    // (KonoAsset管理下等)ではここから先(\4.3\python\Lib\
                    // site-packages\numpy\_core\...)がWindowsのMAX_PATH(260文字)
                    // へ接近/超過し、Blender同梱numpyのDLLロードが失敗する
                    // (LoadLibraryExWへ渡す文字列そのものが長すぎるため)。
                    // 短いNTFSジャンクション経由の別名を用意し、以後はそちらを
                    // 返す(ジャンクション作成に失敗しても実体パスへ安全に
                    // フォールバックするので、既存挙動を壊すことはない)。
                    string shortExe = TryGetShortBlenderPath(c);
                    return shortExe ?? Path.Combine(c, "blender.exe");
                }
            }
            return "blender.exe";
        }

        string FindFirst(string dir, string pattern)
        {
            if (!Directory.Exists(dir)) return null;
            var hits = Directory.GetFileSystemEntries(dir, pattern);
            return hits.Length > 0 ? hits[0] : null;
        }

        // dev#149(MAX_PATH超過でnumpy DLL読込失敗)対策。
        //
        // 背景: 配布物の実体パスは <AppRoot>\assets\tools\blender-4.3.2-windows-x64\
        // 以下と固定的に深い(4.3\python\Lib\site-packages\numpy\_core\
        // _multiarray_umath.cp311-win_amd64.pyd まで足すと単体で150文字超)。
        // これ自体は他の監査・手動配置案内(ensure_blender.ps1の
        // Show-D2PFailureGuidance)が前提にしている場所なので動かさない。
        // 代わりに %LOCALAPPDATA%\Uchinoko\blender_link\<hash> という短い
        // NTFSディレクトリジャンクション(管理者権限不要。symlinkと異なりUACの
        // 対象外)を経由させ、Blenderへ実際に渡すパス文字列自体を短くする。
        //
        // ジャンクションは実体を一切コピーしない別名(エイリアス)なので、
        // ・実体の更新(Blenderの再取得・パッチ差し替え)はジャンクション越しでも
        //   即座に反映される(同一ファイルを指しているだけのため)
        // ・既存インストール(このパッチ適用前に既にBlenderを取得済みの環境)でも、
        //   次回起動時にFindBlender()が呼ばれた時点で自動的にジャンクションが
        //   作られる(ユーザー操作・移行手順は不要)
        // ・ジャンクション作成に失敗する環境(権限・ファイルシステムの制約等)でも
        //   shortExeがnullを返すだけで、呼び出し元は深い実体パスへフォールバック
        //   する(=このパッチ適用前と同じ、常に動く状態を維持する)
        string TryGetShortBlenderPath(string deepBlenderDir)
        {
            try
            {
                string deepExe = Path.Combine(deepBlenderDir, "blender.exe");
                if (!File.Exists(deepExe)) return null;

                string hash = ShortHash(deepBlenderDir.ToLowerInvariant());
                string linkDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Uchinoko", "blender_link", hash);
                string linkExe = Path.Combine(linkDir, "blender.exe");

                if (IsShortBlenderExeValid(linkExe, deepExe)) return linkExe;
                if (!EnsureBlenderJunction(linkDir, deepBlenderDir)) return null;
                return IsShortBlenderExeValid(linkExe, deepExe) ? linkExe : null;
            }
            catch (Exception) { return null; }
        }

        // ジャンクション越しに見えているblender.exeが、意図した実体(deepExe)と
        // 同一かどうかの簡易確認。.NET Framework 4.8には標準でリパースポイントの
        // ターゲットを直接読むAPIが無いため、サイズ+更新日時の一致で代替する
        // (別実体が偶然この2値まで一致する確率は無視できるほど低い)。
        bool IsShortBlenderExeValid(string linkExe, string deepExe)
        {
            try
            {
                if (!File.Exists(linkExe)) return false;
                var a = new FileInfo(linkExe);
                var b = new FileInfo(deepExe);
                return a.Length == b.Length && a.LastWriteTimeUtc == b.LastWriteTimeUtc;
            }
            catch (Exception) { return false; }
        }

        // ジャンクション(mklink /J相当)を作成する。既存のlinkDirが
        // (a) 存在しない -> そのまま作成
        // (b) リパースポイントだが古いターゲットを指す(IsShortBlenderExeValidが
        //     falseだった、= 呼び出し元がここに来た理由) -> 張り直す
        // (c) 万一リパースポイントではない実フォルダが衝突している -> 触らずあきらめる
        //     (Directory.Delete非再帰は空フォルダしか消せないので、中身があれば
        //     例外→catchでfalseになり安全にフォールバックする。中身が空でも
        //     「弊ツール管理外の何か」の可能性が捨てきれないため、リパース
        //     ポイントでないと分かった時点で明示的に手を引く)
        bool EnsureBlenderJunction(string linkDir, string targetDir)
        {
            try
            {
                string parent = Path.GetDirectoryName(linkDir);
                if (parent != null) Directory.CreateDirectory(parent);

                if (Directory.Exists(linkDir))
                {
                    bool isReparse = (File.GetAttributes(linkDir) & FileAttributes.ReparsePoint) != 0;
                    if (!isReparse) return false;
                    // 非再帰削除: リパースポイント自体だけが外れる。ターゲット側
                    // (実体のBlenderフォルダ)の中身には一切影響しない
                    Directory.Delete(linkDir, false);
                }

                var psi = new ProcessStartInfo("cmd.exe",
                    string.Format("/c mklink /J \"{0}\" \"{1}\"", linkDir, targetDir))
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    p.WaitForExit(10000);
                    return p.ExitCode == 0 && Directory.Exists(linkDir);
                }
            }
            catch (Exception) { return false; }
        }

        string ShortHash(string s)
        {
            using (var sha1 = SHA1.Create())
            {
                byte[] h = sha1.ComputeHash(Encoding.UTF8.GetBytes(s));
                var sb = new StringBuilder();
                for (int i = 0; i < 4; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        // u54(2026-07-27): 配布物はBlender本体を同梱しない(BOOTH容量・ビルド時間の
        // 主因だったBlenderポータブル989MBを外した)。FindBlender()の結果が実在
        // しなければ、ここで pipeline\cli\ensure_blender.ps1(公式サイトからの
        // 初回取得+従来make_dist.ps1がビルド時にやっていた差し込み処理と同内容)を
        // バックグラウンドで実行する。起動時(Shown)と
        // 「Blenderを再取得」ボタン(blenderRetryButton)の両方から呼ぶ。
        //
        // dev#236(2026-07-30、オーナー裁定): 以前はここでモーダルダイアログ
        // (BlenderSetupDialog)を出してUIスレッドをブロックしていたが、初回セットアップ
        // (Blender等の取得)は起動時バックグラウンドで実行し、ポップアップ・モーダルを
        // 出してはならないという裁定に伴い撤去した。このメソッド自体はUIスレッドから
        // 呼ばれるが、即座にRunBackground()でワーカースレッドへ処理を投げて戻る
        // (ブロックしない)。実際の判定・取得ロジックはDoEnsureBlenderReady()に移した。
        // 二重起動防止: 既に実行中(blenderSetupRunning)なら何もしない。
        //
        // dev#230対策(踏襲): 以前はここで「exeが実在するか」だけを見て即readyにしていた
        // ため、ensure_blender.ps1のマーカー検証(Test-D2PMarkerValid: version/sha256/
        // patched一致)が「exeが既に存在する」場合には一度も呼ばれなかった。修正は
        // DoEnsureBlenderReady()側にそのまま引き継いである(判定ロジックはensure_blender.ps1
        // 側に一元化、ここでTest-D2PMarkerValid相当を重複実装しない)。
        void EnsureBlenderReadyOnStartup()
        {
            if (blenderSetupRunning || blenderReady) return;
            blenderSetupRunning = true;
            blenderSetupMessage = T("StatusBlenderChecking");
            UpdateButtonStates();
            RunBackground(T("WhatBlenderSetup"), DoEnsureBlenderReady);
        }

        // dev#236: DoEnsureBlenderReady()の分岐をファイルI/O・プロセス起動から切り離し、
        // 3つのbool入力だけで判定する純関数(--check-blender-setup-decisionで
        // ヘッドレスに全8通りを検査できる。既存のDetectLangFromCulture()と同じ狙い)。
        // 実際のマーカー有効性判定自体はensure_blender.ps1のTest-D2PMarkerValidに
        // 一元化されたまま(ここではその「結果」を受け取るだけで重複実装しない)。
        internal enum BlenderSetupAction
        {
            ReadyNoAction,        // 既にBlenderが使える。何もしなくてよい
            NeedFullSetup,        // ensure_blender.ps1のフル実行(取得/再パッチ)が必要
            DevNotFoundNoScript   // 開発チェックアウト等でensurePs1自体が無く、exeも無い
        }

        internal static BlenderSetupAction DecideBlenderSetupAction(
            bool ensurePs1Exists, bool blenderExeExists, bool checkOnlyValid)
        {
            if (!ensurePs1Exists)
            {
                // 取得スクリプト自体が無い(想定外の構成)。マーカー検証もできないため、
                // 旧来どおりexe実在だけで判定する(checkOnlyValidはこの分岐では無関係)。
                return blenderExeExists ? BlenderSetupAction.ReadyNoAction : BlenderSetupAction.DevNotFoundNoScript;
            }
            if (blenderExeExists && checkOnlyValid) return BlenderSetupAction.ReadyNoAction;
            return BlenderSetupAction.NeedFullSetup;
        }

        // dev#236: ワーカースレッドで実行する実処理(UIを一切直接触らない。反映は
        // PostToUi経由)。結果に応じてblenderReady/blenderSetupMessageを更新し、
        // ボタン状態を再計算する。成功していてD&D等からの継続処理
        // (pendingBlenderReadyAction)が積まれていれば、そのままここで実行する
        // (ユーザーに再操作を求めない)。
        void DoEnsureBlenderReady()
        {
            string blender = FindBlender();
            string ensurePs1 = Path.Combine(appRoot, "pipeline", "cli", "ensure_blender.ps1");
            bool ensurePs1Exists = File.Exists(ensurePs1);
            bool blenderExeExists = File.Exists(blender);
            // -CheckOnlyはensurePs1が無ければ意味を持たない(呼び出し不能)ので、
            // 存在する場合のみ評価する(遅延評価。DecideBlenderSetupActionは
            // その結果bool一つだけを受け取る純関数)
            bool checkOnlyValid = ensurePs1Exists && blenderExeExists && RunEnsureBlenderCheckOnly(ensurePs1);

            BlenderSetupAction action = DecideBlenderSetupAction(ensurePs1Exists, blenderExeExists, checkOnlyValid);

            bool ok;
            string failMessage = null;
            switch (action)
            {
                case BlenderSetupAction.ReadyNoAction:
                    ok = true;
                    break;
                case BlenderSetupAction.DevNotFoundNoScript:
                    ok = false;
                    failMessage = TF("MsgBlenderNotFoundDevFormat", blender);
                    break;
                default: // NeedFullSetup
                    ok = RunEnsureBlenderSetupProcess(ensurePs1, out failMessage);
                    break;
            }

            PostToUi(delegate
            {
                blenderSetupRunning = false;
                blenderReady = ok;
                blenderSetupMessage = ok ? null
                    : (string.IsNullOrEmpty(failMessage) ? T("MsgBlenderSetupFailedShort") : failMessage);
                UpdateButtonStates();
                if (ok)
                {
                    // U54 WP-B: Blenderが使える状態になった時点でバニラ準備+
                    // ライブテンプレートの事前計算を静かに開始する(旧実装ではShownの
                    // 最後で無条件に呼んでいたが、EnsureBlenderReadyOnStartup()の
                    // 非同期化に伴いここへ移した——そうしないと「まだ確認中」の間に
                    // blenderReady==falseで毎回no-opになってしまうため)
                    WarmSharedCacheOnStartup();
                    // dev#288 WP(prewarm): Blender本体プロセスのOSディスクキャッシュ
                    // ウォームも同じタイミングで撃つ。ただしpendingBlenderReadyAction
                    // (D&D等で保留されていた変換がこの直後に始まる)がある場合は
                    // 「変換中は実行しない」を満たすため撃たない(実変換のstep01が
                    // 最良のプリウォームそのものになるので、二重に撃つ意味も無い)。
                    if (pendingBlenderReadyAction == null)
                    {
                        WarmBlenderProcessOnStartup();
                    }
                }
                if (ok && pendingBlenderReadyAction != null)
                {
                    Action a = pendingBlenderReadyAction;
                    pendingBlenderReadyAction = null;
                    a();
                }
            });
        }

        // dev#236: 旧BlenderSetupDialog.StartProcess()相当。ensure_blender.ps1の
        // フル実行(取得/再パッチ)をワーカースレッド上で同期的に行う(このスレッド自体が
        // 既にUIから切り離されているので、ここでWaitForExit()してよい)。stdoutの
        // ##PROGRESS##行(旧ダイアログと同じ正規表現ProgressMarkを再利用)を
        // busyBar/statusLabelへ反映する。キャンセルUIは持たない(モーダルではないので
        // ユーザーの操作を妨げておらず、緊急に止める理由がないため。アプリを閉じた
        // 場合はFormClosingでプロセスツリーごと止める)。
        bool RunEnsureBlenderSetupProcess(string ensurePs1, out string failMessage)
        {
            failMessage = null;
            var allOutput = new StringBuilder();
            try
            {
                string args = string.Format(
                    "-NoProfile -ExecutionPolicy Bypass -File \"{0}\" -AppRoot \"{1}\"",
                    ensurePs1, appRoot);
                var psi = new ProcessStartInfo(FindPwsh(), args)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                var proc = new Process { StartInfo = psi };
                DataReceivedEventHandler onData = delegate(object s, DataReceivedEventArgs e)
                {
                    if (e.Data == null) return;
                    lock (allOutput) { allOutput.AppendLine(e.Data); }
                    Match m = ProgressMark.Match(e.Data);
                    if (!m.Success) return;
                    int pct;
                    if (!int.TryParse(m.Groups[1].Value, out pct)) return;
                    pct = Math.Max(0, Math.Min(100, pct));
                    string phase = m.Groups[2].Value.Trim();
                    string text = TF("StatusBlenderSettingUpFormat", phase, pct);
                    PostToUi(delegate
                    {
                        blenderSetupMessage = text;
                        busyBar.Visible = true;
                        busyBar.Value = pct;
                        statusLabel.Text = text;
                    });
                };
                proc.OutputDataReceived += onData;
                proc.ErrorDataReceived += onData;
                blenderSetupProc = proc;
                proc.Start();
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
                proc.WaitForExit();
                blenderSetupProc = null;

                string text2;
                lock (allOutput) { text2 = allOutput.ToString(); }
                if (proc.ExitCode == 0) return true;

                // [D2P_BLENDER_SETUP_FAIL]以降の案内文だけを抜き出す(先頭のPROGRESS行は不要)
                int idx = text2.IndexOf("[D2P_BLENDER_SETUP_FAIL]");
                failMessage = idx >= 0 ? text2.Substring(idx).Trim() : text2.Trim();
                return false;
            }
            catch (Exception ex)
            {
                blenderSetupProc = null;
                failMessage = TF("ErrBlenderSetupStartFailedFormat", ex.Message);
                return false;
            }
        }

        // dev#230: ensure_blender.ps1 -CheckOnly を同期・非表示で実行し、
        // Test-D2PMarkerValid(exe実在+マーカー実在+version/sha256/patched一致)の
        // 結果だけを終了コードで受け取る(0=有効、非0=無効/判定不能)。
        // ダウンロード・展開・進捗表示は一切発生しないため、起動のたびに呼んでも
        // 体感できる遅延にはならない(ファイルI/O数回+JSON1回のパース程度)。
        // 例外・タイムアウト時はfalse(=フル実行へフォールバック、安全側)を返す。
        bool RunEnsureBlenderCheckOnly(string ensurePs1)
        {
            try
            {
                string args = string.Format(
                    "-NoProfile -ExecutionPolicy Bypass -File \"{0}\" -AppRoot \"{1}\" -CheckOnly",
                    ensurePs1, appRoot);
                var psi = new ProcessStartInfo(FindPwsh(), args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    // マーカー検証だけなので即時終了するはずだが、万一詰まっても
                    // 起動フローをブロックし続けないよう上限を設ける(タイムアウト
                    // した場合はkillしてfalse=フル実行フォールバックへ)。
                    if (!p.WaitForExit(10000))
                    {
                        try { p.Kill(); } catch (Exception) { }
                        return false;
                    }
                    return p.ExitCode == 0;
                }
            }
            catch (Exception) { return false; }
        }

        // U54 WP-B(2026-07-27): バニラ準備(extract_vanilla.py)とライブテンプレート
        // (live_template.py)は完全にアバター非依存なので、Blenderが使える状態に
        // なった時点(ensure_blender完了後、Shownの最後)でバックグラウンドへ静かに
        // warm(事前計算)を投げておく。変換開始を1秒たりとも待たせない:
        //   - runningProc(変換本体)とは別プロセス扱いで起動し、UIも他の操作も
        //     一切ブロックしない(Process.Startして即戻るだけ、WaitForExitしない)
        //   - Palworldのpakが解決できない/Blender未セットアップ等で始められない
        //     場合は静かに諦める(ログのみ。変換時のオンデマンド構築に自然と
        //     フォールバックするので実害はない)
        //   - 変換(RunPipeline)と同時に走っても、共有キャッシュ側
        //     (vp_core.acquire_cache_lock)のロックで安全(warmが先に構築するか、
        //     変換側が先に構築してwarmは「既に新鮮」を検出して即終了するかのどちらか)
        void WarmSharedCacheOnStartup()
        {
            try
            {
                // dev#288 WP(prewarm): 以前はここの早期returnが完全に無音だった
                // ("実装した"と"効いている"は別、を自己検証するため各分岐にログを
                // 追加。UIには一切出さない(要件は不変)が、warm_startup.logを見れば
                // 「どのガードで止まったか」が後から追跡できるようにする。
                if (!blenderReady) { WarmDiagLog("warm-cache: skip (blenderReady=false)"); return; }
                string blender = FindBlender();
                if (!File.Exists(blender)) { WarmDiagLog("warm-cache: skip (blender.exe not found: " + blender + ")"); return; }
                string bpython = FindBlenderPython(blender);
                if (bpython == null || !File.Exists(bpython)) { WarmDiagLog("warm-cache: skip (bundled python not found under " + blender + ")"); return; }
                string pak = WarmCachePakPath();
                if (pak == null || !File.Exists(pak)) { WarmDiagLog("warm-cache: skip (pak not resolved: " + (pak ?? "null") + ")"); return; }
                string script = Path.Combine(appRoot, "pipeline", "py", "convert_noue.py");
                if (!File.Exists(script)) { WarmDiagLog("warm-cache: skip (convert_noue.py not found: " + script + ")"); return; }

                Directory.CreateDirectory(workRoot);
                string args = string.Format(
                    "\"{0}\" --warm-cache --pak \"{1}\" --work-root \"{2}\"",
                    script, pak, workRoot);
                var psi = new ProcessStartInfo(bpython, args)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                string logPath = Path.Combine(workRoot, "warm_cache.log");
                DataReceivedEventHandler onData = delegate(object s, DataReceivedEventArgs e)
                {
                    if (e.Data == null) return;
                    try { File.AppendAllText(logPath, e.Data + Environment.NewLine, Encoding.UTF8); }
                    catch (Exception) { }
                };
                var proc = new Process { StartInfo = psi };
                proc.OutputDataReceived += onData;
                proc.ErrorDataReceived += onData;
                proc.EnableRaisingEvents = true;
                DateTime warmT0 = DateTime.UtcNow;
                proc.Exited += delegate
                {
                    try
                    {
                        double sec = (DateTime.UtcNow - warmT0).TotalSeconds;
                        WarmDiagLog(string.Format("warm-cache: exited code={0} elapsed={1:0.00}s", proc.ExitCode, sec));
                    }
                    catch (Exception) { }
                };
                proc.Start();
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
                WarmDiagLog("warm-cache: started pak=" + pak);
                // 意図的にWaitForExitはしない(撃ちっぱなし)。Exitedフックは
                // warm_startup.logへの完了記録専用で、UI・他処理は一切ブロックしない。
                // 失敗してもUIには一切出さない(ログファイルのみ、4.5の「失敗は無視」規定)。
            }
            catch (Exception ex)
            {
                // 失敗は無視。オンデマンド構築へ自然にフォールバックする(挙動は不変)。
                // ただし診断のため理由だけはログへ残す(try/catchで二重に握りつぶさない)。
                try { WarmDiagLog("warm-cache: exception " + ex.Message); } catch (Exception) { }
            }
        }

        // dev#288 WP(prewarm)共通: 起動時warm処理(キャッシュ構築・Blenderプリウォーム)の
        // 「何が起きた/起きなかったか」を1本のログへ集約する。UIには一切出さない
        // (4.5の「失敗は無視」規定を維持したまま、事後診断だけを可能にする)。
        void WarmDiagLog(string line)
        {
            try
            {
                Directory.CreateDirectory(workRoot);
                string path = Path.Combine(workRoot, "warm_startup.log");
                File.AppendAllText(path,
                    DateTime.UtcNow.ToString("o") + " " + line + Environment.NewLine,
                    Encoding.UTF8);
            }
            catch (Exception) { /* ログ自体の失敗で本処理を止めない */ }
        }

        // dev#288(2026-07-30、指揮者ミッション「変換の最適・最高速度化」由来):
        // 実測(work\speed_mission\measure\NOTES.md)で、step01(VRMインポート)の
        // 所要が同一セッション内で3〜18秒とブレることが判明し、原因はOSディスク
        // キャッシュ未ウォーム(初回Blender起動時のディスクI/O待ち)と推定された。
        // WarmSharedCacheOnStartup()はbpy(実Blenderプロセス)を一切使わない
        // pure-Pythonキャッシュ構築(extract_vanilla.py/live_template.pyはbpy
        // import無し)なので、Blender本体のexe/DLL群はそちらでは一切OSキャッシュに
        // 乗らない。ここでは無害な最小起動(--python-expr "pass"、即終了)を1回だけ
        // バックグラウンドで撃ちっぱなしにし、以後の実step01起動でOSファイル
        // キャッシュが効くことを狙う:
        //   - blenderReady確定後にのみ実行(呼び出し元のDoEnsureBlenderReady側で
        //     ok==trueの分岐からのみ呼ぶ)
        //   - runningProc(変換本体)が既に走っていれば実行しない(変換中は資源を
        //     譲る。呼び出し元でもpendingBlenderReadyAction!=null(=直後に変換が
        //     始まる)なら呼ばないようにしてあるが、念のためここでも二重に守る)
        //   - 失敗は静かにログのみ(warm_startup.log)。UIには一切出さない
        void WarmBlenderProcessOnStartup()
        {
            try
            {
                if (!blenderReady) { WarmDiagLog("blender-prewarm: skip (blenderReady=false)"); return; }
                if (runningProc != null) { WarmDiagLog("blender-prewarm: skip (conversion already running)"); return; }
                string blender = FindBlender();
                if (!File.Exists(blender)) { WarmDiagLog("blender-prewarm: skip (blender.exe not found: " + blender + ")"); return; }

                Directory.CreateDirectory(workRoot);
                string args = "--background --factory-startup --python-exit-code 0 --python-expr \"pass\"";
                var psi = new ProcessStartInfo(blender, args)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                string logPath = Path.Combine(workRoot, "warm_blender.log");
                DataReceivedEventHandler onData = delegate(object s, DataReceivedEventArgs e)
                {
                    if (e.Data == null) return;
                    try { File.AppendAllText(logPath, e.Data + Environment.NewLine, Encoding.UTF8); }
                    catch (Exception) { }
                };
                var proc = new Process { StartInfo = psi };
                proc.OutputDataReceived += onData;
                proc.ErrorDataReceived += onData;
                proc.EnableRaisingEvents = true;
                DateTime t0 = DateTime.UtcNow;
                proc.Exited += delegate
                {
                    try
                    {
                        double sec = (DateTime.UtcNow - t0).TotalSeconds;
                        WarmDiagLog(string.Format("blender-prewarm: exited code={0} elapsed={1:0.00}s", proc.ExitCode, sec));
                    }
                    catch (Exception) { }
                };
                proc.Start();
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
                WarmDiagLog("blender-prewarm: started " + blender);
                // 撃ちっぱなし。WaitForExitしない(UIも他の処理も一切ブロックしない)。
            }
            catch (Exception ex)
            {
                try { WarmDiagLog("blender-prewarm: exception " + ex.Message); } catch (Exception) { }
            }
        }

        // convert.ps1の$BPython解決(Get-ChildItem (Split-Path $Blender)\*\python\bin\python.exe)
        // と同じ規則をC#側でも再現する(warm-cacheの起動にBlenderの同梱pythonを使うため)。
        string FindBlenderPython(string blenderExe)
        {
            try
            {
                string blenderDir = Path.GetDirectoryName(blenderExe);
                if (blenderDir == null) return null;
                foreach (string sub in Directory.GetDirectories(blenderDir))
                {
                    string candidate = Path.Combine(sub, "python", "bin", "python.exe");
                    if (File.Exists(candidate)) return candidate;
                }
            }
            catch (Exception) { }
            return null;
        }

        // WriteJob()のpaths.palworld_pak解決(WP16配線)と同じPaksDirQuiet()を使う。
        // ダイアログを一切出さない(warmは「静かに」が要件、GUI起動のたびに
        // フォルダ選択ダイアログを出すのは論外)。
        string WarmCachePakPath()
        {
            string paksDir = PaksDirQuiet();
            if (paksDir == null) return null;
            return Path.Combine(paksDir, PalWindowsPakName);
        }

        // ---------------- プレビューの鮮度(設定変更の追跡) ----------------

        string BuildPreviewSig()
        {
            // プレビューの見た目に影響する設定だけ(影の濃さ・影なしはBlenderプレビューに出ない)
            string input = vrmBox.Text.Trim();
            string settings = string.Join("|", new string[] {
                input, shoulderBar.Value.ToString(),
                mergeFingersCheck.Checked.ToString(), dropBonesBox.Text.Trim() });
            if (!input.EndsWith(".vrm", StringComparison.OrdinalIgnoreCase)) return settings;
            // Older previews may have counted only part of a connected spring group.
            var file = new FileInfo(input);
            return settings + "|spring-v3|" + file.Length + "|" + file.LastWriteTimeUtc.Ticks;
        }

        string SigFile()
        {
            string name = AvatarWorkName(vrmBox.Text.Trim());
            return Path.Combine(workRoot, name, "preview_sig.txt");
        }

        bool IsPreviewFresh()
        {
            try
            {
                string f = SigFile();
                if (!File.Exists(f)) return false;
                return File.ReadAllText(f, Encoding.UTF8) == BuildPreviewSig();
            }
            catch (Exception) { return false; }
        }

        bool SavePreviewSig(string startedWith)
        {
            try
            {
                // Do not mark another avatar or a file replaced during the preview as fresh.
                if (startedWith == null || startedWith != BuildPreviewSig()) return false;
                File.WriteAllText(SigFile(), startedWith, new UTF8Encoding(false));
                return true;
            }
            catch (Exception) { return false; }
        }

        // ---------------- ボタンの有効/無効(押せない操作は押せなくする) ----------------

        // U51: noue(既定)で「影のみ更新」が使えるか = 前回のフル変換の中間成果が揃っているか。
        // 判定材料は pipeline\py\fast_repack.py が実際に再利用するディレクトリと同じ
        // (ここを増減するときは fast_repack.py 側の必須リストと必ず突き合わせること)。
        // 加えて build_provenance.json(convert_noue.py がフル変換の最後に書く)を要求し、
        // 「途中で中断した変換の残骸」で押せてしまうのを防ぐ。
        //
        // dev#42 item7(2026-07-29): U54 WP-Bで live_template の出力先が
        // このアバター固有の build\live_template から、アバター非依存の共有キャッシュ
        // work\_shared_cache\live_template\<fp12>\ へ移った(pipeline\py\live_template.py
        // build_live_template() 参照)。live_template はもう「このアバターがフル変換
        // 済みか」の証拠にならない(共有キャッシュなので他アバターの変換だけでも実在しうるし、
        // 逆にフル変換済みでもこのアバター固有のフォルダには存在しない)。したがって
        // このアバター固有のbuildディレクトリに残る3つ(noue_work\variant / atlas /
        // noue_mat_override)+ build_provenance.json だけで判定する。
        // これは fast_repack.py の実要求(必須ディレクトリ3つ+build_provenance.jsonの
        // 基準利用。live_templateはlive_template.build_live_template()に解決を委ねており
        // 存在チェックの対象にしていない)と厳密に一致させてある。
        bool HasNoueFullBuild()
        {
            string vrm = vrmBox.Text.Trim();
            if (vrm.Length == 0) return false;
            string name = AvatarWorkName(vrm);
            string build = Path.Combine(workRoot, name, "build");
            string[] needDirs = {
                Path.Combine(build, "noue_work", "variant"),
                Path.Combine(build, "atlas"),
                Path.Combine(build, "noue_mat_override")
            };
            foreach (string d in needDirs)
                if (!Directory.Exists(d)) return false;
            return File.Exists(Path.Combine(build, "build_provenance.json"))
                && !File.Exists(Path.Combine(build, ".noue-incomplete"));
        }

        bool OutfitSelectionMatchesFullBuild()
        {
            string vrm = vrmBox.Text.Trim();
            if (vrm.Length == 0) return false;
            string name = AvatarWorkName(vrm);
            string snap = Path.Combine(workRoot, name, "build", "job_snapshot.json");
            if (!File.Exists(snap)) return false;
            try
            {
                string json = File.ReadAllText(snap, Encoding.UTF8);
                if (!json.Contains("\"_repack_inputs\"")) return false;
                if (!string.Equals(vrm, JsonStr(json, "vrm_path"), StringComparison.OrdinalIgnoreCase))
                    return false;
                var saved = JsonStrArray(json, "selected_outfits");
                var set = new HashSet<string>(StringComparer.Ordinal);
                if (saved == null)
                    foreach (string id in outfitCatalog) set.Add(id);
                else
                    foreach (string id in saved)
                    {
                        string normalized = NormalizeOutfitId(id);
                        if (outfitCatalog.Contains(normalized)) set.Add(normalized);
                    }
                if (swayCheck.Checked && JsonStrArray(json, "boss_split") == null)
                    foreach (string id in set)
                        if (id.EndsWith("Boss001", StringComparison.Ordinal)) return false;
                return set.SetEquals(selectedOutfits)
                    && JsonNum(json, "sidedness_version", 0) == 1
                    && JsonBool(json, "force_two_sided", true) == twoSidedCheck.Checked
                    && (JsonStr(json, "sway_intensity") == "normal") == swayCheck.Checked
                    && (decimal)JsonNum(json, "output_scale", 1.0) == outputScaleBox.Value;
            }
            catch (Exception) { return false; }
        }

        void UpdateSwayStatus(bool hasInput, bool fresh, bool busy)
        {
            string text = "";
            if (hasInput)
            {
                if (!vrmBox.Text.Trim().EndsWith(".vrm", StringComparison.OrdinalIgnoreCase))
                    text = T("SwayNotVrm");
                else if (!fresh)
                    text = T(busy ? "SwayChecking" : "SwayUnknown");
                else
                {
                    string result = "";
                    try
                    {
                        string folder = Path.GetDirectoryName(SigFile());
                        result = File.ReadAllText(Path.Combine(folder, "converted", "sway_support.txt"),
                            Encoding.ASCII).Trim();
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    int count;
                    if (result == "empty") text = T("SwayEmpty");
                    else if (result == "incompatible") text = T("SwayIncompatible");
                    else if (int.TryParse(result, NumberStyles.None, CultureInfo.InvariantCulture,
                        out count) && count >= 1 && count <= 9)
                        text = TF(swayCheck.Checked ? "SwaySupportedOnFormat" : "SwaySupportedOffFormat", count);
                    else text = T("SwayUnknown");
                }
            }
            swayStatusLabel.Text = text;
        }

        void UpdateButtonStates()
        {
            bool running = runningProc != null;
            // dev#236: Blenderのバックグラウンド取得中もこのバー(元は変換専用)を
            // 流用して見える化する。値自体はRunEnsureBlenderSetupProcess側の
            // ##PROGRESS##パース経由で直接更新される(このメソッドはVisibleだけ管理)。
            busyBar.Visible = running || blenderSetupRunning;
            // アバターの読み込み中は、保存済みの設定(削除ボーン・影の濃さ)がまだ画面に
            // 載っていない。この隙に変換を始めると古い設定でjob.jsonを書いてしまうので
            // 押させない(実際にはファイル数個の読み込みなので一瞬)
            bool busy = running || avatarLoading;
            bool hasVrm = File.Exists(vrmBox.Text.Trim());
            bool fresh = hasVrm && IsPreviewFresh();
            UpdateSwayStatus(hasVrm, fresh, busy || blenderSetupRunning);

            // u54: Blenderが未セットアップ(初回取得の失敗/キャンセル含む)の間は
            // 変換系ボタンをすべて押させない(convert.ps1に投げても必ず失敗するため)。
            // dev#298: workRootFailed(主系・フォールバック先とも書き込み不可)も同様に
            // 全押させない——job.json自体が書けないので、押しても必ず失敗するだけ
            convertButton.Enabled = !busy && hasVrm && fresh && blenderReady && !workRootFailed;
            previewButton.Enabled = !busy && hasVrm && blenderReady && !workRootFailed;
            // U51: 「影のみ更新」は前回のフル変換の中間成果が揃っている(build\live_template 等)
            // ことが前提。「一度もフル変換していないアバターでは押せない」ことが要件
            // (dev#114でUEモード判定を撤去、noue専用の判定のみ残す)。
            bool hasFullBuild = hasVrm && HasNoueFullBuild();
            bool outfitSelectionFresh = hasFullBuild && OutfitSelectionMatchesFullBuild();
            matsButton.Enabled = !busy && hasVrm && blenderReady && !workRootFailed && outfitSelectionFresh;
            if (matsHintLabel != null)
                matsHintLabel.Text = matsButton.Enabled ? "" :
                    (hasFullBuild && !outfitSelectionFresh
                        ? T("HintFullBuildChanged")
                        : T("HintNeedFullConvertFirst"));
            // 「変換を中止」はrunningProcを殺すボタン。バックグラウンドの読み込みとは無関係
            cancelButton.Enabled = running;
            // 適用中のMODがあるときだけ、チェック0件での再適用（従来の全解除）を許可する。
            applyButton.Enabled = !busy && (pakList.CheckedItems.Count > 0 || removeButton.Enabled);
            localButton.Enabled = !busy && pakList.CheckedItems.Count > 0;
            checkedModCount.Text = TF("CountMods", pakList.CheckedItems.Count, pakList.Items.Count);
            checkAllModsButton.Enabled = !busy && pakList.Items.Count > 0;
            clearModChecksButton.Enabled = !busy && pakList.CheckedItems.Count > 0;
            outfitDetailsButton.Enabled = pakList.SelectedItems.Count > 0;
            zipExportButton.Enabled = !busy && !blenderSetupRunning && pakList.CheckedItems.Count > 0;
            openOutputButton.Enabled = pakList.SelectedItems.Count > 0;
            deleteButton.Enabled = !busy && pakList.CheckedItems.Count > 0;
            // dev#236: バックグラウンドで既に確認/取得が進行中なら再試行ボタンは隠す
            // (二重起動防止。EnsureBlenderReadyOnStartup側もblenderSetupRunningで
            // 二重起動を防いでいるので実害は無いが、押せても無駄なので見せない)
            blenderRetryButton.Visible = !blenderReady && !running && !blenderSetupRunning;

            // 無効ボタンはツールチップが出ないので、理由をステータス行で案内する
            if (!running)
            {
                // バックグラウンドで起きた失敗は握りつぶさず、ここで見せ続ける
                // (次にアバターを入れ直す/変換を始めるまで残る)。
                // dev#298: workRootFailedは最も根本的なブロッカー(job.json自体が書けない)
                // なので、他のどの理由よりも優先して案内する
                if (workRootFailed)
                    statusLabel.Text = T("TitleWorkRootUnwritable");
                else if (!blenderReady)
                    statusLabel.Text = blenderSetupMessage ?? T("StatusBlenderSetupNeeded");
                else if (backgroundError != null)
                    statusLabel.Text = backgroundError;
                else if (avatarLoading)
                    statusLabel.Text = T("StatusAvatarLoading");
                else if (!hasVrm)
                    statusLabel.Text = T("StatusPromptVrmDnd");
                else if (!fresh)
                    statusLabel.Text = T("StatusPreviewStale");
                else
                    statusLabel.Text = T("StatusReadyToConvert");
            }
        }

        void UpdateKodawariAvailability()
        {
        }

        // ---------------- 変換の実行 ----------------

        bool EnsureLicenseConfirmed()
        {
            if (licenseConfirmed) return true;
            var r = MessageBox.Show(
                T("MsgLicenseConfirmBody"),
                T("TitleLicenseConfirm"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r == DialogResult.Yes)
            {
                licenseConfirmed = true;
                return true;
            }
            return false;
        }

        void RunPipeline(bool previewOnly, bool materialsOnly, bool auto)
        {
            if (runningProc != null) { if (!auto) MessageBox.Show(T("MsgAlreadyRunning")); return; }
            if (!File.Exists(vrmBox.Text.Trim())) { if (!auto) MessageBox.Show(T("MsgSpecifyVrmFile")); return; }
            // MODを作る操作はアバター規約の確認(アバターごとに1回)が必要。プレビューは不要
            if (!previewOnly && !EnsureLicenseConfirmed()) return;
            // ここから先はこの実行のログ・ステータスが画面を占める。
            // 過去のバックグラウンド失敗の表示はここで役目を終える
            backgroundError = null;
            silentPreview = auto;
            string previewSig = null;
            try { previewSig = BuildPreviewSig(); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            string jobJson = WriteJob();
            string script = BuildConvertScriptPath();
            string args = BuildConvertArgs(script, jobJson, previewOnly, materialsOnly);

            string shell = FindPwsh();
            var psi = new ProcessStartInfo(shell, args)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            MarkSessionStage(previewOnly ? "変換(プレビュー)" : materialsOnly ? "変換(影のみ更新)" : "変換(フル)");
            logBox.Clear();
            pipelineWarnings.Clear();
            LogPathHealthForThisRun();   // dev#134: この変換回のログにも環境要因を残す(再判定はしない)
            // dev#288 WP-UXIMPL 提案2: この実行のjobDirをAppendLog側から使えるように
            // 保存し、早期プレビュー再読込フラグをリセットする(前回実行の値を持ち越さない)。
            currentPipelineJobDir = Path.GetDirectoryName(jobJson);
            earlyPreviewLoadedThisRun = false;
            runningProc = new Process { StartInfo = psi, EnableRaisingEvents = true };
            DataReceivedEventHandler onData = delegate(object s, DataReceivedEventArgs e)
            {
                if (e.Data == null) return;
                try { BeginInvoke((Action)delegate { AppendLog(e.Data); }); }
                catch (Exception) { }
            };
            runningProc.OutputDataReceived += onData;
            runningProc.ErrorDataReceived += onData;
            string jobDir = Path.GetDirectoryName(jobJson);
            runningProc.Exited += delegate
            {
                int code = runningProc.ExitCode;
                runningProc = null;
                try
                {
                    BeginInvoke((Action)delegate { OnPipelineDone(code, jobDir, previewOnly, previewSig); });
                }
                catch (Exception) { }
            };
            runningProc.Start();
            runningProc.BeginOutputReadLine();
            runningProc.BeginErrorReadLine();
            busyBar.Style = ProgressBarStyle.Continuous;
            busyBar.Value = 0;
            UpdateButtonStates();
            statusLabel.Text = previewOnly ? T("StatusPreviewGenerating")
                : materialsOnly ? T("StatusMaterialsApplying") : T("StatusFullConverting");
        }

        // ---------------- Unityプロジェクトからの輸出(Modular Avatar等の前処理) ----------------
        // export_from_unity.ps1をバックグラウンド実行し、完了したFBXをそのまま
        // いつものアバター取り込み(SetVrm)へ渡す。UIはフリーズしない(RunPipelineと同じ非同期パターン)
        // The FBX path is also the key for the converted avatar's settings.
        // Keep in sync with export_from_unity.ps1 when -Out is omitted.
        internal static string PrefabExportFolder(string root, string prefabPath)
        {
            string path = Path.GetFullPath(prefabPath).ToUpperInvariant();
            using (var sha = SHA256.Create())
            {
                byte[] key = sha.ComputeHash(Encoding.UTF8.GetBytes(path));
                string id = BitConverter.ToString(key, 0, 8).Replace("-", "");
                return Path.Combine(root, "Prefab_" + id + "_export");
            }
        }

        void RunUnityExport(string prefabPath)
        {
            if (runningProc != null)
            {
                MessageBox.Show(T("MsgOtherProcessRunning"));
                return;
            }
            if (!File.Exists(prefabPath) || !prefabPath.ToLower().EndsWith(".prefab"))
            {
                MessageBox.Show(T("MsgSpecifyPrefabFile"));
                return;
            }
            string script = Path.Combine(appRoot, "pipeline", "cli", "export_from_unity.ps1");
            if (!File.Exists(script))
            {
                MessageBox.Show(TF("MsgExportScriptNotFoundFormat", script));
                return;
            }
            string outDir = PrefabExportFolder(workRoot, prefabPath);
            string args = string.Format(
                "-NoProfile -ExecutionPolicy Bypass -File \"{0}\" -Prefab \"{1}\" -Out \"{2}\"",
                script, prefabPath, outDir);
            string shell = FindPwsh();
            var psi = new ProcessStartInfo(shell, args)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            // 2026-07-26 LX: .prefabを選ぶのは常に「新しいアバターに取り掛かる」操作
            // (この後SetVrmが続くが、そちらはnewSession:falseでこのセッションを引き継ぐ)。
            // ここでセッションログをリセットしてから、この工程の区切りを刻む。
            sessionLog.Clear();
            MarkSessionStage("Unityエクスポート: " + Path.GetFileName(prefabPath));
            logBox.Clear();
            runningProc = new Process { StartInfo = psi, EnableRaisingEvents = true };
            DataReceivedEventHandler onData = delegate(object s, DataReceivedEventArgs e)
            {
                if (e.Data == null) return;
                try { BeginInvoke((Action)delegate { AppendLog(e.Data); }); }
                catch (Exception) { }
            };
            runningProc.OutputDataReceived += onData;
            runningProc.ErrorDataReceived += onData;
            runningProc.Exited += delegate
            {
                int code = runningProc.ExitCode;
                runningProc = null;
                try { BeginInvoke((Action)delegate { OnUnityExportDone(code, outDir); }); }
                catch (Exception) { }
            };
            runningProc.Start();
            runningProc.BeginOutputReadLine();
            runningProc.BeginErrorReadLine();
            // 実進捗マーカーが無い工程(Unity起動〜インポート〜ベイク〜輸出)なのでマーキー表示にする
            busyBar.Style = ProgressBarStyle.Marquee;
            busyBar.MarqueeAnimationSpeed = 30;
            UpdateButtonStates();
            statusLabel.Text = T("StatusUnityExporting");
        }

        void OnUnityExportDone(int code, string outDir)
        {
            busyBar.Style = ProgressBarStyle.Continuous;
            UpdateButtonStates();
            // 2026-07-26 LX: Unity側が書く unity_export.log(数百KB、画面には出ない)は
            // サニタイズ除去記録・バインド行列不一致等、成功しても結果がおかしい系の
            // 不具合(例: 帽子が原点に落ちる)の手がかりを持っていることがある。
            // 丸ごとは大きすぎて貼れないので、要点だけをセッションログへ橋渡しする
            // (成否に関わらず。失敗時にも診断の手がかりになりうるため)。
            sessionLog.Append("\r\n").Append(
                ExtractUnityExportLogHighlights(Path.Combine(outDir, "unity_export.log")));
            if (code != 0)
            {
                statusLabel.Text = T("StatusUnityExportFailed");
                MessageBox.Show(T("MsgUnityExportErrorBody"), T("TitleUnityExportError"));
                return;
            }
            // 輸出フォルダから統合FBXを探して、そのままいつものアバター取り込みへ渡す
            string fbx = null;
            if (Directory.Exists(outDir))
            {
                var fbxFiles = Directory.GetFiles(outDir, "*.fbx");
                if (fbxFiles.Length > 0) fbx = fbxFiles[0];
            }
            if (fbx == null)
            {
                statusLabel.Text = T("StatusUnityExportNoFbx");
                MessageBox.Show(TF("MsgUnityExportNoFbxFormat", outDir), T("TitleUnityExport"));
                return;
            }
            statusLabel.Text = T("StatusUnityExportDone");
            // newSession:false — Unity輸出の続きなので、直前に積んだセッションログ
            // (輸出の記録+unity_export.logの要点)を消さずに、この後の変換工程も
            // 同じセッションログへ積み増していく
            SetVrm(fbx, false);
        }

        string FindPwsh()
        {
            // PATHからpwshを探す(Store版はProgram Files\PowerShell\7に居ない)。
            // 見つからなければWindows PowerShell 5.1(convert.ps1は5.1互換で書く)
            string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string dir in pathEnv.Split(';'))
            {
                try
                {
                    string cand = Path.Combine(dir.Trim(), "pwsh.exe");
                    if (File.Exists(cand)) return cand;
                }
                catch (Exception) { }
            }
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pwsh = Path.Combine(pf, "PowerShell", "7", "pwsh.exe");
            if (File.Exists(pwsh)) return pwsh;
            return "powershell.exe";
        }

        // 2026-07-26 LX追加: unity_export.log(Unity自体が -logFile で書く生ログ。
        // 実測20〜30万文字級)から、診断に効く行だけを抜き出す。
        // 全部拾うと大きすぎて貼れなくなるので、次の2種類だけに絞る:
        //   - "D2P:" で始まる行 … このツール自身がUnity側で仕込んでいる意図的な
        //     診断出力(サニタイズ除去記録、バインド行列不一致の警告、
        //     ブレンドシェイプ焼き込み件数等)。全て unity\DiveToPalworldExporter.cs の
        //     Debug.Log/Debug.LogWarning由来で、ノイズではなく狙って出している行。
        //   - 例外の安全網("Exception:" "error CS" "UnityException") …
        //     手元のサンプルでは未発生だが、今後Unity側が本当にクラッシュした場合の保険。
        // 除外(意図的): Unityのライセンス確認が出す"[Licensing::Client] Error"や
        // シャットダウン時の"abort_threads: Failed aborting"は、work\配下の
        // 実ログ30件全てで例外なく出現するヘッドレス起動の定型ノイズと確認済みで
        // (grep実測)、"D2P:"接頭辞を持たないため自然に除外される。
        // 参考: pipeline\cli\convert.ps1 の Write-UnityExportSanitizeHint が
        // 同じ発想(サニタイズ行だけをgrepして橋渡し)を先にやっていた。
        // ここではその対象をD2P:診断行全般+例外の安全網へ広げた。
        static readonly Regex UnityLogHighlightPattern =
            new Regex("D2P:|Exception:|error CS\\d|UnityException");

        // 2026-07-26 LX追加(大崎商会PC実機で発覚した不具合の修正): Unityプロセスが
        // 終了した直後でも、OSやウイルス対策ソフトがログファイルのハンドルを
        // 一瞬掴んだままのことがあり、File.ReadAllLines(既定の共有モード=FileShare.Read、
        // つまり他プロセスの書き込みロックを許容しない)がIOExceptionで失敗していた
        // (実機エラー: "別のプロセスで使用されているため、プロセスはファイル
        // '...\unity_export.log' にアクセスできません。")。
        // FileShare.ReadWriteで開き直し(他プロセスの読み書きロックを許容する)、
        // それでも一瞬の競合で失敗する場合に備えて短い間隔で数回だけリトライする。
        // ここはUIスレッド(BeginInvoke経由)から呼ばれるが、合計待ち時間は最大でも
        // 900ms程度(Unity輸出自体は数十秒〜かかる工程の直後の一度きりの遅延なので、
        // 体感への影響は無視できる)
        static string[] ReadAllLinesShared(string path)
        {
            int[] retryDelaysMs = { 0, 300, 600 };
            Exception last = null;
            foreach (int delay in retryDelaysMs)
            {
                if (delay > 0) System.Threading.Thread.Sleep(delay);
                try
                {
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var sr = new StreamReader(fs, Encoding.UTF8))
                    {
                        var list = new List<string>();
                        string line;
                        while ((line = sr.ReadLine()) != null) list.Add(line);
                        return list.ToArray();
                    }
                }
                catch (IOException ex) { last = ex; }
            }
            throw last;
        }

        string ExtractUnityExportLogHighlights(string logPath)
        {
            var sb = new StringBuilder();
            if (!File.Exists(logPath))
            {
                sb.Append("--- Unityエクスポートログ(unity_export.log)は見つかりませんでした: ")
                  .Append(logPath).Append(" ---\r\n");
                return sb.ToString();
            }
            string[] lines;
            try { lines = ReadAllLinesShared(logPath); }
            catch (Exception ex)
            {
                sb.Append("--- Unityエクスポートログの読み込みに失敗しました: ").Append(ex.Message).Append(" ---\r\n");
                return sb.ToString();
            }
            var hits = new List<string>();
            foreach (string l in lines)
            {
                if (UnityLogHighlightPattern.IsMatch(l)) hits.Add(l);
            }
            sb.Append("--- Unityエクスポートログの要点(全").Append(lines.Length).Append("行中")
              .Append(hits.Count).Append("行を抽出。全文はここ: ").Append(logPath).Append(") ---\r\n");
            if (hits.Count == 0)
            {
                sb.Append("(D2P:診断行・例外らしき行は見つかりませんでした)\r\n");
            }
            else
            {
                foreach (string h in hits) sb.Append(h).Append("\r\n");
            }
            sb.Append("--- 要点ここまで ---\r\n");
            return sb.ToString();
        }

        static readonly Regex AnsiEscape = new Regex("\x1b\\[[0-9;]*[A-Za-z]");
        static readonly Regex ProgressMark = new Regex("##PROGRESS## (\\d+) (.*)");
        // 2026-07-26追加: convert_noue.py が出す「ビルドは通ったが見た目が
        // 崩れる可能性がある」警告(UVタイル境界をまたぐ面の除外等)。
        // ログ欄にも通常どおり残しつつ、内容はpipelineWarningsへ集めて
        // OnPipelineDone完了時のダイアログでも明示提示する(ログ欄だけでは
        // スクロールに埋もれて見落とされるため)。
        static readonly Regex AvatarWarnMark = new Regex("##AVATAR_WARNING## (.*)");

        void AppendLog(string line)
        {
            // 保険: Blender/UE等が吐くANSIカラーコードを剥がしてから表示する
            string clean = AnsiEscape.Replace(line, "");
            // 進捗マーカーはバーとステータスに反映(ログ欄には出さない)
            var pm = ProgressMark.Match(clean);
            if (pm.Success)
            {
                int pct;
                if (int.TryParse(pm.Groups[1].Value, out pct) && runningProc != null)
                {
                    busyBar.Value = Math.Max(0, Math.Min(100, pct));
                    // dev#304裁定A: 進捗ラベルは多言語化の対象内。辞書(Strings.ProgressLabels/
                    // ProgressLabelTemplates)にあれば翻訳、無ければ原文表示(フォールバック)
                    statusLabel.Text = Strings.TranslateProgressLabel(pm.Groups[2].Value.Trim())
                        + "... (" + pct + "%)";
                    // dev#288 WP-UXIMPL 提案2: Phase1完了(39%到達)時点でプレビュー画像は
                    // 既に生成済み(gender並列ブロックのrender_preview.py実行が担当)。
                    // OnPipelineDone(全工程完了後)を待たずここで1回だけ再読込することで、
                    // 「設定変更後に直接フル変換」した場合の新プレビュー反映が30〜59秒早まる。
                    // 失敗してもフル変換本体には一切影響させない(try/catchで握り、
                    // 画面には出さずセッションログにだけ残す=「静かにログのみ」)。
                    if (pct >= 39 && !earlyPreviewLoadedThisRun
                        && !string.IsNullOrEmpty(currentPipelineJobDir))
                    {
                        earlyPreviewLoadedThisRun = true;
                        try { LoadPreviews(currentPipelineJobDir); }
                        catch (Exception ex)
                        {
                            sessionLog.Append("[preview-early] LoadPreviews failed at pct=")
                                .Append(pct).Append(": ").Append(ex.Message).Append("\r\n");
                        }
                    }
                }
                return;
            }
            var wm = AvatarWarnMark.Match(clean);
            if (wm.Success)
            {
                pipelineWarnings.Add(wm.Groups[1].Value.Trim());
            }
            logBox.AppendText(clean + "\r\n");
            // 2026-07-26 LX: 画面表示(logBox)と同じ内容をセッション全体ログにも残す。
            // logBoxは工程が変わるとClear()されるが、sessionLogはされない。
            sessionLog.Append(clean).Append("\r\n");
        }

        // 2026-07-26 LX追加: 新しい工程(Unity輸出/変換)を始める時にセッションログへ
        // 区切りを刻む。logBoxはこの直後にClear()されて画面には最新工程だけが出るが、
        // sessionLogは消えないので、コピー時にどの工程がどこで始まったか分かる。
        void MarkSessionStage(string stageLabel)
        {
            sessionLog.Append("\r\n=== ").Append(stageLabel).Append(" (")
                .Append(DateTime.Now.ToString("HH:mm:ss")).Append(") ===\r\n");
        }

        void OnPipelineDone(int code, string jobDir, bool previewOnly, string previewSig)
        {
            UpdateButtonStates();
            if (code != 0)
            {
                statusLabel.Text = T("StatusFailedOrCancelled");
                return;
            }
            bool current = !previewOnly || SavePreviewSig(previewSig);
            if (current) LoadPreviews(jobDir);
            // 2026-07-26追加: ##AVATAR_WARNING## を拾っていたら、ログ欄だけに
            // 頼らずここで必ず1回ダイアログ提示する(見た目崩れの可能性がある、
            // という重要な注意なので完了メッセージに埋もれさせない)
            if (pipelineWarnings.Count > 0)
            {
                MessageBox.Show(
                    TF("MsgConvertDoneWithWarningsFormat", string.Join("\n\n", pipelineWarnings.ToArray())),
                    T("TitleConvertDoneWithWarnings"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            if (previewOnly)
            {
                UpdateButtonStates();  // フル変換ボタンがここで解禁される
                if (!current)
                {
                    statusLabel.Text = T("StatusPreviewStale");
                    return;
                }
                statusLabel.Text = T("StatusPreviewDone");
                if (!silentPreview)
                    MessageBox.Show(T("MsgPreviewDoneBody"), T("TitlePreviewDone"));
            }
            else
            {
                statusLabel.Text = T("StatusConvertDone");
                RefreshPakList();
                // 完成したMODは行選択して場所を示すだけにする。
                // 適用対象のチェックは自動で入れず、Palworld側の状態も変更しない。
                string avatar = Path.GetFileName(jobDir);
                foreach (ListViewItem item in pakList.Items)
                {
                    if (item.SubItems[0].Text == avatar)
                    {
                        item.Selected = true;
                        item.EnsureVisible();
                        break;
                    }
                }
                UpdateButtonStates();
                MessageBox.Show(T("MsgConvertDoneBody"), T("TitleConvertDone"));
            }
        }

        void LoadPreviews(string jobDir)
        {
            string front = Path.Combine(jobDir, "converted", "preview_male_stand.png");
            string side = Path.Combine(jobDir, "converted", "preview_male_stand_side.png");
            if (File.Exists(front)) previewFront.Image = LoadImageNoLock(front);
            if (File.Exists(side)) previewSide.Image = LoadImageNoLock(side);
        }

        Image LoadImageNoLock(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read))
            {
                return Image.FromStream(fs);
            }
        }

        // ---------------- MOD一覧と適用/解除/削除 ----------------

        // WP16(公開issue #8): Palworldが既定のCドライブ以外にインストールされて
        // いる環境で、Mod適用(このPaksDir()系列)は元々ダイアログで救済できていたが、
        // バニラ抽出(pipeline\py側のpaths.palworld_pak)には配線されておらず、
        // 変換前の時点で失敗していた。ここでは「フォルダが見つかった」だけで
        // 満足せず、Pal-Windows.pak本体の実在まで確認する(フォルダはあるが
        // pakが無い=未解決 扱い。移動済み/アンインストール後の残骸フォルダに
        // 誤って乗る事故を防ぐ)。自動探索はpipeline\py\palworld_locate.pyと
        // 同じ方針(レジストリ→Steamのlibraryfolders.vdf→既定パス)。
        // 実装は言語が違うため別コードだが、探索順序・pak実在確認という
        // 考え方を1本に揃えてある(二重実装を増やさない)。
        const string PalWindowsPakName = "Pal-Windows.pak";

        static bool PaksDirHasPak(string dir)
        {
            return !string.IsNullOrEmpty(dir) && Directory.Exists(dir)
                && File.Exists(Path.Combine(dir, PalWindowsPakName));
        }

        static List<string> DistinctPreserveOrder(IEnumerable<string> items)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var outp = new List<string>();
            foreach (string it in items)
            {
                if (string.IsNullOrEmpty(it)) continue;
                string norm = it.TrimEnd('\\', '/');
                if (seen.Add(norm.ToLowerInvariant())) outp.Add(norm);
            }
            return outp;
        }

        // Steamのインストールルート候補(レジストリ優先、既定パスは最後の保険)
        static List<string> SteamRootCandidates()
        {
            var roots = new List<string>();
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    if (key != null)
                    {
                        object v = key.GetValue("SteamPath") ?? key.GetValue("InstallPath");
                        if (v != null) roots.Add(v.ToString());
                    }
                }
            }
            catch (Exception) { }
            try
            {
                using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam"))
                {
                    if (key != null)
                    {
                        object v = key.GetValue("InstallPath");
                        if (v != null) roots.Add(v.ToString());
                    }
                }
            }
            catch (Exception) { }
            roots.Add(@"C:\Program Files (x86)\Steam");
            roots.Add(@"C:\Program Files\Steam");
            return DistinctPreserveOrder(roots);
        }

        // steamRoot配下のlibraryfolders.vdfから登録済み全ライブラリの"path"を集める
        // (steamRoot自身も1ライブラリとして含める)。KeyValues完全パーサは持たず、
        // "path"の値を正規表現で拾うだけ(実在確認はファイルシステム側でやる設計)。
        static List<string> SteamLibraryRoots(string steamRoot)
        {
            var libs = new List<string>();
            if (string.IsNullOrEmpty(steamRoot)) return libs;
            libs.Add(steamRoot);
            string vdf = Path.Combine(steamRoot, @"steamapps\libraryfolders.vdf");
            if (File.Exists(vdf))
            {
                try
                {
                    string text = File.ReadAllText(vdf);
                    foreach (Match m in Regex.Matches(text, "\"path\"\\s*\"([^\"]*)\""))
                    {
                        string p = m.Groups[1].Value.Replace("\\\\", "\\");
                        if (p.Length > 0) libs.Add(p);
                    }
                }
                catch (Exception) { }
            }
            return DistinctPreserveOrder(libs);
        }

        // 自動探索(ダイアログなし)。見つからなければnull
        static string AutoDiscoverPaksDir()
        {
            foreach (string steamRoot in SteamRootCandidates())
            {
                foreach (string lib in SteamLibraryRoots(steamRoot))
                {
                    string paks = Path.Combine(lib, @"steamapps\common\Palworld\Pal\Content\Paks");
                    if (PaksDirHasPak(paks)) return paks;
                }
            }
            return null;
        }

        string PaksDir()
        {
            if (PaksDirHasPak(paksDirCache)) return paksDirCache;
            string saved = Path.Combine(appRoot, "settings_paksdir.txt");
            if (File.Exists(saved))
            {
                string p = File.ReadAllText(saved).Trim();
                if (PaksDirHasPak(p)) { paksDirCache = p; return p; }
            }
            string auto = AutoDiscoverPaksDir();
            if (auto != null)
            {
                File.WriteAllText(saved, auto);
                paksDirCache = auto;
                return auto;
            }
            // 自動探索でも見つからない場合のみダイアログ(WP16: pakが無いフォルダを
            // 選んだ場合は理由を伝えて再度ダイアログを出す。無言で受理しない)
            while (true)
            {
                using (var dlg = new FolderBrowserDialog
                {
                    Description = T("DlgDescPaksFolder")
                })
                {
                    if (dlg.ShowDialog() != DialogResult.OK) return null;
                    if (PaksDirHasPak(dlg.SelectedPath))
                    {
                        File.WriteAllText(saved, dlg.SelectedPath);
                        paksDirCache = dlg.SelectedPath;
                        return paksDirCache;
                    }
                    MessageBox.Show(this,
                        TF("MsgPaksNotFoundFormat", PalWindowsPakName, dlg.SelectedPath),
                        T("TitlePalworldNotFound"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        bool IsGameRunning()
        {
            return Process.GetProcessesByName("Palworld-Win64-Shipping").Length > 0;
        }

        // ---------------- 対応パルワールドバージョンの確認 ----------------
        // パルワールド本体が更新されると、バニラ資産の構造が変わって変換が壊れうる。
        // 検証済みのバージョンを覚えておき、違っていたら**警告する**(ブロックはしない。
        // 動くかもしれないのでユーザーが続行を選べること)。
        //
        // 何を見てバージョンを判定するか(2026-07-25 実測で選定):
        //   ① Steam の appmanifest_1623730.acf の buildid — 単調増加でビルドを一意に特定できる。
        //      本命。<Paks>\..\..\..\..\appmanifest_1623730.acf に位置する
        //   ② Pal-Windows.pak のサイズ — Steam以外/移動済みインストールでも効く保険。
        //      パイプライン側も live_template のキャッシュ判定にこの値を使っている
        // 採らなかったもの: Palworld-Win64-Shipping.exe のバージョン情報は
        //   FileVersion が空で、取れるのは UE エンジンの 5.1.1.0 だけ。ゲーム版数と無関係で使えない。
        // work\<avatar>\vanilla\version.txt は**我々の抽出器のスキーマ版数**(extract_vanilla.py の
        //   VANILLA_VERSION)であって、パルワールドのバージョンではない。流用不可。
        //
        // 単一の「検証済みバージョン」定数を
        // ハードコードする旧方式は、パルワールドが更新されるたび**必ず**擬陽性警告を
        // 出す構造的欠陥だった(dev#87実測: v1.0.2でv1.0.1検証済みの警告が出るが、
        // 実際は変換が消費する材料は完全不変=無害)。新方式は2階層:
        //   1) 既知版番号リスト(known_versions、buildid+pakサイズの組)を1件constでなく
        //      pipeline\py\known_good_palworld.json(同梱データ、複数件持てる)
        //      から作る。判定ロジック本体は PalworldCompat(このファイル末尾の独立
        //      静的クラス、--check-palworld-compat で単体試験可能)に切り出した。
        //   2) 1)が未知でも、抽出物マニフェスト(vanilla_manifest.json の combined_hash、
        //      pipeline\py\extract_vanilla.py dev#91)が既知良好と一致すれば警告しない
        //      (版番号ではなく「変換が実際に消費する材料」で互換を自己判定する)。
        // 判定に使うデータの型・マージ・評価ロジックは PalworldCompat 参照。

        // dev#98/#103: 与えられたPaksフォルダ内の、自分自身(InstallName/レガシー名)と
        // バニラ本体(Pal-Windows.pak)を除いた他の.pak件数を返す。判定不能
        // (フォルダ不明/未存在)ならnullを返す。dev#103裁定「診断ログにファイル名を
        // そのまま列挙してよいか」への答えが伏字化(拡張子と件数のみ)だったため、
        // ファイル名は一切保持しない(rd_98 PROPOSAL.mdのOtherPakSummaryLine案は
        // 名前列挙前提だったため不採用)。純粋関数(instance状態・PaksDirQuiet()の
        // 自動探索に依存しない)にしてあるのは、--check-other-pak隠しCLI(下記)から
        // 実機のPalworld設置状況に左右されず単体試験できるようにするため
        // (既存の--check-i18n/--check-palworld-compatと同じ動機)
        static int? CountOtherPaks(string paksDir)
        {
            if (paksDir == null || !Directory.Exists(paksDir)) return null;
            var exclude = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                InstallName, PalWindowsPakName
            };
            foreach (var legacy in LegacyInstallNames) exclude.Add(legacy);
            try
            {
                int count = 0;
                foreach (string f in Directory.GetFiles(paksDir, "*.pak"))
                {
                    if (!exclude.Contains(Path.GetFileName(f))) count++;
                }
                return count;
            }
            catch (Exception) { return null; }
        }

        // 診断ログ用の1行。ファイル名は出さない(dev#103裁定どおり伏字化)。
        static string SummarizeOtherPaks(int? n)
        {
            if (n == null) return "other_paks: unknown (paks dir not found)";
            if (n.Value == 0) return "other_paks: none";
            return "other_paks: " + n.Value + " (.pak)";
        }

        int? OtherPakCount()
        {
            return CountOtherPaks(PaksDirQuiet());
        }

        string OtherPakSummaryLine()
        {
            return SummarizeOtherPaks(OtherPakCount());
        }

        // dev#103(裁定2026-07-29「他MOD共存は一切対応しない/検出した時点でNG」): 起動時に
        // 他の.pakを検出したら警告のみ表示する(変換のブロックまでは裁定されていないため
        // ブロックしない)。CheckPalworldVersionOnce()と同じくディスクI/Oを起動直後の
        // UIスレッドで固めないよう、専用バックグラウンドスレッドに乗せる
        void CheckOtherModsOnce()
        {
            var thread = new System.Threading.Thread(delegate ()
            {
                int? n;
                try { n = OtherPakCount(); }
                catch (Exception) { return; }
                if (n == null || n.Value == 0) return;
                int count = n.Value;
                PostToUi(delegate
                {
                    AppendLog("Warning: " + count + " other .pak file(s) detected in the Paks folder "
                        + "— running Uchinoko for Palworld alongside other mods is not supported");
                    MessageBox.Show(this,
                        TF("MsgOtherModsDetectedFormat", count.ToString(CultureInfo.InvariantCulture)),
                        T("TitleOtherModsDetected"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                });
            });
            thread.IsBackground = true;
            thread.Name = "OtherModsCheck";
            thread.Start();
        }

        // ---------------- dev#134: インストール/作業先パスの自動健全性チェック ----------------
        // rd_125第14案(GUI内「自己診断」ボタン)は2026-07-29ぱん裁定でボタン案を却下、
        // 「自動で診断して、エラーで出すなり自己修正」する方針へ転換された(dev#134コメント
        // 参照)。他の診断要素(Blender検出=EnsureBlenderReadyOnStartup、Palworld版判定=
        // CheckPalworldVersionOnce/PalworldCompat、他MOD検出=CheckOtherModsOnce)は既に
        // 「起動時自動実行+AppendLogでセッションログに残る+必要なら警告」を満たしている
        // ため、ここで重複させて二重警告にはしない。新設するのはこれまで無かった
        // 「インストール/作業先パスの健全性」(非ASCII/UNC/OneDrive配下/パス長)だけ:
        // pipeline\cli\convert.ps1のGet-PathFacts(失敗直後の診断用に既存)と同じ観点を
        // 事前チェックへ転用したもの(BuildPathFacts/PathHealthProblem/PathHealthLine、
        // ファイル末尾寄りに配置。単体表は--check-path-health隠しCLI参照)。
        //
        // ぱん裁定の3分類:
        //   (a) 自己修正可能→黙って修正: パス自体は自動移動できないため該当なし
        //   (b) ユーザー操作が要る→次アクション付き警告: リスクありと判定した時、
        //       既存のCause/Actionペア方式(ShowApplyFailure/MsgApplyFailureBodyFormatと
        //       同じ型)でMessageBoxとAppendLogの両方に出す
        //   (c) 正常→ログに構造を残すのみ: 健全な時はAppendLogに1行だけ残す(無言の
        //       打ち切りにしない。CLAUDE.md「成功時にも構造が残らないと診断できない」)
        //
        // 起動時(Shown)に1回判定・警告し、さらに変換開始のたび(RunPipeline)にも同じ
        // 事実をログへ再掲する(LogPathHealthForThisRun)。appRoot/workRootの位置は
        // アプリ起動中に変わらないため再判定はしない(判定済みの結果を再掲するだけ)。
        // 再掲する理由は、問い合わせ時に「その変換回のログ」だけを見ても環境要因が
        // 追えるようにするため(CLAUDE.mdの「成功したのに結果が変」系の問い合わせ実例で、
        // 実行毎のログに環境要因が残っていることが決め手になった教訓を踏まえる)。
        // dev#298: workRoot決定(自動→フォールバック→ログの三点セット)の結果を1行に
        // まとめる。フォールバックが起きた/起きなかったに関わらず必ず出す
        // (「成功時にも構造が残らないと診断できない」CLAUDE.md方針)。
        string WorkRootResolutionLine()
        {
            if (!workRootUsedFallback && !workRootFailed)
                return "work_root: " + workRoot + " (install location, writable)";
            if (workRootUsedFallback)
                return "work_root: " + workRoot + " (fallback to a user-writable location; "
                    + "install location \"" + workRootPrimaryPath + "\" is not writable: "
                    + workRootPrimaryError + ")";
            return "work_root: " + workRoot + " [!] neither the install location (\""
                + workRootPrimaryPath + "\": " + workRootPrimaryError + ") nor the fallback (\""
                + workRootFallbackPath + "\": " + workRootFallbackError + ") is writable";
        }

        void CheckPathHealthOnStartup()
        {
            PathHealthFacts install, work;
            ComputePathHealthFacts(out install, out work);

            AppendLog(PathHealthLine(install));
            AppendLog(PathHealthLine(work));
            AppendLog(WorkRootResolutionLine());

            // dev#298: 主系・フォールバック先ともに書き込み不可(稀)は、他のパス健全性
            // 警告とは別枠の明確なエラーとして案内する(自動修復のしようがない、
            // ユーザー操作が必須のケースのため)。変換系ボタンはUpdateButtonStatesが
            // workRootFailedを見て無効化する。
            if (workRootFailed)
            {
                AppendLog("[!] " + T("TitleWorkRootUnwritable"));
                MessageBox.Show(this,
                    TF("MsgWorkRootUnwritableFormat", workRootPrimaryPath, workRootFallbackPath),
                    T("TitleWorkRootUnwritable"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            if (!PathHealthProblem(install) && !PathHealthProblem(work)) return;

            var bullets = new List<string>();
            if (PathHealthHasTooLong(install) || PathHealthHasTooLong(work))
                bullets.Add("- " + T("CausePathTooLong") + " / " + T("ActionPathTooLong"));
            if (install.Unc || work.Unc)
                bullets.Add("- " + T("CausePathUnc") + " / " + T("ActionPathUnc"));
            if (install.UnderOneDrive || work.UnderOneDrive)
                bullets.Add("- " + T("CausePathOneDrive") + " / " + T("ActionPathOneDrive"));

            string detail = PathHealthLine(install) + "\n" + PathHealthLine(work);
            AppendLog("[!] " + T("TitlePathHealthWarning") + ": " + string.Join(" / ", bullets.ToArray()));
            MessageBox.Show(this,
                TF("MsgPathHealthRiskFormat", string.Join("\n", bullets.ToArray()), detail),
                T("TitlePathHealthWarning"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        // 変換開始のたびに呼ぶ(RunPipeline冒頭)。事実は起動時から変わらないため
        // 再判定はせず、その変換回のログにも環境要因が残るように再掲するだけ
        // (ポップアップは起動時の1回のみ。ここでは出さない)。
        void LogPathHealthForThisRun()
        {
            PathHealthFacts install, work;
            ComputePathHealthFacts(out install, out work);
            AppendLog(PathHealthLine(install));
            AppendLog(PathHealthLine(work));
            AppendLog(WorkRootResolutionLine());
        }

        void ComputePathHealthFacts(out PathHealthFacts install, out PathHealthFacts work)
        {
            string oneDrive = null;
            try { oneDrive = Environment.GetEnvironmentVariable("OneDrive"); }
            catch (Exception) { }
            install = BuildPathFacts("install", appRoot, oneDrive);
            work = BuildPathFacts("work", workRoot, oneDrive);
        }

        // ダイアログを出さずに Paks フォルダを探す(起動時の確認でユーザーに問わないため)
        string PaksDirQuiet()
        {
            if (PaksDirHasPak(paksDirCache)) return paksDirCache;
            try
            {
                string saved = Path.Combine(appRoot, "settings_paksdir.txt");
                if (File.Exists(saved))
                {
                    string p = File.ReadAllText(saved).Trim();
                    if (PaksDirHasPak(p)) return p;
                }
            }
            catch (Exception) { }
            return AutoDiscoverPaksDir();
        }

        static string ReadSteamBuildId(string paks)
        {
            // <...>\steamapps\common\Palworld\Pal\Content\Paks → <...>\steamapps
            try
            {
                var d = new DirectoryInfo(paks);
                for (int i = 0; i < 5 && d != null; i++) d = d.Parent;   // Content, Pal, Palworld, common, steamapps
                if (d == null) return null;
                string acf = Path.Combine(d.FullName, "appmanifest_1623730.acf");
                if (!File.Exists(acf)) return null;
                foreach (string line in File.ReadAllLines(acf))
                {
                    // 	"buildid"		"24181527"
                    int k = line.IndexOf("\"buildid\"", StringComparison.OrdinalIgnoreCase);
                    if (k < 0) continue;
                    var parts = line.Substring(k + 9).Split(new[] { '"' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (string p in parts)
                    {
                        string s = p.Trim();
                        if (s.Length == 0) continue;
                        bool digits = true;
                        foreach (char c in s) if (!char.IsDigit(c)) { digits = false; break; }
                        if (digits) return s;
                    }
                }
            }
            catch (Exception) { }
            return null;
        }

        string KnownGoodBundledPath()
        {
            return Path.Combine(appRoot, "pipeline", "py", "known_good_palworld.json");
        }

        // convert_noue.py _warm_job()が使うjob_dir固定名("_warm_dummy")と、
        // extract_vanilla._sync_job_local_copy()がそのままコピーする既定ファイル名
        // (vanilla_manifest.json)に合わせた固定パス。Python側のfingerprintハッシュ
        // (build_fingerprint()、pak mtime等machine依存値込み)をC#側で1バイトも
        // 違わず再現する必要をなくすための選択(既存機構の再利用、入口で正規化の原則。
        // 詳細はpipeline\py\extract_vanilla.pyのU54 WP-Bコメント参照)。
        string PalworldManifestBreadcrumbPath()
        {
            return Path.Combine(workRoot, "_warm_dummy", "vanilla", "vanilla_manifest.json");
        }

        KnownGoodPalworld LoadKnownGood()
        {
            string bundled = "";
            try { bundled = File.ReadAllText(KnownGoodBundledPath(), Encoding.UTF8); }
            catch (Exception) { }   // 同梱データが読めない(パッケージング事故)= 空リストのまま。
                                    // 空でも動作は変わらない(常に「既知一致なし」寄りに倒れるだけ)
            return PalworldCompat.MergeKnownGood(bundled);
        }

        PalworldDetection DetectPalworldVersion()
        {
            var det = new PalworldDetection();
            string paks = PaksDirQuiet();
            if (paks == null) return det;   // 場所が判らない = 判定不能。従来どおり黙って動く
            det.Detected = true;
            det.BuildId = ReadSteamBuildId(paks);
            try
            {
                string pak = Path.Combine(paks, "Pal-Windows.pak");
                if (File.Exists(pak))
                {
                    var info = new FileInfo(pak);
                    det.PakSize = info.Length;
                    det.PakFileTime = info.LastWriteTimeUtc.ToFileTimeUtc().ToString(CultureInfo.InvariantCulture);
                }
            }
            catch (Exception) { }
            return det;
        }

        string ReadManifestCombinedHash(PalworldDetection det)
        {
            try
            {
                string path = PalworldManifestBreadcrumbPath();
                if (!File.Exists(path)) return null;
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrEmpty(det.PakFileTime) || det.PakSize <= 0 || JsonNum(json, "pak_size", -1) != det.PakSize ||
                    JsonStr(json, "pak_filetime") != det.PakFileTime) return null;
                return JsonStr(json, "combined_hash");
            }
            catch (Exception) { return null; }
        }

        /// <summary>今この瞬間の状態から判定する(待たない、I/O一式込み)。
        /// BuildDiagnosticsText()のログ行と、CheckPalworldVersionOnce()の判定の
        /// どちらからも呼ぶ共通経路(1箇所にまとめることで両者の判定基準を必ず一致させる)。</summary>
        PalworldCompatStatus EvaluateCompatNow(out KnownGoodPalworld known)
        {
            known = LoadKnownGood();
            var det = DetectPalworldVersion();
            string manifestHash = ReadManifestCombinedHash(det);
            return PalworldCompat.Evaluate(known, det, manifestHash);
        }

        // 起動時に呼ばれる。acfの読み取りや40GBのpakへのアクセスはディスク次第で
        // 待たされる(ゲームがHDDや外付けにある環境では体感できる)ので、
        // 判定はバックグラウンドで行い、警告が要る時だけUIスレッドで出す。
        //
        // dev#91追記: 版番号が既知と不一致でも、抽出物マニフェスト
        // (vanilla_manifest.json)が既知良好と一致すれば警告しない。しかしmanifestは
        // 起動直後に自動で走るwarm-cache(WarmSharedCacheOnStartup、冷抽出で実測
        // 数十秒〜74秒程度)が完了しないと手に入らない。**アプリの起動自体は
        // 一切ブロックしない**(このメソッドは元々ThreadPool経由の別スレッド実行
        // だったが、最大5分ブロックしうる待ちをThreadPoolに乗せるとプール枯渇の
        // リスクがあるため、専用のバックグラウンドThreadへ切り替えた)。
        // 待った上でも駄目なら従来どおり警告する(Blender未セットアップ等で
        // warm-cacheが動けない場合の出口でもある)。
        void CheckPalworldVersionOnce()
        {
            var thread = new System.Threading.Thread(delegate ()
            {
                KnownGoodPalworld known;
                PalworldCompatStatus st;
                try { st = EvaluateCompatNow(out known); }
                catch (Exception) { return; }    // 確認に失敗しても本体の動作は一切変えない
                if (!st.Detected || !st.ShouldWarn) return;

                if (!st.ManifestAvailable)
                {
                    const int pollIntervalMs = 3000;
                    const int timeoutMs = 5 * 60 * 1000;   // 5分(冷抽出の実測に十分な余裕)
                    int waited = 0;
                    while (waited < timeoutMs)
                    {
                        System.Threading.Thread.Sleep(pollIntervalMs);
                        waited += pollIntervalMs;
                        try { st = EvaluateCompatNow(out known); }
                        catch (Exception) { break; }
                        if (!st.ShouldWarn || st.ManifestAvailable) break;
                    }
                }
                if (!st.ShouldWarn) return;

                PostToUi(delegate
                {
                    AppendLog("Warning: the detected Palworld version differs from the verified "
                        + "version (" + PalworldCompat.FormatDetected(st) + ", supported: "
                        + PalworldCompat.FormatSupported(known) + ") — you can continue");
                    MessageBox.Show(this,
                        TF("MsgPalworldVersionMismatchFormat",
                            PalworldCompat.FormatSupported(known), PalworldCompat.FormatDetected(st)),
                        T("TitlePalworldVersionCheck"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                });
            });
            thread.IsBackground = true;
            thread.Name = "PalworldCompatCheck";
            thread.Start();
        }
        // 照合はバックグラウンドで走るので、その最中にユーザーが「Palworldに適用」
        // (上書きコピー)や「MODを解除」(削除)を押すことがある。共有指定を緩めて
        // おかないと、そちらが「他のプロセスが使用中」で失敗してしまう。
        // 読んでいる途中で差し替えられた場合の結果は世代番号(appliedStatusGen)で
        // 捨てられるため、誤った表示は残らない
        string Sha1File(string path)
        {
            using (var sha = System.Security.Cryptography.SHA1.Create())
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                                           FileShare.ReadWrite | FileShare.Delete))
            {
                return BitConverter.ToString(sha.ComputeHash(fs));
            }
        }

        List<string[]> BuiltPaks()  // {path, avatarName}
        {
            var result = new List<string[]>();
            if (!Directory.Exists(workRoot)) return result;
            foreach (string jobDir in Directory.GetDirectories(workRoot))
            {
                string buildDir = Path.Combine(jobDir, "build");
                if (!Directory.Exists(buildDir)) continue;
                foreach (string pak in Directory.GetFiles(buildDir, "*_PlayerSwap_P.pak"))
                    result.Add(new string[] { pak, Path.GetFileName(jobDir) });
            }
            return result;
        }

        // A display order only. The checked state and the install ledger have their own files.
        static readonly string[] PakColumnKeys = { "ColAvatar", "ColTargets", "ColFile", "ColSize", "ColCreatedAt" };
        int pakSortColumn = -1;
        bool pakDescending;
        ListViewItem draggedPak;
        readonly Panel dropLine = new Panel { Height = 2, BackColor = SystemColors.Highlight, Enabled = false, Visible = false };
        const string PakDragFormat = "Uchinoko.ModOrder";
        int lastScroll;

        void ShowPakSort()
        {
            for (int i = 0; i < PakColumnKeys.Length; ++i)
                pakList.Columns[i].Text = T(PakColumnKeys[i]) +
                    (i == pakSortColumn ? (pakDescending ? " ▼" : " ▲") : "");
        }

        static string PakOrderKey(ListViewItem item)
        {
            return ModStateKey(item.Text, Path.GetFileName((string)item.Tag));
        }

        string PakOrderFile() { return Path.Combine(appRoot, "settings_mod_order.txt"); }

        void SavePakOrder()
        {
            try
            {
                var lines = new List<string> { "v1\t" + pakSortColumn + "\t" + (pakDescending ? "desc" : "asc") };
                if (pakSortColumn < 0)
                    foreach (ListViewItem item in pakList.Items) lines.Add(EncodeStateField(PakOrderKey(item)));
                File.WriteAllLines(PakOrderFile(), lines.ToArray(), new UTF8Encoding(false));
            }
            catch (Exception ex) { AppendLog("[MOD order] " + ex.Message); }
        }

        void RestorePakOrder()
        {
            pakSortColumn = -1;
            try
            {
                if (!File.Exists(PakOrderFile())) return;
                string[] lines = File.ReadAllLines(PakOrderFile(), Encoding.UTF8);
                if (lines.Length == 0) return;
                string[] header = lines[0].Split('\t');
                int column;
                if (header.Length != 3 || header[0] != "v1" || !int.TryParse(header[1], out column)
                    || column < -1 || column >= PakColumnKeys.Length) return;
                pakSortColumn = column;
                pakDescending = header[2] == "desc";
                var order = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int i = 1; i < lines.Length; ++i)
                {
                    string key = DecodeStateField(lines[i]);
                    if (!string.IsNullOrEmpty(key)) order[key] = i;
                }
                SortPakList(order);
            }
            catch (Exception ex) { AppendLog("[MOD order] " + ex.Message); }
            finally { ShowPakSort(); }
        }

        // Native sorting keeps the same items, selection, keyboard focus and checkboxes.
        sealed class PakComparer : System.Collections.IComparer
        {
            readonly int column, direction;
            readonly Dictionary<ListViewItem, long> values = new Dictionary<ListViewItem, long>();
            readonly Dictionary<ListViewItem, int> previous = new Dictionary<ListViewItem, int>();

            public PakComparer(ListView list, int column, bool descending, Dictionary<string, int> order)
            {
                this.column = column;
                direction = column >= 0 && descending ? -1 : 1;
                foreach (ListViewItem item in list.Items)
                {
                    previous[item] = item.Index;
                    if (column < 0)
                    {
                        int rank;
                        values[item] = order.TryGetValue(PakOrderKey(item), out rank) ? rank : int.MaxValue;
                    }
                    else if (column >= 3)
                    {
                        var file = new FileInfo((string)item.Tag);
                        values[item] = !file.Exists ? -1 : column == 3 ? file.Length : file.LastWriteTimeUtc.Ticks;
                    }
                }
            }

            public int Compare(object x, object y)
            {
                var a = (ListViewItem)x;
                var b = (ListViewItem)y;
                int cmp = column >= 0 && column <= 2
                    ? StringComparer.CurrentCultureIgnoreCase.Compare(a.SubItems[column].Text, b.SubItems[column].Text)
                    : values[a].CompareTo(values[b]);
                return cmp != 0 ? direction * cmp : previous[a].CompareTo(previous[b]);
            }
        }

        void SortPakList(Dictionary<string, int> order)
        {
            if (pakList.Items.Count > 1)
            {
                pakList.ListViewItemSorter = new PakComparer(pakList, pakSortColumn, pakDescending, order);
                pakList.ListViewItemSorter = null;
            }
            ShowPakSort();
        }

        void SortPakColumn(int column)
        {
            if (column < 0 || column >= PakColumnKeys.Length || refreshingPakList) return;
            pakDescending = column == pakSortColumn ? !pakDescending : column >= 3;
            pakSortColumn = column;
            SortPakList(null);
            SavePakOrder();
        }

        void MovePakRow(ListViewItem item, int gap)
        {
            if (item == null || item.ListView != pakList || gap < 0 || gap > pakList.Items.Count || refreshingPakList) return;
            int from = item.Index;
            if (gap > from) --gap;
            if (gap == from) return;
            var rows = new List<ListViewItem>();
            foreach (ListViewItem row in pakList.Items) rows.Add(row);
            rows.RemoveAt(from);
            rows.Insert(gap, item);
            var order = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < rows.Count; ++i) order[PakOrderKey(rows[i])] = i;
            pakSortColumn = -1;
            pakDescending = false;
            SortPakList(order);
            item.EnsureVisible();
            SavePakOrder();
        }

        int PakDropGap(int y, bool scroll)
        {
            if (pakList.Items.Count == 0 || pakList.TopItem == null) return -1;
            var top = pakList.TopItem;
            int edge = top.Bounds.Top;
            if (scroll && unchecked(Environment.TickCount - lastScroll) >= 120)
            {
                if (y < edge + 7 && top.Index > 0) pakList.TopItem = pakList.Items[top.Index - 1];
                else if (y >= pakList.ClientSize.Height - 9 && top.Index + 1 < pakList.Items.Count)
                    pakList.TopItem = pakList.Items[top.Index + 1];
                lastScroll = Environment.TickCount;
            }
            var row = pakList.GetItemAt(6, Math.Max(y, edge));
            int gap = row == null ? pakList.Items.Count :
                row.Index + (y >= row.Bounds.Top + row.Bounds.Height / 2 ? 1 : 0);
            int position = gap < pakList.Items.Count ? pakList.Items[gap].Bounds.Top :
                pakList.Items[gap - 1].Bounds.Bottom;
            dropLine.SetBounds(0, Math.Max(edge, Math.Min(position - 1, pakList.ClientSize.Height - 2)),
                               pakList.ClientSize.Width, 2);
            dropLine.Visible = true;
            dropLine.BringToFront();
            return gap;
        }

        void EnablePakOrdering()
        {
            pakList.ColumnClick += delegate(object sender, ColumnClickEventArgs e) { SortPakColumn(e.Column); };
            pakList.Controls.Add(dropLine);
            pakList.AllowDrop = true;
            pakList.ItemDrag += delegate(object sender, ItemDragEventArgs e)
            {
                if (e.Button != MouseButtons.Left || refreshingPakList) return;
                draggedPak = (ListViewItem)e.Item;
                lastScroll = Environment.TickCount;
                try { pakList.DoDragDrop(new DataObject(PakDragFormat, "row"), DragDropEffects.Move); }
                finally { dropLine.Visible = false; draggedPak = null; }
            };
            DragEventHandler hover = delegate(object sender, DragEventArgs e)
            {
                if (draggedPak == null || !e.Data.GetDataPresent(PakDragFormat))
                {
                    OnDragEnter(sender, e);
                    return;
                }
                e.Effect = DragDropEffects.Move;
                PakDropGap(pakList.PointToClient(new Point(e.X, e.Y)).Y, true);
            };
            pakList.DragEnter += hover;
            pakList.DragOver += hover;
            pakList.DragLeave += delegate { dropLine.Visible = false; };
            pakList.DragDrop += delegate(object sender, DragEventArgs e)
            {
                if (draggedPak != null && e.Data.GetDataPresent(PakDragFormat))
                    MovePakRow(draggedPak, PakDropGap(pakList.PointToClient(new Point(e.X, e.Y)).Y, false));
                else OnDragDrop(sender, e);
            };
        }

        string CheckedModsFile() { return Path.Combine(appRoot, "settings_checked_mods.txt"); }
        string AppliedModsFile() { return Path.Combine(appRoot, "settings_applied_mods.txt"); }

        static string EncodeStateField(string value)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? ""));
        }

        static string DecodeStateField(string value)
        {
            try { return Encoding.UTF8.GetString(Convert.FromBase64String(value)); }
            catch (Exception) { return null; }
        }

        static string ModStateKey(string avatar, string sourcePakName)
        {
            return (avatar ?? "") + "\n" + (sourcePakName ?? "");
        }

        static bool IsSafeStateName(string value)
        {
            return !string.IsNullOrWhiteSpace(value)
                && value != "." && value != ".."
                && string.Equals(value, Path.GetFileName(value), StringComparison.Ordinal)
                && value.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        }

        static bool IsManagedInstalledPakName(string name)
        {
            if (!IsSafeStateName(name)) return false;
            if (string.Equals(name, InstallName, StringComparison.OrdinalIgnoreCase)) return true;
            foreach (string legacy in LegacyInstallNames)
                if (string.Equals(name, legacy, StringComparison.OrdinalIgnoreCase)) return true;
            if (!name.StartsWith(ManagedPakPrefix, StringComparison.OrdinalIgnoreCase)
                    || !name.EndsWith("_P.pak", StringComparison.OrdinalIgnoreCase)) return false;
            string middle = name.Substring(ManagedPakPrefix.Length,
                name.Length - ManagedPakPrefix.Length - "_P.pak".Length);
            if (middle.Length != 24) return false;
            foreach (char c in middle)
                if (!((c >= '0' && c <= '9') || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f')))
                    return false;
            return true;
        }

        static string ManagedPakName(string avatar, string sourcePakName)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(ModStateKey(avatar, sourcePakName));
            using (var sha = SHA256.Create())
            {
                string hex = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
                return ManagedPakPrefix + hex.Substring(0, 24) + "_P.pak";
            }
        }

        HashSet<string> LoadCheckedModKeys()
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string path = CheckedModsFile();
                if (!File.Exists(path)) return result;
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string[] parts = line.Split('\t');
                    if (parts.Length != 3 || parts[0] != "v1") continue;
                    string avatar = DecodeStateField(parts[1]);
                    string pakName = DecodeStateField(parts[2]);
                    if (IsSafeStateName(avatar) && IsSafeStateName(pakName))
                        result.Add(ModStateKey(avatar, pakName));
                }
            }
            catch (Exception) { }
            return result;
        }

        void SaveCheckedModKeys(IEnumerable<string[]> checkedMods)
        {
            try
            {
                var lines = new List<string>();
                foreach (string[] item in checkedMods)
                    if (item != null && item.Length >= 2
                            && IsSafeStateName(item[0]) && IsSafeStateName(item[1]))
                        lines.Add("v1\t" + EncodeStateField(item[0]) + "\t" + EncodeStateField(item[1]));
                lines.Sort(StringComparer.Ordinal);
                File.WriteAllLines(CheckedModsFile(), lines.ToArray(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                AppendLog("[警告] MODのチェック状態を保存できません: " + ex.Message);
            }
        }

        void SaveCheckedModsFromList()
        {
            var checkedMods = new List<string[]>();
            foreach (ListViewItem item in pakList.CheckedItems)
                checkedMods.Add(new string[] { item.SubItems[0].Text,
                    Path.GetFileName((string)item.Tag) });
            SaveCheckedModKeys(checkedMods);
        }

        void SetAllModChecks(bool value)
        {
            refreshingPakList = true;
            try
            {
                foreach (ListViewItem item in pakList.Items) item.Checked = value;
            }
            finally { refreshingPakList = false; }
            SaveCheckedModsFromList();
            UpdateButtonStates();
        }

        List<AppliedModRecord> LoadAppliedModRecords()
        {
            var result = new List<AppliedModRecord>();
            try
            {
                string path = AppliedModsFile();
                if (!File.Exists(path)) return result;
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string[] parts = line.Split('\t');
                    if (parts.Length != 4 || parts[0] != "v1") continue;
                    string avatar = DecodeStateField(parts[1]);
                    string sourcePakName = DecodeStateField(parts[2]);
                    string installedPakName = DecodeStateField(parts[3]);
                    if (!IsSafeStateName(avatar) || !IsSafeStateName(sourcePakName)
                            || !IsManagedInstalledPakName(installedPakName)
                            || !seen.Add(installedPakName)) continue;
                    result.Add(new AppliedModRecord { Avatar = avatar,
                        SourcePakName = sourcePakName, InstalledPakName = installedPakName });
                }
            }
            catch (Exception) { }
            return result;
        }

        void SaveAppliedModRecords(IEnumerable<AppliedModRecord> records)
        {
            var lines = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (AppliedModRecord record in records)
            {
                if (record == null || !IsSafeStateName(record.Avatar)
                        || !IsSafeStateName(record.SourcePakName)
                        || !IsManagedInstalledPakName(record.InstalledPakName)
                        || !seen.Add(record.InstalledPakName)) continue;
                lines.Add("v1\t" + EncodeStateField(record.Avatar) + "\t"
                    + EncodeStateField(record.SourcePakName) + "\t"
                    + EncodeStateField(record.InstalledPakName));
            }
            lines.Sort(StringComparer.Ordinal);
            File.WriteAllLines(AppliedModsFile(), lines.ToArray(), new UTF8Encoding(false));
        }

        static void ReplaceRecord(List<AppliedModRecord> records, AppliedModRecord value)
        {
            records.RemoveAll(delegate(AppliedModRecord r)
            {
                return string.Equals(r.InstalledPakName, value.InstalledPakName,
                    StringComparison.OrdinalIgnoreCase);
            });
            records.Add(value);
        }

        // The standalone PAKs carry individual tables. During multi-apply each
        // installed copy must resolve the same slots regardless of load order.
        sealed class BossTablePatch
        {
            public long Offset;
            public string Before;
            public byte[] Payload;

            public void Apply(string temp)
            {
                using (var fs = File.Open(temp, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                using (var reader = new BinaryReader(fs))
                using (var sha = SHA1.Create())
                {
                    // vp_pakwrite v11, plain local entry. The index holds only
                    // offsets/sizes, so changing equal-sized data preserves it.
                    if (Offset < 0 || Offset > fs.Length - 53 - Payload.Length)
                        throw new InvalidDataException("Invalid equipment table offset");
                    fs.Position = Offset;
                    if (reader.ReadInt64() != Offset || reader.ReadInt64() != Payload.Length
                            || reader.ReadInt64() != Payload.Length || reader.ReadInt32() != 0
                            || Convert.ToBase64String(reader.ReadBytes(20)) != Before
                            || reader.ReadByte() != 0 || reader.ReadInt32() != 0
                            || Convert.ToBase64String(sha.ComputeHash(reader.ReadBytes(Payload.Length))) != Before)
                        throw new InvalidDataException("Equipment table changed during install");
                    fs.Position = Offset + 28;
                    byte[] digest = sha.ComputeHash(Payload);
                    fs.Write(digest, 0, digest.Length);
                    fs.Position = Offset + 53;
                    fs.Write(Payload, 0, Payload.Length);
                }
            }
        }

        Dictionary<string, BossTablePatch> PrepareBossTables(List<ListViewItem> items, string paks)
        {
            var patches = new Dictionary<string, BossTablePatch>(StringComparer.OrdinalIgnoreCase);
            var sources = new List<string>();
            foreach (ListViewItem item in items)
            {
                string path = (string)item.Tag;
                string snapshot = Path.Combine(Path.GetDirectoryName(path), "job_snapshot.json");
                if (!File.Exists(snapshot)) continue;
                var slots = JsonStrArray(File.ReadAllText(snapshot, Encoding.UTF8), "boss_split");
                if (slots != null && slots.Count > 0) sources.Add(path);
            }
            if (sources.Count == 0) return patches;

            // Validate even a single table against the current game before copying.
            string python = FindBlenderPython(FindBlender());
            if (python == null) throw new FileNotFoundException("Blender Python");
            string script = Path.Combine(appRoot, "pipeline", "py", "boss_install.py");
            string args = "\"" + script + "\" \"" + Path.Combine(paks, PalWindowsPakName)
                + "\" \"" + string.Join("\" \"", sources.ToArray()) + "\"";
            var start = new ProcessStartInfo(python, args)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            start.EnvironmentVariables["PYTHONUTF8"] = "1";
            using (var proc = Process.Start(start))
            {
                var stdout = proc.StandardOutput.ReadToEndAsync();
                var stderr = proc.StandardError.ReadToEndAsync();
                if (!proc.WaitForExit(60000))
                {
                    proc.Kill();
                    throw new TimeoutException("boss_install.py");
                }
                if (proc.ExitCode != 0) throw new InvalidDataException(stderr.Result);
                string[] lines = stdout.Result.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                if (lines.Length != 1 + sources.Count)
                    throw new InvalidDataException("Invalid boss_install.py output");
                byte[] payload = Convert.FromBase64String(lines[0]);
                for (int i = 0; i < sources.Count; ++i)
                {
                    string[] fields = lines[i + 1].Split(' ');
                    patches.Add(sources[i], new BossTablePatch {
                        Payload = payload, Offset = long.Parse(fields[0], CultureInfo.InvariantCulture),
                        Before = fields[1]
                    });
                }
            }
            return patches;
        }

        static void CopyPakAtomically(string source, string target, BossTablePatch patch = null)
        {
            string temp = target + ".tmp-" + Guid.NewGuid().ToString("N");
            string backup = target + ".bak-" + Guid.NewGuid().ToString("N");
            try
            {
                File.Copy(source, temp, true);
                if (patch != null) patch.Apply(temp);
                if (File.Exists(target))
                {
                    File.Replace(temp, target, backup, true);
                    try { if (File.Exists(backup)) File.Delete(backup); } catch (Exception) { }
                }
                else File.Move(temp, target);
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { }
            }
        }

        List<string> BuiltOutfitIds(ListViewItem item)
        {
            // A preview can change job.json without rebuilding the MOD.
            List<string> ids;
            string error;
            return TryReadOutfitsForPak(item, out ids, out error, true) ? ids : new List<string>();
        }

        List<string> BuiltOutfitLabels(ListViewItem item)
        {
            return BuiltOutfitIds(item).ConvertAll(OutfitDisplayName);
        }

        void DescribeBuiltMod(ListViewItem item)
        {
            var file = new FileInfo((string)item.Tag);
            var ids = BuiltOutfitIds(item);
            var labels = ids.ConvertAll(OutfitDisplayName);
            string summary;
            if (File.Exists(Path.Combine(file.DirectoryName, ".noue-incomplete")))
                summary = T("HintNeedFullConvertFirst");
            else if (ids.Count == 0) summary = T("UnknownTargets");
            else if (ids.Count == 1) summary = labels[0];
            else if (ids.Count == outfitCatalog.Count && new HashSet<string>(ids).SetEquals(outfitCatalog))
                summary = TF("AllTargets", ids.Count);
            else summary = TF("OutfitSummary", ids.Count, labels[0]);
            item.SubItems[1].Text = summary;
            item.SubItems[2].Text = file.Name;
            item.SubItems[3].Text = file.Exists ? string.Format("{0:F1} MB", file.Length / 1048576.0) : "-";
            item.SubItems[4].Text = file.Exists ? file.LastWriteTime.ToString("yyyy/MM/dd HH:mm") : "-";
            item.ToolTipText = file.Name + "\n" + (labels.Count > 0 && labels.Count <= 6
                ? string.Join("\n", labels.ToArray()) : summary + "  /  " + T("BtnOutfitDetails"));
        }

        void ShowBuiltOutfits()
        {
            if (pakList.SelectedItems.Count == 0) return;
            ListViewItem item = pakList.SelectedItems[0];
            var labels = BuiltOutfitLabels(item);
            using (var dialog = new Form())
            {
                dialog.Text = item.Text + "  —  " + T("ColTargets") + " (" + labels.Count + ")";
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.ClientSize = new Size(490, 420);
                dialog.MinimumSize = new Size(340, 210);
                dialog.ShowInTaskbar = false;
                var list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false,
                    HorizontalScrollbar = true, SelectionMode = SelectionMode.One };
                if (labels.Count == 0) list.Items.Add(T("UnknownTargets"));
                else list.Items.AddRange(labels.ToArray());
                var close = new Button { Dock = DockStyle.Bottom, Height = 32,
                    Text = "OK", DialogResult = DialogResult.OK };
                dialog.Controls.Add(list);
                dialog.Controls.Add(close);
                dialog.AcceptButton = dialog.CancelButton = close;
                dialog.ShowDialog(this);
            }
        }

        static bool BuiltHeadSway(string json)
        {
            // Older builds recorded only the requested mode. Never infer this from a later preview.
            return JsonStr(json, "sway_intensity") == "normal" && JsonBool(json, "_built_head_sway", true);
        }

        static readonly string[] BundleFlags = { "weapons", "calm" };

        static void ToggleBundleColumn(DataGridView grid, int column)
        {
            if (column < 0 || !(grid.Columns[column] is DataGridViewCheckBoxColumn)) return;
            grid.EndEdit();
            bool enable = false;
            foreach (DataGridViewRow row in grid.Rows)
            {
                var cell = row.Cells[column];
                if (!cell.ReadOnly && !true.Equals(cell.Value)) enable = true;
            }
            foreach (DataGridViewRow row in grid.Rows)
            {
                if (!row.Cells[column].ReadOnly) row.Cells[column].Value = enable;
            }
        }

        static string ZipMode(Form dialog)
        {
            return ((RadioButton)dialog.Controls["zipLocal"]).Checked ? "bundle" : "normal";
        }

        sealed class ZipBuild
        {
            internal string Pak;
            internal string Digest;
            internal List<string> Outfits = new List<string>();
            internal string Labels;
            internal double Scale = 1;
            internal bool HeadSway;
            internal bool Complete;
        }

        ZipBuild ReadZipBuild(ListViewItem item)
        {
            var build = new ZipBuild { Pak = (string)item.Tag };
            string dir = Path.GetDirectoryName(build.Pak);
            build.Complete = File.Exists(build.Pak) && !File.Exists(Path.Combine(dir, ".noue-incomplete"));
            string snapshot = Path.Combine(dir, "job_snapshot.json");
            if (!build.Complete || !File.Exists(snapshot)) return build;

            // Bind local export settings to the exact snapshot shown in the list, not a later preview.
            byte[] data = File.ReadAllBytes(snapshot);
            string json = Encoding.UTF8.GetString(data);
            var pairs = new List<string>();
            foreach (string raw in JsonStrArray(json, "selected_outfits") ?? new List<string>())
            {
                string id = NormalizeOutfitId(raw);
                if (!outfitCatalog.Contains(id)) return build;
                if (build.Outfits.Contains(id)) continue;
                build.Outfits.Add(id);
                pairs.Add("\"" + WiringJsonEscape(id) + "\":\"" + WiringJsonEscape(OutfitDisplayName(id)) + "\"");
            }
            if (pairs.Count == 0) return build;
            build.Labels = string.Join(",", pairs.ToArray());
            build.Scale = JsonNum(json, "output_scale", 1.0);
            build.HeadSway = BuiltHeadSway(json);
            using (var sha = SHA256.Create())
                build.Digest = BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
            return build;
        }

        ZipBuild AddBundleRow(DataGridView grid, ListViewItem item)
        {
            ZipBuild build;
            try { build = ReadZipBuild(item); }
            catch (Exception ex)
            {
                AppendLog("[ZIP] " + item.Text + " " + ex.Message);
                build = new ZipBuild { Pak = (string)item.Tag };
            }
            var labels = build.Outfits.ConvertAll(OutfitDisplayName);
            string summary = build.Digest == null ? T("UnknownTargets") :
                labels.Count == 1 ? labels[0] : labels.Count == outfitCatalog.Count
                ? TF("AllTargets", labels.Count) : TF("OutfitSummary", labels.Count, labels[0]);
            bool canFit = build.Digest != null && build.Scale >= 0.01 && build.Scale <= 100 && build.Scale != 1.0;
            string scale = build.Digest == null ? "—" : build.Scale.ToString("0.####", CultureInfo.InvariantCulture) + "×";
            int index = grid.Rows.Add(item.Text, summary, scale);
            var row = grid.Rows[index];
            row.Tag = build;
            row.Cells["audience"].Value = T("SelfOnly");
            row.Cells["outfits"].ToolTipText = string.Join("\n", labels.ToArray());
            foreach (string flag in BundleFlags)
            {
                var cell = row.Cells[flag];
                bool available = flag == "calm" ? build.HeadSway : canFit;
                cell.Value = available;
                if (available) continue;
                cell.ReadOnly = true;
                cell.Style.BackColor = cell.Style.SelectionBackColor = SystemColors.Control;
                cell.ToolTipText = T(flag == "calm" ? "ZipNoPhysics" : "FitUnavailable");
            }
            return build;
        }

        Form CreateBundleDialog(List<ListViewItem> items)
        {
            return CreateAvatarDialog(items, false);
        }

        Form CreateAvatarDialog(List<ListViewItem> items, bool direct)
        {
            var dialog = new Form
            {
                Text = T(direct ? "BtnLocal" : "BtnZipExport"), StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                ShowInTaskbar = false, ClientSize = new Size(888, 514)
            };
            try
            {
                var caption = new Label { Left = 16, Top = 12, Width = 310, Height = 20,
                    Text = T(direct ? "ZipSet" : "ZipContent") };
                var count = new Label { Name = "zipCount", Left = 396, Top = 12, Width = 476, Height = 20,
                    Text = TF("ZipChecked", items.Count), TextAlign = ContentAlignment.TopRight, ForeColor = Color.DarkSlateBlue };
                var normal = new RadioButton { Name = "zipNormal", Left = 16, Top = 36, Width = 116, Height = 30,
                    Text = T("ZipNormal"), TabIndex = 0 };
                var normalHelp = new Label { Name = "zipNormalHelp", Left = 136, Top = 34, Width = 736, Height = 34,
                    Text = T("ZipNormalHelp"), TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.DarkRed };
                var local = new RadioButton { Name = "zipLocal", Left = 16, Top = 74, Width = 116, Height = 30,
                    Text = T("ZipSet"), TabIndex = 1 };
                var localHelp = new Label { Name = "zipLocalHelp", Left = 136, Top = 72, Width = 736, Height = 34,
                    Text = T("ZipSetHelp") + " " + T("ZipNeedsUE"), TextAlign = ContentAlignment.MiddleLeft };
                if (!direct) normalHelp.Click += delegate { normal.Checked = true; };
                localHelp.Click += delegate { local.Checked = true; };
                var root = new CheckBox { Name = "bundleRoot", Left = 136, Top = 112, AutoSize = true,
                    Checked = !direct, Text = T("BundleRoot"), TabIndex = 2 };
                var grid = new DataGridView
                {
                    Name = "bundleGrid", Left = 16, Width = 856, TabIndex = 2,
                    Height = 32 + 22 * Math.Min(7, Math.Max(2, items.Count)),
                    AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                    RowHeadersVisible = false, BackgroundColor = SystemColors.Window,
                    MultiSelect = false, SelectionMode = DataGridViewSelectionMode.CellSelect,
                    ColumnHeadersHeight = 28, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
                };
                dialog.Controls.Add(grid);
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "avatar", HeaderText = T("ColAvatar"),
                    ReadOnly = true, FillWeight = 165, SortMode = DataGridViewColumnSortMode.NotSortable });
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "outfits", HeaderText = T("ColTargets"),
                    ReadOnly = true, FillWeight = 224, SortMode = DataGridViewColumnSortMode.NotSortable });
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "scale", HeaderText = T("BundleScale"),
                    ReadOnly = true, FillWeight = 63, SortMode = DataGridViewColumnSortMode.NotSortable });
                grid.Columns.Add(new DataGridViewComboBoxColumn { Name = "audience", HeaderText = T("Audience"),
                    Items = { T("SelfOnly"), T("BothPlayers") }, FillWeight = 157, MinimumWidth = 142,
                    ToolTipText = T("ZipSetHelp"), SortMode = DataGridViewColumnSortMode.NotSortable });
                string[] keys = { "BundleWeapons", "BundleHair" };
                string[] hints = { "FitWeapons", "ZipCalm" };
                for (int i = 0; i < BundleFlags.Length; i++)
                    grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = BundleFlags[i], HeaderText = T(keys[i]),
                        ToolTipText = T(hints[i]), FillWeight = i == 1 ? 116 : 91 });
                grid.ColumnHeaderMouseClick += delegate(object sender, DataGridViewCellMouseEventArgs e)
                {
                    if (e.Button == MouseButtons.Left) ToggleBundleColumn(grid, e.ColumnIndex);
                };
                grid.CurrentCellDirtyStateChanged += delegate
                {
                    if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
                };
                string unavailable = null;
                var owners = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                bool complete = true;
                foreach (var item in items)
                {
                    var build = AddBundleRow(grid, item);
                    if (!build.Complete) complete = false;
                    if (build.Digest == null && unavailable == null) unavailable = item.Text;
                    if (build.Digest != null) AddOutfitOwner(owners, item.Text, build.Outfits);
                }
                string conflicts = OutfitConflictText(owners);
                var help = new Label { Left = 16, Width = 856, Height = 36, Text = T("BundleHelp") };
                var note = new Label { Left = 16, Width = 856, Height = 21, Text = T("FitWeaponNote"),
                    ForeColor = Color.DarkRed };
                var warning = new Label { Name = "zipWarning", Left = 16, Width = 690, Height = 38,
                    ForeColor = Color.DarkRed, UseMnemonic = false, AutoEllipsis = true };
                var details = new Button { Name = "bundleDetails", Left = 714, Width = 158, Height = 28,
                    Text = T("BundleShowOverlap"), TabIndex = 3 };
                details.Click += delegate { MessageBox.Show(dialog, conflicts, T("TitleOutfitConflict"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning); };
                var share = new Label { Left = 16, Width = 505, Height = 36,
                    Text = T("ZipShare"), TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.DarkSlateBlue };
                var save = new Button { Name = "zipSave", Left = 535, Width = 182, Height = 30,
                    Text = T(direct ? "ApplyUE" : "ZipSave"), DialogResult = DialogResult.OK, TabIndex = 4 };
                var cancel = new Button { Left = 727, Width = 145, Height = 30,
                    Text = T("BtnDialogCancel"), DialogResult = DialogResult.Cancel, TabIndex = 5 };
                dialog.Controls.AddRange(new Control[] { caption, count, normal, normalHelp, local, localHelp, root,
                    help, note, warning, details, share, save, cancel });
                dialog.AcceptButton = save;
                dialog.CancelButton = cancel;
                if (direct)
                {
                    normal.Visible = local.Visible = share.Visible = false;
                    normalHelp.Text = T("LocalConfirm");
                    normalHelp.Left = localHelp.Left = 16;
                    normalHelp.Width = localHelp.Width = grid.Width;
                    normalHelp.ForeColor = Color.DarkRed;
                }
                Action layoutMode = delegate
                {
                    bool useUE4SS = local.Checked;
                    bool overlap = conflicts != null;
                    string error = null;
                    if (items.Count == 0) error = T("ZipNoChecks");
                    else if (!complete) error = T("HintNeedFullConvertFirst") + " " + unavailable;
                    else if (useUE4SS && unavailable != null) error = T("ZipLegacy") + " " + unavailable;
                    else if ((direct || !useUE4SS) && overlap) error = T("MsgOutfitConflictHeader");
                    dialog.SuspendLayout();
                    root.Visible = root.Enabled = useUE4SS && !direct;
                    grid.Top = useUE4SS && !direct ? 142 : 115;
                    grid.Columns["audience"].Visible = useUE4SS;
                    foreach (string flag in BundleFlags) grid.Columns[flag].Visible = useUE4SS;
                    int y = grid.Bottom + 8;
                    help.Visible = note.Visible = useUE4SS;
                    help.Top = y;
                    note.Top = y + 38;
                    if (useUE4SS) y += 66;
                    warning.Text = error ?? (overlap ? T("BundleOverlap") : "");
                    warning.Visible = warning.Text.Length > 0;
                    warning.Top = y + 4;
                    details.Visible = overlap;
                    details.Top = y;
                    if (warning.Text.Length > 0) y += 44;
                    share.Top = y - 3;
                    save.Enabled = error == null;
                    save.Top = cancel.Top = y;
                    dialog.ClientSize = new Size(888, y + 46);
                    dialog.ResumeLayout();
                };
                local.Checked = true;
                local.CheckedChanged += delegate { layoutMode(); };
                layoutMode();
                return dialog;
            }
            catch
            {
                dialog.Dispose();
                throw;
            }
        }

        static bool CheckedOption(DataGridViewRow row, string flag)
        {
            var cell = row.Cells[flag];
            return !cell.ReadOnly && true.Equals(cell.Value);
        }

        static string BundleRequest(Form dialog)
        {
            var grid = (DataGridView)dialog.Controls["bundleGrid"];
            grid.EndEdit();
            string mode = ZipMode(dialog);
            bool root = mode == "bundle" && ((CheckBox)dialog.Controls["bundleRoot"]).Checked;
            var rows = new List<string>();
            foreach (DataGridViewRow row in grid.Rows)
            {
                var build = (ZipBuild)row.Tag;
                var record = new StringBuilder("{\"pak\":\"").Append(WiringJsonEscape(build.Pak)).Append("\"");
                if (mode != "normal")
                {
                    record.Append(",\"snapshot\":\"").Append(build.Digest).Append("\",\"outfits\":{")
                        .Append(build.Labels).Append("}");
                    var audience = (DataGridViewComboBoxColumn)grid.Columns["audience"];
                    bool others = object.Equals(row.Cells["audience"].Value, audience.Items[1]);
                    record.Append(",\"others\":").Append(others ? "true" : "false");
                    foreach (string key in BundleFlags)
                        record.Append(",\"").Append(key).Append("\":").Append(CheckedOption(row, key) ? "true" : "false");
                }
                rows.Add(record.Append("}").ToString());
            }
            return "{\"mode\":\"" + mode + "\",\"root_builder\":" + (root ? "true" : "false") +
                ",\"items\":[" + string.Join(",", rows.ToArray()) + "]}";
        }

        static string ZipFileName(Form dialog)
        {
            var grid = (DataGridView)dialog.Controls["bundleGrid"];
            string root = ((CheckBox)dialog.Controls["bundleRoot"]).Checked ? "_RootBuilder" : "";
            string mode = ZipMode(dialog);
            if (mode == "bundle") return "Uchinoko_MO2" + root + ".zip";
            var row = grid.Rows[0];
            string name = (string)row.Cells["avatar"].Value;
            return (grid.Rows.Count == 1 ? name : "Uchinoko") + "_PlayerSwap.zip";
        }

        void SaveBundle(string request, string destination)
        {
            string temp = Path.GetTempFileName();
            try
            {
                File.WriteAllText(temp, request, new UTF8Encoding(false));
                RunLocalHelper("local_bundle.py", "\"" + temp + "\" \"" + destination + "\"");
            }
            finally { File.Delete(temp); }
        }

        void ExportCheckedZip()
        {
            var items = CheckedPakItems();
            if (items.Count == 0) return;
            try
            {
                using (var dialog = CreateBundleDialog(items))
                using (var save = new SaveFileDialog())
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    bool useUE4SS = ZipMode(dialog) == "bundle";
                    save.Filter = "ZIP (*.zip)|*.zip";
                    save.DefaultExt = "zip";
                    save.RestoreDirectory = true;
                    save.OverwritePrompt = true;
                    save.FileName = ZipFileName(dialog);
                    if (save.ShowDialog(this) != DialogResult.OK) return;
                    string request = BundleRequest(dialog);
                    string destination = save.FileName;
                    Exception failure = null;
                    using (var busy = new Form { Text = T("BtnZipExport"), StartPosition = FormStartPosition.CenterParent,
                        FormBorderStyle = FormBorderStyle.FixedDialog, ControlBox = false, ShowInTaskbar = false,
                        ClientSize = new Size(424, 76), UseWaitCursor = true })
                    {
                        busy.Controls.Add(new Label { Left = 14, Top = 12, Width = 396, Height = 20,
                            Text = T(useUE4SS ? "ZipSet" : "ZipNormal") });
                        busy.Controls.Add(new ProgressBar { Left = 14, Top = 39, Width = 396, Height = 21,
                            Style = ProgressBarStyle.Marquee });
                        busy.Shown += async delegate
                        {
                            try { await System.Threading.Tasks.Task.Run(() => SaveBundle(request, destination)); }
                            catch (Exception ex) { failure = ex; }
                            finally { busy.Close(); }
                        };
                        busy.ShowDialog(this);
                    }
                    if (failure != null) throw failure;
                    MessageBox.Show(this, T("ZipDone") + "\n\n" + destination + "\n\n" +
                        T(useUE4SS ? "ZipInstall" : "ZipNormalHelp"), T("BtnZipExport"),
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                AppendLog("[ZIP] " + ex.Message);
                string message = ex.Message.Contains("No compatible physics") ? T("ZipNoPhysics") :
                    (ex.Message.Contains("Conflicting normal outfits") ? T("MsgOutfitConflictHeader") : T("ZipError"));
                MessageBox.Show(this, message, T("BtnZipExport"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void RefreshPakList()
        {
            var checkedKeys = LoadCheckedModKeys();
            refreshingPakList = true;
            try
            {
                pakList.Items.Clear();
                foreach (var entry in BuiltPaks())
                {
                    var item = new ListViewItem(new string[] { entry[1], "", "", "", "" });
                    item.Tag = entry[0];
                    DescribeBuiltMod(item);
                    item.Checked = checkedKeys.Contains(ModStateKey(entry[1], Path.GetFileName(entry[0])));
                    pakList.Items.Add(item);
                }
                RestorePakOrder();
            }
            finally { refreshingPakList = false; }
            // 存在しなくなったMODのチェック記録はここで安全に落とす。
            SaveCheckedModsFromList();
            UpdateAppliedStatus();
            UpdateButtonStates();
        }

        // 現在解決済みのworkRootと一覧のアバター名から<avatar>\buildを組み立てる。
        // PAKのTagをそのままexplorer.exeへ渡さないのは、古い一覧情報や意図しないパスを
        // 開かないため。GetFullPath後にもworkRoot配下であることを確認し、".."等による
        // ディレクトリ脱出を防ぐ。テストからも同じ解決処理を検証できるようstaticにする。
        internal static string ResolveBuildDirectoryForAvatar(string workRootPath, string avatarName)
        {
            if (string.IsNullOrWhiteSpace(workRootPath) || string.IsNullOrWhiteSpace(avatarName))
                return null;

            string avatar = avatarName.Trim();
            if (!string.Equals(avatar, Path.GetFileName(avatar), StringComparison.Ordinal) ||
                avatar == "." || avatar == ".." ||
                avatar.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                return null;

            try
            {
                string work = Path.GetFullPath(workRootPath);
                string build = Path.GetFullPath(Path.Combine(work, avatar, "build"));
                string workPrefix = work.TrimEnd(Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (!build.StartsWith(workPrefix, StringComparison.OrdinalIgnoreCase)) return null;
                return build;
            }
            catch (Exception) { return null; }
        }

        internal static ProcessStartInfo BuildExplorerStartInfo(string buildDir)
        {
            return new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = "\"" + buildDir + "\"",
                UseShellExecute = true
            };
        }

        internal static string ValidateBuildDirectory(string workRootPath, string avatarName,
            out string buildDir)
        {
            buildDir = ResolveBuildDirectoryForAvatar(workRootPath, avatarName);
            if (buildDir == null)
                return "選択したアバターの出力フォルダを安全に特定できませんでした。";
            if (!Directory.Exists(buildDir))
                return "出力フォルダが見つかりません。\n\n" + buildDir;
            return null;
        }

        void OpenSelectedOutputFolder()
        {
            if (pakList.SelectedItems.Count == 0)
            {
                MessageBox.Show("作成済みMOD一覧からアバターを選んでください。",
                    "出力フォルダを開く");
                return;
            }

            string avatar = pakList.SelectedItems[0].SubItems[0].Text;
            string buildDir;
            string validationError = ValidateBuildDirectory(workRoot, avatar, out buildDir);
            if (validationError != null)
            {
                MessageBox.Show(validationError, "出力フォルダを開く");
                return;
            }

            try
            {
                // 引数全体を引用符で囲むため、空白・日本語を含む展開先でも1つのパスとして
                // explorer.exeへ渡る。Windowsのファイル名には引用符自体は使用できない。
                Process.Start(BuildExplorerStartInfo(buildDir));
            }
            catch (Exception ex)
            {
                AppendLog("[エラー] 出力フォルダを開けませんでした: " + buildDir +
                    " / [" + ex.GetType().Name + "] " + ex.Message);
                MessageBox.Show("出力フォルダを開けませんでした。\n\n" + buildDir,
                    "出力フォルダを開く");
            }
        }

        // 現在Palworld側に存在する「Uchinokoが管理履歴を持つPAK」のみを数える。
        // Paksフォルダ全体を列挙したり、接頭辞だけで他MODを管理対象にしたりはしない。
        void UpdateAppliedStatus()
        {
            string paks = PaksDir();
            if (paks == null)
            {
                appliedLabel.Text = T("AppliedStatusNoPaksDir");
                removeButton.Enabled = false;
                UpdateButtonStates();
                tip.SetToolTip(appliedLabel, "");
                return;
            }
            var names = new List<string>();
            var countedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (AppliedModRecord record in LoadAppliedModRecords())
            {
                string target = Path.Combine(paks, record.InstalledPakName);
                if (File.Exists(target) && countedFiles.Add(record.InstalledPakName))
                    names.Add(record.Avatar);
            }
            var legacyNames = new List<string>();
            legacyNames.Add(InstallName);
            legacyNames.AddRange(LegacyInstallNames);
            foreach (string legacyName in legacyNames)
            {
                if (countedFiles.Contains(legacyName)) continue;
                if (File.Exists(Path.Combine(paks, legacyName)))
                {
                    countedFiles.Add(legacyName);
                    names.Add("旧形式MOD");
                }
            }
            bool local = HasLocalFiles(paks);
            removeButton.Enabled = local || countedFiles.Count > 0;
            if (local)
            {
                appliedLabel.Text = T("LocalStatus");
                tip.SetToolTip(appliedLabel, T("TipLocal"));
            }
            else if (countedFiles.Count == 0)
            {
                appliedLabel.Text = T("AppliedStatusNone");
                tip.SetToolTip(appliedLabel, "");
            }
            else
            {
                appliedLabel.Text = TF("AppliedStatusCountFormat", countedFiles.Count);
                tip.SetToolTip(appliedLabel, string.Join("\n", names.ToArray()));
            }
            UpdateButtonStates();
        }

        // 2026-07-26 LX追加: Palworldフォルダへの書き込み/削除失敗を、.NET例外の
        // 生メッセージのままユーザーに見せない。オーナー実機(Windows Sandbox)で
        // "Access to the path '...' is denied." がそのまま出て「エラーが優しくない」と
        // 指摘された。非エンジニア(BOOTHで買った人)は英語の例外文を見ても
        // 次に何をすればいいか分からない。
        // 例外の型で原因を大まかに分類し、①原因 ②対処 を短く示す。
        // 元の例外メッセージ・適用先パスは削らず、ダイアログには要約だけを出しつつ、
        // 全文は必ずAppendLog経由でログ欄・セッションログ(「ログをコピー」)に残す
        // (診断情報を減らさない。CLAUDE.mdの「無言の打ち切り禁止」と同じ考え方)。
        // 事前チェック(書き込めるかを先に試す等)は追加していない: 誤判定で正常な
        // 適用/解除まで止めるリスクの方が大きいと判断したため(本日、別班の早期検査が
        // 誤判定を2回起こしている)。実際にコピー/削除を試みて、失敗した"結果"だけを
        // 元にメッセージを出す設計に留めた
        void ShowApplyFailure(string actionLabel, string targetPath, Exception ex)
        {
            string cause, action;
            if (ex is UnauthorizedAccessException)
            {
                cause = T("CauseNoWritePermission");
                action = T("ActionNoWritePermission");
            }
            else if (ex is IOException && ((uint)ex.HResult == 0x80070070 || (uint)ex.HResult == 0x80070027))
            {
                // ERROR_DISK_FULL(0x70)/ERROR_HANDLE_DISK_FULL(0x27)。メッセージ文言は
                // OSのUI言語で変わりうるため、文字列一致ではなくHResultで判定する
                cause = T("CauseDiskFull");
                action = T("ActionDiskFull");
            }
            else if (ex is IOException)
            {
                cause = T("CauseFileInUse");
                action = T("ActionFileInUse");
            }
            else if (ex is DirectoryNotFoundException || ex is DriveNotFoundException)
            {
                cause = T("CauseTargetFolderNotFound");
                action = T("ActionTargetFolderNotFound");
            }
            else
            {
                cause = T("CauseUnexpected");
                action = T("ActionUnexpected");
            }
            AppendLog("[エラー] " + actionLabel + "に失敗: " + targetPath
                + " / [" + ex.GetType().Name + "] " + ex.Message);
            MessageBox.Show(
                TF("MsgApplyFailureBodyFormat", actionLabel, cause, action, targetPath),
                TF("MsgApplyFailureTitleFormat", actionLabel));
        }

        bool TryReadOutfitsForPak(ListViewItem item, out List<string> outfits, out string error,
            bool snapshotOnly = false)
        {
            outfits = new List<string>();
            error = null;
            try
            {
                string pak = (string)item.Tag;
                string jobDir = Path.GetDirectoryName(Path.GetDirectoryName(pak));
                // Preview rewrites job.json. Resolve conflicts using the last successful build.
                if (File.Exists(Path.Combine(jobDir, "build", ".noue-incomplete")))
                {
                    error = T("HintNeedFullConvertFirst") + " " + item.SubItems[0].Text;
                    return false;
                }
                string snapshot = Path.Combine(jobDir, "build", "job_snapshot.json");
                string jobJson = snapshotOnly || File.Exists(snapshot) ? snapshot : Path.Combine(jobDir, "job.json");
                if (!File.Exists(jobJson))
                {
                    error = "防具選択情報(job.json)が見つかりません: " + item.SubItems[0].Text;
                    return false;
                }
                string json = File.ReadAllText(jobJson, Encoding.UTF8);
                List<string> saved = JsonStrArray(json, "selected_outfits");
                if (snapshotOnly && saved == null) return false;
                if (saved == null) outfits.AddRange(outfitCatalog);  // 旧job.jsonは従来どおり全選択
                else
                {
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    foreach (string raw in saved)
                    {
                        string id = NormalizeOutfitId(raw);
                        if (id.Length > 0 && seen.Add(id)) outfits.Add(id);
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                error = "防具選択情報を読み込めません: " + item.SubItems[0].Text
                    + "\n" + ex.Message;
                return false;
            }
        }

        string FindOutfitConflict(List<ListViewItem> items, out string readError)
        {
            readError = null;
            var owners = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (ListViewItem item in items)
            {
                List<string> outfits;
                if (!TryReadOutfitsForPak(item, out outfits, out readError)) return null;
                AddOutfitOwner(owners, item.SubItems[0].Text, outfits);
            }
            return OutfitConflictText(owners);
        }

        static void AddOutfitOwner(Dictionary<string, List<string>> owners, string avatar, List<string> outfits)
        {
            foreach (string outfit in outfits)
            {
                List<string> list;
                if (!owners.TryGetValue(outfit, out list))
                {
                    list = new List<string>();
                    owners[outfit] = list;
                }
                if (!list.Contains(avatar)) list.Add(avatar);
            }
        }

        string OutfitConflictText(Dictionary<string, List<string>> owners)
        {
            var lines = new List<string>();
            foreach (var pair in owners)
            {
                if (pair.Value.Count < 2) continue;
                lines.Add(string.Join(" / ", pair.Value.ToArray()) + ": " + OutfitDisplayName(pair.Key));
                if (lines.Count >= 20) break;
            }
            return lines.Count == 0 ? null : string.Join("\n", lines.ToArray());
        }

        List<ListViewItem> CheckedPakItems()
        {
            var result = new List<ListViewItem>();
            foreach (ListViewItem item in pakList.CheckedItems) result.Add(item);
            return result;
        }

        bool AnyManagedPakExists(string paks, IEnumerable<AppliedModRecord> records)
        {
            foreach (AppliedModRecord record in records)
                if (File.Exists(Path.Combine(paks, record.InstalledPakName))) return true;
            if (File.Exists(Path.Combine(paks, InstallName))) return true;
            foreach (string legacy in LegacyInstallNames)
                if (File.Exists(Path.Combine(paks, legacy))) return true;
            return false;
        }

        bool RemoveManagedPaks(string paks, List<AppliedModRecord> records, string exceptInstalledName,
            out string failedPath, out Exception failure)
        {
            failedPath = null;
            failure = null;
            foreach (AppliedModRecord record in new List<AppliedModRecord>(records))
            {
                if (exceptInstalledName != null && string.Equals(record.InstalledPakName,
                        exceptInstalledName, StringComparison.OrdinalIgnoreCase)) continue;
                string target = Path.Combine(paks, record.InstalledPakName);
                try
                {
                    if (File.Exists(target)) File.Delete(target);
                    records.Remove(record);
                    SaveAppliedModRecords(records);
                }
                catch (Exception ex) { failedPath = target; failure = ex; return false; }
            }
            var legacyNames = new List<string>();
            legacyNames.Add(InstallName);
            legacyNames.AddRange(LegacyInstallNames);
            foreach (string legacyName in legacyNames)
            {
                string target = Path.Combine(paks, legacyName);
                try { if (File.Exists(target)) File.Delete(target); }
                catch (Exception ex) { failedPath = target; failure = ex; return false; }
            }
            return true;
        }

        static bool HasLocalFiles(string paks)
        {
            if (string.IsNullOrEmpty(paks)) return false;
            return File.Exists(Path.Combine(paks, "Uchinoko_LocalOnly_P.pak"))
                || Directory.Exists(Path.Combine(paks, @"..\..\Binaries\Win64\ue4ss\Mods\UchinokoLocal"));
        }

        int RunLocalInstall(string paks, string request)
        {
            string folder = "\"" + Path.GetFullPath(paks).TrimEnd('\\') + "\"";
            if (request == null)
                return int.Parse(RunLocalHelper("local_install.py", "remove " + folder), CultureInfo.InvariantCulture);

            string temp = Path.GetTempFileName();
            try
            {
                File.WriteAllText(temp, request, new UTF8Encoding(false));
                string args = "apply-plan " + folder + " \"" + temp + "\"";
                return int.Parse(RunLocalHelper("local_install.py", args), CultureInfo.InvariantCulture);
            }
            finally { File.Delete(temp); }
        }

        string RunLocalHelper(string scriptName, string arguments)
        {
            string python = FindBlenderPython(FindBlender());
            if (python == null) throw new FileNotFoundException("Blender Python");
            string script = Path.Combine(appRoot, "pipeline", "py", scriptName);
            var start = new ProcessStartInfo(python, "\"" + script + "\" " + arguments)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            start.EnvironmentVariables["PYTHONUTF8"] = "1";
            using (var proc = Process.Start(start))
            {
                var stdout = proc.StandardOutput.ReadToEndAsync();
                var stderr = proc.StandardError.ReadToEndAsync();
                // Never terminate the helper in the middle of a two-path rollback.
                proc.WaitForExit();
                if (proc.ExitCode != 0) throw new InvalidDataException(stderr.Result);
                return stdout.Result.Trim();
            }
        }

        bool ChangeLocalInstall(string paks, string request)
        {
            UseWaitCursor = true;
            try
            {
                int outfits = RunLocalInstall(paks, request);
                statusLabel.Text = request == null ? T("StatusModRemoved") : TF("LocalInstalled", outfits);
                AppendLog("[UchinokoLocal] " + statusLabel.Text);
                return true;
            }
            catch (Exception ex)
            {
                AppendLog("[UchinokoLocal] " + ex.Message);
                MessageBox.Show(T("LocalError"), T("BtnLocal"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            finally
            {
                UseWaitCursor = false;
                UpdateAppliedStatus();
            }
        }

        void ApplySelected(bool local = false)
        {
            var selected = CheckedPakItems();
            string readError;
            string conflicts = FindOutfitConflict(selected, out readError);
            if (readError != null)
            {
                MessageBox.Show(readError, T("TitleOutfitConflict"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (conflicts != null)
            {
                MessageBox.Show(T("MsgOutfitConflictHeader") + "\n\n" + conflicts,
                    T("TitleOutfitConflict"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (IsGameRunning())
            {
                MessageBox.Show(T("MsgGameRunningApply"));
                return;
            }
            string paks = PaksDir();
            if (paks == null) return;
            var working = LoadAppliedModRecords();
            bool hasLocal = HasLocalFiles(paks);
            if (selected.Count == 0 && hasLocal)
            {
                RemoveApplied();
                return;
            }
            if ((local && AnyManagedPakExists(paks, working)) || (!local && hasLocal))
            {
                MessageBox.Show(T("LocalConflict"));
                return;
            }
            if (local)
            {
                if (selected.Count == 0) return;
                using (var dialog = CreateAvatarDialog(selected, true))
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    if (IsGameRunning()) { MessageBox.Show(T("MsgGameRunningApply")); return; }
                    ChangeLocalInstall(paks, BundleRequest(dialog));
                }
                return;
            }
            if (selected.Count == 0 && !AnyManagedPakExists(paks, working))
            {
                MessageBox.Show(T("MsgNoCheckedOrAppliedMods"));
                return;
            }

            var desired = new List<AppliedModRecord>();
            var desiredNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ListViewItem item in selected)
            {
                string src = (string)item.Tag;
                if (!File.Exists(src))
                {
                    MessageBox.Show(TF("MsgModFileNotFoundFormat", src));
                    RefreshPakList();
                    return;
                }
                string avatar = item.SubItems[0].Text;
                string sourcePakName = Path.GetFileName(src);
                string installedName = ManagedPakName(avatar, sourcePakName);
                if (!desiredNames.Add(installedName))
                {
                    MessageBox.Show("管理用PAK名が重複したため適用を中止しました: " + installedName);
                    return;
                }
                desired.Add(new AppliedModRecord { Avatar = avatar,
                    SourcePakName = sourcePakName, InstalledPakName = installedName });
            }

            Dictionary<string, BossTablePatch> patches;
            try { patches = PrepareBossTables(selected, paks); }
            catch (Exception ex)
            {
                AppendLog("[boss] " + ex.Message);
                MessageBox.Show(T("MsgBossTableFailure"), T("TitleOutfitConflict"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            foreach (AppliedModRecord record in desired)
            {
                ListViewItem item = selected.Find(delegate(ListViewItem x)
                {
                    return string.Equals(x.SubItems[0].Text, record.Avatar, StringComparison.Ordinal)
                        && string.Equals(Path.GetFileName((string)x.Tag), record.SourcePakName,
                            StringComparison.OrdinalIgnoreCase);
                });
                string src = (string)item.Tag;
                string target = Path.Combine(paks, record.InstalledPakName);
                bool alreadyManaged = working.Exists(delegate(AppliedModRecord x)
                {
                    return string.Equals(x.InstalledPakName, record.InstalledPakName,
                        StringComparison.OrdinalIgnoreCase);
                });
                if (File.Exists(target) && !alreadyManaged)
                {
                    MessageBox.Show("Uchinokoの管理履歴にない同名PAKが存在するため、上書きしません。\n\n" + target);
                    return;
                }
                try
                {
                    BossTablePatch patch;
                    patches.TryGetValue(src, out patch);
                    CopyPakAtomically(src, target, patch);
                    ReplaceRecord(working, record);
                    try { SaveAppliedModRecords(working); }
                    catch (Exception)
                    {
                        if (!alreadyManaged) try { if (File.Exists(target)) File.Delete(target); } catch (Exception) { }
                        throw;
                    }
                }
                catch (Exception ex)
                {
                    ShowApplyFailure(T("LabelApply"), target, ex);
                    UpdateAppliedStatus();
                    return;
                }
            }

            // すべての新PAKのコピー成功後に、今回のチェック対象外を履歴から限定削除する。
            foreach (AppliedModRecord old in new List<AppliedModRecord>(working))
            {
                if (desiredNames.Contains(old.InstalledPakName)) continue;
                string target = Path.Combine(paks, old.InstalledPakName);
                try
                {
                    if (File.Exists(target)) File.Delete(target);
                    working.Remove(old);
                    SaveAppliedModRecords(working);
                }
                catch (Exception ex)
                {
                    ShowApplyFailure(T("LabelRemove"), target, ex);
                    UpdateAppliedStatus();
                    return;
                }
            }
            string failedPath;
            Exception failure;
            var noRecords = new List<AppliedModRecord>();
            if (!RemoveManagedPaks(paks, noRecords, null, out failedPath, out failure))
            {
                ShowApplyFailure(T("LabelRemove"), failedPath, failure);
                UpdateAppliedStatus();
                return;
            }
            UpdateAppliedStatus();
            if (desired.Count == 0)
            {
                statusLabel.Text = T("StatusModRemoved");
                MessageBox.Show(T("StatusModRemoved"), T("TitleApplySuccess"));
            }
            else
            {
                statusLabel.Text = TF("StatusAppliedCountFormat", desired.Count);
                MessageBox.Show(TF("MsgApplySuccessCountFormat", desired.Count), T("TitleApplySuccess"));
            }
        }

        sealed class DeleteTarget
        {
            public string Avatar, Pak, JobDir, Input, ProjectDir;
            public readonly List<string> Installed = new List<string>();
        }

        // Resolve paths from the configured roots, never from an arbitrary job.json path.
        static void CheckDeleteFolder(string folder, string input)
        {
            if (!string.IsNullOrEmpty(input) && Path.GetFullPath(input).StartsWith(
                folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException(T("DeleteUnsafe"));
            var pending = new Stack<string>();
            pending.Push(folder);
            while (pending.Count > 0)
            {
                string current = pending.Pop();
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0 ||
                    Directory.GetFiles(current, "*.vrm").Length > 0)
                    throw new IOException(T("DeleteUnsafe") + "\n" + current);
                foreach (string sub in Directory.GetDirectories(current)) pending.Push(sub);
            }
        }

        List<DeleteTarget> PlanCheckedDeletion(List<ListViewItem> items, string paks,
            List<AppliedModRecord> records)
        {
            var targets = new List<DeleteTarget>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ListViewItem item in items)
            {
                string avatar = item.Text;
                string build = ResolveBuildDirectoryForAvatar(workRoot, avatar);
                string pak = Path.GetFullPath((string)item.Tag);
                if (build == null || !seen.Add(build) || !File.Exists(pak) ||
                    !string.Equals(Path.GetDirectoryName(pak), build, StringComparison.OrdinalIgnoreCase) ||
                    !pak.EndsWith("_PlayerSwap_P.pak", StringComparison.OrdinalIgnoreCase) ||
                    Directory.GetFiles(build, "*_PlayerSwap_P.pak").Length != 1)
                    throw new IOException(T("DeleteUnsafe") + "\n" + avatar);

                var target = new DeleteTarget { Avatar = avatar, Pak = pak, JobDir = Path.GetDirectoryName(build) };
                string job = Path.Combine(target.JobDir, "job.json");
                if (File.Exists(job))
                {
                    string json = File.ReadAllText(job, Encoding.UTF8);
                    target.Input = JsonStr(json, "vrm_path");
                    string ue = JsonStr(json, "ue_project");
                    if (!string.IsNullOrEmpty(ue))
                    {
                        string root = Path.GetFullPath(Path.Combine(appRoot, "ue_project"));
                        string expected = Path.Combine(root, avatar);
                        if (Directory.Exists(expected) && string.Equals(Path.GetDirectoryName(Path.GetFullPath(ue)),
                            Path.Combine(expected, "Pal"), StringComparison.OrdinalIgnoreCase))
                        {
                            if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0)
                                throw new IOException(T("DeleteUnsafe"));
                            target.ProjectDir = expected;
                            CheckDeleteFolder(expected, target.Input);
                        }
                    }
                }
                CheckDeleteFolder(target.JobDir, target.Input);
                if (paks != null)
                {
                    foreach (var record in records)
                    {
                        if (!string.Equals(record.Avatar, avatar, StringComparison.OrdinalIgnoreCase) ||
                            !string.Equals(record.SourcePakName, Path.GetFileName(pak), StringComparison.OrdinalIgnoreCase) ||
                            !IsManagedInstalledPakName(record.InstalledPakName)) continue;
                        string installed = Path.Combine(paks, record.InstalledPakName);
                        if (File.Exists(installed)) target.Installed.Add(installed);
                    }
                    var legacy = new List<string>(LegacyInstallNames) { InstallName };
                    foreach (string name in legacy)
                    {
                        string file = Path.Combine(paks, name);
                        if (!File.Exists(file) || records.Exists(r =>
                            string.Equals(r.InstalledPakName, name, StringComparison.OrdinalIgnoreCase))) continue;
                        if (new FileInfo(file).Length == new FileInfo(pak).Length && Sha1File(file) == Sha1File(pak))
                            target.Installed.Add(file);
                    }
                }
                targets.Add(target);
            }
            return targets;
        }

        Form CreateDeleteDialog(List<DeleteTarget> targets, bool hasLocal)
        {
            var lines = new StringBuilder();
            var names = new List<string>();
            foreach (var target in targets) names.Add(target.Avatar);
            lines.AppendLine(string.Join("  /  ", names.ToArray()));
            foreach (var target in targets)
            {
                lines.AppendLine();
                lines.AppendLine(TF("LineModFileFormat", Path.GetFileName(target.Pak)));
                lines.AppendLine(TF("LineWorkFolderFormat", target.JobDir));
                if (target.ProjectDir != null) lines.AppendLine(TF("LineUeProjectFormat", target.ProjectDir));
                if (target.Installed.Count > 0)
                {
                    lines.AppendLine(T("ConfirmDeleteAppliedMod"));
                    foreach (string path in target.Installed) lines.AppendLine(path);
                }
            }
            var dialog = new Form { Text = T("TitleConfirmDelete"), ClientSize = new Size(670, 410),
                StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
                ShowInTaskbar = false, MaximizeBox = false, MinimizeBox = false };
            var header = new Label { Left = 16, Top = 14, Width = 640, Height = 22,
                ForeColor = Color.DarkRed, Text = TF("ConfirmDeleteHeaderFormat", targets.Count) };
            var warning = new Label { Left = 16, Top = 40, Width = 640, Height = 36, Text = T("NoteReloadVrmToRedo") };
            var details = new TextBox { Left = 16, Top = 80, Width = 638, Height = 210, ReadOnly = true,
                Multiline = true, ScrollBars = ScrollBars.Vertical, Text = lines.ToString(), TabStop = false };
            var note = new Label { Left = 16, Top = 302, Width = 640, Height = 56,
                Text = T("NoteVrmNotDeleted") + (hasLocal ? "\n" + T("LocalDelete") : "") };
            var cancel = new Button { Text = T("BtnDialogCancel"), Left = 510, Top = 365, Width = 144,
                Height = 32, DialogResult = DialogResult.Cancel, TabIndex = 0 };
            var delete = new Button { Text = TF("DeleteCountFormat", targets.Count), ForeColor = Color.DarkRed,
                Left = 352, Top = 365, Width = 144, Height = 32, DialogResult = DialogResult.Yes, TabIndex = 1 };
            dialog.Controls.AddRange(new Control[] { header, warning, details, note, cancel, delete });
            dialog.AcceptButton = dialog.CancelButton = cancel;
            dialog.ActiveControl = cancel;
            return dialog;
        }

        void DeleteCheckedMods()
        {
            var items = CheckedPakItems();
            if (items.Count == 0 || runningProc != null || avatarLoading) return;
            bool confirmed = false;
            int done = 0;
            try
            {
                string paks = PaksDirQuiet();
                var records = LoadAppliedModRecords();
                var targets = PlanCheckedDeletion(items, paks, records);
                using (var dialog = CreateDeleteDialog(targets, HasLocalFiles(paks)))
                    if (dialog.ShowDialog(this) != DialogResult.Yes) return;
                if (targets.Exists(t => t.Installed.Count > 0) && IsGameRunning())
                {
                    MessageBox.Show(T("MsgGameRunningRemove"));
                    return;
                }
                // Refuse a changed scope, including another PAK added during confirmation.
                var current = PlanCheckedDeletion(items, paks, records);
                for (int i = 0; i < targets.Count; ++i)
                {
                    var a = targets[i];
                    var b = current[i];
                    if (a.JobDir != b.JobDir || a.Pak != b.Pak || a.Input != b.Input || a.ProjectDir != b.ProjectDir ||
                        !new HashSet<string>(a.Installed).SetEquals(b.Installed))
                        throw new IOException(T("DeleteUnsafe"));
                }
                confirmed = true;
                foreach (var target in targets)
                {
                    DeleteCheckedTarget(target, records);
                    ++done;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(TF("MsgDeleteFailedFormat", ex.Message), T("TitleConfirmDelete"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (confirmed)
                {
                    RefreshPakList();
                    statusLabel.Text = TF("StatusDeletedFormat", done);
                }
            }
        }

        void DeleteCheckedTarget(DeleteTarget target, List<AppliedModRecord> records)
        {
            foreach (string file in target.Installed)
            {
                File.Delete(file);
                if (records.RemoveAll(r => string.Equals(r.InstalledPakName, Path.GetFileName(file),
                    StringComparison.OrdinalIgnoreCase)) > 0) SaveAppliedModRecords(records);
            }
            if (target.ProjectDir != null) Directory.Delete(target.ProjectDir, true);
            Directory.Delete(target.JobDir, true);
            if (string.IsNullOrEmpty(target.Input)) return;
            try
            {
                string f = LastVrmFile();
                if (File.Exists(f) && string.Equals(File.ReadAllText(f, Encoding.UTF8).Trim(),
                    target.Input, StringComparison.OrdinalIgnoreCase)) File.Delete(f);
            }
            catch (Exception) { }
            if (string.Equals(vrmBox.Text.Trim(), target.Input, StringComparison.OrdinalIgnoreCase))
            {
                vrmBox.Text = "";
                previewFront.Image = null;
                previewSide.Image = null;
                licenseConfirmed = false;
            }
        }

        // ---------------- 診断ログコピー/UEチェック ----------------

        // 2026-07-26 LX追加: sessionLogをそのまま貼ると、同じアバターで何度も
        // 変換をやり直した場合などに際限なく育つ恐れがある(通常の「フル変換」
        // 1回だけでも実測5万〜9万文字あるため、上限は低くしすぎない)。
        // SessionLogCharsを超えたら「先頭(古い方)」を切り捨て、「末尾(直近)」を残す。
        // 優先度を末尾にした理由: ユーザーが今困っている症状は、そのセッションの
        // 最後にやった操作(たいてい最後の変換)に紐づくことがほとんどで、
        // 古い試行錯誤の記録より価値が高いと判断したため。切り捨てた場合は
        // その旨を必ずログ自身に明記する(無言の打ち切りはしない)
        string GetCappedSessionLog()
        {
            string text = sessionLog.ToString();
            if (text.Length == 0) return "(no conversion executed in this session)";
            if (text.Length <= SessionLogCapChars) return text;
            int cut = text.Length - SessionLogCapChars;
            string tail = text.Substring(cut);
            return string.Format(
                "[Note: log was too long, truncated the first (oldest) {0} characters. " +
                "Showing the most recent {1} characters below]\r\n\r\n{2}",
                cut, SessionLogCapChars, tail);
        }

        // 2026-07-26 LX追加: Environment.OSVersion.VersionStringは.NET Frameworkの
        // 互換シムの影響で、app.manifestでWin10/11対応を宣言しない限り
        // "Microsoft Windows NT 6.2.9200.0"(Windows 8相当)に固定されてしまい、
        // Windows 8.1でも11でも同じ値になる(実機で確認済みの症状)。
        // レジストリのCurrentVersionキーから実際のビルド番号を直接読むことで、
        // マニフェスト変更なしに実OSを見分けられるようにする
        // (pipeline\cli\convert.ps1が環境情報ヘッダで既にやっている手口と同じ発想)。
        string GetOsDescription()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (key != null)
                    {
                        object productName = key.GetValue("ProductName");
                        object buildNumber = key.GetValue("CurrentBuildNumber");
                        if (productName != null && buildNumber != null)
                        {
                            string name = productName.ToString();
                            int build;
                            // ビルド22000以降=Windows 11というのは公知の判定基準。
                            // レジストリのProductNameは更新されず"Windows 10"のまま
                            // 残っている環境があるための補正
                            if (int.TryParse(buildNumber.ToString(), out build) && build >= 22000
                                && name.IndexOf("Windows 10", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                name = name.Replace("Windows 10", "Windows 11");
                            }
                            object ubr = key.GetValue("UBR");
                            object displayVersion = key.GetValue("DisplayVersion") ?? key.GetValue("ReleaseId");
                            string buildStr = buildNumber.ToString() + (ubr != null ? "." + ubr : "");
                            string verStr = displayVersion != null ? " " + displayVersion : "";
                            return name + verStr + " (build " + buildStr + ", " +
                                (Environment.Is64BitOperatingSystem ? "x64" : "x86") + ")";
                        }
                    }
                }
            }
            catch (Exception) { }
            // レジストリが読めない特殊環境向けの保険。互換シムで古く見えることがある値だが、無いよりまし
            return Environment.OSVersion.VersionString + " (registry read failed)";
        }

        // ---------------- dev#260: 配布チャネルの記録 ----------------
        // 背景: BOOTH/itchへは devtools\release.py がビルドするcanonical zip
        // (build\make_dist.ps1)を**同一バイトのまま**手動アップロードしており、
        // 問い合わせが来てもどの配布チャネル経由で入手したユーザーかが
        // 診断ログから一切わからなかった(ZC87VNQX問い合わせで発覚)。
        // 採用した設計(3案比較、詳細はdev#260): canonical zip自体は従来どおり単一のまま
        // 維持し(release.pyのzip内容ゲート・sha256記録に一切影響させない)、各ストアへの
        // アップロード直前に devtools\stamp_channel.py が appRoot直下(ランチャー廃止後は
        // 配布物ルート直下そのもの。旧レイアウトのzip内 _internal\ ではない)へ
        // channel.txt を書き足した**別名の**zipを作る。
        // (注記: devtools\stamp_channel.pyはこの改修の対象外のため
        // 未改修の場合がある。同スクリプトが旧レイアウト前提のまま_internal\へ書き続けている場合、
        // 実際にはchannel.txtが読まれる場所とズレるため追随が必要。
        // fail-closed設計(下記)によりチャネル不明="unknown"に倒れるだけで、
        // アプリの起動・変換自体は損なわれない)
        //   - チャネル別に3zipをビルドする案(a)は release.py のzip内容ゲートを3倍走らせ、
        //     dev#220裁定「リリース10分未満」に反するため却下
        //   - 初回起動時に入手元を尋ねるダイアログ案(c)は、dev#218で類似の初回言語
        //     ポップアップを摩擦低減のため廃止したばかりの方針と矛盾するため却下
        // channel.txtが無い(=旧zip・スタンプ忘れ・非対応の入手経路)場合はfail-closedで
        // "unknown"に倒す(誤ったチャネルを断定するより安全)。
        static readonly string[] KnownDistChannels = { "booth", "itch", "github", "dev" };
        const string UnknownDistChannel = "unknown";

        // 純粋関数(I/Oなし): 生の文字列 -> 既知チャネルの正規化。
        // trimして完全一致でのみ採用する(部分一致はしない)。これにより、
        // 手作業でchannel.txtが壊れた場合(例: 複数行・末尾にゴミ)や、将来追加された
        // 未知の値が紛れ込んだ場合も、誤ったチャネルとして扱わずunknownに倒れる
        // (単体表 CheckDistChannelLogic の負の対照 case7/case8参照)。
        internal static string NormalizeDistChannel(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return UnknownDistChannel;
            string trimmed = raw.Trim().ToLowerInvariant();
            foreach (string known in KnownDistChannels)
            {
                if (trimmed == known) return known;
            }
            return UnknownDistChannel;
        }

        // ファイルI/Oを含むが、パスを外から渡せる形にして単体試験できるようにしてある
        // (--check-path-health の BuildPathFacts と同じ考え方)。読み取り失敗(ファイル無し・
        // 権限エラー等)は例外を握りつぶしてunknownへ倒す(診断ログの他の項目と同じ流儀)。
        internal static string ReadDistChannelFromFile(string filePath)
        {
            try
            {
                if (!File.Exists(filePath)) return UnknownDistChannel;
                return NormalizeDistChannel(File.ReadAllText(filePath, Encoding.UTF8));
            }
            catch (Exception)
            {
                return UnknownDistChannel;
            }
        }

        // appRoot直下の channel.txt を読む。settings_*.txt(ユーザー設定、アプリ自身が
        // 書き込む)とは異なり、こちらは配布側(devtools\stamp_channel.py)が
        // パッケージング時にのみ書く読み取り専用のマーカーで、アプリは一切書き込まない
        string ReadDistChannel()
        {
            return ReadDistChannelFromFile(Path.Combine(appRoot, "channel.txt"));
        }

        internal static bool CheckDistChannelLogic(out List<string> problems)
        {
            problems = new List<string>();

            // case1-4: 既知チャネルはそのまま採用(大文字小文字・前後空白を許容)
            if (NormalizeDistChannel("booth") != "booth") problems.Add("case1(booth): normalize failed");
            if (NormalizeDistChannel("  ITCH  \r\n") != "itch") problems.Add("case2(ITCH, mixed case+whitespace): normalize failed");
            if (NormalizeDistChannel("GitHub") != "github") problems.Add("case3(GitHub, mixed case): normalize failed");
            if (NormalizeDistChannel("dev") != "dev") problems.Add("case4(dev): normalize failed");

            // case5/6(負の対照): 空・nullはunknownへ倒れること
            if (NormalizeDistChannel("") != UnknownDistChannel) problems.Add("case5(empty string): expected unknown");
            if (NormalizeDistChannel(null) != UnknownDistChannel) problems.Add("case6(null): expected unknown");
            // 新チャネル追加漏れ等で誤ったラベルが付くのを防ぐ)
            if (NormalizeDistChannel("steam") != UnknownDistChannel) problems.Add("case7(unknown value 'steam'): expected unknown, must not pass through");

            // case8(負の対照): 部分一致で誤採用しないこと(channel.txtが壊れた場合の保険)
            if (NormalizeDistChannel("booth\nextra garbage") != UnknownDistChannel) problems.Add("case8(corrupted multi-line content): expected unknown, must not partial-match");

            // case9(正の対照、ファイルI/O経由): 実在するファイルの内容が正しく反映されること
            string tmpFile = Path.Combine(Path.GetTempPath(), "d2p_channel_check_" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                File.WriteAllText(tmpFile, "itch", new UTF8Encoding(false));
                if (ReadDistChannelFromFile(tmpFile) != "itch")
                    problems.Add("case9(file containing 'itch'): expected 'itch'");
            }
            finally
            {
                try { File.Delete(tmpFile); } catch (Exception) { }
            }

            // case10(負の対照、受入条件の核心): マーカーファイルが存在しないzip(=従来の
            // canonical zip・旧バージョン)を読んだ場合、必ずunknownへ安全に倒れること
            string missingFile = Path.Combine(Path.GetTempPath(), "d2p_channel_missing_" + Guid.NewGuid().ToString("N") + ".txt");
            if (ReadDistChannelFromFile(missingFile) != UnknownDistChannel)
                problems.Add("case10(marker file absent, i.e. legacy zip): expected unknown");

            return problems.Count == 0;
        }

        static void CheckDistChannelCli(string outDir)
        {
            Directory.CreateDirectory(outDir);
            List<string> problems;
            bool ok = CheckDistChannelLogic(out problems);
            var sb = new StringBuilder();
            sb.AppendLine("=== dist channel logic unit table (dev#260) ===");
            sb.AppendLine("result=" + (ok ? "PASS" : "FAIL"));
            foreach (string p in problems) sb.AppendLine("  " + p);
            File.WriteAllText(Path.Combine(outDir, "dist_channel_check.txt"), sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine(ok ? "DIST_CHANNEL_CHECK_OK" : "DIST_CHANNEL_CHECK_FAIL");
            Environment.Exit(ok ? 0 : 1);
        }

        // ---------------- dev#7: SanitizeForClipboardの単体表 ----------------
        // 実ユーザー報告4AL4M4GT(非%USERPROFILE%ドライブの絶対パス漏洩)を受けた三段構成
        // (work\issue_zero\i7\NOTES.md)の最終防衛段の検査。--check-i18n等と同じ「隠しCLI+
        // internal static純粋関数」パターンを使う(実exeをビルドして検査。dev#7の監査コメントが
        // 言及していた「Harness.cs(リフレクション経由)」は実在せず未実装だったため、
        // 既存の確立パターンに倣った)。
        // フィクスチャは全て架空の値(実在の個人情報は使わない)。
        internal static bool CheckSanitizeForClipboardLogic(out List<string> problems)
        {
            problems = new List<string>();

            // case1(正の対照、既存機能の無退行): %USERPROFILE%配下はこれまでどおり
            // トークン化される
            string up = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string underUp = Path.Combine(up, "Downloads", "avatar.vrm");
            string r1 = SanitizeForClipboard("input: " + underUp);
            if (!r1.Contains("%USERPROFILE%") || r1.Contains(up))
                problems.Add("case1(%USERPROFILE%配下): トークン化されない、または生パスが残った: " + r1);
            string r2 = SanitizeForClipboard("steamid: 76561198012345678");
            if (!r2.Contains("<SteamID>") || r2.Contains("76561198012345678"))
                problems.Add("case2(SteamID64): マスクされない: " + r2);

            // case3(正の対照、既存機能の無退行): アカウント名の単語境界一致
            string userName = Environment.UserName;
            if (!string.IsNullOrEmpty(userName) && userName.Length > 3)
            {
                string r3 = SanitizeForClipboard("path fragment: xxx-" + userName + "-yyy has " + userName + " alone");
                if (!r3.Contains("<user>") || r3.Contains(userName))
                    problems.Add("case3(ユーザー名の保険置換): マスクされない: " + r3);
            }

            // case4(核心、dev#7): 非%USERPROFILE%ドライブの絶対パス。実ユーザー報告
            // 4AL4M4GTの実例(Unity/VCCのインストール先・Steamライブラリ)を模した架空の
            // フィクスチャ(実在の個人情報は使わない)。旧実装はこれを一切マスクせず
            // 素通りしていた
            const string fakeUserFolder = "D:\\Users\\SampleTaro\\UnityProjects\\MyAvatarProject\\Assets\\avatar.prefab";
            string r4 = SanitizeForClipboard("Unity project: " + fakeUserFolder);
            if (r4.Contains(fakeUserFolder) || r4.Contains("SampleTaro"))
                problems.Add("case4(非UserProfileドライブの絶対パス、核心): 生パスまたはユーザー名が残った: " + r4);
            // case4b(診断可用性): マスク後も原因切り分けに使える拡張子情報は残ること
            if (!r4.Contains("ext=.prefab"))
                problems.Add("case4b(伏字化後の診断可用性): 拡張子(.prefab)の情報が失われた: " + r4);

            // case5(核心、dev#7): UNCパスも同様に非UserProfileの絶対パスとして漏れうる
            const string fakeUncPath = "\\\\BUILDSERVER\\share\\SampleHanako\\SteamLibrary\\steamapps\\common\\Palworld\\Pal-Windows.pak";
            string r5 = SanitizeForClipboard("Palworld pak: " + fakeUncPath);
            if (r5.Contains(fakeUncPath) || r5.Contains("SampleHanako"))
                problems.Add("case5(UNCパス): 生パスまたはユーザー名が残った: " + r5);

            // case6(負の対照): パスに見えない通常の文章・URLはマスクされず読めるままであること
            // (誤検知で診断本文を過剰に壊さないことの確認。"C:"のような単独ドライブ文字は
            // バックスラッシュを伴わないためマッチしない)
            string plain = "status: converting avatar, see https://example.com/help for C: drive info";
            string r6 = SanitizeForClipboard(plain);
            if (!r6.Contains("https://example.com/help"))
                problems.Add("case6(誤検知しないこと): 無関係な文字列まで壊れた: " + r6);
            if (SanitizeForClipboard("") != "") problems.Add("case7a(空文字列): 空文字列以外を返した");
            if (SanitizeForClipboard(null) != null) problems.Add("case7b(null): nullを返さなかった");

            return problems.Count == 0;
        }

        static void CheckSanitizeForClipboardCli(string outDir)
        {
            Directory.CreateDirectory(outDir);
            List<string> problems;
            bool ok = CheckSanitizeForClipboardLogic(out problems);
            var sb = new StringBuilder();
            sb.AppendLine("=== SanitizeForClipboard logic unit table (dev#7) ===");
            sb.AppendLine("result=" + (ok ? "PASS" : "FAIL"));
            foreach (string p in problems) sb.AppendLine("  " + p);
            File.WriteAllText(Path.Combine(outDir, "sanitize_clipboard_check.txt"), sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine(ok ? "SANITIZE_CLIPBOARD_CHECK_OK" : "SANITIZE_CLIPBOARD_CHECK_FAIL");
            Environment.Exit(ok ? 0 : 1);
        }

        // 診断ログ本文の組み立て。
        // 戻り値は**未伏字**。呼び出し元はクリップボードへ渡す直前に
        // 必ず SanitizeForClipboard() を通すこと(画面表示・ログファイルには適用しない方針のため)
        string BuildDiagnosticsText()
        {
            var sb = new StringBuilder();
            sb.AppendLine("--- Uchinoko for Palworld Bug Report Log ---");
            sb.AppendLine("version: " + ToolVersion);
            // dev#260: どの配布チャネル(booth/itch/github/dev/unknown)経由の入手かを記録。
            // 「os:」等と同じく技術ログ行(非翻訳、言語問わず固定英語ラベル)
            sb.AppendLine("channel: " + ReadDistChannel());
            sb.AppendLine("date: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            sb.AppendLine("os: " + GetOsDescription());
            // dev#87追記2(2026-07-29 コーディネーター指示): 表示に使っているUI言語と
            // OSロケールの両方を残す。目的は環境依存バグの診断ではなく、問い合わせ者
            // 本人の言語でサポート返信するため(judged by GetOsDescription()と違い、
            // これ自体は機体固有情報ではなく単なる表示設定+OSロケールなので毎回軽い)
            sb.AppendLine("lang: " + LangToCode(Strings.Current) + " (ui) / "
                + CultureInfo.CurrentUICulture.Name + " (os)");
            sb.AppendLine("avatar: " + (vrmBox.Text.Trim().Length > 0
                ? Path.GetFileName(vrmBox.Text.Trim()) : "(not selected)"));
            // dev#87(wp878991): 検出Palworld版・動作確認済み版の両方を必ず数字入りで
            // 残す(検出失敗時も"not found"の事実を残す)。EvaluateCompatNow()は
            // CheckPalworldVersionOnce()と同じ判定基準を使う共通経路(小さいファイル
            // 読み取りのみ、ネットワークアクセスなし・待ちなしで軽い)
            try
            {
                KnownGoodPalworld pcKnown;
                PalworldCompatStatus pcStatus = EvaluateCompatNow(out pcKnown);
                sb.AppendLine(PalworldCompat.BuildLogLine(pcKnown, pcStatus));
            }
            catch (Exception ex)
            {
                sb.AppendLine("palworld: check failed (" + ex.Message + ")");
            }
            sb.AppendLine(OtherPakSummaryLine());   // dev#98/#103
            sb.AppendLine("status: " + statusLabel.Text);
            sb.AppendLine("--- Execution Log (all work on this avatar, including across process steps) ---");
            sb.AppendLine(GetCappedSessionLog());
            return sb.ToString();
        }
        void CopyLogToClipboard()
        {
            try
            {
                // U-log: クリップボードに渡す直前だけサニタイズする(画面表示・ログファイルは元のまま)
                Clipboard.SetText(SanitizeForClipboard(BuildDiagnosticsText()));
                MessageBox.Show(T("MsgLogCopiedBody"), T("TitleLogCopied"));
            }
            catch (Exception ex)
            {
                MessageBox.Show(TF("MsgCopyFailedFormat", ex.Message));
            }
        }
        // クリップボードへ渡す文字列からユーザーを特定できる情報を伏せる。
        // 呼び出し元はコピー直前のみで使うこと(画面表示・ログファイルには適用しない)。
        // dev#7(2026-07-30): 三段構成(work\issue_zero\i7\NOTES.md)の最終防衛段。
        // convert.ps1/export_from_unity.ps1側のfactify(Mask-Path引退+各所factify)を
        // すり抜けた場合や、まだ手当てされていない出力元(将来判明する事故パターン含む)の
        // 保険として、既知フォルダ限定でなく任意ドライブの絶対パス/UNCパスを一般に
        // 検出する汎用ガード(手順5)を追加した。単体表はCheckSanitizeForClipboardLogic
        // (--check-sanitize-clipboard で検査可能、tests\shipcheck\test_sanitize_clipboard_cs.py)。
        // internal static(NormalizeDistChannel等と同じくI/O・インスタンス状態に依存しない
        // 純粋関数)にして、隠しCLIから直接呼べるようにしてある。
        internal static string SanitizeForClipboard(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;

            // 1) 既知フォルダのパスを伏せる。%LOCALAPPDATA% / %APPDATA% は %USERPROFILE% の
            //    サブフォルダなので、%USERPROFILE% を先に置換すると
            //    「%USERPROFILE%\AppData\Local」のような中途半端な結果になり伏字の意味が薄れる。
            //    そのため実際のパス文字列が長いものから順に置換する(決め打ちせず環境変数から取得)。
            List<string[]> folderMap = new List<string[]>();
            AddFolderToken(folderMap, Environment.SpecialFolder.LocalApplicationData, "%LOCALAPPDATA%");
            AddFolderToken(folderMap, Environment.SpecialFolder.ApplicationData, "%APPDATA%");
            AddFolderToken(folderMap, Environment.SpecialFolder.UserProfile, "%USERPROFILE%");

            // 長い順に並べ替え(要素数が数個なので単純な選択ソートで十分)
            for (int i = 0; i < folderMap.Count; i++)
            {
                for (int j = i + 1; j < folderMap.Count; j++)
                {
                    if (folderMap[j][0].Length > folderMap[i][0].Length)
                    {
                        string[] tmp = folderMap[i];
                        folderMap[i] = folderMap[j];
                        folderMap[j] = tmp;
                    }
                }
            }

            foreach (string[] kv in folderMap)
            {
                text = Regex.Replace(text, Regex.Escape(kv[0]), kv[1], RegexOptions.IgnoreCase);
            }

            // 2) SteamID64(7656119で始まる17桁の数字)
            text = Regex.Replace(text, @"\b7656119\d{10}\b", "<SteamID>");

            // 3) アカウント名がパス以外(プロセス名や作業フォルダ名の一部等)に露出している
            //    場合の保険。3文字以下の短い名前は他の単語を巻き込んで誤爆する恐れがあるため
            //    置換しない(例: アカウント名が "a" や "abc" のケース)
            string userName = Environment.UserName;
            if (!string.IsNullOrEmpty(userName) && userName.Length > 3)
            {
                text = Regex.Replace(text, "(?<![A-Za-z0-9_])" + Regex.Escape(userName) + "(?![A-Za-z0-9_])",
                    "<user>", RegexOptions.IgnoreCase);
            }

            // 4) PCのマシン名も同様の理由で保険として伏せる(短い名前は除外)
            string machineName = Environment.MachineName;
            if (!string.IsNullOrEmpty(machineName) && machineName.Length > 3)
            {
                text = Regex.Replace(text, "(?<![A-Za-z0-9_])" + Regex.Escape(machineName) + "(?![A-Za-z0-9_])",
                    "<machine>", RegexOptions.IgnoreCase);
            }

            // 5) dev#7: 汎用の最終防衛。上記1)は既知の特殊フォルダとの完全一致プレフィックス
            //    しか扱えず、%USERPROFILE%外の別ドライブ・任意フォルダ名(実ユーザー報告
            //    4AL4M4GTで実証: 非%USERPROFILE%ドライブのUnity/VCC・インストール先・
            //    Steamライブラリの絶対パス)は素通りしていた(監査 work\rd_23_audit\AUDIT.md
            //    指摘2)。ここで任意ドライブの絶対パス(X:\...)・UNCパス(\\server\share\...)を
            //    構造保存型(長さ・拡張子のみ)で伏せる。1)〜4)より後に実行することで、
            //    既に%USERPROFILE%等のトークンへ置換済みの文字列(先頭がドライブ文字や
            //    バックスラッシュではない)を誤って再度巻き込まない。
            text = GenericAbsolutePathRegex.Replace(text, m => FactifyGenericPath(m.Value));

            return text;
        }

        // 任意ドライブの絶対パス(例: D:\Users\...\avatar.prefab)またはUNCパス
        // (\\server\share\...)にマッチする。パス文字(空白は単語区切りとして1個までは許容し、
        // その後に空白またはカッコが続く場合はそこで打ち切る)を貪欲に消費する。
        // 例: "C:\Program Files\Unity\Unity.exe" は1つのパスとしてマッチするが、
        // "D:\foo\bar.log (see above)" は "D:\foo\bar.log" までで止まる
        // (直後の空白+"("の手前で打ち切り、後続の診断文まで巻き込まない)。
        // 過剰マッチ(非パス文字列を誤って消費する)は安全側なので許容し、
        // 過少マッチ(パスの一部が生で残る)だけを避ける設計。
        static readonly Regex GenericAbsolutePathRegex = new Regex(
            @"(?:[A-Za-z]:\\|\\\\)[^\s""'<>|?*\r\n]+(?:[ \t](?![ \t(),])[^\s""'<>|?*\r\n]+)*",
            RegexOptions.Compiled);

        // 生パスの代わりに、診断に要る「事実」だけを返す(convert.ps1のGet-PathFacts/
        // pipeline\py\path_privacy.pyと同じ「構造保存型の伏字化」の考え方)。
        // 拡張子は原因切り分けに有用(.pak/.prefab/.log等)かつ個人情報を含まないため残す。
        internal static string FactifyGenericPath(string rawPath)
        {
            if (string.IsNullOrEmpty(rawPath)) return rawPath;
            string ext = "";
            try { ext = Path.GetExtension(rawPath); } catch (Exception) { }
            // 異常に長い/記号だらけの「拡張子」はGetExtensionの誤爆(区切りの無い長い文字列
            // 等)の可能性があるため出さない
            if (ext == null || ext.Length == 0 || ext.Length > 10) ext = "";
            bool isUnc = rawPath.StartsWith(@"\\", StringComparison.Ordinal);
            return string.Format("<path len={0}{1}{2}>", rawPath.Length,
                isUnc ? " unc=true" : "",
                string.IsNullOrEmpty(ext) ? "" : " ext=" + ext);
        }

        static void AddFolderToken(List<string[]> map, Environment.SpecialFolder folder, string token)
        {
            string path = Environment.GetFolderPath(folder);
            // ルート直下等の異常に短い値は誤爆の恐れがあるため対象外にする
            if (!string.IsNullOrEmpty(path) && path.Length > 3)
            {
                map.Add(new string[] { path, token });
            }
        }

        void RemoveApplied()
        {
            if (IsGameRunning())
            {
                MessageBox.Show(T("MsgGameRunningRemove"));
                return;
            }
            string paks = PaksDir();
            if (paks == null) return;
            var records = LoadAppliedModRecords();
            bool local = HasLocalFiles(paks);
            if (local && !ChangeLocalInstall(paks, null)) return;
            if (!AnyManagedPakExists(paks, records))
            {
                if (local) SetAllModChecks(false);
                statusLabel.Text = T(local ? "StatusModRemoved" : "StatusNoModApplied");
                UpdateAppliedStatus();
                return;
            }
            string failedPath;
            Exception failure;
            if (!RemoveManagedPaks(paks, records, null, out failedPath, out failure))
            {
                ShowApplyFailure(T("LabelRemove"), failedPath, failure);
                return;
            }
            SaveAppliedModRecords(records);
            SetAllModChecks(false);
            UpdateAppliedStatus();
            statusLabel.Text = T("StatusModRemoved");
        }

        // ---------------- WP11(2026-07-27): ヘッドレス配線契約検査 ----------------
        // 「フル変換」クリックが実際に行う job.json生成 → convert.ps1起動 の配線
        // (2026-07-26のcp932事故はGUI経由の出力リダイレクトが引き金だった)を、
        // Unityクリック自動化なしで検査できるようにする隠しCLIモード。
        //
        // 使い方: Uchinoko.exe --emit-wiring <出力先dir> <appRootに使うリポジトリ直下>
        //
        // 実際にGUIが「フル変換」を押した時に呼ぶのと同じメソッド(WriteJob /
        // BuildConvertScriptPath / BuildConvertArgs / FindPwsh)をそのまま呼び出し、
        // その結果(job.jsonの中身、起動しようとするシェル・スクリプトパス・引数)を
        // ファイルへ書き出して終了する。convert.ps1は起動しない。GUIの見た目・
        // 通常起動時の動作(この分岐以外)には一切手を入れていない。
        //
        // 第2引数(repoRoot)について: 検査用にビルドしたexeは配布物と違う場所
        // (例: work\relgate\wp11\...\build\)に置かれるため、通常起動時のappRoot
        // 自動検出(コンストラクタの「exeの隣、無ければ親にpipeline\があるか」判定)
        // だけでは正しいリポジトリ直下を見つけられないことがある。配線検査が見たいのは
        // job.jsonの値そのもの(検体依存、この検査の対象外)ではなく「convert.ps1の
        // 実ファイルを正しいパスで指せているか」なので、appRoot/workRootをこの引数で
        // 明示上書きできるようにしている。WriteJob()等のロジック自体には一切手を
        // 入れていない。
        static void EmitWiring(string outDir, string repoRoot)
        {
            Directory.CreateDirectory(outDir);
            var form = new MainForm();
            form.appRoot = repoRoot;
            form.workRoot = Path.Combine(outDir, "work");
            form.vrmBox.Text = Path.Combine(outDir, "sample_avatar.vrm");

            string jobJson = form.WriteJob();
            string script = form.BuildConvertScriptPath();
            string args = form.BuildConvertArgs(script, jobJson, false, false);
            string shell = form.FindPwsh();

            string jobText;
            try { jobText = File.ReadAllText(jobJson, Encoding.UTF8); }
            catch (Exception ex) { jobText = "<job.json読み込み失敗: " + ex.Message + ">"; }

            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.AppendFormat("  \"job_json_path\": \"{0}\",\n", WiringJsonEscape(jobJson));
            sb.AppendFormat("  \"shell\": \"{0}\",\n", WiringJsonEscape(shell));
            sb.AppendFormat("  \"script\": \"{0}\",\n", WiringJsonEscape(script));
            sb.AppendFormat("  \"args\": \"{0}\"\n", WiringJsonEscape(args));
            sb.Append("}\n");
            File.WriteAllText(Path.Combine(outDir, "wiring.json"), sb.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(outDir, "job.json"), jobText, new UTF8Encoding(false));

            Console.WriteLine("EMIT_WIRING_OK");
        }

        static string WiringJsonEscape(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
        // ---------------- dev#29: 辞書完全性 + 言語判定の機械検査(隠しCLI) ----------------
        // 使い方: Uchinoko.exe --check-i18n <出力先dir>
        //
        // 1) Strings.Table の全キーが5言語(ja/en/ko/zh-TW/zh-CN)とも非空文字列を
        //    持つことを検査する(受入条件2: 辞書の完全性)。
        // 2) DetectLangFromCulture()の単体表(ja/ko/zh-TW/zh-CN/en/その他/不正の7ケース、
        //    受入条件5)を実行し、期待値と突き合わせる。
        // どちらも純粋な検査(ファイル書き込み・ネットワーク等の副作用なし)。
        // 結果は i18n_check.txt へ書き出し、両方PASSならI18N_CHECK_OK/exit 0、
        // どちらか1つでもFAILならI18N_CHECK_FAIL/exit 1を返す。

        /// <summary>Strings.Table の全キーが5要素とも非空かを検査する純関数。
        /// problemsに違反箇所(キー名+詳細)を積む。戻り値は「問題ゼロ」かどうか。</summary>
        internal static bool CheckDictionaryCompleteness(out List<string> problems)
        {
            problems = new List<string>();
            foreach (KeyValuePair<string, string[]> kv in Strings.Table)
            {
                if (kv.Value == null || kv.Value.Length != 5)
                {
                    problems.Add(kv.Key + ": expected 5 language entries, got " +
                        (kv.Value == null ? "null" : kv.Value.Length.ToString()));
                    continue;
                }
                for (int i = 0; i < kv.Value.Length; i++)
                {
                    if (string.IsNullOrEmpty(kv.Value[i]))
                        problems.Add(kv.Key + ": empty at index " + i + " (" + ((Lang)i) + ")");
                }
            }
            return problems.Count == 0;
        }

        static void CheckI18nCli(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var sb = new StringBuilder();

            List<string> problems;
            bool dictOk = CheckDictionaryCompleteness(out problems);
            sb.AppendLine("=== dictionary completeness ===");
            sb.AppendLine("total_keys=" + Strings.Table.Count);
            sb.AppendLine("result=" + (dictOk ? "PASS" : "FAIL"));
            foreach (string p in problems) sb.AppendLine("  " + p);
            sb.AppendLine();

            sb.AppendLine("=== DetectLangFromCulture unit table (7 cases) ===");
            // ja / ko / zh-TW / zh-CN / en / その他 / 不正(null) の7ケース(受入条件5)
            string[] inputs = { "ja-JP", "ko-KR", "zh-TW", "zh-CN", "en-US", "fr-FR", null };
            Lang[] expected = { Lang.Ja, Lang.Ko, Lang.ZhTW, Lang.ZhCN, Lang.En, Lang.En, Lang.En };
            string[] caseLabel = { "ja", "ko", "zh-TW", "zh-CN", "en", "other(fr-FR)", "invalid(null)" };
            bool langOk = true;
            for (int i = 0; i < inputs.Length; i++)
            {
                Lang actual = DetectLangFromCulture(inputs[i]);
                bool ok = actual == expected[i];
                if (!ok) langOk = false;
                sb.AppendLine(string.Format("  case={0,-14} input={1,-8} expected={2,-6} actual={3,-6} {4}",
                    caseLabel[i], inputs[i] ?? "<null>", expected[i], actual, ok ? "OK" : "FAIL"));
            }
            sb.AppendLine();

            sb.AppendLine("=== S(key, lang) explicit-language lookup unit table (dev#150系実機テスト由来、dev#218で対象キー入替) ===");
            // dev#150系実機テストの動機だった確認MessageBox(MsgLanguageSaved/
            // TitleLanguageSetting)はdev#218で廃止し、辞書からも削除済み(完全に
            // 死んだキーを検査対象に残さない)。ただしS(key, lang)自体(Strings.Current
            // に依存せず引数のlangだけで文字列を返す)は他の生きた用途(langCombo選択時の
            // ApplyLanguage、CheckApplyLanguageLogicのTipLanguageSwitch検査等)で
            // 引き続き使われているため、その回帰検査として現役キー2つで代替する。
            Lang savedCurrent = Strings.Current;
            bool langSwitchOk = true;
            try
            {
                string[] checkKeys = { "LabelLanguage", "TipLanguageSwitch" };
                Lang[] allLangs = { Lang.Ja, Lang.En, Lang.Ko, Lang.ZhTW, Lang.ZhCN };
                foreach (string key in checkKeys)
                {
                    string[] table = Strings.Table[key];
                    // Currentをテスト対象と無関係な値に固定し、S(key, lang)がCurrentを
                    // 見ていない(=引数のlangだけで決まる)ことを積極的に確認する。
                    Strings.Current = Lang.Ja;
                    foreach (Lang lang in allLangs)
                    {
                        string expectedText = table[(int)lang];
                        string actual = Strings.S(key, lang);
                        bool ok = actual == expectedText;
                        if (!ok) langSwitchOk = false;
                        sb.AppendLine(string.Format("  key={0,-20} lang={1,-6} expected_matches_actual={2}",
                            key, lang, ok ? "OK" : "FAIL(expected=" + expectedText + " actual=" + actual + ")"));
                    }
                    // 負の対照: Current(Ja固定のまま)とEn選択時の結果が実際に異なることを
                    // 確認する(=もしS(key,lang)が内部でCurrentへフォールバックしていたら
                    // ここで一致してしまい検出できる)。ただし2026-07-30裁定でLabelLanguageは
                    // 全言語で"Language"に統一されたため、この特定キーはJa/Enの辞書値自体が
                    // 一致しており、この負の対照では原理的にCurrent依存バグを検出できない
                    // (一致=バグ、を意味しない)。辞書値が実際に異なるキーに限って対照を実施する
                    // (TipLanguageSwitchは引き続き言語ごとに異なる文言なので有効)。
                    if (table[(int)Lang.Ja] == table[(int)Lang.En])
                    {
                        sb.AppendLine(string.Format(
                            "  negative control: key={0,-20} skipped(Ja/En辞書値が意図的に同一のため対照不能)",
                            key));
                    }
                    else
                    {
                        string viaCurrent = Strings.S(key);
                        string viaEn = Strings.S(key, Lang.En);
                        bool differs = viaCurrent != viaEn;
                        if (!differs) langSwitchOk = false;
                        sb.AppendLine(string.Format("  negative control: key={0,-20} S(key)!=S(key,En) -> {1}",
                            key, differs ? "OK(異なる=Currentに依存していない)" : "FAIL(一致=Current依存のバグが残っている)"));
                    }
                }
            }
            finally
            {
                Strings.Current = savedCurrent;
            }
            sb.AppendLine();

            bool overallOk = dictOk && langOk && langSwitchOk;
            sb.AppendLine("=== overall ===");
            sb.AppendLine(overallOk ? "I18N_CHECK_OK" : "I18N_CHECK_FAIL");

            File.WriteAllText(Path.Combine(outDir, "i18n_check.txt"), sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine(overallOk ? "I18N_CHECK_OK" : "I18N_CHECK_FAIL");
            Environment.Exit(overallOk ? 0 : 1);
        }

        // ---------------- dev#236: Blenderセットアップ判定の単体表(隠しCLI) ----------------
        // 使い方: Uchinoko.exe --check-blender-setup-decision <出力先dir>
        //
        // 背景: dev#236でモーダル(BlenderSetupDialog)を撤去し、EnsureBlenderReadyOnStartup()
        // をバックグラウンド化した際、実際に何をすべきか(即readyか/フル取得が必要か/
        // 開発環境で手詰まりか)を決める分岐をDecideBlenderSetupAction()という純関数へ
        // 切り出した(ファイルI/O・プロセス起動を一切含まない、bool3個->enum1個)。
        // ここではその全8通りの入力組み合わせを総当たりし、期待値と突き合わせる
        // (--check-i18nと同じ動機・同じ手口。tests\shipcheck\test_blender_setup_decision_cs.py
        // からsubprocessで呼ばれる)。
        //
        // 期待値の根拠:
        //   - ensurePs1が無い(開発チェックアウト等)場合、checkOnlyValidの値に関わらず
        //     exeの有無だけで決まる(旧実装からの踏襲。マーカー検証はensurePs1側の
        //     責務なので、そのスクリプト自体が無ければ検証しようがない)
        //   - ensurePs1がある場合、exeがあってcheckOnlyValid(=Test-D2PMarkerValid相当)が
        //     trueの時だけReadyNoAction。それ以外(exe無し、またはマーカー無効)は
        //     NeedFullSetup(dev#230対策: 「exeがあるだけ」でreadyにしない、が核心)
        internal static bool CheckBlenderSetupDecisionLogic(out List<string> problems)
        {
            problems = new List<string>();
            // (ensurePs1Exists, blenderExeExists, checkOnlyValid, expected)
            var cases = new[]
            {
                Tuple.Create(false, false, false, BlenderSetupAction.DevNotFoundNoScript),
                Tuple.Create(false, false, true,  BlenderSetupAction.DevNotFoundNoScript),
                Tuple.Create(false, true,  false, BlenderSetupAction.ReadyNoAction),
                Tuple.Create(false, true,  true,  BlenderSetupAction.ReadyNoAction),
                Tuple.Create(true,  false, false, BlenderSetupAction.NeedFullSetup),
                Tuple.Create(true,  false, true,  BlenderSetupAction.NeedFullSetup),
                // dev#230の核心: exeはあるがマーカー無効 -> 即readyにせず必ずフル実行
                Tuple.Create(true,  true,  false, BlenderSetupAction.NeedFullSetup),
                Tuple.Create(true,  true,  true,  BlenderSetupAction.ReadyNoAction),
            };
            foreach (var c in cases)
            {
                BlenderSetupAction actual =
                    DecideBlenderSetupAction(c.Item1, c.Item2, c.Item3);
                if (actual != c.Item4)
                {
                    problems.Add(string.Format(
                        "ensurePs1Exists={0} blenderExeExists={1} checkOnlyValid={2}: expected={3} actual={4}",
                        c.Item1, c.Item2, c.Item3, c.Item4, actual));
                }
            }
            return problems.Count == 0;
        }

        static void CheckBlenderSetupDecisionCli(string outDir)
        {
            Directory.CreateDirectory(outDir);
            List<string> problems;
            bool ok = CheckBlenderSetupDecisionLogic(out problems);
            var sb = new StringBuilder();
            sb.AppendLine("=== DecideBlenderSetupAction unit table (dev#236, 8 cases) ===");
            sb.AppendLine("result=" + (ok ? "PASS" : "FAIL"));
            foreach (string p in problems) sb.AppendLine("  " + p);
            File.WriteAllText(Path.Combine(outDir, "blender_setup_decision_check.txt"), sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine(ok ? "BLENDER_SETUP_DECISION_CHECK_OK" : "BLENDER_SETUP_DECISION_CHECK_FAIL");
            Environment.Exit(ok ? 0 : 1);
        }

        // ---------------- dev#288 WP-UXIMPL(2026-07-30): 進捗中間マーカー+早期プレビュー
        // 反映(提案2・3)の単体試験+負の対照(隠しCLI) ----------------
        // 使い方: Uchinoko.exe --check-progress-relay <出力先dir>
        //
        // 背景: 提案2(Phase1完了=39%到達時にLoadPreviews(jobDir)を1回だけ呼ぶ)と
        // 提案3(96%ラベルを「preflight完了済みの事後表示」だと分かる文言へ変更)は
        // どちらもAppendLog()内の##PROGRESS##処理(2026-07-30改修)に閉じている。
        // 実プロセス・実Blender・GUI表示を一切使わず、AppendLog()へ直接
        // ##PROGRESS##行を渡して機械検査する(既存の--check-blender-setup-decision等と
        // 同じ動機。かつてここにあった--check-warm-startupはSignPath審査対応
        // (2026-07-31)でdevtools\shipcheck_src\へ分離済み)。
        //   1) 正: pct=39到達でLoadPreviews()が実際に呼ばれ、previewFront/Side.Image
        //      が非nullになること(=「実装した」だけでなく「効いている」ことの確認)。
        //   2) 正(1回だけ): pct=39到達後、別のpct(58)がもう一度来てもLoadPreviews()を
        //      再度呼ばない(previewFront.Imageの参照が変わらないことで確認。同じ内容の
        //      画像でもLoadPreviews()は毎回新しいImageインスタンスを作るため、再呼び出しが
        //      あれば参照は必ず変わる)。
        //   3) 負の対照①(境界): pct=38(39未満)ではLoadPreviews()を呼ばないこと。
        //      これが無いと「常にプレビューを読み込むだけの無条件コード」でも
        //      ケース1だけは偶然PASSしてしまう(検査の空洞化を防ぐ)。
        //   4) 負の対照②(既存ガードの回帰確認): runningProc==nullなら##PROGRESS##
        //      ブロック自体が丸ごとスキップされる既存仕様(2026-07-26以前からの実装)が、
        //      今回の改修後も壊れていないこと(busyBar/statusLabel/previewのいずれも
        //      変化しないこと)。
        //   5) 提案3: pct=96 + 新ラベル("Packaging complete, verifying result")を
        //      渡すと、statusLabel.Textが期待どおり整形されること。
        internal static bool RunProgressRelayChecks(string outDir, out List<string> problems)
        {
            problems = new List<string>();
            Directory.CreateDirectory(outDir);
            var form = new MainForm();
            form.runningProc = new Process();   // Start()はしない。非null判定だけが対象

            // ---- 準備: プレビュー画像2枚(前面・側面)を用意 ----
            string jobDir = Path.Combine(outDir, "job1");
            string convertedDir = Path.Combine(jobDir, "converted");
            Directory.CreateDirectory(convertedDir);
            string frontPath = Path.Combine(convertedDir, "preview_male_stand.png");
            string sidePath = Path.Combine(convertedDir, "preview_male_stand_side.png");
            using (var bmp = new Bitmap(2, 2))
            {
                bmp.Save(frontPath, System.Drawing.Imaging.ImageFormat.Png);
                bmp.Save(sidePath, System.Drawing.Imaging.ImageFormat.Png);
            }

            // ---- case3(負の対照①、先にやる): pct=38(39未満)ではまだ読み込まれない ----
            form.currentPipelineJobDir = jobDir;
            form.earlyPreviewLoadedThisRun = false;
            form.AppendLog("##PROGRESS## 38 Retargeting skeleton + preview (parallel: Male, Female)");
            if (form.previewFront.Image != null || form.previewSide.Image != null)
                problems.Add("case3(負の対照①): pct=38(39未満)なのにLoadPreviews()が呼ばれてしまった"
                    + "(常時読み込みの無条件実装との区別ができていない疑い)");
            if (form.earlyPreviewLoadedThisRun)
                problems.Add("case3: pct=38でearlyPreviewLoadedThisRunがtrueになった(境界条件が39でない疑い)");

            // ---- case1(正): pct=39到達でLoadPreviews()が実際に効く ----
            form.AppendLog("##PROGRESS## 39 Skeleton + preview complete (parallel)");
            if (form.previewFront.Image == null)
                problems.Add("case1: pct=39到達後もpreviewFront.Imageがnullのまま(LoadPreviews()が効いていない)");
            if (form.previewSide.Image == null)
                problems.Add("case1: pct=39到達後もpreviewSide.Imageがnullのまま(LoadPreviews()が効いていない)");
            if (!form.earlyPreviewLoadedThisRun)
                problems.Add("case1: pct=39到達後もearlyPreviewLoadedThisRunがfalseのまま");
            if (form.busyBar.Value != 39)
                problems.Add("case1: busyBar.Valueが39になっていない(実測=" + form.busyBar.Value + ")");

            // ---- case2(正、1回だけ): 別のpct(58)が来てもLoadPreviews()を再度呼ばない ----
            object frontRefBefore = form.previewFront.Image;
            object sideRefBefore = form.previewSide.Image;
            form.AppendLog("##PROGRESS## 58 Preparing template assets");
            if (!ReferenceEquals(form.previewFront.Image, frontRefBefore)
                || !ReferenceEquals(form.previewSide.Image, sideRefBefore))
                problems.Add("case2: pct=58(2回目の39%以上到達)でLoadPreviews()が再度呼ばれた"
                    + "(Imageの参照が変わった=「1回だけ」の制約が効いていない)");

            // ---- case4(負の対照②、既存ガードの回帰確認): runningProc==nullなら丸ごとskip ----
            var form2 = new MainForm();
            form2.runningProc = null;
            form2.currentPipelineJobDir = jobDir;
            form2.earlyPreviewLoadedThisRun = false;
            int barBefore = form2.busyBar.Value;
            form2.AppendLog("##PROGRESS## 39 Skeleton + preview complete (parallel)");
            if (form2.busyBar.Value != barBefore)
                problems.Add("case4(負の対照②): runningProc==nullなのにbusyBar.Valueが変化した"
                    + "(既存の実行中ガードが壊れている)");
            if (form2.previewFront.Image != null)
                problems.Add("case4(負の対照②): runningProc==nullなのにLoadPreviews()が呼ばれてしまった");
            if (form2.earlyPreviewLoadedThisRun)
                problems.Add("case4(負の対照②): runningProc==nullなのにearlyPreviewLoadedThisRunがtrueになった");

            // ---- case5(提案3): 96%の新ラベルがstatusLabelへ正しく整形されること ----
            var form3 = new MainForm();
            // dev#304裁定Aで進捗ラベルが翻訳対象になったため、statusLabel.Textは
            // Strings.Currentに依存するようになった(MainForm()コンストラクタが
            // 実行環境のCultureInfoから初期値を決めるため、開発機のOS言語設定に
            // よってこの単体表の期待値が揺れてしまう)。この単体表は「整形ロジック
            // 自体」の検査なので、言語をEnへ明示的に固定して決定的にする
            // (English側のProgressLabelsエントリは原文と同一の文字列にしてあるため、
            // 期待値の文字列自体はdev#304適用前と変わらない)。
            Strings.Current = Lang.En;
            form3.runningProc = new Process();
            form3.AppendLog("##PROGRESS## 96 Packaging complete, verifying result");
            string expectedStatus96 = "Packaging complete, verifying result... (96%)";
            if (form3.statusLabel.Text != expectedStatus96)
                problems.Add("case5: 96%のstatusLabel.Textが期待と異なる: 実測="
                    + form3.statusLabel.Text + " 期待=" + expectedStatus96);
            if (form3.busyBar.Value != 96)
                problems.Add("case5: busyBar.Valueが96になっていない(実測=" + form3.busyBar.Value + ")");

            return problems.Count == 0;
        }

        static void CheckProgressRelayCli(string outDir)
        {
            Directory.CreateDirectory(outDir);
            List<string> problems;
            bool ok = RunProgressRelayChecks(outDir, out problems);
            var sb = new StringBuilder();
            sb.AppendLine("=== progress relay + early preview reload wiring check (dev#288 WP-UXIMPL) ===");
            sb.AppendLine("result=" + (ok ? "PASS" : "FAIL"));
            foreach (string p in problems) sb.AppendLine("  " + p);
            File.WriteAllText(Path.Combine(outDir, "progress_relay_check.txt"), sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine(ok ? "PROGRESS_RELAY_CHECK_OK" : "PROGRESS_RELAY_CHECK_FAIL");
            Environment.Exit(ok ? 0 : 1);
        }

        // ---------------- dev#304裁定A(2026-07-30): 進捗ラベル辞書化の単体試験+
        // 負の対照(隠しCLI) ----------------
        // 使い方: Uchinoko.exe --check-progress-label-i18n <出力先dir>
        //
        // --check-progress-relay(PR#307)と同じ動機・同じ手口を踏襲した拡張(WP-LABELI18N
        // 安全制約「先例に倣い拡張してよい」)。画面・実プロセス・ネットワークI/Oを
        // 一切使わず、Strings.TranslateProgressLabel()系の純関数とAppendLog()経由の
        // 統合経路を機械検査する:
        //   1) 辞書完全性: ProgressLabels/ProgressLabelTemplatesの全エントリが
        //      5言語とも非空であること(Strings.Tableに対する既存CheckDictionaryCompleteness
        //      と同じ検査をこの辞書にも適用する)。
        //   2) 正: 既知ラベルが実際に5言語それぞれで翻訳されること(en以外は原文と
        //      異なること、enは原文と同一であること=既存試験の期待文字列を変えない
        //      設計上の要請)。
        //   3) 正(動的テンプレート): 性別名などの可変部を含むラベルが、可変部は
        //      そのまま・静的部分だけ翻訳されること。
        //   4) 負の対照①(未知ラベル): 辞書に無いラベルは原文のままフォールバックする
        //      こと(無表示・"??"マーカーにならないこと)。
        //   5) 負の対照②(辞書エントリを意図的に破壊): TranslateProgressLabelFrom()へ
        //      テスト専用の壊れた辞書(全言語空文字列のエントリ、5要素に満たない配列)
        //      を注入し、例外を投げず・空文字列にもならず、原文へフォールバックする
        //      ことを確認する(検査自体がフォールバックの機能を検出できることの証明)。
        //   6) 統合(「実装した」と「効いている」の区別): AppendLog()経由でstatusLabel.Text
        //      が既知ラベルは翻訳され、未知ラベルは原文のまま出ることを確認する
        //      (純関数のテストだけでなく実際の配線を確認する)。
        internal static bool RunProgressLabelI18nChecks(out List<string> problems)
        {
            problems = new List<string>();

            // ---- case1: ProgressLabels/ProgressLabelTemplatesの辞書完全性 ----
            foreach (KeyValuePair<string, string[]> kv in Strings.ProgressLabels)
            {
                if (kv.Value == null || kv.Value.Length != 5)
                {
                    problems.Add("case1(完全性): " + kv.Key + ": 5言語ぶんの配列が無い(実測="
                        + (kv.Value == null ? "null" : kv.Value.Length.ToString()) + ")");
                    continue;
                }
                for (int i = 0; i < kv.Value.Length; i++)
                {
                    if (string.IsNullOrEmpty(kv.Value[i]))
                        problems.Add("case1(完全性): " + kv.Key + ": index " + i + " ("
                            + ((Lang)i) + ") が空");
                }
            }
            foreach (Strings.ProgressLabelTemplate t in Strings.ProgressLabelTemplates)
            {
                if (t.Format == null || t.Format.Length != 5)
                {
                    problems.Add("case1(完全性): テンプレート " + t.Pattern + ": 5言語ぶんの配列が無い");
                    continue;
                }
                for (int i = 0; i < t.Format.Length; i++)
                {
                    if (string.IsNullOrEmpty(t.Format[i]))
                        problems.Add("case1(完全性): テンプレート " + t.Pattern + ": index " + i
                            + " (" + ((Lang)i) + ") が空");
                }
            }

            // ---- case2(正): 既知ラベルが5言語それぞれで翻訳される。enは原文と同一 ----
            const string knownRaw = "Preparing";
            string enTranslated = Strings.TranslateProgressLabel(knownRaw, Lang.En);
            if (enTranslated != knownRaw)
                problems.Add("case2: En訳が原文と異なる(設計上は原文と同一のはず): 実測="
                    + enTranslated);
            Lang[] nonEnglish = { Lang.Ja, Lang.Ko, Lang.ZhTW, Lang.ZhCN };
            foreach (Lang lang in nonEnglish)
            {
                string translated = Strings.TranslateProgressLabel(knownRaw, lang);
                if (translated == knownRaw)
                    problems.Add("case2: " + lang + "訳が原文のまま(翻訳されていない): " + translated);
                if (string.IsNullOrEmpty(translated))
                    problems.Add("case2: " + lang + "訳が空文字列(フォールバックが壊れている)");
            }

            // ---- case3(正、動的テンプレート): 可変部(性別名)はそのまま・静的部分だけ翻訳 ----
            string dynRaw = "Retargeting skeleton (Female)";
            string dynJa = Strings.TranslateProgressLabel(dynRaw, Lang.Ja);
            if (!dynJa.Contains("Female"))
                problems.Add("case3: 動的テンプレートで可変部(Female)が失われた: 実測=" + dynJa);
            if (dynJa == dynRaw)
                problems.Add("case3: 動的テンプレートの静的部分が翻訳されていない(原文のまま): " + dynJa);
            string dynEn = Strings.TranslateProgressLabel(dynRaw, Lang.En);
            if (dynEn != dynRaw)
                problems.Add("case3: 動的テンプレートのEn訳が原文と異なる(設計上は原文と同一のはず): "
                    + dynEn);

            // ---- case4(負の対照①): 辞書に無いラベルは原文のままフォールバック ----
            const string unknownRaw = "This label is intentionally absent from the dictionary";
            foreach (Lang lang in new[] { Lang.Ja, Lang.En, Lang.Ko, Lang.ZhTW, Lang.ZhCN })
            {
                string translated = Strings.TranslateProgressLabel(unknownRaw, lang);
                if (translated != unknownRaw)
                    problems.Add("case4(負の対照①): " + lang + "で未知ラベルが原文と異なる文字列になった"
                        + "(無表示/誤表示の疑い): 実測=" + translated);
            }

            // ---- case5(負の対照②): 辞書エントリを意図的に破壊してもフォールバックが機能する ----
            // 全言語空文字列のエントリ(実運用では起きないはずの壊れ方)。
            var brokenTable = new Dictionary<string, string[]> {
                { "Broken all-empty", new[] { "", "", "", "", "" } },
                { "Broken short array", new[] { "短い配列" } },   // 5要素未満(想定外の壊れ方)
            };
            string brokenResult1 = Strings.TranslateProgressLabelFrom(
                "Broken all-empty", Lang.Ja, brokenTable, Strings.ProgressLabelTemplates);
            if (brokenResult1 != "Broken all-empty")
                problems.Add("case5(負の対照②): 全言語空のエントリで原文フォールバックが機能しなかった: 実測="
                    + brokenResult1);
            // Lang.Ko(index 2)は1要素配列の範囲外 -> index0へのフォールバック分岐を通る
            // (Lang.Jaのindex 0で試すと範囲内アクセスになってしまい、この分岐を検査できない)
            string brokenResult2 = Strings.TranslateProgressLabelFrom(
                "Broken short array", Lang.Ko, brokenTable, Strings.ProgressLabelTemplates);
            if (brokenResult2 != "短い配列")
                problems.Add("case5(負の対照②): 短い配列でindex0へのフォールバックが機能しなかった: 実測="
                    + brokenResult2);
            // さらに壊した場合(index0も空): 例外を投げず原文へ落ちること
            var brokenTable2 = new Dictionary<string, string[]> {
                { "Broken empty index0", new string[0] },
            };
            string brokenResult3 = Strings.TranslateProgressLabelFrom(
                "Broken empty index0", Lang.Ja, brokenTable2, Strings.ProgressLabelTemplates);
            if (brokenResult3 != "Broken empty index0")
                problems.Add("case5(負の対照②): 0要素配列で原文フォールバックが機能しなかった: 実測="
                    + brokenResult3);

            // ---- case6(統合): AppendLog()経由でstatusLabel.Textが実際に翻訳される ----
            Lang savedCurrent = Strings.Current;
            try
            {
                var form = new MainForm();
                form.runningProc = new Process();
                Strings.Current = Lang.Ja;
                form.AppendLog("##PROGRESS## 55 Generating MOD files");
                string expectedJa = Strings.ProgressLabels["Generating MOD files"][(int)Lang.Ja]
                    + "... (55%)";
                if (form.statusLabel.Text != expectedJa)
                    problems.Add("case6(統合、既知ラベル): Ja表示でstatusLabel.Textが期待と異なる: 実測="
                        + form.statusLabel.Text + " 期待=" + expectedJa);

                // ---- case7(統合、負の対照): 未知ラベルはAppendLog経由でも原文のまま出る ----
                var form2 = new MainForm();
                form2.runningProc = new Process();
                Strings.Current = Lang.Ja;
                form2.AppendLog("##PROGRESS## 70 " + unknownRaw);
                string expectedUnknown = unknownRaw + "... (70%)";
                if (form2.statusLabel.Text != expectedUnknown)
                    problems.Add("case7(統合、未知ラベル): Ja表示でも原文フォールバックされるはずが異なる: 実測="
                        + form2.statusLabel.Text + " 期待=" + expectedUnknown);
            }
            finally
            {
                Strings.Current = savedCurrent;
            }

            return problems.Count == 0;
        }

        static void CheckProgressLabelI18nCli(string outDir)
        {
            Directory.CreateDirectory(outDir);
            List<string> problems;
            bool ok = RunProgressLabelI18nChecks(out problems);
            var sb = new StringBuilder();
            sb.AppendLine("=== progress label i18n dictionary check (dev#304 裁定A) ===");
            sb.AppendLine("progress_label_count=" + Strings.ProgressLabels.Count);
            sb.AppendLine("progress_label_template_count=" + Strings.ProgressLabelTemplates.Length);
            sb.AppendLine("result=" + (ok ? "PASS" : "FAIL"));
            foreach (string p in problems) sb.AppendLine("  " + p);
            File.WriteAllText(Path.Combine(outDir, "progress_label_i18n_check.txt"), sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine(ok ? "PROGRESS_LABEL_I18N_CHECK_OK" : "PROGRESS_LABEL_I18N_CHECK_FAIL");
            Environment.Exit(ok ? 0 : 1);
        }

        // ---------------- dev#87/#89/#91(wp878991): PalworldCompat単体表(隠しCLI) ----------------
        // 使い方: Uchinoko.exe --check-palworld-compat <出力先dir>
        //
        // PalworldCompat(このファイル末尾の独立静的クラス)の判定ロジックを、画面を
        // 出さず・実機のPalworldインストールも使わずに検査する(--check-i18nと同じ動機:
        // C#にはこのリポジトリで使えるNuGet/xUnit系のテストランナーが無いため、
        // ビルド済みexeへ隠しCLIとして仕込み、python側のpytestからsubprocessで
        // 呼び出して合否をアサートする ―― tests\shipcheck\test_palworld_compat_cs.py 参照)。
        //
        // 受入ゲート項目1(判定ロジックの各分岐)との対応:
        //   case1   … 既知pakハッシュ(buildid+pakサイズの組)一致
        //   case3   … 抽出物マニフェスト一致(版番号は未知でもよい)
        //   case4/8 … 負の対照(未知版+抽出物不一致 / 同梱リスト空)
        internal static bool CheckPalworldCompatLogic(out List<string> problems)
        {
            problems = new List<string>();
            const string bundledJson = "{\"known_versions\":[{\"build_id\":\"111\",\"pak_size\":1000,"
                + "\"label\":\"1.0.1\"}],\"known_vanilla_manifest_sha256\":[\"aaaa\"]}";

            // case1: 既知版番号(buildid+pakサイズ)に一致 -> 警告しない
            {
                var known = PalworldCompat.MergeKnownGood(bundledJson);
                var det = new PalworldDetection { Detected = true, BuildId = "111", PakSize = 1000 };
                var st = PalworldCompat.Evaluate(known, det, null);
                if (!(st.Detected && st.KnownVersion && !st.ShouldWarn))
                    problems.Add("case1(known version): unexpected status ShouldWarn=" + st.ShouldWarn);
            }
            // case3(dev#91の核心): 版番号は未知でも抽出物マニフェストが既知一致なら警告しない
            {
                var known = PalworldCompat.MergeKnownGood(bundledJson);
                var det = new PalworldDetection { Detected = true, BuildId = "999", PakSize = 9999 };
                var st = PalworldCompat.Evaluate(known, det, "aaaa");
                if (!(st.ManifestAvailable && st.KnownManifest && !st.ShouldWarn))
                    problems.Add("case3(known manifest, unknown version): unexpected status ShouldWarn=" + st.ShouldWarn);
            }

            // case4(負の対照①): 未知版+抽出物マニフェストも不一致 -> 警告する
            {
                var known = PalworldCompat.MergeKnownGood(bundledJson);
                var det = new PalworldDetection { Detected = true, BuildId = "999", PakSize = 9999 };
                var st = PalworldCompat.Evaluate(known, det, "zzzz");
                if (!(st.ShouldWarn && st.ManifestAvailable && !st.KnownManifest))
                    problems.Add("case4(negative control: unknown version+manifest mismatch): "
                        + "should warn but ShouldWarn=" + st.ShouldWarn);
            }

            // case5: マニフェスト未取得(null) -> 警告する側に倒れる(待つかはCheckPalworldVersionOnce側の責務)
            {
                var known = PalworldCompat.MergeKnownGood(bundledJson);
                var det = new PalworldDetection { Detected = true, BuildId = "999", PakSize = 9999 };
                var st = PalworldCompat.Evaluate(known, det, null);
                if (!(st.ShouldWarn && !st.ManifestAvailable))
                    problems.Add("case5(manifest not available yet): unexpected status ShouldWarn=" + st.ShouldWarn);
            }

            // case6: 判定不能(Paksフォルダが見つからない) -> 従来どおり黙って動く(警告しない)
            {
                var known = PalworldCompat.MergeKnownGood(bundledJson);
                var det = new PalworldDetection { Detected = false };
                var st = PalworldCompat.Evaluate(known, det, null);
                if (!(!st.Detected && !st.ShouldWarn))
                    problems.Add("case6(undetectable): unexpected status Detected=" + st.Detected
                        + " ShouldWarn=" + st.ShouldWarn);
            }
            {
                var known = PalworldCompat.MergeKnownGood(bundledJson);
                if (known.Versions.Count != 1 || known.ManifestHashes.Count != 1)
                    problems.Add("case7(bundled data): expected bundled-only 1+1 entries, got "
                        + known.Versions.Count + "+" + known.ManifestHashes.Count);
            }

            // case8(負の対照②): 同梱リストが空(改変/未知化) -> 元なら既知の値でも警告する
            {
                var known = PalworldCompat.MergeKnownGood(
                    "{\"known_versions\":[],\"known_vanilla_manifest_sha256\":[]}");
                var det = new PalworldDetection { Detected = true, BuildId = "111", PakSize = 1000 };
                var st = PalworldCompat.Evaluate(known, det, null);
                if (!st.ShouldWarn)
                    problems.Add("case8(negative control: bundled list emptied): "
                        + "should warn but ShouldWarn=" + st.ShouldWarn);
            }

            // case9(dev#87): 診断ログ用の1行が検出値・対応リストの両方を数字入りで残すこと
            {
                var known = PalworldCompat.MergeKnownGood(bundledJson);
                var det = new PalworldDetection { Detected = false };
                var st = PalworldCompat.Evaluate(known, det, null);
                string line = PalworldCompat.BuildLogLine(known, st);
                if (!line.StartsWith("palworld: not found") || !line.Contains("111"))
                    problems.Add("case9(log line, not found): unexpected content: " + line);

                det = new PalworldDetection { Detected = true, BuildId = "111", PakSize = 1000 };
                st = PalworldCompat.Evaluate(known, det, null);
                line = PalworldCompat.BuildLogLine(known, st);
                if (!line.Contains("111") || !line.Contains("1.0.1"))
                    problems.Add("case9(log line, known version): missing detected/supported numbers: " + line);
            }
            return problems.Count == 0;
        }

        // ---------------- dev#98/#103: 他MOD検出(CountOtherPaks/SummarizeOtherPaks)単体表(隠しCLI) ----------------
        // 使い方: Uchinoko.exe --check-other-pak <出力先dir>
        //
        // 実機のPalworldインストール状況に一切依存せず(--outDir配下に自前で作った
        // 使い捨てフォルダのみを使う)、伏字化裁定(dev#103: ファイル名は出さず
        // 拡張子+件数のみ)が実装どおりに効いているかを機械検査する。
        internal static bool CheckOtherPakLogic(string workDir, out List<string> problems)
        {
            problems = new List<string>();
            string fakePaks = Path.Combine(workDir, "fake_paks_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(fakePaks);
            try
            {
                File.WriteAllBytes(Path.Combine(fakePaks, PalWindowsPakName), new byte[] { 0 });
                File.WriteAllBytes(Path.Combine(fakePaks, InstallName), new byte[] { 0 });
                File.WriteAllBytes(Path.Combine(fakePaks, LegacyInstallNames[0]), new byte[] { 0 });

                // case1: 自分自身(現行名+レガシー名)とバニラ本体だけ -> 他MODなし
                int? n1 = CountOtherPaks(fakePaks);
                if (n1 != 0)
                    problems.Add("case1(self+legacy+vanilla only): expected 0, got " + n1);
                string line1 = SummarizeOtherPaks(n1);
                if (line1 != "other_paks: none")
                    problems.Add("case1: unexpected summary line: " + line1);
                // 一切出ない(dev#103裁定の核心。伏字化が漏れていないかの負の対照)
                const string dummyName = "ZZZ_SomeOtherModWithASecretName_P.pak";
                File.WriteAllBytes(Path.Combine(fakePaks, dummyName), new byte[] { 0 });
                int? n2 = CountOtherPaks(fakePaks);
                if (n2 != 1)
                    problems.Add("case2(1 other mod): expected 1, got " + n2);
                string line2 = SummarizeOtherPaks(n2);
                if (line2 != "other_paks: 1 (.pak)")
                    problems.Add("case2: unexpected summary line: " + line2);
                if (line2.IndexOf("SomeOtherMod", StringComparison.OrdinalIgnoreCase) >= 0)
                    problems.Add("case2(negative control FAILED): file name leaked into summary line "
                        + "(violates dev#103 obfuscation ruling): " + line2);
                File.WriteAllBytes(Path.Combine(fakePaks, "AAA_AnotherMod_P.pak"), new byte[] { 0 });
                int? n2b = CountOtherPaks(fakePaks);
                if (n2b != 2)
                    problems.Add("case2b(2 other mods): expected 2, got " + n2b);

                // case3: 撤去したら元に戻る(negative control: 常態への復帰)
                File.Delete(Path.Combine(fakePaks, dummyName));
                File.Delete(Path.Combine(fakePaks, "AAA_AnotherMod_P.pak"));
                int? n3 = CountOtherPaks(fakePaks);
                if (n3 != 0)
                    problems.Add("case3(removed): expected 0, got " + n3);
                string line3 = SummarizeOtherPaks(n3);
                if (line3 != "other_paks: none")
                    problems.Add("case3: unexpected summary line: " + line3);

                // case4: フォルダ不明(判定不能) -> unknown、件数を決め打ちしない
                int? n4 = CountOtherPaks(Path.Combine(workDir, "does_not_exist_" + Guid.NewGuid().ToString("N")));
                if (n4 != null)
                    problems.Add("case4(unresolvable dir): expected null, got " + n4);
                string line4 = SummarizeOtherPaks(n4);
                if (line4 != "other_paks: unknown (paks dir not found)")
                    problems.Add("case4: unexpected summary line: " + line4);
            }
            finally
            {
                try { Directory.Delete(fakePaks, true); } catch (Exception) { }
            }
            return problems.Count == 0;
        }

        static void CheckOtherPakCli(string outDir)
        {
            Directory.CreateDirectory(outDir);
            List<string> problems;
            bool ok = CheckOtherPakLogic(outDir, out problems);
            var sb = new StringBuilder();
            sb.AppendLine("=== other-pak detection unit table (dev#98/#103) ===");
            sb.AppendLine("result=" + (ok ? "PASS" : "FAIL"));
            foreach (string p in problems) sb.AppendLine("  " + p);
            File.WriteAllText(Path.Combine(outDir, "other_pak_check.txt"), sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine(ok ? "OTHER_PAK_CHECK_OK" : "OTHER_PAK_CHECK_FAIL");
            Environment.Exit(ok ? 0 : 1);
        }

        static void CheckPalworldCompatCli(string outDir)
        {
            Directory.CreateDirectory(outDir);
            List<string> problems;
            bool ok = CheckPalworldCompatLogic(out problems);
            var sb = new StringBuilder();
            sb.AppendLine("=== PalworldCompat logic unit table (dev#87/#89/#91) ===");
            sb.AppendLine("result=" + (ok ? "PASS" : "FAIL"));
            foreach (string p in problems) sb.AppendLine("  " + p);
            File.WriteAllText(Path.Combine(outDir, "palworld_compat_check.txt"), sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine(ok ? "PALWORLD_COMPAT_CHECK_OK" : "PALWORLD_COMPAT_CHECK_FAIL");
            Environment.Exit(ok ? 0 : 1);
        }

        // ---------------- dev#134: インストール/作業先パスの健全性判定(純粋ロジック) ----------------
        // 使い方: Uchinoko.exe --check-path-health <出力先dir>
        //
        // 2026-07-29ぱん裁定でrd_125第14案(GUI「自己診断」ボタン)は却下、「自動で診断して
        // 警告する」方針へ転換された(MainForm.CheckPathHealthOnStartup参照)。ここは
        // その判定本体(I/Oなしの純粋関数)で、pipeline\cli\convert.ps1のGet-PathFacts
        // (非ASCII/UNC/OneDrive配下/パス長、失敗直後の診断用に既存)と同じ観点をC#側の
        // 事前チェックへ転用したもの。長さの閾値200はWindowsのMAX_PATH(260)から、
        // 変換パイプラインが後段で継ぎ足す典型的なサブパス分の余裕を差し引いた値
        // (実測合わせの調整ではない)。事前チェック用なので、convert.ps1側と違い
        // hasSpaceは持たない(空白は既存コードが全経路で引用符付けしており実害の実績が
        // 無いため、警告扱いにすると誤検知が増えるだけと判断。パス長超過・UNC・OneDrive
        // 配下は個別に実害事例/既知の落とし穴があるものだけを対象にした)。
        const int PathLengthWarnThreshold = 200;

        static PathHealthFacts BuildPathFacts(string label, string path, string oneDriveRootOrNull)
        {
            var f = new PathHealthFacts { Label = label };
            if (string.IsNullOrEmpty(path)) return f;
            f.Length = path.Length;
            foreach (char c in path) { if (c > 127) { f.NonAscii = true; break; } }
            f.Unc = path.StartsWith("\\\\", StringComparison.Ordinal);
            if (!string.IsNullOrEmpty(oneDriveRootOrNull))
                f.UnderOneDrive = path.StartsWith(oneDriveRootOrNull, StringComparison.OrdinalIgnoreCase);
            return f;
        }

        static bool PathHealthHasTooLong(PathHealthFacts f) { return f.Length > PathLengthWarnThreshold; }

        static bool PathHealthProblem(PathHealthFacts f)
        {
            return PathHealthHasTooLong(f) || f.Unc || f.UnderOneDrive;
        }

        static string PathHealthLine(PathHealthFacts f)
        {
            var notes = new List<string>();
            if (PathHealthHasTooLong(f))
                notes.Add("length " + f.Length + " > " + PathLengthWarnThreshold);
            if (f.Unc) notes.Add("UNC path (unsupported)");
            if (f.UnderOneDrive) notes.Add("under OneDrive (sync can lock files during conversion)");
            if (f.NonAscii) notes.Add("non-ASCII characters");
            string status = PathHealthProblem(f) ? "risk" : "ok";
            string detail = notes.Count > 0 ? " [" + string.Join(", ", notes) + "]" : "";
            return f.Label + "_path: " + status + " (len=" + f.Length + ")" + detail;
        }

        internal static bool CheckPathHealthLogic(out List<string> problems)
        {
            problems = new List<string>();

            // case1(基準点): 健全なパス(短い・ASCIIのみ・UNCでない・OneDrive配下でない) -> 問題なし
            {
                var f = BuildPathFacts("install", @"C:\P\Work\DiveToPalworld", null);
                if (PathHealthProblem(f))
                    problems.Add("case1(healthy path): unexpectedly flagged, len=" + f.Length);
                if (f.NonAscii) problems.Add("case1: unexpectedly flagged NonAscii for a pure-ASCII path");
                if (f.Unc) problems.Add("case1: unexpectedly flagged Unc for a plain local path");
                if (f.UnderOneDrive) problems.Add("case1: unexpectedly flagged UnderOneDrive (no OneDrive root given)");
            }
            {
                string longPath = @"C:\" + new string('a', 220);
                var f = BuildPathFacts("install", longPath, null);
                if (!PathHealthProblem(f))
                    problems.Add("case2(long path len=" + longPath.Length + "): expected problem");
                string line = PathHealthLine(f);
                if (line.IndexOf(longPath.Length.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal) < 0)
                    problems.Add("case2: log line missing the actual length: " + line);
            }

            // case3(境界値): 閾値ちょうど以下の長さは問題にしないこと(過検知の負の対照)
            {
                string atThreshold = @"C:\" + new string('a', PathLengthWarnThreshold - 4);
                var f = BuildPathFacts("boundary", atThreshold, null);
                if (PathHealthProblem(f))
                    problems.Add("case3(boundary length <= threshold): unexpectedly flagged, len=" + f.Length);
            }

            // case4: UNCパスは長さに関わらずproblem(convert.ps1のGet-FreeSpaceGBが
            // 「ドライブレターでない=非対応」とする既存の判定と一致させる)
            {
                var f = BuildPathFacts("unc", @"\\server\share\short", null);
                if (!PathHealthProblem(f))
                    problems.Add("case4(UNC path): expected problem regardless of length");
            }

            // case5(負の対照): OneDrive配下 -> problem。OneDriveルートが渡されない/一致しない
            // 時はUnderOneDriveを立てないこと(誤検知の負の対照も合わせて確認)
            {
                const string oneDrive = @"C:\Users\someone\OneDrive";
                var under = BuildPathFacts("work", oneDrive + @"\DiveToPalworld\work", oneDrive);
                if (!PathHealthProblem(under))
                    problems.Add("case5(under OneDrive): expected problem");
                var outside = BuildPathFacts("work", @"C:\DiveToPalworld\work", oneDrive);
                if (PathHealthProblem(outside))
                    problems.Add("case5(outside OneDrive, root given but not a prefix): unexpectedly flagged");
                var noRoot = BuildPathFacts("work", oneDrive + @"\DiveToPalworld\work", null);
                if (PathHealthProblem(noRoot))
                    problems.Add("case5(OneDrive-like path but root unknown/offline): unexpectedly flagged "
                        + "(OneDrive env var unavailable must fail safe, not false-positive)");
            }

            // case6: 非ASCII文字はnotesに残すが、単独ではproblem扱いにしないこと(過検知の負の対照。
            // 日本語ユーザー名配下は珍しくないため、これだけで警告するとノイズが大きすぎる)
            {
                var f = BuildPathFacts("install", @"C:\Users\ぱん\DiveToPalworld", null);
                if (!f.NonAscii) problems.Add("case6: expected NonAscii=true to be recorded");
                if (PathHealthProblem(f))
                    problems.Add("case6(non-ASCII alone): unexpectedly flagged as problem");
                if (PathHealthLine(f).IndexOf("non-ASCII", StringComparison.Ordinal) < 0)
                    problems.Add("case6: log line should still mention non-ASCII as a note: " + PathHealthLine(f));
            }
            {
                var f = BuildPathFacts("install", null, null);
                if (PathHealthProblem(f)) problems.Add("case7(null path): unexpectedly flagged");
                if (f.Length != 0) problems.Add("case7(null path): expected length 0, got " + f.Length);
            }

            return problems.Count == 0;
        }

        static void CheckPathHealthCli(string outDir)
        {
            Directory.CreateDirectory(outDir);
            List<string> problems;
            bool ok = CheckPathHealthLogic(out problems);
            var sb = new StringBuilder();
            sb.AppendLine("=== path health logic unit table (dev#134) ===");
            sb.AppendLine("result=" + (ok ? "PASS" : "FAIL"));
            foreach (string p in problems) sb.AppendLine("  " + p);
            File.WriteAllText(Path.Combine(outDir, "path_health_check.txt"), sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine(ok ? "PATH_HEALTH_CHECK_OK" : "PATH_HEALTH_CHECK_FAIL");
            Environment.Exit(ok ? 0 : 1);
        }

        // ---------------- dev#298: workRootの書き込み可否プローブ+自動フォールバック ----------------
        // 使い方: Uchinoko.exe --check-work-root-fallback <出力先dir>
        //
        // 実報告R7GJY5W3: C:\Program Files\配下にインストールした環境でwork\配下の
        // フォルダ作成がUnauthorizedAccessExceptionで失敗する(export_from_unity.ps1:258の
        // New-Item -ItemType Directory -Force $Out が最初の表面化箇所)。CLAUDE.md
        // 「外部依存パスの原則」(自動発見は必ず手動指定フォールバックを持つ)と同種の
        // 書き込み可否版。ここではUI手動指定ではなく自動フォールバック
        // (%LOCALAPPDATA%\Uchinoko\work)にした——書き込み不可は「壊れないための
        // 唯一の選択」であり曖昧な分岐ではないため(feedback-ambiguity-ask-user.md参照)。
        //
        // 実際の書き込みプローブ(I/O)はProbeWorkRootWritable、フォールバック順序の
        // 判定ロジック(I/Oなし・単体試験可能)はWorkRootResolveLogic(ファイル末尾寄り、
        // PathHealthFacts等と同じ理由でMainFormの外に独立させてある)。

        /// <summary>実際にディレクトリを作成し、一時ファイルを書いて消せるかで書き込み可否を
        /// 判定する(New-Item -ItemType Directory -Force $Out と同じ失敗モードを、実行前に
        /// 検知する)。書き込めればnull、書き込めなければ例外メッセージを返す。</summary>
        internal static string ProbeWorkRootWritable(string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                string probe = Path.Combine(dir, ".write_probe_" + Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllText(probe, "ok", new UTF8Encoding(false));
                File.Delete(probe);
                return null;
            }
            catch (Exception ex)
            {
                return ex.GetType().Name + ": " + ex.Message;
            }
        }

        internal static bool CheckWorkRootFallbackLogic(string outDir, out List<string> problems)
        {
            problems = new List<string>();

            // case1(基準点): 主系(appRoot\work)が書き込み可能 -> 主系をそのまま使う。
            // フォールバック先へは一切触れない(不要な書き込み可否チェックをしないこと自体も確認)
            {
                bool fallbackProbed = false;
                var res = WorkRootResolveLogic.Resolve("C:\\primary", "C:\\fallback", p =>
                {
                    if (p == "C:\\fallback") fallbackProbed = true;
                    return null;
                });
                if (res.UsedFallback) problems.Add("case1(primary writable): unexpectedly used fallback");
                if (res.Failed) problems.Add("case1: unexpectedly Failed");
                if (res.Path != "C:\\primary") problems.Add("case1: expected Path=primary, got " + res.Path);
                if (fallbackProbed) problems.Add("case1: fallback should not be probed when primary succeeds");
            }
            // モック) -> 自動的にフォールバックへ切り替わり、主系のエラー文言も保持されること
            {
                var res = WorkRootResolveLogic.Resolve(
                    "C:\\Program Files\\Uchinoko_for_Palworld\\work", "C:\\fallback",
                    p => p.StartsWith("C:\\Program Files", StringComparison.Ordinal)
                        ? "UnauthorizedAccessException: Access to the path is denied." : null);
                if (!res.UsedFallback) problems.Add("case2(primary unwritable): expected fallback to be used");
                if (res.Failed) problems.Add("case2: unexpectedly Failed");
                if (res.Path != "C:\\fallback") problems.Add("case2: expected Path=fallback, got " + res.Path);
                if (res.PrimaryError == null
                    || res.PrimaryError.IndexOf("Denied", StringComparison.OrdinalIgnoreCase) < 0)
                    problems.Add("case2: primary error text not carried through: " + res.PrimaryError);
            }

            // case3(負の対照): 主系・フォールバック先の両方が書き込み不可 -> Failed=trueで
            // 明確に報告し、両方のエラー文言が残ること。Pathはnullを返さない(呼び出し側の
            // 以降のPath.Combine等がNullReferenceExceptionで死なないための安全なデフォルト)
            {
                var res = WorkRootResolveLogic.Resolve("C:\\primary", "C:\\fallback", p => "Access is denied");
                if (!res.Failed) problems.Add("case3(both unwritable): expected Failed=true");
                if (res.PrimaryError == null || res.FallbackError == null)
                    problems.Add("case3: expected both PrimaryError and FallbackError to be recorded");
                if (string.IsNullOrEmpty(res.Path))
                    problems.Add("case3: Path should not be null/empty even on failure (safe default)");
            }

            // case4(実I/O、基準点): 実際に書き込み可能な一時フォルダはエラー無し判定になること
            {
                string real = Path.Combine(outDir, "real_writable_probe");
                string err = ProbeWorkRootWritable(real);
                if (err != null) problems.Add("case4(real writable dir): unexpected probe error: " + err);
                if (!Directory.Exists(real)) problems.Add("case4: probe should have created the directory");
                if (Directory.Exists(real))
                    foreach (string f in Directory.GetFiles(real))
                        problems.Add("case4: probe left a stray file behind (should self-clean): " + f);
            }

            // case5(実I/O、負の対照): 存在しないドライブレターの配下は書き込み不可と
            // 判定されること(実在するドライブだと偽陽性になるので、実在しない時だけ検査する)
            {
                if (!Directory.Exists("Z:\\"))
                {
                    string err = ProbeWorkRootWritable("Z:\\__d2p_nonexistent_drive_probe__\\work");
                    if (err == null)
                        problems.Add("case5(nonexistent drive): expected probe to fail, but it reported success");
                }
            }

            return problems.Count == 0;
        }

        static void CheckWorkRootFallbackCli(string outDir)
        {
            Directory.CreateDirectory(outDir);
            List<string> problems;
            bool ok = CheckWorkRootFallbackLogic(outDir, out problems);
            var sb = new StringBuilder();
            sb.AppendLine("=== work root fallback logic unit table (dev#298) ===");
            sb.AppendLine("result=" + (ok ? "PASS" : "FAIL"));
            foreach (string p in problems) sb.AppendLine("  " + p);
            File.WriteAllText(Path.Combine(outDir, "work_root_fallback_check.txt"), sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine(ok ? "WORK_ROOT_FALLBACK_CHECK_OK" : "WORK_ROOT_FALLBACK_CHECK_FAIL");
            Environment.Exit(ok ? 0 : 1);
        }

        // FIX38(2026-07-31): dev#216 WP1の「--check-self-update」隠しCLIと
        // CheckSelfUpdateLogic/CheckSelfUpdateCli/BuildFakeDistZip(自己更新の
        // ダウンロード・検証・展開・pending.json書き込みロジックの単体表)は、
        // 検査対象のSelfUpdateクラス自体を削除したためまとめて削除した
        // (FIX36: 適用エンジンがランチャー廃止で配布物から消え、ダウンロードした
        // 内容を適用する者がいなくなっていた)。復活防止テストは
        // tests\shipcheck\test_selfupdate_removed.py へ移した。

        // ---------------- dev#173: 言語切替の即時反映(ApplyLanguage)単体検査(隠しCLI) ----------------
        // 使い方: Uchinoko.exe --check-apply-language <出力先dir>
        //
        // MainFormをヘッドレスに1個生成し(画面は一切出さない。--emit-wiring/
        // --check-palworld-compat等と同じ手口)、ApplyLanguage(Lang.En) を呼んだ結果
        // 実際に画面のText/Tooltipが英語辞書へ切り替わっていること(正の対照)、
        // 続けて ApplyLanguage(Lang.Ja) で日本語へ戻ること(負の対照: 一度切り替えたら
        // 固着して戻らない退行を検出する)を5言語共通の1経路で確認する。
        // 登録数が異常に少ない場合(RegisterI18nText/RegisterI18nTipの配線漏れ)も
        // FAILにする。
        internal static bool CheckApplyLanguageLogic(out List<string> problems)
        {
            problems = new List<string>();
            var form = new MainForm();
            string paksProbeDir = null;
            try
            {
                // dev#317(2026-07-30): hosted CIでこの検査がTimeoutExpired(60秒→180秒でも
                // 解消せず)していた真因。ApplyLanguage()はUpdateAppliedStatus()経由で
                // PaksDir()(3205行目)を呼ぶが、PaksDir()は自動探索に失敗すると
                // FolderBrowserDialogを**モーダル表示してユーザー入力を待つ**
                // (1926行目のコメント「PaksDir()は自動探索/ダイアログにより時間がかかる
                // ことがある」がまさにこの箇所。WriteJob()は同じ理由でダイアログを
                // 出さないPaksDirQuiet()を使っている)。開発機ではPalworldが実在する/
                // settings_paksdir.txtが残っているため自動探索が成功しダイアログへ
                // 到達しないが、hosted CIの新規checkoutにはどちらも無いため
                // ShowDialog()が非対話プロセスを永久にブロックしていた
                // (TimeoutExpiredの正体は「遅延」ではなく「無人環境でのモーダル
                // ダイアログ待ち」)。本番のPaksDir()自体は変更しない(実ユーザーに
                // とってこのフォールバックは意図した挙動)。この検査はheadless
                // (Application.Run()を呼ばずMainFormを直接操作する)前提なので、
                // 他の検査(CheckBlenderSetupDecisionLogicのform.appRoot/blenderReady等)と
                // 同様にダミーの検体を用意してPaksDir()の最短経路
                // (paksDirCacheキャッシュヒット)だけを通す形で隔離する。
                paksProbeDir = Path.Combine(Path.GetTempPath(),
                    "d2p_apply_language_paks_probe_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(paksProbeDir);
                File.WriteAllBytes(Path.Combine(paksProbeDir, PalWindowsPakName), new byte[] { 0 });
                form.paksDirCache = paksProbeDir;

                // 配線漏れの検出: ソース中の RegisterI18nText/RegisterI18nTip 呼び出し数
                // (定義行を除く実際の呼び出し箇所)と厳密に一致する
                // ことを確認する。閾値ではなく厳密一致にしているのは、1箇所だけ登録漏れが
                // あっても(=そのコントロールだけ切り替わらない退行)閾値判定だと他の
                // コントロールの登録数に紛れて検出できないため(実測: convertButton1個の
                // 登録漏れは「15件以上」の閾値では素通りしてしまい、実際にこの単体表で
                // 検出できなかった。2026-07-29 負の対照で確認済み)。
                // 新しいコントロールを追加してRegisterI18n*を呼ぶ場合は、この期待値も
                // 一緒に更新すること
                const int expectedTextRegistrations = 30;
                const int expectedTipRegistrations = 17;
                if (form.i18nTextControls.Count != expectedTextRegistrations)
                    problems.Add("i18nTextControls登録数が期待値と不一致(配線漏れ/重複の疑い): expected="
                        + expectedTextRegistrations + " actual=" + form.i18nTextControls.Count);
                if (form.i18nTooltipControls.Count != expectedTipRegistrations)
                    problems.Add("i18nTooltipControls登録数が期待値と不一致(配線漏れ/重複の疑い): expected="
                        + expectedTipRegistrations + " actual=" + form.i18nTooltipControls.Count);

                CheckApplyLanguageOneWay(form, Lang.Ko, problems);
                CheckApplyLanguageOneWay(form, Lang.ZhTW, problems);
                CheckApplyLanguageOneWay(form, Lang.ZhCN, problems);
                CheckApplyLanguageOneWay(form, Lang.En, problems);
                // 負の対照: 一度Enへ切り替えた後、Jaへ戻して本当に戻ることを確認する
                // (どちらのLangでも同じ経路(ApplyLanguage)を通るだけで言語ごとの
                // 分岐は書いていないので、これは経路自体の往復検査になる)
                CheckApplyLanguageOneWay(form, Lang.Ja, problems);
                // dev#173裁定: 「反映は次回起動時」の記述はもう嘘になったので、
                // ユーザー向け文言(TipLanguageSwitch)から取り除けているかも確認する
                foreach (Lang lang in new[] { Lang.Ja, Lang.En, Lang.Ko, Lang.ZhTW, Lang.ZhCN })
                {
                    string tip = Strings.S("TipLanguageSwitch", lang);
                    if (tip.IndexOf("次回起動", StringComparison.Ordinal) >= 0
                        || tip.IndexOf("restart", StringComparison.OrdinalIgnoreCase) >= 0
                        || tip.IndexOf("다음 실행", StringComparison.Ordinal) >= 0
                        || tip.IndexOf("重新啟動", StringComparison.Ordinal) >= 0
                        || tip.IndexOf("重启", StringComparison.Ordinal) >= 0)
                        problems.Add("TipLanguageSwitch(" + lang + ")にまだ再起動前提の文言が残っている: " + tip);
                }
            }
            finally
            {
                form.Dispose();
                if (paksProbeDir != null)
                {
                    try { Directory.Delete(paksProbeDir, true); } catch (Exception) { }
                }
            }
            return problems.Count == 0;
        }

        static void AssertText(Control c, string key, Lang lang, List<string> problems)
        {
            string expected = Strings.Table[key][(int)lang];
            if (c.Text != expected)
                problems.Add("ApplyLanguage(" + lang + ")後にText不一致(直接参照): control=" + c.Name
                    + " key=" + key + " expected=" + expected + " actual=" + c.Text);
        }

        // 1方向ぶんの検査(ApplyLanguage(lang)後、登録済み全コントロールが
        // Strings.Table[key][lang] と一致するか)。往復検査(正/負の対照)の共通部分
        static void CheckApplyLanguageOneWay(MainForm form, Lang lang, List<string> problems)
        {
            form.ApplyLanguage(lang);

            if (Strings.Current != lang)
                problems.Add("ApplyLanguage(" + lang + ")後もStrings.Currentが更新されていない: " + Strings.Current);

            string expectedSubtitle = Strings.Table["TitleSubtitle"][(int)lang];
            if (form.Text.IndexOf(expectedSubtitle, StringComparison.Ordinal) < 0)
                problems.Add("ApplyLanguage(" + lang + ")後もウィンドウタイトルへ未反映: " + form.Text);

            foreach (KeyValuePair<Control, string> kv in form.i18nTextControls)
            {
                string expected = Strings.Table[kv.Value][(int)lang];
                if (kv.Key.Text != expected)
                    problems.Add("ApplyLanguage(" + lang + ")後にText不一致: key=" + kv.Value
                        + " expected=" + expected + " actual=" + kv.Key.Text);
            }
            foreach (KeyValuePair<Control, string> kv in form.i18nTooltipControls)
            {
                string expected = Strings.Table[kv.Value][(int)lang];
                string actual = form.tip.GetToolTip(kv.Key);
                if (actual != expected)
                    problems.Add("ApplyLanguage(" + lang + ")後にTooltip不一致: key=" + kv.Value
                        + " expected=" + expected + " actual=" + actual);
            }

            // 主要ボタン(フィールドとして直接参照できるもの)は、登録簿経由の一般検査に
            // 加えてピンポイントでも確認する(登録簿自体に誤ったキーが入る/別コントロールに
            // 登録される、といった一般検査では拾いにくい取り違えの保険)
            AssertText(form.convertButton, "BtnFullConvert", lang, problems);
            AssertText(form.cancelButton, "BtnCancelConvert", lang, problems);
            AssertText(form.matsButton, "BtnMatsOnly", lang, problems);
            AssertText(form.previewButton, "BtnPreviewUpdate", lang, problems);
            AssertText(form.applyButton, "BtnApply", lang, problems);
            AssertText(form.localButton, "BtnLocal", lang, problems);
            AssertText(form.outfitDetailsButton, "BtnOutfitDetails", lang, problems);
            AssertText(form.zipExportButton, "BtnZipExport", lang, problems);
            AssertText(form.removeButton, "BtnRemoveMod", lang, problems);
            AssertText(form.openOutputButton, "BtnOpenOutput", lang, problems);
            AssertText(form.deleteButton, "BtnDeleteResult", lang, problems);
            AssertText(form.copyLogButton, "BtnCopyLogManually", lang, problems);
            AssertText(form.checkAllModsButton, "BtnCheckAllMods", lang, problems);
            AssertText(form.clearModChecksButton, "BtnClearModChecks", lang, problems);
            AssertText(form.blenderRetryButton, "BtnBlenderRetry", lang, problems);

            if (form.pakList.Columns.Count == 5)
            {
                string[] colKeys = { "ColAvatar", "ColTargets", "ColFile", "ColSize", "ColCreatedAt" };
                for (int i = 0; i < colKeys.Length; i++)
                {
                    string expected = Strings.Table[colKeys[i]][(int)lang];
                    if (form.pakList.Columns[i].Text != expected)
                        problems.Add("ApplyLanguage(" + lang + ")後にpakList列見出し不一致: key=" + colKeys[i]
                            + " expected=" + expected + " actual=" + form.pakList.Columns[i].Text);
                }
            }
            else
            {
                problems.Add("pakList.Columns.Countが想定の5ではない: " + form.pakList.Columns.Count);
            }

            string expectedToggle = (form.kodawariPanel.Visible ? "▲" : "▼") + " "
                + Strings.Table["LabelKodawari"][(int)lang];
            if (form.kodawariToggle.Text != expectedToggle)
                problems.Add("ApplyLanguage(" + lang + ")後にkodawariToggle不一致: expected=" + expectedToggle
                    + " actual=" + form.kodawariToggle.Text);
        }

        static void CheckApplyLanguageCli(string outDir)
        {
            Directory.CreateDirectory(outDir);
            List<string> problems;
            bool ok = CheckApplyLanguageLogic(out problems);
            var sb = new StringBuilder();
            sb.AppendLine("=== ApplyLanguage (dev#173) unit table ===");
            sb.AppendLine("result=" + (ok ? "PASS" : "FAIL"));
            foreach (string p in problems) sb.AppendLine("  " + p);
            File.WriteAllText(Path.Combine(outDir, "apply_language_check.txt"), sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine(ok ? "APPLY_LANGUAGE_CHECK_OK" : "APPLY_LANGUAGE_CHECK_FAIL");
            Environment.Exit(ok ? 0 : 1);
        }

        internal static bool CheckMultiApplyLogic(string testRoot, out List<string> problems)
        {
            problems = new List<string>();
            Directory.CreateDirectory(testRoot);
            string paks = Path.Combine(testRoot, "Paks");
            Directory.CreateDirectory(paks);
            string otherPak = Path.Combine(paks, "OtherAuthor_KeepMe_P.pak");
            File.WriteAllBytes(otherPak, new byte[] { 9, 9, 9 });
            var form = new MainForm();
            try
            {
                form.appRoot = testRoot;
                string sourceA = Path.Combine(testRoot, "A_PlayerSwap_P.pak");
                string sourceB = Path.Combine(testRoot, "B_PlayerSwap_P.pak");
                File.WriteAllBytes(sourceA, new byte[] { 1, 2, 3 });
                File.WriteAllBytes(sourceB, new byte[] { 4, 5, 6 });
                string nameA = ManagedPakName("AvatarA", Path.GetFileName(sourceA));
                string nameB = ManagedPakName("AvatarB", Path.GetFileName(sourceB));
                if (nameA == nameB || !IsManagedInstalledPakName(nameA) || !IsManagedInstalledPakName(nameB))
                    problems.Add("managed names are not distinct/safe");
                // 1件だけを適用する境界ケース。2件目を追加する前に、管理対象が
                // 厳密にAだけであり、第三者PAKへ触れていないことを確認する。
                CopyPakAtomically(sourceA, Path.Combine(paks, nameA));
                if (!File.Exists(Path.Combine(paks, nameA)) || File.Exists(Path.Combine(paks, nameB)))
                    problems.Add("single checked MOD did not produce exactly one managed PAK");
                if (!File.Exists(otherPak))
                    problems.Add("single checked MOD deleted a non-Uchinoko PAK");
                // 複数件の境界ケース。
                CopyPakAtomically(sourceB, Path.Combine(paks, nameB));
                var records = new List<AppliedModRecord> {
                    new AppliedModRecord { Avatar="AvatarA", SourcePakName=Path.GetFileName(sourceA), InstalledPakName=nameA },
                    new AppliedModRecord { Avatar="AvatarB", SourcePakName=Path.GetFileName(sourceB), InstalledPakName=nameB }
                };
                form.SaveAppliedModRecords(records);
                var reloaded = form.LoadAppliedModRecords();
                if (reloaded.Count != 2) problems.Add("applied state did not round-trip");

                form.SaveCheckedModKeys(new[] { new string[] { "AvatarA", Path.GetFileName(sourceA) } });
                if (!form.LoadCheckedModKeys().Contains(ModStateKey("AvatarA", Path.GetFileName(sourceA))))
                    problems.Add("checked state did not round-trip");
                File.AppendAllText(form.AppliedModsFile(), "broken\tstate\n", new UTF8Encoding(false));
                if (form.LoadAppliedModRecords().Count != 2)
                    problems.Add("corrupt state was not ignored safely");

                string workA = Path.Combine(testRoot, "work", "AvatarA");
                string workB = Path.Combine(testRoot, "work", "AvatarB");
                Directory.CreateDirectory(Path.Combine(workA, "build"));
                Directory.CreateDirectory(Path.Combine(workB, "build"));
                string pakA = Path.Combine(workA, "build", "A_PlayerSwap_P.pak");
                string pakB = Path.Combine(workB, "build", "B_PlayerSwap_P.pak");
                File.WriteAllBytes(pakA, new byte[] { 1 });
                File.WriteAllBytes(pakB, new byte[] { 2 });
                string outfit1 = "Player/Outfit/Test/SK_Player_Male_Outfit_Test001";
                string outfit2 = "Player/Outfit/Test/SK_Player_Male_Outfit_Test002";
                File.WriteAllText(Path.Combine(workA, "job.json"),
                    "{\"selected_outfits\":[\"" + outfit1 + "\"]}", new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(workB, "job.json"),
                    "{\"selected_outfits\":[\"" + outfit1 + "\"]}", new UTF8Encoding(false));
                var itemA = new ListViewItem(new[] { "AvatarA", Path.GetFileName(pakA), "", "" }); itemA.Tag = pakA;
                var itemB = new ListViewItem(new[] { "AvatarB", Path.GetFileName(pakB), "", "" }); itemB.Tag = pakB;
                string readError;
                string conflict = form.FindOutfitConflict(new List<ListViewItem> { itemA, itemB }, out readError);
                if (readError != null || conflict == null || conflict.IndexOf("AvatarA", StringComparison.Ordinal) < 0)
                    problems.Add("same-outfit conflict was not detected");
                File.WriteAllText(Path.Combine(workB, "job.json"),
                    "{\"selected_outfits\":[\"" + outfit2 + "\"]}", new UTF8Encoding(false));
                conflict = form.FindOutfitConflict(new List<ListViewItem> { itemA, itemB }, out readError);
                if (readError != null || conflict != null)
                    problems.Add("non-conflicting outfits were rejected");

                string failedPath; Exception failure;
                if (!form.RemoveManagedPaks(paks, reloaded, null, out failedPath, out failure))
                    problems.Add("tracked removal failed: " + failedPath);
                if (File.Exists(Path.Combine(paks, nameA)) || File.Exists(Path.Combine(paks, nameB)))
                    problems.Add("tracked PAK remained after removal");
                if (!File.Exists(otherPak))
                    problems.Add("non-Uchinoko PAK was deleted");
            }
            finally
            {
                form.Dispose();
            }
            return problems.Count == 0;
        }

        static void CheckMultiApplyCli(string outDir)
        {
            Directory.CreateDirectory(outDir);
            string testRoot = Path.Combine(outDir, "case");
            List<string> problems;
            bool ok = CheckMultiApplyLogic(testRoot, out problems);
            var sb = new StringBuilder();
            sb.AppendLine("=== multi apply / managed removal / conflict check ===");
            sb.AppendLine("result=" + (ok ? "PASS" : "FAIL"));
            foreach (string p in problems) sb.AppendLine("  " + p);
            File.WriteAllText(Path.Combine(outDir, "multi_apply_check.txt"), sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine(ok ? "MULTI_APPLY_CHECK_OK" : "MULTI_APPLY_CHECK_FAIL");
            Environment.Exit(ok ? 0 : 1);
        }

        [STAThread]
        public static void Main()
        {
            string[] cmdArgs = Environment.GetCommandLineArgs();
            for (int i = 1; i < cmdArgs.Length; i++)
            {
                if (string.Equals(cmdArgs[i], "--emit-wiring", StringComparison.OrdinalIgnoreCase)
                    && i + 2 < cmdArgs.Length)
                {
                    EmitWiring(cmdArgs[i + 1], cmdArgs[i + 2]);
                    return;
                }
                if (string.Equals(cmdArgs[i], "--check-i18n", StringComparison.OrdinalIgnoreCase)
                    && i + 1 < cmdArgs.Length)
                {
                    CheckI18nCli(cmdArgs[i + 1]);
                    return;
                }
                if (string.Equals(cmdArgs[i], "--check-palworld-compat", StringComparison.OrdinalIgnoreCase)
                    && i + 1 < cmdArgs.Length)
                {
                    CheckPalworldCompatCli(cmdArgs[i + 1]);
                    return;
                }
                if (string.Equals(cmdArgs[i], "--check-other-pak", StringComparison.OrdinalIgnoreCase)
                    && i + 1 < cmdArgs.Length)
                {
                    CheckOtherPakCli(cmdArgs[i + 1]);
                    return;
                }
                if (string.Equals(cmdArgs[i], "--check-path-health", StringComparison.OrdinalIgnoreCase)
                    && i + 1 < cmdArgs.Length)
                {
                    CheckPathHealthCli(cmdArgs[i + 1]);
                    return;
                }
                if (string.Equals(cmdArgs[i], "--check-work-root-fallback", StringComparison.OrdinalIgnoreCase)
                    && i + 1 < cmdArgs.Length)
                {
                    CheckWorkRootFallbackCli(cmdArgs[i + 1]);
                    return;
                }
                if (string.Equals(cmdArgs[i], "--check-apply-language", StringComparison.OrdinalIgnoreCase)
                    && i + 1 < cmdArgs.Length)
                {
                    CheckApplyLanguageCli(cmdArgs[i + 1]);
                    return;
                }
                if (string.Equals(cmdArgs[i], "--check-blender-setup-decision", StringComparison.OrdinalIgnoreCase)
                    && i + 1 < cmdArgs.Length)
                {
                    CheckBlenderSetupDecisionCli(cmdArgs[i + 1]);
                    return;
                }
                if (string.Equals(cmdArgs[i], "--check-dist-channel", StringComparison.OrdinalIgnoreCase)
                    && i + 1 < cmdArgs.Length)
                {
                    CheckDistChannelCli(cmdArgs[i + 1]);
                    return;
                }
                if (string.Equals(cmdArgs[i], "--check-sanitize-clipboard", StringComparison.OrdinalIgnoreCase)
                    && i + 1 < cmdArgs.Length)
                {
                    CheckSanitizeForClipboardCli(cmdArgs[i + 1]);
                    return;
                }
                if (string.Equals(cmdArgs[i], "--check-progress-relay", StringComparison.OrdinalIgnoreCase)
                    && i + 1 < cmdArgs.Length)
                {
                    CheckProgressRelayCli(cmdArgs[i + 1]);
                    return;
                }
                if (string.Equals(cmdArgs[i], "--check-progress-label-i18n", StringComparison.OrdinalIgnoreCase)
                    && i + 1 < cmdArgs.Length)
                {
                    CheckProgressLabelI18nCli(cmdArgs[i + 1]);
                    return;
                }
                if (string.Equals(cmdArgs[i], "--check-multi-apply", StringComparison.OrdinalIgnoreCase)
                    && i + 1 < cmdArgs.Length)
                {
                    CheckMultiApplyCli(cmdArgs[i + 1]);
                    return;
                }
            }
            Application.EnableVisualStyles();
            Application.Run(new MainForm());
        }
    }

    // ================================================================================
    // dev#87/#89/#91(wp878991、2026-07-29): Palworld版違い警告の擬陽性解消。
    // ----------------------------------------------------------------------------
    // MainFormから独立させたのは、--check-palworld-compat隠しCLI(MainForm.
    // CheckPalworldCompatLogic参照)から画面を出さずに単体試験できるようにするため
    // (既存の--check-i18nと同じ動機)。ネットワークI/O・ファイルI/Oは一切含まない
    // 純粋な判定ロジックだけをここに置く(I/O自体はMainForm側、詳細は下記)。
    //
    // 3階層の判定(Evaluate()がMainForm.CheckPalworldVersionOnce()から呼ばれる順):
    //   1) 既知版番号(known_versions: Steam buildid + Pal-Windows.pakサイズの組)。
    //      pipeline\py\known_good_palworld.json(同梱)が持つ。判定にpak本体は
    //      一切読まない(buildid/pakサイズはMainForm.DetectPalworldVersion()が
    //      Steamのappmanifest/ファイルサイズから軽量に取得済みの値)。
    //   2) 抽出物マニフェスト(known_vanilla_manifest_sha256、dev#91)。
    //      pipeline\py\extract_vanilla.pyが書くvanilla_manifest.jsonのcombined_hash
    //      と比較する。版番号が未知でも、実際に変換が消費する材料が既知良好と
    //      一致していれば警告を出さない(層理論の互換プローブ、dev#91)。
    //      manifestは起動直後に自動で走るwarm-cache(MainForm.
    //      WarmSharedCacheOnStartup)がwork\_warm_dummy\vanilla\vanilla_manifest.json
    //      へ書く(既存の_sync_job_local_copyがそのままコピーするので新規の
    //      複製経路は追加していない)。
    //   3) どちらにも一致しなければ警告する(旧来の1)だけの判定と同じ安全側)。
    //
    // known_versions/known_vanilla_manifest_sha256 は同梱データだけから読み込む。
    // ================================================================================
    internal struct KnownPalworldVersion
    {
        public string BuildId;
        public long PakSize;
        public string Label;
    }

    internal class KnownGoodPalworld
    {
        public List<KnownPalworldVersion> Versions = new List<KnownPalworldVersion>();
        public List<string> ManifestHashes = new List<string>();
    }

    /// <summary>1回分のバージョン検出結果(I/O抜きの値だけ)。Paksが見つからなければ
    /// Detectedがfalseのまま(従来の「判定不能=黙って動く」を表す)。</summary>
    internal struct PalworldDetection
    {
        public bool Detected;
        public string PakFileTime;
        public string BuildId;   // 取得できなければnull
        public long PakSize;     // 取得できなければ0
    }

    /// <summary>PalworldCompat.Evaluate()の結果。ShouldWarnがtrueの時だけ警告を出す。</summary>
    internal struct PalworldCompatStatus
    {
        public bool Detected;
        public string BuildId;
        public long PakSize;
        public bool KnownVersion;
        public string VersionLabel;
        public bool ManifestAvailable;
        public string ManifestHash;
        public bool KnownManifest;
        public bool ShouldWarn;
    }

    internal static class PalworldCompat
    {
        internal static List<KnownPalworldVersion> ParseKnownVersions(string json)
        {
            var list = new List<KnownPalworldVersion>();
            if (string.IsNullOrEmpty(json)) return list;
            var arr = Regex.Match(json, "\"known_versions\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline);
            if (!arr.Success) return list;
            foreach (Match obj in Regex.Matches(arr.Groups[1].Value, "\\{[^{}]*\\}"))
            {
                string body = obj.Value;
                string buildId = MainForm.JsonStr(body, "build_id");
                double pakSize = MainForm.JsonNum(body, "pak_size", -1);
                if (string.IsNullOrEmpty(buildId) || pakSize < 0) continue;
                string label = MainForm.JsonStr(body, "label");
                list.Add(new KnownPalworldVersion
                {
                    BuildId = buildId,
                    PakSize = (long)pakSize,
                    Label = string.IsNullOrEmpty(label) ? buildId : label
                });
            }
            return list;
        }

        internal static List<string> ParseKnownManifestHashes(string json)
        {
            return MainForm.JsonStrArray(json, "known_vanilla_manifest_sha256") ?? new List<string>();
        }
        /// <summary>同梱済み互換性データだけを読み込む。ネットワークによる拡張は行わない。</summary>
        internal static KnownGoodPalworld MergeKnownGood(string bundledJson)
        {
            var result = new KnownGoodPalworld();
            result.Versions.AddRange(ParseKnownVersions(bundledJson));
            result.ManifestHashes.AddRange(ParseKnownManifestHashes(bundledJson));
            return result;
        }
        internal static bool IsKnownVersion(KnownGoodPalworld known, string buildId, long pakSize)
        {
            if (string.IsNullOrEmpty(buildId)) return false;
            foreach (var v in known.Versions)
                if (v.BuildId == buildId && v.PakSize == pakSize) return true;
            return false;
        }

        internal static string LabelFor(KnownGoodPalworld known, string buildId, long pakSize)
        {
            foreach (var v in known.Versions)
                if (v.BuildId == buildId && v.PakSize == pakSize) return v.Label;
            return null;
        }

        internal static bool IsKnownManifest(KnownGoodPalworld known, string manifestHash)
        {
            if (string.IsNullOrEmpty(manifestHash)) return false;
            foreach (var h in known.ManifestHashes)
                if (string.Equals(h, manifestHash, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        internal static string SupportedLabelsJoined(KnownGoodPalworld known)
        {
            var labels = new List<string>();
            foreach (var v in known.Versions)
                if (!labels.Contains(v.Label)) labels.Add(v.Label);
            return labels.Count > 0 ? string.Join(", ", labels) : "(none)";
        }

        /// <summary>純粋なロジックのみ(I/Oなし)。manifestHashは呼び出し側が既に読み込んだ値
        /// (無ければnull)を渡す。判定不能(Paksが見つからない)ならDetected=falseのまま返す。</summary>
        internal static PalworldCompatStatus Evaluate(KnownGoodPalworld known,
            PalworldDetection det, string manifestHash)
        {
            var st = new PalworldCompatStatus
            {
                Detected = det.Detected,
                BuildId = det.BuildId,
                PakSize = det.PakSize
            };
            if (!det.Detected) { st.ShouldWarn = false; return st; }

            if (det.BuildId != null && IsKnownVersion(known, det.BuildId, det.PakSize))
            {
                st.KnownVersion = true;
                st.VersionLabel = LabelFor(known, det.BuildId, det.PakSize);
                st.ShouldWarn = false;
                return st;
            }
            // 保険経路: buildidが取れない環境でも、pakサイズだけでも既知の値に一致すれば
            // 十分とする(旧PalworldVersionWarning()のサイズ保険と同じ考え方)
            if (det.BuildId == null && det.PakSize > 0)
            {
                foreach (var v in known.Versions)
                {
                    if (v.PakSize == det.PakSize)
                    {
                        st.KnownVersion = true;
                        st.VersionLabel = v.Label;
                        st.ShouldWarn = false;
                        return st;
                    }
                }
            }

            if (!string.IsNullOrEmpty(manifestHash))
            {
                st.ManifestAvailable = true;
                st.ManifestHash = manifestHash;
                if (IsKnownManifest(known, manifestHash))
                {
                    st.KnownManifest = true;
                    st.ShouldWarn = false;
                    return st;
                }
            }

            st.ShouldWarn = true;
            return st;
        }

        internal static string FormatDetected(PalworldCompatStatus st)
        {
            if (!st.Detected) return "not found";
            if (st.BuildId != null && st.PakSize > 0)
                return "build " + st.BuildId + ", pak "
                    + st.PakSize.ToString("N0", CultureInfo.InvariantCulture) + " bytes";
            if (st.BuildId != null) return "build " + st.BuildId;
            if (st.PakSize > 0)
                return "pak " + st.PakSize.ToString("N0", CultureInfo.InvariantCulture) + " bytes";
            return "unknown";
        }

        internal static string FormatSupported(KnownGoodPalworld known)
        {
            var parts = new List<string>();
            foreach (var v in known.Versions) parts.Add(v.Label + " (build " + v.BuildId + ")");
            return parts.Count > 0 ? string.Join(", ", parts) : "(none)";
        }

        /// <summary>dev#87: 診断ログヘッダ用の1行。検出成否・版番号・マニフェスト自己判定
        /// の結果を必ず数字入りで残す(検出失敗時も"not found"の事実を残す)。</summary>
        internal static string BuildLogLine(KnownGoodPalworld known, PalworldCompatStatus st)
        {
            string supported = FormatSupported(known);
            if (!st.Detected) return "palworld: not found (supported: " + supported + ")";
            if (st.KnownVersion)
                return "palworld: " + st.VersionLabel + " (build " + st.BuildId + ") (supported: " + supported + ")";
            string note = st.ManifestAvailable
                ? (st.KnownManifest
                    ? "extracted materials match known-good, warning suppressed (dev#91)"
                    : "extracted materials differ from known-good")
                : "extraction manifest not available yet";
            return "palworld: unknown (" + FormatDetected(st) + ") (supported: " + supported + ") [" + note + "]";
        }
    }

    // ================================================================================
    // dev#134(rd_125第14案 → 2026-07-29ぱん裁定でボタン案を却下、自動診断へ転換):
    // インストール/作業先パスの健全性判定。MainForm.CheckPathHealthOnStartup()/
    // BuildPathFacts()/PathHealthProblem()/PathHealthLine()参照。I/Oを含まない
    // 純粋な事実表現だけをここに置く(上のPalworldCompatと同じ理由、--check-path-health
    // 隠しCLIから実環境なしに単体試験できるようにするため)。
    // ================================================================================

    /// <summary>1つのパス(インストール先/作業先)の健全性を表す事実。
    /// pipeline\cli\convert.ps1のGet-PathFacts(非ASCII/空白/UNC/OneDrive配下/パス長)と
    /// 同じ観点をC#側の事前チェックに転用したもの(hasSpaceは対象外、理由はMainForm.
    /// BuildPathFacts直上のコメント参照)。</summary>
    internal struct PathHealthFacts
    {
        public string Label;
        public int Length;
        public bool NonAscii;
        public bool Unc;
        public bool UnderOneDrive;
    }

    // ================================================================================
    // dev#298: workRoot(appRoot\work)の書き込み可否に応じた自動フォールバック判定。
    // 実報告R7GJY5W3(C:\Program Files\配下インストールでUnauthorizedAccessException)
    // への対応。MainForm.ProbeWorkRootWritable()(実I/O)から呼ばれる想定だが、判定
    // ロジック自体はI/Oを含まない純粋関数にしてある(PathHealthFacts/PalworldCompatと
    // 同じ理由。--check-work-root-fallback隠しCLIから実ファイルシステムなしに
    // 単体試験できるようにするため)。
    // ================================================================================

    /// <summary>workRoot解決の結果。Pathは常に非null(両方失敗してもフォールバック先の
    /// パス文字列を入れておく——呼び出し側がこの後Path.Combine等を続けても
    /// NullReferenceExceptionで落ちない安全なデフォルトのため)。</summary>
    internal struct WorkRootResolution
    {
        public string Path;
        public bool UsedFallback;
        public bool Failed;           // 主系・フォールバック先ともに書き込み不可
        public string PrimaryPath;
        public string FallbackPath;
        public string PrimaryError;   // 主系が書き込めた場合はnull
        public string FallbackError;  // フォールバックを試さなかった/書き込めた場合はnull
    }

    internal static class WorkRootResolveLogic
    {
        /// <summary>primaryPathへの書き込みをprobeで試す。書ければそのまま使う。書けなければ
        /// fallbackPathを試し、書ければそちらへ切り替える(UsedFallback=true)。どちらも
        /// 書けなければFailed=trueで両方のエラーを持ち帰る(呼び出し側が明示的にユーザーへ
        /// 案内するための材料)。probeは書き込み不可を表す非nullエラー文字列、書き込み可能
        /// ならnullを返す関数(実装はMainForm.ProbeWorkRootWritable、テストではスタブに
        /// 差し替え可能)。</summary>
        internal static WorkRootResolution Resolve(string primaryPath, string fallbackPath, Func<string, string> probe)
        {
            var r = new WorkRootResolution { PrimaryPath = primaryPath, FallbackPath = fallbackPath };
            r.PrimaryError = probe(primaryPath);
            if (r.PrimaryError == null)
            {
                r.Path = primaryPath;
                return r;
            }
            r.FallbackError = probe(fallbackPath);
            if (r.FallbackError == null)
            {
                r.Path = fallbackPath;
                r.UsedFallback = true;
                return r;
            }
            r.Failed = true;
            // 両方失敗でも下流コードが安全に動けるよう、フォールバック先のパス文字列だけは残す
            // (実際には書き込めないが、Directory.CreateDirectory等の呼び出しは例外を投げるだけで
            // アプリ全体がクラッシュするわけではない。UpdateButtonStatesがworkRootFailedを見て
            // 変換系ボタンを無効化し、CheckPathHealthOnStartupが明示的なエラーダイアログを出す)
            r.Path = fallbackPath;
            return r;
        }
    }

    // ================================================================================
    // ================================================================================
}
