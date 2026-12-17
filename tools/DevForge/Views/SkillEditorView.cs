using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>
    /// 玩家技能編輯器：圖形化編輯 skills.json 的技能資料、技能欄位與新增技能。
    /// 技能 ID 會被事件「解鎖技能」與地圖戰鬥共用，所以改 ID 要同步改事件。
    /// </summary>
    public sealed class SkillEditorView : ForgeView
    {
        private readonly Label info;
        private readonly ListBox skillList;
        private readonly TextBox idBox;
        private readonly TextBox nameBox;
        private readonly ComboBox typeCombo;
        private readonly ComboBox effectCombo;
        private readonly TextBox descriptionBox;
        private readonly NumericUpDown manaBox;
        private readonly NumericUpDown cooldownBox;
        private readonly NumericUpDown rangeBox;
        private readonly NumericUpDown multiplierBox;
        private readonly NumericUpDown flatDamageBox;
        private readonly NumericUpDown bindBox;
        private readonly NumericUpDown guardBox;
        private readonly NumericUpDown defenseBox;
        private readonly TextBox requiresBox;
        private readonly TextBox unlockNoteBox;
        private readonly TextBox sfxBox;
        private readonly NumericUpDown volumeBox;
        private readonly TextBox normalKeyBox;
        private readonly Panel slotsPanel;
        private readonly Label selectedInfo;

        private SkillCatalogFile? catalog;
        private SkillDef? current;
        private bool dirty;
        private bool loading;

        public SkillEditorView(ForgeForm host) : base(host, "技能編輯")
        {
            info = Ui.Label("", 54);

            var row = Ui.Row(
                DockStyle.Top,
                Ui.Button("新增技能", "新增技能", "建立一個新的玩家技能，並可指定它要放在哪個快捷鍵欄位", (_, _) => AddSkill()),
                Ui.Button("複製技能", "複製技能", "以目前技能為模板複製一份，ID 會自動加後綴", (_, _) => DuplicateSkill()),
                Ui.Button("刪除技能", "刪除技能", "刪除目前選取的技能，刪除前會先詢問；已參照它的欄位會清空", (_, _) => DeleteSkill()),
                Ui.Button("儲存 (Ctrl+S)", "儲存技能資料", "把技能與快捷欄寫回 skills.json，存檔前會先備份", (_, _) => OnSave()),
                Ui.Button("重新載入 (F2)", "重新載入技能資料", "放棄未儲存的變更，重新讀取 skills.json", (_, _) => OnRefresh()),
                Ui.Button("用 VS Code 開啟", "用 VS Code 開啟技能資料", "直接檢視完整 skills.json", (_, _) => Host.OpenInVsCode(Host.Project.SkillsPath)));
            row.Height = 62;
            row.WrapContents = true;

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };

            skillList = Ui.ListBox("玩家技能清單", "上下鍵選擇要編輯的技能，按 Enter 跳到第一個欄位");
            skillList.SelectedIndexChanged += (_, _) => ShowSelectedSkill();

            var editor = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(18, 8, 8, 8) };

            selectedInfo = new Label
            {
                Location = new Point(18, 10),
                Size = new Size(660, 40),
                Font = Ui.TitleFont,
                Text = "先從左邊選一個技能，或按「新增技能」。",
                AccessibleName = "目前選取的技能"
            };
            editor.Controls.Add(selectedInfo);

            editor.Controls.Add(Fields.Text("技能 ID（英文底線，例如 sword_qi）", 18, 56, 320));
            idBox = Fields.Input("技能 ID", 18, 80, 320);
            editor.Controls.Add(idBox);
            Ui.EnableActivateKey(skillList, () => idBox.Focus());

            editor.Controls.Add(Fields.Text("技能名稱（NVDA 會念這個）", 356, 56, 300));
            nameBox = Fields.Input("技能名稱", 356, 80, 300);
            editor.Controls.Add(nameBox);

            editor.Controls.Add(Fields.Text("技能類型", 18, 124, 220));
            typeCombo = Fields.Combo("技能類型", 18, 148, 220);
            typeCombo.Items.AddRange(new object[] { "melee", "line", "ranged", "dash", "self" });
            typeCombo.AccessibleDescription = "melee 近戰、line 直線、ranged 遠程、dash 衝刺、self 自身";
            editor.Controls.Add(typeCombo);

            editor.Controls.Add(Fields.Text("效果", 256, 124, 220));
            effectCombo = Fields.Combo("技能效果", 256, 148, 220);
            effectCombo.Items.AddRange(new object[] { "damage", "dash", "bind", "guard" });
            effectCombo.AccessibleDescription = "damage 傷害、dash 位移、bind 束縛、guard 防禦";
            editor.Controls.Add(effectCombo);

            editor.Controls.Add(Fields.Text("描述", 18, 192, 640));
            descriptionBox = new TextBox
            {
                Location = new Point(18, 216),
                Size = new Size(646, 52),
                Multiline = true,
                Font = Ui.BaseFont,
                AccessibleName = "技能描述"
            };
            editor.Controls.Add(descriptionBox);

            editor.Controls.Add(Fields.Text("消耗靈力", 18, 286, 110));
            manaBox = Fields.Number("技能消耗靈力", 18, 310, 0, 99999, 0);
            editor.Controls.Add(manaBox);
            editor.Controls.Add(Fields.Text("冷卻（毫秒）", 144, 286, 130));
            cooldownBox = Fields.Number("技能冷卻毫秒", 144, 310, 0, 999999, 1000);
            editor.Controls.Add(cooldownBox);
            editor.Controls.Add(Fields.Text("距離（格）", 290, 286, 100));
            rangeBox = Fields.Number("技能距離", 290, 310, 0, 99, 1);
            editor.Controls.Add(rangeBox);
            editor.Controls.Add(Fields.Text("傷害倍率（1.00 = 一倍）", 406, 286, 130));
            multiplierBox = new NumericUpDown
            {
                Location = new Point(406, 310),
                Size = new Size(128, 28),
                Minimum = 0,
                Maximum = 100,
                DecimalPlaces = 2,
                Increment = 0.1m,
                Value = 1,
                Font = Ui.BaseFont,
                AccessibleName = "技能傷害倍率"
            };
            editor.Controls.Add(multiplierBox);
            editor.Controls.Add(Fields.Text("固定傷害", 550, 286, 110));
            flatDamageBox = Fields.Number("技能固定傷害", 550, 310, 0, 99999, 0);
            editor.Controls.Add(flatDamageBox);

            editor.Controls.Add(Fields.Text("束縛時間（毫秒）", 18, 356, 150));
            bindBox = Fields.Number("技能束縛毫秒", 18, 380, 0, 999999, 0);
            editor.Controls.Add(bindBox);
            editor.Controls.Add(Fields.Text("防禦持續（毫秒）", 186, 356, 150));
            guardBox = Fields.Number("技能防禦持續毫秒", 186, 380, 0, 999999, 0);
            editor.Controls.Add(guardBox);
            editor.Controls.Add(Fields.Text("防禦加成", 354, 356, 120));
            defenseBox = Fields.Number("技能防禦加成", 354, 380, 0, 999, 0);
            editor.Controls.Add(defenseBox);

            editor.Controls.Add(Fields.Text("需要持有的道具 ID（留空 = 一開始就會；填了要靠道具或事件解鎖）", 18, 430, 640));
            requiresBox = Fields.Input("需要道具 ID", 18, 454, 300);
            editor.Controls.Add(requiresBox);
            editor.Controls.Add(Fields.Text("解鎖提示（例如：06 章焚天劍法）", 336, 430, 320));
            unlockNoteBox = Fields.Input("解鎖提示", 336, 454, 320);
            editor.Controls.Add(unlockNoteBox);

            editor.Controls.Add(Fields.Text("音效檔路徑（留空不播放）", 18, 500, 400));
            sfxBox = Fields.Input("技能音效檔", 18, 524, 400);
            editor.Controls.Add(sfxBox);
            var browse = Ui.Button("瀏覽…", "瀏覽技能音效檔", "用檔案對話框挑選音效，轉成專案相對路徑", (_, _) => BrowseSound());
            browse.Location = new Point(430, 546);
            editor.Controls.Add(browse);
            editor.Controls.Add(Fields.Text("音量倍率（100 = 原音量）", 528, 500, 110));
            volumeBox = new NumericUpDown
            {
                Location = new Point(528, 546),
                Size = new Size(110, 28),
                Minimum = 0,
                Maximum = 500,
                Value = 100,
                Font = Ui.BaseFont,
                AccessibleName = "技能音量倍率"
            };
            editor.Controls.Add(volumeBox);

            var slots = new GroupBox
            {
                Text = "快捷鍵欄位（修改後按 Ctrl+S 才会生效）",
                Location = new Point(18, 600),
                Size = new Size(650, 210),
                Font = Ui.BaseFont,
                AccessibleName = "技能快捷鍵欄位"
            };
            slots.Controls.Add(Fields.Text("普通攻擊鍵（通常是 Space）", 12, 14, 220));
            normalKeyBox = Fields.Input("普通攻擊鍵", 12, 38, 120);
            slots.Controls.Add(normalKeyBox);
            var addSlot = Ui.Button("新增欄位", "新增技能欄位", "在快捷欄最後面加一格", (_, _) => AddSlot());
            addSlot.Location = new Point(470, 36);
            slots.Controls.Add(addSlot);
            var removeSlot = Ui.Button("刪除最後欄位", "刪除最後技能欄位", "移除最後一個快捷欄", (_, _) => RemoveLastSlot());
            removeSlot.Location = new Point(360, 36);
            slots.Controls.Add(removeSlot);
            slotsPanel = new Panel
            {
                Location = new Point(12, 76),
                Size = new Size(620, 124),
                AutoScroll = true
            };
            slots.Controls.Add(slotsPanel);
            editor.Controls.Add(slots);

            WireText(idBox, nameBox, descriptionBox, requiresBox, unlockNoteBox, sfxBox);
            WireCombo(typeCombo);
            WireCombo(effectCombo);
            WireNumber(manaBox, cooldownBox, rangeBox, flatDamageBox, bindBox, guardBox, defenseBox, volumeBox);
            multiplierBox.ValueChanged += (_, _) =>
            {
                if (loading || current == null) return;
                current.DamageMultiplier = (double)multiplierBox.Value;
                MarkDirty();
            };
            normalKeyBox.TextChanged += (_, _) =>
            {
                if (loading || catalog == null) return;
                catalog.NormalAttackKey = normalKeyBox.Text.Trim();
                MarkDirty();
            };
            idBox.Leave += (_, _) => RebuildSlots();
            nameBox.Leave += (_, _) => RebuildSlots();

            body.Controls.Add(editor);
            body.Controls.Add(skillList);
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
            skillList.Focus();
            Host.Announce("技能編輯。上下鍵選擇技能，Ctrl S 儲存。");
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
                Host.SetStatus("技能編輯。" + (dirty ? "有未儲存的變更。" : "目前沒有未儲存的變更。"));
            }
        }

        public override void OnRefresh()
        {
            if (dirty && !Ui.Confirm(this, "重新載入技能資料", "目前有未儲存的變更，重新載入會放棄它們。要繼續嗎？"))
            {
                return;
            }

            LoadCatalog();
        }

        public override void OnSave()
        {
            if (catalog == null)
            {
                Host.Announce("尚未載入技能資料，請先按 F2 重新載入。");
                return;
            }

            string[] ids = catalog.Skills.Select(s => s.Id.Trim()).ToArray();
            if (ids.Any(string.IsNullOrWhiteSpace))
            {
                Host.Announce("有技能沒有填 ID，無法儲存。");
                return;
            }
            if (ids.GroupBy(id => id, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            {
                Host.Announce("有重複的技能 ID，無法儲存。");
                return;
            }

            if (!Host.Project.SaveSkills(catalog, out string? error))
            {
                Host.Announce("儲存 skills.json 失敗：" + error);
                return;
            }

            dirty = false;
            UpdateInfo();
            Host.Announce($"技能資料已儲存：{catalog.Skills.Count} 個技能，{catalog.SkillSlots.Count} 個快捷欄。");
        }

        private void LoadCatalog()
        {
            loading = true;
            SkillCatalogFile? loaded = Host.Project.LoadSkills(out string? error);
            if (loaded == null)
            {
                dirty = false;
                loading = false;
                skillList.Items.Clear();
                slotsPanel.Controls.Clear();
                selectedInfo.Text = error ?? "無法載入技能資料。";
                UpdateInfo();
                Host.Announce(error ?? "讀取 skills.json 失敗。");
                return;
            }

            catalog = loaded;
            skillList.Items.Clear();
            foreach (SkillDef skill in catalog.Skills)
            {
                skillList.Items.Add(skill);
            }

            dirty = false;
            loading = false;
            if (skillList.Items.Count > 0)
            {
                skillList.SelectedIndex = 0;
            }
            else
            {
                current = null;
                selectedInfo.Text = "目前沒有技能，按「新增技能」建立一個。";
            }

            normalKeyBox.Text = catalog.NormalAttackKey;
            RebuildSlots();
            UpdateInfo();
            Host.SetStatus($"技能資料已載入：{catalog.Skills.Count} 個技能。");
        }

        private void ShowSelectedSkill()
        {
            SkillDef? skill = skillList.SelectedItem as SkillDef;
            current = skill;
            loading = true;

            if (skill == null)
            {
                selectedInfo.Text = "沒有選取技能。";
                idBox.Text = "";
                nameBox.Text = "";
                descriptionBox.Text = "";
                requiresBox.Text = "";
                unlockNoteBox.Text = "";
                sfxBox.Text = "";
                loading = false;
                return;
            }

            selectedInfo.Text = $"技能：{skill.Name}（{skill.Id}）";
            selectedInfo.AccessibleName = selectedInfo.Text;
            idBox.Text = skill.Id;
            nameBox.Text = skill.Name;
            typeCombo.SelectedItem = skill.Type;
            if (typeCombo.SelectedIndex < 0) typeCombo.SelectedIndex = 0;
            effectCombo.SelectedItem = skill.Effect;
            if (effectCombo.SelectedIndex < 0) effectCombo.SelectedIndex = 0;
            descriptionBox.Text = skill.Description;
            manaBox.Value = Math.Clamp(skill.ManaCost, 0, 99999);
            cooldownBox.Value = Math.Clamp(skill.CooldownMs, 0, 999999);
            rangeBox.Value = Math.Clamp(skill.Range, 0, 99);
            multiplierBox.Value = Math.Clamp((decimal)skill.DamageMultiplier, 0m, 100m);
            flatDamageBox.Value = Math.Clamp(skill.FlatDamage, 0, 99999);
            bindBox.Value = Math.Clamp(skill.BindMs, 0, 999999);
            guardBox.Value = Math.Clamp(skill.GuardMs, 0, 999999);
            defenseBox.Value = Math.Clamp(skill.DefenseBonus, 0, 999);
            requiresBox.Text = skill.RequiresItem;
            unlockNoteBox.Text = skill.UnlockNote;
            sfxBox.Text = skill.Sfx;
            volumeBox.Value = (decimal)Math.Clamp((skill.SfxVolume ?? 1f) * 100f, 0f, 500f);
            loading = false;
            Host.Announce($"選取技能 {skill.Name}。");
        }

        private void AddSkill()
        {
            if (catalog == null)
            {
                Host.Announce("尚未載入技能資料。");
                return;
            }

            string? id = TextPromptDialog.Ask(this, "新增技能", "輸入技能 ID（英文底線，例如 thunder_sword）", "new_skill");
            if (string.IsNullOrWhiteSpace(id))
            {
                return;
            }
            id = id.Trim();
            if (catalog.Skills.Any(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase)))
            {
                Host.Announce($"技能 ID「{id}」已經存在。");
                return;
            }

            var skill = new SkillDef { Id = id, Name = id, DamageMultiplier = 1.0, CooldownMs = 1000, Range = 1 };
            catalog.Skills.Add(skill);
            RefreshSkillList(skill);
            RebuildSlots();
            MarkDirty();
            Host.Announce($"已新增技能 {id}。設好欄位還要指定快捷鍵才用得出來。");
            idBox.Focus();
        }

        private void DuplicateSkill()
        {
            if (catalog == null || current == null)
            {
                Host.Announce("先選一個技能再複製。");
                return;
            }

            SkillDef copy = current.Clone();
            string baseId = copy.Id + "_copy";
            string id = baseId;
            int suffix = 2;
            while (catalog.Skills.Any(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase)))
            {
                id = baseId + suffix++;
            }

            copy.Id = id;
            copy.Name = copy.Name + " 副本";
            catalog.Skills.Add(copy);
            RefreshSkillList(copy);
            RebuildSlots();
            MarkDirty();
            Host.Announce($"已複製成 {id}。記得按 Ctrl S 儲存。");
        }

        private void DeleteSkill()
        {
            if (catalog == null || current == null)
            {
                Host.Announce("先選一個技能再刪除。");
                return;
            }

            SkillDef skill = current;
            if (!Ui.Confirm(this, "刪除技能", $"確定要刪除技能「{skill.Name}（{skill.Id}）」嗎？\n快捷欄裡指向它的設定會一併清空。"))
            {
                return;
            }

            catalog.Skills.Remove(skill);
            foreach (SkillSlotDef slot in catalog.SkillSlots)
            {
                if (string.Equals(slot.SkillId, skill.Id, StringComparison.OrdinalIgnoreCase))
                {
                    slot.SkillId = "";
                }
            }
            RefreshSkillList(null);
            RebuildSlots();
            MarkDirty();
            Host.Announce($"已刪除技能 {skill.Name}，還沒存檔。");
        }

        private void RefreshSkillList(SkillDef? select)
        {
            loading = true;
            int index = skillList.SelectedIndex;
            skillList.Items.Clear();
            foreach (SkillDef skill in catalog?.Skills ?? new List<SkillDef>())
            {
                skillList.Items.Add(skill);
            }
            loading = false;

            if (select != null)
            {
                skillList.SelectedItem = select;
            }
            else if (index > 0 && index < skillList.Items.Count)
            {
                skillList.SelectedIndex = index;
            }
            else if (skillList.Items.Count > 0)
            {
                skillList.SelectedIndex = 0;
            }
            else
            {
                ShowSelectedSkill();
            }
        }

        private void AddSlot()
        {
            if (catalog == null || catalog.SkillSlots.Count >= 12)
            {
                Host.Announce("快捷欄最多 12 格，夠用了。");
                return;
            }
            catalog.SkillSlots.Add(new SkillSlotDef { Key = "", SkillId = "" });
            RebuildSlots();
            MarkDirty();
            Host.Announce("已新增一個快捷欄，請填按鍵並選擇技能。");
        }

        private void RemoveLastSlot()
        {
            if (catalog == null || catalog.SkillSlots.Count == 0)
            {
                Host.Announce("已經沒有快捷欄了。");
                return;
            }
            catalog.SkillSlots.RemoveAt(catalog.SkillSlots.Count - 1);
            RebuildSlots();
            MarkDirty();
            Host.Announce("已移除最後一個快捷欄。");
        }

        private void RebuildSlots()
        {
            if (catalog == null)
            {
                return;
            }

            // 建立下拉時就不要把「選取預設值」當成使用者修改，否則一載入就顯示未存檔。
            bool wasLoading = loading;
            loading = true;
            slotsPanel.Controls.Clear();
            for (int i = 0; i < catalog.SkillSlots.Count; i++)
            {
                SkillSlotDef slot = catalog.SkillSlots[i];
                int y = i * 26;
                slotsPanel.Controls.Add(new Label
                {
                    Text = $"欄位 {i + 1}",
                    Location = new Point(4, y + 3),
                    Size = new Size(60, 22),
                    Font = Ui.BaseFont
                });

                var key = new TextBox
                {
                    Text = slot.Key,
                    Location = new Point(64, y),
                    Size = new Size(60, 24),
                    Font = Ui.BaseFont,
                    AccessibleName = $"快捷欄 {i + 1} 按鍵",
                    Tag = slot
                };
                key.TextChanged += (_, _) =>
                {
                    if (loading) return;
                    slot.Key = key.Text.Trim().ToUpperInvariant();
                    MarkDirty();
                };
                slotsPanel.Controls.Add(key);

                var combo = new ComboBox
                {
                    Location = new Point(134, y),
                    Size = new Size(260, 24),
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    Font = Ui.BaseFont,
                    AccessibleName = $"快捷欄 {i + 1} 技能",
                    Tag = slot
                };
                combo.Items.Add(new SkillOption("", "（不使用）"));
                foreach (SkillDef skill in catalog.Skills)
                {
                    combo.Items.Add(new SkillOption(skill.Id, skill.Name + "（" + skill.Id + "）"));
                }
                SkillOption? match = combo.Items.OfType<SkillOption>()
                    .FirstOrDefault(o => string.Equals(o.Id, slot.SkillId, StringComparison.OrdinalIgnoreCase));
                combo.SelectedItem = match ?? combo.Items[0];
                combo.SelectedIndexChanged += (_, _) =>
                {
                    if (loading || combo.SelectedItem is not SkillOption option) return;
                    slot.SkillId = option.Id;
                    MarkDirty();
                };
                slotsPanel.Controls.Add(combo);
            }

            loading = wasLoading;
        }

        private void BrowseSound()
        {
            using var dialog = new OpenFileDialog
            {
                Title = "選擇技能音效",
                Filter = "音訊檔|*.wav;*.mp3;*.ogg|所有檔案|*.*",
                CheckFileExists = true,
                InitialDirectory = Directory.Exists(Host.Project.RootDirectory)
                    ? Host.Project.RootDirectory
                    : Environment.CurrentDirectory
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                string relative = Path.GetRelativePath(Host.Project.RootDirectory, dialog.FileName);
                sfxBox.Text = relative.StartsWith("..", StringComparison.Ordinal)
                    ? dialog.FileName
                    : relative.Replace('\\', '/');
            }
            catch
            {
                sfxBox.Text = dialog.FileName;
            }
        }

        private void WireText(params TextBox[] boxes)
        {
            foreach (TextBox box in boxes)
            {
                box.TextChanged += (_, _) =>
                {
                    if (loading || current == null) return;
                    if (box == idBox) current.Id = box.Text.Trim();
                    else if (box == nameBox) current.Name = box.Text.Trim();
                    else if (box == descriptionBox) current.Description = box.Text.Trim();
                    else if (box == requiresBox) current.RequiresItem = box.Text.Trim();
                    else if (box == unlockNoteBox) current.UnlockNote = box.Text.Trim();
                    else if (box == sfxBox) current.Sfx = box.Text.Trim();
                    MarkDirty();
                };
            }
        }

        private void WireCombo(ComboBox combo)
        {
            combo.SelectedIndexChanged += (_, _) =>
            {
                if (loading || current == null) return;
                if (combo == typeCombo) current.Type = combo.SelectedItem?.ToString() ?? "melee";
                else if (combo == effectCombo) current.Effect = combo.SelectedItem?.ToString() ?? "damage";
                MarkDirty();
            };
        }

        private void WireNumber(params NumericUpDown[] boxes)
        {
            foreach (NumericUpDown box in boxes)
            {
                box.ValueChanged += (_, _) =>
                {
                    if (loading || current == null) return;
                    if (box == manaBox) current.ManaCost = (int)box.Value;
                    else if (box == cooldownBox) current.CooldownMs = (int)box.Value;
                    else if (box == rangeBox) current.Range = (int)box.Value;
                    else if (box == flatDamageBox) current.FlatDamage = (int)box.Value;
                    else if (box == bindBox) current.BindMs = (int)box.Value;
                    else if (box == guardBox) current.GuardMs = (int)box.Value;
                    else if (box == defenseBox) current.DefenseBonus = (int)box.Value;
                    else if (box == volumeBox) current.SfxVolume = (float)box.Value / 100f;
                    MarkDirty();
                };
            }
        }

        private void MarkDirty()
        {
            dirty = true;
            UpdateInfo();
            Host.SetStatus(Host.Project.SkillsPath + "　＊尚未儲存，按 Ctrl S 寫檔。");
        }

        private void UpdateInfo()
        {
            info.Text = "檔案：" + Host.Project.SkillsPath
                        + (dirty ? "　＊尚未儲存" : "")
                        + "\n「需要道具 ID」留空的技能一開始就能用；填了就要靠道具或事件解鎖。";
        }

        private sealed class SkillOption
        {
            public SkillOption(string id, string label)
            {
                Id = id;
                Label = label;
            }

            public string Id { get; }
            public string Label { get; }
            public override string ToString() => Label;
        }
    }
}
