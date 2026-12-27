using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>
    /// 第 16 模組「夥伴編輯」：圖形化編輯 companions.json 的名稱、描述、數值與招募提示。
    /// 空表起步，不會自動塞示範夥伴；Ctrl+S 寫檔前照樣先備份。
    /// </summary>
    public sealed class CompanionEditorView : ForgeView
    {
        private readonly Label info;
        private readonly ListBox companionList;
        private readonly Label selectedInfo;
        private readonly TextBox idBox;
        private readonly TextBox nameBox;
        private readonly TextBox titleBox;
        private readonly TextBox descriptionBox;
        private readonly TextBox attackNameBox;
        private readonly TextBox sfxBox;
        private readonly TextBox recruitQuestIdBox;
        private readonly NumericUpDown maxHpBox;
        private readonly NumericUpDown attackBox;
        private readonly NumericUpDown defenseBox;
        private readonly NumericUpDown speedBox;
        private readonly NumericUpDown rangeBox;
        private readonly NumericUpDown intervalBox;
        private readonly NumericUpDown volumeBox;

        private CompanionCatalogFile? catalog;
        private CompanionDef? current;
        private bool dirty;
        private bool loading;

        public CompanionEditorView(ForgeForm host) : base(host, "夥伴編輯")
        {
            info = Ui.Label("", 54);

            var row = Ui.Row(
                DockStyle.Top,
                Ui.Button("新增夥伴", "新增夥伴", "建立一個新的夥伴，接著編輯它的名稱與數值", (_, _) => AddCompanion()),
                Ui.Button("複製夥伴", "複製夥伴", "以目前選取的夥伴為模板複製一份，ID 會自動加後綴", (_, _) => DuplicateCompanion()),
                Ui.Button("刪除夥伴", "刪除夥伴", "刪除目前選取的夥伴，刪除前會先詢問", (_, _) => DeleteCompanion()),
                Ui.Button("儲存 (Ctrl+S)", "儲存夥伴資料", "把夥伴資料寫回 companions.json，存檔前會先備份", (_, _) => OnSave()),
                Ui.Button("重新載入 (F2)", "重新載入夥伴資料", "放棄未儲存的變更，重新讀取 companions.json", (_, _) => OnRefresh()),
                Ui.Button("用 VS Code 開啟", "用 VS Code 開啟夥伴資料", "直接檢視完整 companions.json", (_, _) => Host.OpenInVsCode(Host.Project.CompanionsPath)));
            row.Height = 62;
            row.WrapContents = true;

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };

            companionList = Ui.ListBox("夥伴清單", "上下鍵選擇要編輯的夥伴，按 Enter 跳到第一個欄位");
            companionList.SelectedIndexChanged += (_, _) => ShowSelectedCompanion();

            var editor = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(18, 8, 8, 8) };

            selectedInfo = new Label
            {
                Location = new Point(18, 10),
                Size = new Size(660, 46),
                Font = Ui.TitleFont,
                Text = "先從左邊選一個夥伴，或按「新增夥伴」。",
                AccessibleName = "目前選取的夥伴"
            };
            editor.Controls.Add(selectedInfo);

            editor.Controls.Add(Fields.Text("夥伴 ID（英文底線，例如 sword_maiden）", 18, 64, 330));
            idBox = Fields.Input("夥伴 ID", 18, 88, 330);
            editor.Controls.Add(idBox);
            Ui.EnableActivateKey(companionList, () => idBox.Focus());

            editor.Controls.Add(Fields.Text("名稱（NVDA 會念這個）", 366, 64, 300));
            nameBox = Fields.Input("夥伴名稱", 366, 88, 300);
            editor.Controls.Add(nameBox);

            editor.Controls.Add(Fields.Text("稱號（可留白）", 18, 132, 330));
            titleBox = Fields.Input("夥伴稱號", 18, 156, 330);
            editor.Controls.Add(titleBox);

            editor.Controls.Add(Fields.Text("招募提示任務 ID（可留白，給 F1 夥伴畫面顯示）", 366, 132, 300));
            recruitQuestIdBox = Fields.Input("招募提示任務 ID", 366, 156, 300);
            editor.Controls.Add(recruitQuestIdBox);

            editor.Controls.Add(Fields.Text("描述（可留白）", 18, 200, 640));
            descriptionBox = new TextBox
            {
                Location = new Point(18, 224),
                Size = new Size(646, 58),
                Multiline = true,
                Font = Ui.BaseFont,
                AccessibleName = "夥伴描述"
            };
            editor.Controls.Add(descriptionBox);

            editor.Controls.Add(Fields.Text("自動出手招式名稱", 18, 298, 330));
            attackNameBox = Fields.Input("夥伴招式名稱", 18, 322, 330);
            editor.Controls.Add(attackNameBox);

            editor.Controls.Add(Fields.Text("出手音效路徑（可留白）", 366, 298, 300));
            sfxBox = Fields.Input("夥伴出手音效", 366, 322, 300);
            editor.Controls.Add(sfxBox);

            editor.Controls.Add(Fields.Text("最大 HP", 18, 366, 110));
            maxHpBox = Fields.Number("夥伴最大 HP", 18, 390, 1, 999999, 100);
            editor.Controls.Add(maxHpBox);

            editor.Controls.Add(Fields.Text("攻擊", 144, 366, 110));
            attackBox = Fields.Number("夥伴攻擊", 144, 390, 1, 99999, 10);
            editor.Controls.Add(attackBox);

            editor.Controls.Add(Fields.Text("防禦", 270, 366, 110));
            defenseBox = Fields.Number("夥伴防禦", 270, 390, 0, 99999, 0);
            editor.Controls.Add(defenseBox);

            editor.Controls.Add(Fields.Text("速度", 396, 366, 80));
            speedBox = Fields.Number("夥伴速度", 396, 390, 1, 99, 1);
            speedBox.Width = 78;
            editor.Controls.Add(speedBox);

            editor.Controls.Add(Fields.Text("出手距離（曼哈頓）", 486, 366, 110));
            rangeBox = Fields.Number("夥伴出手距離", 486, 390, 1, 20, 1);
            editor.Controls.Add(rangeBox);

            editor.Controls.Add(Fields.Text("出手間隔（毫秒）", 608, 366, 140));
            intervalBox = Fields.Number("夥伴出手間隔毫秒", 608, 390, 400, 60000, 1600);
            editor.Controls.Add(intervalBox);

            editor.Controls.Add(Fields.Text("音效音量（0.0 ～ 1.0）", 18, 434, 180));
            volumeBox = new NumericUpDown
            {
                Location = new Point(18, 458),
                Size = new Size(120, 30),
                Minimum = 0m,
                Maximum = 1m,
                DecimalPlaces = 1,
                Increment = 0.1m,
                Value = 1m,
                Font = Ui.BaseFont,
                AccessibleName = "夥伴音效音量"
            };
            editor.Controls.Add(volumeBox);

            editor.Controls.Add(new Label
            {
                Location = new Point(170, 434),
                Size = new Size(520, 58),
                Font = Ui.BaseFont,
                ForeColor = Color.DimGray,
                Text = "招募方式：把「夥伴招募」類別的支線任務綁定這個夥伴 ID，任務結案時就會招募他。多名夥伴可在 F1 夥伴畫面同時出戰。"
            });

            WireText(idBox);
            WireText(nameBox);
            WireText(titleBox);
            WireText(descriptionBox);
            WireText(attackNameBox);
            WireText(sfxBox);
            WireText(recruitQuestIdBox);
            WireNumber(maxHpBox);
            WireNumber(attackBox);
            WireNumber(defenseBox);
            WireNumber(speedBox);
            WireNumber(rangeBox);
            WireNumber(intervalBox);
            volumeBox.ValueChanged += (_, _) =>
            {
                if (loading || current == null) return;
                current.SfxVolume = (float)volumeBox.Value;
                MarkDirty();
            };

            body.Controls.Add(editor);
            body.Controls.Add(companionList);
            Controls.Add(body);
            Ui.AddTop(this, info, row);

            foreach (Control control in row.Controls)
            {
                control.GotFocus += (_, _) => Host.Announce(control.AccessibleDescription ?? control.Text);
            }
        }

        public override bool HasUnsavedChanges => dirty;

        public override void FocusFirst()
        {
            companionList.Focus();
            Host.Announce("夥伴編輯。上下鍵選擇夥伴，Ctrl S 儲存。");
        }

        public override void OnActivate()
        {
            if (catalog == null)
            {
                LoadCatalog();
            }
            else
            {
                UpdateInfo();
                Host.SetStatus("夥伴編輯。" + (dirty ? "有未儲存的變更。" : "目前沒有未儲存的變更。"));
            }
        }

        public override void OnRefresh()
        {
            if (dirty && !Ui.Confirm(this, "重新載入夥伴資料", "目前有未儲存的變更，重新載入會放棄它們。要繼續嗎？"))
            {
                return;
            }

            LoadCatalog();
        }

        public override void OnSave()
        {
            if (catalog == null)
            {
                Host.Announce("尚未載入夥伴資料，請先按 F2 重新載入。");
                return;
            }

            string[] ids = catalog.Companions.Select(c => c.Id.Trim()).ToArray();
            if (ids.Any(string.IsNullOrWhiteSpace))
            {
                Host.Announce("有夥伴沒有填 ID，無法儲存。");
                return;
            }
            if (ids.GroupBy(id => id, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            {
                Host.Announce("有重複的夥伴 ID，無法儲存。");
                return;
            }

            if (!Host.Project.SaveCompanions(catalog, out string? error))
            {
                Host.Announce("儲存 companions.json 失敗：" + error);
                return;
            }

            dirty = false;
            UpdateInfo();
            Host.Announce($"夥伴資料已儲存：{catalog.Companions.Count} 個夥伴。");
        }

        private void LoadCatalog()
        {
            loading = true;
            CompanionCatalogFile loaded = Host.Project.LoadCompanions(out string? error);
            if (error != null)
            {
                dirty = false;
                loading = false;
                selectedInfo.Text = error;
                companionList.Items.Clear();
                UpdateInfo();
                Host.Announce(error);
                return;
            }

            catalog = loaded;
            companionList.Items.Clear();
            foreach (CompanionDef companion in catalog.Companions)
            {
                companionList.Items.Add(companion);
            }

            dirty = false;
            loading = false;
            if (companionList.Items.Count > 0)
            {
                companionList.SelectedIndex = 0;
            }
            else
            {
                current = null;
                selectedInfo.Text = "目前沒有夥伴，按「新增夥伴」建立一個。";
                ClearFields();
            }

            UpdateInfo();
            Host.SetStatus($"夥伴資料已載入：{catalog.Companions.Count} 個夥伴。");
        }

        private void ClearFields()
        {
            idBox.Text = "";
            nameBox.Text = "";
            titleBox.Text = "";
            descriptionBox.Text = "";
            attackNameBox.Text = "出擊";
            sfxBox.Text = "";
            recruitQuestIdBox.Text = "";
            maxHpBox.Value = 100;
            attackBox.Value = 10;
            defenseBox.Value = 0;
            speedBox.Value = 1;
            rangeBox.Value = 1;
            intervalBox.Value = 1600;
            volumeBox.Value = 1m;
        }

        private void ShowSelectedCompanion()
        {
            CompanionDef? companion = companionList.SelectedItem as CompanionDef;
            current = companion;
            loading = true;

            if (companion == null)
            {
                selectedInfo.Text = "沒有選取夥伴。";
                ClearFields();
                loading = false;
                return;
            }

            selectedInfo.Text = $"夥伴：{companion.Name}（{companion.Id}）";
            selectedInfo.AccessibleName = selectedInfo.Text;
            idBox.Text = companion.Id;
            nameBox.Text = companion.Name;
            titleBox.Text = companion.Title;
            descriptionBox.Text = companion.Description;
            attackNameBox.Text = companion.AttackName;
            sfxBox.Text = companion.Sfx;
            recruitQuestIdBox.Text = companion.RecruitQuestId;
            maxHpBox.Value = Math.Clamp(companion.MaxHp, 1, 999999);
            attackBox.Value = Math.Clamp(companion.Attack, 1, 99999);
            defenseBox.Value = Math.Clamp(companion.Defense, 0, 99999);
            speedBox.Value = Math.Clamp(companion.Speed, 1, 99);
            rangeBox.Value = Math.Clamp(companion.Range, 1, 20);
            intervalBox.Value = Math.Clamp(companion.AttackIntervalMs, 400, 60000);
            volumeBox.Value = Math.Clamp((decimal)(companion.SfxVolume ?? 1f), 0m, 1m);

            loading = false;
            Host.Announce($"選取夥伴 {companion.Name}，最大 HP {companion.MaxHp}，攻擊 {companion.Attack}。");
        }

        private void AddCompanion()
        {
            if (catalog == null)
            {
                Host.Announce("尚未載入夥伴資料。");
                return;
            }

            string? id = TextPromptDialog.Ask(this, "新增夥伴", "輸入夥伴 ID（英文底線，例如 sword_maiden）", "new_companion");
            if (string.IsNullOrWhiteSpace(id))
            {
                return;
            }
            id = id.Trim();
            if (catalog.Companions.Any(c => string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase)))
            {
                Host.Announce($"夥伴 ID「{id}」已經存在。");
                return;
            }

            var companion = new CompanionDef { Id = id, Name = id };
            catalog.Companions.Add(companion);
            RefreshCompanionList(companion);
            MarkDirty();
            Host.Announce($"已新增夥伴 {id}。欄位準備好了，改完按 Ctrl S 儲存。");
            idBox.Focus();
        }

        private void DuplicateCompanion()
        {
            if (catalog == null || current == null)
            {
                Host.Announce("先選一個夥伴再複製。");
                return;
            }

            CompanionDef copy = current.Clone();
            string baseId = copy.Id + "_copy";
            string id = baseId;
            int suffix = 2;
            while (catalog.Companions.Any(c => string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase)))
            {
                id = baseId + suffix++;
            }

            copy.Id = id;
            copy.Name = copy.Name + " 副本";
            catalog.Companions.Add(copy);
            RefreshCompanionList(copy);
            MarkDirty();
            Host.Announce($"已複製成 {id}。記得按 Ctrl S 儲存。");
        }

        private void DeleteCompanion()
        {
            if (catalog == null || current == null)
            {
                Host.Announce("先選一個夥伴再刪除。");
                return;
            }

            CompanionDef companion = current;
            if (!Ui.Confirm(this, "刪除夥伴", $"確定要刪除夥伴「{companion.Name}（{companion.Id}）」嗎？\n這個動作在按 Ctrl+S 前都還能重新載入復原。"))
            {
                return;
            }

            catalog.Companions.Remove(companion);
            RefreshCompanionList(null);
            MarkDirty();
            Host.Announce($"已刪除夥伴 {companion.Name}，還沒存檔。");
        }

        private void RefreshCompanionList(CompanionDef? select)
        {
            loading = true;
            int index = companionList.SelectedIndex;
            companionList.Items.Clear();
            foreach (CompanionDef companion in catalog?.Companions ?? new List<CompanionDef>())
            {
                companionList.Items.Add(companion);
            }
            loading = false;

            if (select != null)
            {
                companionList.SelectedItem = select;
            }
            else if (index > 0 && index < companionList.Items.Count)
            {
                companionList.SelectedIndex = index;
            }
            else if (companionList.Items.Count > 0)
            {
                companionList.SelectedIndex = 0;
            }
            else
            {
                ShowSelectedCompanion();
            }
        }

        private void WireText(TextBox box)
        {
            box.TextChanged += (_, _) =>
            {
                if (loading || current == null) return;
                if (box == idBox) current.Id = box.Text.Trim();
                else if (box == nameBox) current.Name = box.Text.Trim();
                else if (box == titleBox) current.Title = box.Text.Trim();
                else if (box == descriptionBox) current.Description = box.Text.Trim();
                else if (box == attackNameBox) current.AttackName = box.Text.Trim();
                else if (box == sfxBox) current.Sfx = box.Text.Trim();
                else if (box == recruitQuestIdBox) current.RecruitQuestId = box.Text.Trim();
                MarkDirty();
            };
        }

        private void WireNumber(NumericUpDown box)
        {
            box.ValueChanged += (_, _) =>
            {
                if (loading || current == null) return;
                if (box == maxHpBox) current.MaxHp = (int)box.Value;
                else if (box == attackBox) current.Attack = (int)box.Value;
                else if (box == defenseBox) current.Defense = (int)box.Value;
                else if (box == speedBox) current.Speed = (int)box.Value;
                else if (box == rangeBox) current.Range = (int)box.Value;
                else if (box == intervalBox) current.AttackIntervalMs = (int)box.Value;
                MarkDirty();
            };
        }

        private void MarkDirty()
        {
            dirty = true;
            UpdateInfo();
            Host.SetStatus(Host.Project.CompanionsPath + "　＊尚未儲存，按 Ctrl S 寫檔。");
        }

        private void UpdateInfo()
        {
            info.Text = "檔案：" + Host.Project.CompanionsPath
                        + (dirty ? "　＊尚未儲存" : "")
                        + "\n改完按 Ctrl S 寫回 companions.json，寫檔前會自動備份舊檔。";
        }
    }
}
