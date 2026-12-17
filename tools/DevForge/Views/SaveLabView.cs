using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>
    /// 存檔實驗室：直接編輯「文件\My Games\Eternal Immortal Venerable\save.json」。
    /// 適合重現玩家回報的進度、跳章節測試，或把存檔改成某個事件前面。
    /// 每次寫入前一定備份，刪除存檔也先備份。
    /// </summary>
    public sealed class SaveLabView : ForgeView
    {
        private readonly Label info;
        private readonly ComboBox mapCombo;
        private readonly NumericUpDown xBox;
        private readonly NumericUpDown yBox;
        private readonly CheckBox bagCheck;
        private readonly CheckBox equipCheck;
        private readonly TextBox itemsBox;
        private readonly TextBox equippedBox;
        private readonly TextBox defeatedEncountersBox;
        private readonly CheckedListBox chapterList;
        private readonly Label mapSizeLabel;

        private MapFile? maps;
        private List<string> chapters = new List<string>();
        private SaveData? current;
        private bool dirty;
        private bool loading;

        public SaveLabView(ForgeForm host) : base(host, "存檔實驗室")
        {
            info = Ui.Label("", 54);

            FlowLayoutPanel row = Ui.Row(
                DockStyle.Top,
                Ui.Button("重新載入 (F2)", "重新載入存檔", "重新從磁碟讀取 save.json", (_, _) => LoadSave()),
                Ui.Button("套用並儲存 (Ctrl+S)", "套用並儲存存檔", "把畫面欄位寫回 save.json，寫入前會先備份", (_, _) => OnSave()),
                Ui.Button("刪除存檔…", "刪除存檔", "備份後刪除 save.json", (_, _) => DeleteSave()),
                Ui.Button("開啟存檔資料夾", "開啟存檔資料夾", "用檔案總管開啟存檔所在的資料夾", (_, _) => Host.OpenFolder(Host.Project.SaveDirectory)),
                Ui.Button("啟動遊戲", "啟動遊戲", "啟動已經建置好的遊戲，直接看存檔效果", (_, _) => Host.StartGame()));
            row.Height = 96;
            row.WrapContents = true;

            var editor = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(12)
            };

            editor.Controls.Add(Fields.Text("目前地圖", 16, 6, 240));
            mapCombo = Fields.Combo("目前地圖", 16, 30, 240);
            mapCombo.SelectedIndexChanged += (_, _) =>
            {
                if (!loading)
                {
                    MarkDirty();
                    UpdateMapSize();
                }
            };
            editor.Controls.Add(mapCombo);

            mapSizeLabel = new Label
            {
                Location = new Point(268, 58),
                Size = new Size(260, 24),
                Font = Ui.BaseFont,
                ForeColor = Color.DimGray,
                Text = ""
            };
            editor.Controls.Add(mapSizeLabel);

            editor.Controls.Add(Fields.Text("X 座標", 16, 96));
            xBox = Fields.Number("X 座標", 16, 120, 0, 9999, 0);
            xBox.ValueChanged += (_, _) => MarkDirty();
            editor.Controls.Add(xBox);

            editor.Controls.Add(Fields.Text("Y 座標", 146, 96));
            yBox = Fields.Number("Y 座標", 146, 120, 0, 9999, 0);
            yBox.ValueChanged += (_, _) => MarkDirty();
            editor.Controls.Add(yBox);

            bagCheck = new CheckBox
            {
                Text = "背包已解鎖",
                Location = new Point(300, 120),
                AutoSize = true,
                Font = Ui.BaseFont,
                AccessibleName = "背包已解鎖",
                AccessibleDescription = "勾選代表這個存檔可以使用背包功能"
            };
            bagCheck.CheckedChanged += (_, _) => MarkDirty();
            editor.Controls.Add(bagCheck);

            equipCheck = new CheckBox
            {
                Text = "裝備已解鎖",
                Location = new Point(300, 152),
                AutoSize = true,
                Font = Ui.BaseFont,
                AccessibleName = "裝備已解鎖",
                AccessibleDescription = "勾選代表這個存檔可以使用裝備功能"
            };
            equipCheck.CheckedChanged += (_, _) => MarkDirty();
            editor.Controls.Add(equipCheck);

            editor.Controls.Add(Fields.Text("背包道具 ID（用逗號分隔，例如 flying_sword）", 16, 182, 520));
            itemsBox = Fields.Input("背包道具 ID", 16, 206, 500);
            itemsBox.TextChanged += (_, _) => MarkDirty();
            editor.Controls.Add(itemsBox);

            editor.Controls.Add(Fields.Text("已裝備的道具 ID（留空代表沒有裝備）", 16, 250, 520));
            equippedBox = Fields.Input("已裝備的道具 ID", 16, 274, 240);
            equippedBox.TextChanged += (_, _) => MarkDirty();
            editor.Controls.Add(equippedBox);

            editor.Controls.Add(Fields.Text("已播放章節（勾選代表遊戲不會再播一次）", 16, 318, 520));
            chapterList = new CheckedListBox
            {
                Location = new Point(16, 344),
                Size = new Size(500, 260),
                Font = Ui.BaseFont,
                CheckOnClick = true,
                IntegralHeight = false,
                AccessibleName = "已播放章節清單",
                AccessibleDescription = "空白鍵切換勾選，勾選的章節遊戲會視為已播放"
            };
            chapterList.ItemCheck += (_, _) =>
            {
                if (!loading)
                {
                    BeginInvoke(new Action(MarkDirty));
                }
            };
            editor.Controls.Add(chapterList);

            editor.Controls.Add(Fields.Text("已擊敗地圖遭遇（每行一筆，勿拆開遭遇識別碼）", 16, 612, 520));
            defeatedEncountersBox = new TextBox
            {
                Location = new Point(16, 638),
                Size = new Size(500, 100),
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                WordWrap = false,
                Font = Ui.BaseFont,
                AccessibleName = "已擊敗地圖遭遇清單",
                AccessibleDescription = "每行一筆已擊敗遭遇識別碼；留空代表沒有已擊敗遭遇"
            };
            defeatedEncountersBox.TextChanged += (_, _) => MarkDirty();
            editor.Controls.Add(defeatedEncountersBox);

            Controls.Add(editor);
            Ui.AddTop(this, info, row);
        }

        public override bool HasUnsavedChanges => dirty;

        public override void FocusFirst()
        {
            mapCombo.Focus();
        }

        public override void OnActivate()
        {
            EnsureMaps();
            LoadSave();
        }

        public override void OnRefresh()
        {
            if (dirty && !Ui.Confirm(this, "重新載入", "目前有未儲存的存檔變更，重新載入會放棄它們。要繼續嗎？"))
            {
                return;
            }

            LoadSave();
        }

        public override void OnSave()
        {
            if (current == null)
            {
                Host.Announce("目前沒有載入中的存檔，請先按 F2 重新載入。");
                return;
            }

            if (mapCombo.SelectedItem is not string mapName || string.IsNullOrWhiteSpace(mapName))
            {
                Host.Announce("請先選一張地圖。");
                mapCombo.Focus();
                return;
            }

            MapDef? map = maps?.Maps.FirstOrDefault(m => string.Equals(m.Name, mapName, StringComparison.Ordinal));
            int x = (int)xBox.Value;
            int y = (int)yBox.Value;

            if (map != null)
            {
                if (x < 0 || y < 0 || x >= map.Width || y >= map.Height)
                {
                    Host.Announce($"座標 ({x},{y}) 在地圖「{map.Name}」範圍外，請先修正。");
                    xBox.Focus();
                    return;
                }

                if (map.IsWall(x, y))
                {
                    Host.Announce($"座標 ({x},{y}) 在「{map.Name}」是牆壁，玩家會卡在牆裡。請先修正。");
                    return;
                }
            }

            current.Version = 1;
            current.Map = mapName;
            current.X = x;
            current.Y = y;
            current.BagUnlocked = bagCheck.Checked;
            current.EquipmentUnlocked = equipCheck.Checked;
            current.InventoryItems = SplitItems(itemsBox.Text);
            current.DefeatedEncounters = SplitEncounterKeys(defeatedEncountersBox.Text);
            current.EquippedItemId = string.IsNullOrWhiteSpace(equippedBox.Text) ? null : equippedBox.Text.Trim();
            current.PlayedChapters = CheckedChapters();

            if (current.EquippedItemId != null
                && !current.InventoryItems.Contains(current.EquippedItemId, StringComparer.Ordinal))
            {
                Host.Announce($"已裝備的道具「{current.EquippedItemId}」不在背包裡，遊戲讀檔後會自動忽略。");
            }

            string? backup = Host.Project.Backup(Host.Project.SavePath);
            if (!SaveStore.Save(Host.Project.SavePath, current, out string? error))
            {
                Host.Announce("儲存存檔失敗：" + error);
                return;
            }

            dirty = false;
            UpdateInfo();
            Host.Announce("存檔已套用。" + (backup != null ? "舊檔已備份。" : ""));
        }

        private void EnsureMaps()
        {
            if (maps != null)
            {
                return;
            }

            maps = Host.Project.LoadMaps(out string? error);
            if (maps == null)
            {
                Host.Announce(error ?? "讀取 map.json 失敗，存檔實驗室只能手動輸入。");
                return;
            }

            loading = true;
            mapCombo.Items.Clear();
            foreach (MapDef map in maps.Maps)
            {
                mapCombo.Items.Add(map.Name);
            }
            loading = false;

            var story = Host.Project.LoadStory(out _);
            chapters = story == null ? new List<string>() : ForgeProject.ChapterNames(story);

            chapterList.Items.Clear();
            foreach (string chapter in chapters)
            {
                chapterList.Items.Add(chapter);
            }
        }

        private void LoadSave()
        {
            EnsureMaps();
            loading = true;

            current = SaveStore.Load(Host.Project.SavePath, out string? error);
            if (current == null)
            {
                current = new SaveData
                {
                    Map = mapCombo.Items.Count > 0 ? mapCombo.Items[0]?.ToString() ?? "" : "",
                    X = maps?.Maps.FirstOrDefault()?.Start.X ?? 0,
                    Y = maps?.Maps.FirstOrDefault()?.Start.Y ?? 0
                };

                if (!string.IsNullOrWhiteSpace(error))
                {
                    Host.Announce(error);
                }
                else
                {
                    Host.SetStatus("目前沒有存檔，已載入空白範本。修改後按 Ctrl+S 建立存檔。");
                }
            }

            if (!string.IsNullOrWhiteSpace(current.Map))
            {
                mapCombo.SelectedItem = current.Map;
            }
            if (mapCombo.SelectedIndex < 0 && mapCombo.Items.Count > 0)
            {
                mapCombo.SelectedIndex = 0;
            }

            xBox.Value = Math.Clamp(current.X, (int)xBox.Minimum, (int)xBox.Maximum);
            yBox.Value = Math.Clamp(current.Y, (int)yBox.Minimum, (int)yBox.Maximum);
            bagCheck.Checked = current.BagUnlocked;
            equipCheck.Checked = current.EquipmentUnlocked;
            itemsBox.Text = string.Join(", ", current.InventoryItems);
            equippedBox.Text = current.EquippedItemId ?? "";
            defeatedEncountersBox.Text = string.Join(Environment.NewLine, current.DefeatedEncounters);

            for (int i = 0; i < chapterList.Items.Count; i++)
            {
                string chapter = chapterList.Items[i]?.ToString() ?? "";
                bool played = current.PlayedChapters.Contains(chapter, StringComparer.Ordinal);
                chapterList.SetItemChecked(i, played);
            }

            // 存檔裡可能有 story.json 已經刪掉的章節，保留在清單尾端，避免一存檔就被吃掉。
            foreach (string chapter in current.PlayedChapters)
            {
                if (!chapters.Contains(chapter, StringComparer.Ordinal) && !chapterList.Items.Contains(chapter))
                {
                    chapterList.Items.Add(chapter, true);
                }
            }

            dirty = false;
            loading = false;
            UpdateMapSize();
            UpdateInfo();
        }

        private void UpdateMapSize()
        {
            MapDef? map = maps?.Maps.FirstOrDefault(m =>
                string.Equals(m.Name, mapCombo.SelectedItem?.ToString(), StringComparison.Ordinal));

            mapSizeLabel.Text = map == null ? "" : $"地圖尺寸：{map.Width} × {map.Height}，起點 ({map.Start.X},{map.Start.Y})";
        }

        private void UpdateInfo()
        {
            bool exists = File.Exists(Host.Project.SavePath);
            string suffix = exists && current != null && current.SavedAt != default
                ? $"　存檔時間：{current.SavedAt:yyyy-MM-dd HH:mm:ss}"
                : "　（尚未建立存檔）";
            info.Text = "存檔路徑：" + Host.Project.SavePath + suffix + (dirty ? "　＊有未套用的變更" : "");
            Host.SetStatus(info.Text);
        }

        private void MarkDirty()
        {
            if (loading)
            {
                return;
            }

            dirty = true;
            UpdateInfo();
        }

        private List<string> CheckedChapters()
        {
            var list = new List<string>();
            foreach (object item in chapterList.CheckedItems)
            {
                if (item is string chapter)
                {
                    list.Add(chapter);
                }
            }

            return list;
        }

        private static List<string> SplitItems(string text)
        {
            return text.Split(new[] { ',', '，', ';', '；', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(item => item.Trim())
                .Where(item => item.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }

            private static List<string> SplitEncounterKeys(string text)
            {
                return text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(item => item.Trim())
                .Where(item => item.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            }

        private void DeleteSave()
        {
            if (!File.Exists(Host.Project.SavePath))
            {
                Host.Announce("目前沒有存檔可以刪除。");
                return;
            }

            if (!Ui.Confirm(
                    this,
                    "刪除存檔",
                    "確定要刪除 save.json？\n\n刪除前會先備份到 DevForge 的備份資料夾，但遊戲裡的進度還是會消失。"))
            {
                return;
            }

            string? backup = Host.Project.Backup(Host.Project.SavePath);
            if (!SaveStore.Delete(Host.Project.SavePath, out string? error))
            {
                Host.Announce("刪除存檔失敗：" + error);
                return;
            }

            current = null;
            dirty = false;
            LoadSave();
            Host.Announce("存檔已刪除。" + (backup != null ? "備份在 DevForge 備份資料夾。" : ""));
        }
    }
}
