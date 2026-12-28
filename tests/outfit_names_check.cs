// Test-only partial class. Exercise the production list with no visible window.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace DiveToPalworld
{
    public partial class MainForm
    {
        static void RequireOutfit(bool ok, string problem)
        {
            if (!ok) throw new Exception(problem);
        }

        internal void CheckOutfitLabels(string root, bool capture)
        {
            appRoot = root;
            workRoot = Path.Combine(root, "work");
            outfitCatalog = File.ReadAllLines(Path.Combine(root, "catalog.txt")).ToList();
            selectedOutfits = new HashSet<string>(outfitCatalog, StringComparer.Ordinal);
            var pending = new HashSet<string>(selectedOutfits, StringComparer.Ordinal);
            var report = new List<string>();
            foreach (Lang lang in Enum.GetValues(typeof(Lang)))
            {
                Strings.Current = lang;
                var labels = new HashSet<string>();
                foreach (string id in outfitCatalog)
                {
                    string label = OutfitDisplayName(id);
                    string code = id.Substring(id.LastIndexOf("_Outfit_", StringComparison.Ordinal) + 8);
                    RequireOutfit(!label.Contains(code) && !label.Contains("??") && labels.Add(label), label);
                    report.Add(lang + "\t" + id + "\t" + label);
                }
            }
            File.WriteAllLines(Path.Combine(root, "labels.tsv"), report, new UTF8Encoding(false));
            Strings.Current = Lang.Ja;
            RequireOutfit(OutfitDisplayName("SK_Player_Male_Outfit_Future001.uasset") ==
                "男性用 / Future001", "Missing fallback");
            using (var dlg = CreateOutfitSelectionDialog(pending))
            {
                var list = dlg.Controls.OfType<CheckedListBox>().Single();
                var search = dlg.Controls.OfType<TextBox>().Single();
                RequireOutfit(list.Items.Count == outfitCatalog.Count && list.CheckedItems.Count == list.Items.Count,
                    "Initial selection");
                if (capture)
                {
                    dlg.StartPosition = FormStartPosition.Manual;
                    dlg.Location = new Point(-32000, -32000);
                    dlg.ShowInTaskbar = false;
                    dlg.Show();
                    dlg.Refresh();
                    using (var bitmap = new Bitmap(dlg.Width, dlg.Height))
                    {
                        dlg.DrawToBitmap(bitmap, new Rectangle(Point.Empty, dlg.Size));
                        bitmap.Save(Path.Combine(root, "outfits.png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                search.Text = "Male";
                RequireOutfit(list.Items.Count * 2 == outfitCatalog.Count, "Male matched Female");
                search.Text = "女性用　耐熱";
                RequireOutfit(list.Items.Count == 7, "Female heat variants");
                search.Text = "Female / Iron001_v02_2";
                RequireOutfit(list.Items.Count == 1 && list.Items[0].ToString() ==
                    "女性用 / 耐熱精錬金属アーマー", "Legacy search");
                string female = ((OutfitListItem)list.Items[0]).Id;
                list.SetItemChecked(0, false);
                search.Text = "耐熱精錬";
                RequireOutfit(list.Items.Count == 2 && list.CheckedItems.Count == 1 &&
                    list.CheckedItems[0].ToString() == "男性用 / 耐熱精錬金属アーマー", "Leaked selection");
                search.Text = "初期服";
                RequireOutfit(list.Items.Count == 2, "Default outfit");
                search.Text = "";
                RequireOutfit(pending.Count == outfitCatalog.Count - 1 && !pending.Contains(female) &&
                    selectedOutfits.Count == outfitCatalog.Count, "Filtering changed the selected IDs");
                search.Text = "ゾーイ";
                RequireOutfit(list.Items.Count == (outfitCatalog.Count == 76 ? 2 : 0), "Boss search");
            }

            string savedId = outfitCatalog.Single(id => id.EndsWith("_Female_Outfit_Iron001_v02_2"));
            string saved = "{\"selected_outfits\":[\"" + savedId + ".uasset\"]}";
            ApplyRestoredSettings(saved, workRoot, false, true, null, null);
            RequireOutfit(selectedOutfits.SetEquals(new[] { savedId }), "Saved selection");
            var owners = new List<ListViewItem>();
            foreach (string avatar in new[] { "A", "B" })
            {
                string jobDir = Path.Combine(workRoot, avatar);
                Directory.CreateDirectory(Path.Combine(jobDir, "build"));
                File.WriteAllText(Path.Combine(jobDir, "job.json"), saved);
                owners.Add(new ListViewItem(avatar) { Tag = Path.Combine(jobDir, "build", "dummy.pak") });
            }
            string error;
            string conflict = FindOutfitConflict(owners, out error);
            RequireOutfit(error == null && conflict == "A / B: 女性用 / 耐熱精錬金属アーマー", "Conflict label");
            string pak = Path.Combine(workRoot, "A", "build", "A_PlayerSwap_P.pak");
            string snapshot = Path.Combine(Path.GetDirectoryName(pak), "job_snapshot.json");
            File.WriteAllText(pak, "sample");
            var row = new ListViewItem(new[] { "A", "", "", "", "" }) { Tag = pak };
            if (File.Exists(snapshot)) File.Delete(snapshot);
            DescribeBuiltMod(row);
            RequireOutfit(row.SubItems[1].Text == T("UnknownTargets"), "Preview used as a build record");
            string cloth = outfitCatalog.Single(id => id.EndsWith("_Male_Outfit_Cloth001"));
            File.WriteAllText(snapshot, "{\"selected_outfits\":[\"" + cloth + "\"]}");
            DescribeBuiltMod(row);
            RequireOutfit(row.SubItems[1].Text == "男性用 / 布の服", "Single selection");
            foreach (Lang lang in Enum.GetValues(typeof(Lang)))
            {
                Strings.Current = lang;
                DescribeBuiltMod(row);
                RequireOutfit(row.SubItems[1].Text == OutfitDisplayName(cloth), "Stale language");
            }
            Strings.Current = Lang.Ja;
            File.WriteAllText(snapshot, "{\"selected_outfits\":[\"" + cloth + "\",\"" + savedId + "\"]}");
            DescribeBuiltMod(row);
            RequireOutfit(row.SubItems[1].Text == "2件（男性用 / 布の服 ほか）"
                && BuiltOutfitLabels(row).Last() == "女性用 / 耐熱精錬金属アーマー", "Multiple outfits");
            File.WriteAllText(snapshot, "{\"selected_outfits\":[\"" + string.Join("\",\"", outfitCatalog) + "\"]}");
            DescribeBuiltMod(row);
            RequireOutfit(row.SubItems[1].Text == TF("AllTargets", outfitCatalog.Count)
                && BuiltOutfitLabels(row).Count == outfitCatalog.Count, "All outfits");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(pak), ".noue-incomplete"), "");
            RequireOutfit(BuiltOutfitLabels(row).Count == 0, "Incomplete build");
            File.Delete(Path.Combine(Path.GetDirectoryName(pak), ".noue-incomplete"));
            RequireOutfit(zipExportButton.Parent.Name == "exportGroup" &&
                outfitDetailsButton.Parent.Name == "selectedGroup" &&
                openOutputButton.Parent == outfitDetailsButton.Parent &&
                outfitDetailsButton.Parent.Top >= pakList.Bottom &&
                openOutputButton.Parent.Right < deleteButton.Left, "Row actions below the list");
            RequireOutfit(applyButton.Parent.Name == "installGroup" &&
                localButton.Parent == applyButton.Parent && removeButton.Parent == applyButton.Parent &&
                appliedLabel.Parent == applyButton.Parent && zipExportButton.Parent.Bottom < applyButton.Parent.Top &&
                deleteButton.Parent == pakList.Parent && copyLogButton.Top >= logBox.Bottom, "Direct install and delete");
            var handle = pakList.Handle;
            pakList.Items.Add(row);
            row.Selected = true;
            UpdateButtonStates();
            RequireOutfit(!zipExportButton.Enabled && outfitDetailsButton.Enabled && !deleteButton.Enabled &&
                !localButton.Enabled && !applyButton.Enabled && CheckedPakItems().Count == 0,
                "Selection is not a check");
            row.Checked = true;
            row.Selected = false;
            UpdateButtonStates();
            RequireOutfit(zipExportButton.Enabled && !outfitDetailsButton.Enabled && deleteButton.Enabled &&
                localButton.Enabled && applyButton.Enabled && checkedModCount.Text == TF("CountMods", 1, 1),
                "Checked actions independent of highlighted row");
            row.Checked = false;
            removeButton.Enabled = true;
            UpdateButtonStates();
            RequireOutfit(applyButton.Enabled && !zipExportButton.Enabled && checkedModCount.Text == TF("CountMods", 0, 1),
                "No export without a check");
            CheckBundleDialog(cloth, savedId);
            CheckBatchDeletion();
            CheckPakOrdering(capture);
        }

        void CheckPakOrdering(bool capture)
        {
            pakList.Items.Clear();
            Strings.Current = Lang.Ja;
            string dir = Path.Combine(workRoot, "Sort");
            Directory.CreateDirectory(dir);
            var rows = new List<ListViewItem>();
            foreach (string name in new[] { "Charlie", "Alpha", "Bravo" })
            {
                int i = rows.Count;
                string filename = (3 - i) + "_PlayerSwap_P.pak";
                string path = Path.Combine(dir, filename);
                File.WriteAllBytes(path, new byte[] { 1, 2, 3 }.Take(i + 1).ToArray());
                File.SetLastWriteTimeUtc(path, new DateTime(2026, 1, 1, 0, 0, 6 - i * 2, DateTimeKind.Utc));
                var row = new ListViewItem(new[] { name, "Gear " + i, filename, "0.0 MB", "2026/01/01 00:00" });
                row.Tag = path;
                pakList.Items.Add(row);
                rows.Add(row);
            }
            rows[2].Checked = true;
            rows[1].Selected = rows[1].Focused = true;
            Action<string> order = delegate(string expected)
            {
                RequireOutfit(string.Concat(pakList.Items.Cast<ListViewItem>().Select(r => r.Text[0])) == expected,
                    "Order " + expected + " actual " + string.Join(",", pakList.Items.Cast<ListViewItem>().Select(r => r.Text)));
                RequireOutfit(rows[1].Selected && rows[1].Focused && !rows[1].Checked &&
                    CheckedPakItems().Single() == rows[2], "Sort changed selection or checked MODs");
            };
            SortPakColumn(0); order("ABC");
            SortPakColumn(0); order("CBA");
            SortPakColumn(1); order("CAB");
            SortPakColumn(2); order("BAC");
            SortPakColumn(3); order("BAC");
            SortPakColumn(3); order("CAB");
            SortPakColumn(4); order("CAB");
            SortPakColumn(4); order("BAC");
            RequireOutfit(pakList.Columns[4].Text.EndsWith("▲"), "Sort direction");
            pakSortColumn = -1;
            RestorePakOrder(); order("BAC");
            RequireOutfit(pakSortColumn == 4 && !pakDescending, "Sort preference");
            if (capture)
            {
                using (var bitmap = new Bitmap(pakList.Width, pakList.Height))
                {
                    pakList.DrawToBitmap(bitmap, new Rectangle(Point.Empty, pakList.Size));
                    bitmap.Save(Path.Combine(appRoot, "list.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            MovePakRow(rows[0], PakDropGap(rows[2].Bounds.Top + 1, false)); order("CBA");
            MovePakRow(rows[0], PakDropGap(rows[2].Bounds.Bottom - 1, false)); order("BCA");
            MovePakRow(rows[2], PakDropGap(pakList.Height - 6, false)); order("CAB");
            dropLine.Visible = false;
            RequireOutfit(pakSortColumn == -1 && !pakList.Columns[4].Text.EndsWith("▲"), "Manual order");
            var saved = File.ReadAllBytes(PakOrderFile());
            SortPakColumn(0); order("ABC");
            File.WriteAllBytes(PakOrderFile(), saved);
            var added = new ListViewItem(new[] { "New", "", "", "", "" }) { Tag = "New.pak" };
            pakList.Items.Insert(0, added);
            RestorePakOrder(); order("CABN");
            File.WriteAllText(PakOrderFile(), "v1\t99\tinvalid\nnot base64");
            RestorePakOrder(); order("CABN");
            RequireOutfit(LoadCheckedModKeys().SetEquals(new[] { PakOrderKey(rows[2]) }), "Reorder rewrote checks");
            rows[2].Checked = false;
            pakList.Items.Clear();
        }

        void CheckBundleHints(DataGridView grid, Lang lang)
        {
            var column = grid.Columns["weapons"];
            RequireOutfit(column.HeaderText == T("BundleWeapons") && column.ToolTipText.Contains(T("FitWeapons")) &&
                (lang != Lang.Ja || (column.HeaderText == "武器サイズ補正" &&
                    column.ToolTipText.Contains("オフにすると武器は元のサイズ") &&
                    column.ToolTipText.Contains("手や背中からずれて見える"))), "Weapon scaling label and tip");
            RequireOutfit(column.ToolTipText.Contains(T("BundleToggle")) &&
                grid.Columns["calm"].ToolTipText.Contains(T("BundleToggle")) &&
                grid.Rows[0].Cells["weapons"].ToolTipText == T("FitWeapons") &&
                grid.Rows[1].Cells["weapons"].ToolTipText == T("FitUnavailable") &&
                grid.Rows[0].Cells["calm"].ToolTipText == T("CalmUnavailable") &&
                grid.Rows[1].Cells["calm"].ToolTipText == T("ZipCalm"), "Contextual checkbox help");
            var help = grid.Parent.Controls["bundleHelp"];
            var save = grid.Parent.Controls["zipSave"];
            RequireOutfit(help.Text == T("BundleHelp") && !help.Text.Contains("\n") &&
                TextRenderer.MeasureText(help.Text, help.Font).Width <= help.Width &&
                help.Top == save.Top && help.Right < save.Left, "Fixed adjustment hint " + lang);
            RequireOutfit(grid.Parent.Controls.OfType<Label>().All(label =>
                label == help || label.Text.Length == 0 || label.Bottom <= save.Top),
                "Only the automatic adjustment hint belongs in the footer");
            RequireOutfit(TextRenderer.MeasureText(column.HeaderText, grid.ColumnHeadersDefaultCellStyle.Font ?? grid.Font)
                .Width <= column.Width, "Clipped weapon scaling label " + lang);
        }

        void CheckBundleDialog(string cloth, string other)
        {
            var items = new List<ListViewItem>();
            foreach (string name in new[] { "Small", "Normal" })
            {
                string folder = Path.Combine(workRoot, name, "build");
                Directory.CreateDirectory(folder);
                string pak = Path.Combine(folder, name + "_PlayerSwap_P.pak");
                File.WriteAllText(pak, "test");
                File.WriteAllText(Path.Combine(folder, "job_snapshot.json"),
                    "{\"sway_intensity\":\"normal\",\"_built_head_sway\":" +
                    (name == "Small" ? "false,\"output_scale\":0.65" : "true,\"output_scale\":1") +
                    ",\"selected_outfits\":[\"" + (name == "Small" ? cloth : other) + "\"]}");
                items.Add(new ListViewItem(name) { Tag = pak });
            }
            foreach (Lang lang in Enum.GetValues(typeof(Lang)))
            {
                Strings.Current = lang;
                using (var dialog = CreateBundleDialog(items))
                {
                    var grid = (DataGridView)dialog.Controls["bundleGrid"];
                    CheckBundleHints(grid, lang);
                    var localOption = (RadioButton)dialog.Controls["zipLocal"];
                    var normalOption = (RadioButton)dialog.Controls["zipNormal"];
                    var root = (CheckBox)dialog.Controls["bundleRoot"];
                    RequireOutfit(lang != Lang.Ja || (localOption.Text == "UE4SS版" && normalOption.Text == "通常版" &&
                        dialog.Controls["zipNormalHelp"].Text.Contains("頭部が消え") &&
                        dialog.Controls["zipLocalHelp"].Text.Contains("他のプレイヤー") &&
                        dialog.Controls["zipLocalHelp"].Text.Contains("自分の画面だけ") &&
                        dialog.Controls["zipLocalHelp"].Text.Contains("UE4SS本体が必要")), "Both explanations visible");
                    RequireOutfit(dialog.Controls.OfType<RadioButton>().Count() == 2 && dialog.Controls["zipMode"] == null &&
                        ZipMode(dialog) == "bundle" && localOption.Checked && !normalOption.Checked &&
                        dialog.Controls["bundleSeparate"] == null && dialog.Controls["bundleMerged"] == null,
                        "Only normal and UE4SS");
                    RequireOutfit(grid.Rows.Count == 2 && grid.Rows[0].Cells["scale"].Value.Equals("0.65×") &&
                        grid.Rows[1].Cells["outfits"].Value.Equals(OutfitDisplayName(other)), "Bundle builds");
                    RequireOutfit(grid.Rows[0].Cells["calm"].ReadOnly && !grid.Rows[1].Cells["calm"].ReadOnly &&
                        grid.Rows[1].Cells["weapons"].ReadOnly, "Unavailable bundle options");
                    var scope = (DataGridViewComboBoxColumn)grid.Columns["audience"];
                    RequireOutfit(grid.Columns["gliders"] == null && grid.Columns["seats"] == null &&
                        scope.Items.Count == 2 && scope.Items[0].Equals(T("SelfOnly")) &&
                        scope.Items[1].Equals(T("BothPlayers")) && grid.Rows.Cast<DataGridViewRow>()
                        .All(row => row.Cells["audience"].Value.Equals(scope.Items[0])), "Safe audience defaults");
                    string first = BundleRequest(dialog);
                    RequireOutfit(JsonBool(first, "root_builder", false) && !first.Contains("separate") &&
                        first.Contains(OutfitDisplayName(cloth)) && first.Contains(OutfitDisplayName(other)) &&
                        first.Contains("\"others\":false,\"weapons\":true,\"calm\":false") &&
                        first.Contains("\"others\":false,\"weapons\":false,\"calm\":true"), "Bundle defaults");
                    foreach (string key in BundleFlags) ToggleBundleColumn(grid, grid.Columns[key].Index);
                    RequireOutfit(dialog.Controls["bundleHelp"].Text == T("BundleHelp"),
                        "Weapon toggle changed the footer");
                    string disabledRequest = BundleRequest(dialog);
                    foreach (string key in BundleFlags)
                        RequireOutfit(!disabledRequest.Contains("\"" + key + "\":true"), "Cannot disable default " + key);
                    grid.Rows[0].Cells["audience"].Value = scope.Items[1];
                    ToggleBundleColumn(grid, scope.Index);
                    ToggleBundleColumn(grid, grid.Columns["calm"].Index);
                    grid.Rows[1].Cells["weapons"].Value = true; // A read-only cell must never be exported.
                    root.Checked = false;
                    RequireOutfit(!JsonBool(BundleRequest(dialog), "root_builder", true), "Standard layout");
                    root.Checked = true;
                    foreach (string kind in new[] { "bundle", "normal" })
                    {
                        ((RadioButton)dialog.Controls[kind == "normal" ? "zipNormal" : "zipLocal"]).Checked = true;
                        string request = BundleRequest(dialog);
                        bool local = kind == "bundle";
                        bool control = local;
                        RequireOutfit(JsonBool(request, "root_builder", false) == control && root.Enabled == control &&
                            JsonStr(request, "mode") == kind && dialog.Controls["zipSave"].Enabled, "Mode flags");
                        RequireOutfit(grid.Enabled &&
                            request.Contains("Small_PlayerSwap_P.pak") &&
                            request.Contains("Normal_PlayerSwap_P.pak"), "Checked selection");
                        RequireOutfit(request.Contains("\"snapshot\"") == local && request.Contains("\"calm\"") == local &&
                            request.Contains("\"others\"") == local && request.Contains("\"weapons\"") == local &&
                            !request.Contains("\"seats\"") && !request.Contains("\"gliders\"") && scope.Visible == local,
                            "Settings leaked into another ZIP mode");
                        if (local)
                            RequireOutfit(request.Contains("\"others\":true,\"weapons\":false,\"calm\":false") &&
                                request.Contains("\"others\":false,\"weapons\":false,\"calm\":true"),
                                "Per-avatar bundle options");
                        foreach (Control option in dialog.Controls.OfType<ButtonBase>())
                            RequireOutfit(option.Left + option.GetPreferredSize(Size.Empty).Width <= dialog.ClientSize.Width,
                                "ZIP overflow " + option.Text);
                        foreach (Label label in dialog.Controls.OfType<Label>())
                            RequireOutfit(label.GetPreferredSize(new Size(label.Width, 0)).Height <= label.Height,
                                "ZIP wrap " + label.Text);
                        RequireOutfit(dialog.Controls["zipSave"].Bottom < dialog.ClientSize.Height, "Clipped save");
                    }
                    localOption.Checked = true;
                    RequireOutfit(BundleRequest(dialog).Contains("\"calm\":true") &&
                        BundleRequest(dialog).Contains("\"others\":true"), "Settings lost after mode change");
                }
                using (var direct = CreateAvatarDialog(items, true))
                {
                    var grid = (DataGridView)direct.Controls["bundleGrid"];
                    CheckBundleHints(grid, lang);
                    RequireOutfit(direct.Controls["zipSave"].Enabled && !direct.Controls["bundleRoot"].Enabled &&
                        !BundleRequest(direct).Contains("\"others\":true"), "Direct defaults");
                    grid.Rows[1].Cells["audience"].Value = T("BothPlayers");
                    string request = BundleRequest(direct);
                    RequireOutfit(request.Contains("\"others\":true,\"weapons\":false,\"calm\":true") &&
                        request.Contains("\"others\":false,\"weapons\":true,\"calm\":false"), "Direct per-avatar scope");
                    foreach (Label label in direct.Controls.OfType<Label>())
                        RequireOutfit(label.GetPreferredSize(new Size(label.Width, 0)).Height <= label.Height,
                            "Direct wrap " + label.Text);
                }
            }
            Strings.Current = Lang.Ja;
            using (var normalScale = CreateBundleDialog(new List<ListViewItem> { items[1] }))
                RequireOutfit(normalScale.Controls["bundleHelp"].Text == T("BundleHelp"), "Fixed hint at normal scale");
            using (var dialog = CreateBundleDialog(new List<ListViewItem>()))
            {
                RequireOutfit(!dialog.Controls["zipSave"].Enabled && dialog.Controls["zipWarning"].Text == T("ZipNoChecks"),
                    "No implicit selection");
            }
            string build = Path.GetDirectoryName((string)items[1].Tag);
            string snapshot = Path.Combine(build, "job_snapshot.json");
            foreach (double scale in new[] { 0.0, 1.0, 1.25, 101.0 })
            {
                File.WriteAllText(snapshot, "{\"selected_outfits\":[\"" + cloth + "\"],\"output_scale\":" +
                    scale.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}");
                using (var dialog = CreateBundleDialog(items))
                {
                    var grid = (DataGridView)dialog.Controls["bundleGrid"];
                    RequireOutfit(dialog.Controls["zipWarning"].Text == T("BundleOverlap") &&
                        dialog.Controls["zipSave"].Enabled &&
                        dialog.Controls["zipWarning"].Bottom <= dialog.Controls["bundleHelp"].Top &&
                        dialog.Controls["bundleHelp"].Text == T("BundleHelp"), "Overlap warning above fixed hint");
                    RequireOutfit(grid.Rows[1].Cells["weapons"].ReadOnly == (scale != 1.25) &&
                        CheckedOption(grid.Rows[1], "weapons") == (scale == 1.25) &&
                        grid.Rows[1].Cells["calm"].ReadOnly && !CheckedOption(grid.Rows[1], "calm"),
                        "Scale and missing physics");
                    ((RadioButton)dialog.Controls["zipNormal"]).Checked = true;
                    RequireOutfit(!dialog.Controls["zipSave"].Enabled, "Overlapping normal outfits");
                }
            }
            File.WriteAllText(snapshot, "{\"selected_outfits\":[\"" + other + "\"],\"output_scale\":0.5," +
                "\"sway_intensity\":\"normal\",\"_built_head_sway\":true}");
            using (var dialog = CreateBundleDialog(new List<ListViewItem> { items[1] }))
            {
                RequireOutfit(BundleRequest(dialog).Contains(
                    "\"others\":false,\"weapons\":true,\"calm\":true"), "Available checkbox defaults");
            }
            File.Delete(snapshot);
            using (var dialog = CreateBundleDialog(new List<ListViewItem> { items[1] }))
            {
                RequireOutfit(!dialog.Controls["zipSave"].Enabled, "No local export without a build");
                ((RadioButton)dialog.Controls["zipNormal"]).Checked = true;
                RequireOutfit(dialog.Controls["zipSave"].Enabled && ZipFileName(dialog) == "Normal_PlayerSwap.zip",
                    "Old build still supports PAK-only ZIP");
            }
            string marker = Path.Combine(build, ".noue-incomplete");
            File.WriteAllText(marker, "");
            using (var dialog = CreateBundleDialog(items))
            {
                foreach (string kind in new[] { "bundle", "normal" })
                {
                    ((RadioButton)dialog.Controls[kind == "normal" ? "zipNormal" : "zipLocal"]).Checked = true;
                    RequireOutfit(!dialog.Controls["zipSave"].Enabled, "Incomplete conversion");
                }
            }
            File.Delete(marker);
        }

        void CheckBatchDeletion()
        {
            string temp = Path.Combine(appRoot, "checked-" + Guid.NewGuid().ToString("N"));
            appRoot = temp;
            workRoot = Path.Combine(temp, "work");
            string paks = Path.Combine(temp, "mock-paks");
            Directory.CreateDirectory(paks);
            string input = Path.Combine(temp, "original.vrm");
            File.WriteAllText(input, "input");
            var items = new List<ListViewItem>();
            foreach (string name in new[] { "One", "Two", "Keep" })
            {
                string job = Path.Combine(workRoot, name);
                Directory.CreateDirectory(Path.Combine(job, "build"));
                File.WriteAllText(Path.Combine(job, "job.json"),
                    "{\"vrm_path\":\"" + J(input) + "\",\"ue_project\":\"" +
                    J(Path.Combine(temp, "ue_project_extra", "Pal", "Pal.uproject")) + "\"}");
                string pak = Path.Combine(job, "build", name + "_PlayerSwap_P.pak");
                File.WriteAllText(pak, name);
                items.Add(new ListViewItem(name) { Tag = pak });
            }
            string managed = Path.Combine(paks, InstallName);
            string unrelated = Path.Combine(paks, "Other.pak");
            File.WriteAllText(managed, "managed");
            File.WriteAllText(unrelated, "unrelated");
            var ledger = new List<AppliedModRecord> { new AppliedModRecord
            {
                Avatar = "One", SourcePakName = Path.GetFileName((string)items[0].Tag), InstalledPakName = InstallName
            } };
            var checkedRows = items.GetRange(0, 2);
            var plan = PlanCheckedDeletion(checkedRows, paks, ledger);
            RequireOutfit(plan.Count == 2 && plan.All(t => t.ProjectDir == null) &&
                plan[0].Installed.Single() == managed && plan[1].Installed.Count == 0, "Deletion scope");
            foreach (Lang lang in Enum.GetValues(typeof(Lang)))
            {
                Strings.Current = lang;
                using (var dialog = CreateDeleteDialog(plan, true))
                {
                    var box = dialog.Controls.OfType<TextBox>().Single();
                    RequireOutfit(box.ReadOnly && box.Text.Contains("One") && box.Text.Contains("Two")
                        && !box.Text.Contains("Keep_PlayerSwap") && box.Text.Contains(managed), "Confirmation scope");
                    RequireOutfit(dialog.AcceptButton == dialog.CancelButton &&
                        dialog.ActiveControl == dialog.CancelButton, "Cancel by default");
                }
            }
            Strings.Current = Lang.Ja;
            RequireOutfit(File.Exists(managed) && File.Exists((string)items[0].Tag), "Cancelled delete");
            string nested = Path.Combine(plan[1].JobDir, "source.vrm");
            string extra = Path.Combine(plan[1].JobDir, "build", "Other_PlayerSwap_P.pak");
            foreach (var path in new[] { nested, extra })
            {
                File.WriteAllText(path, "preserve");
                bool refused = false;
                try { PlanCheckedDeletion(checkedRows, paks, ledger); }
                catch (IOException) { refused = true; }
                RequireOutfit(refused && File.Exists(path) && File.Exists(managed), "Unsafe deletion accepted");
                File.Delete(path);
            }
            foreach (var target in plan) DeleteCheckedTarget(target, ledger);
            RequireOutfit(!File.Exists(managed) && ledger.Count == 0 && !Directory.Exists(plan[0].JobDir)
                && !Directory.Exists(plan[1].JobDir) && File.Exists((string)items[2].Tag)
                && File.Exists(input) && File.Exists(unrelated), "Unselected or unrelated files affected");
        }

    }

    internal static class OutfitNamesCheck
    {
        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                Application.EnableVisualStyles();
                List<string> problems;
                if (!MainForm.CheckApplyLanguageLogic(out problems))
                    throw new Exception(string.Join(Environment.NewLine, problems));
                using (var form = new MainForm())
                    form.CheckOutfitLabels(AppDomain.CurrentDomain.BaseDirectory, args.Length > 0);
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
        }
    }
}
