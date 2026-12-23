using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>
    /// 敵人編輯器：圖形化編輯 enemies.json，包含數值與招式，也能新增、複製、刪除敵人。
    /// 跟其他模組一樣只存在於工坊主視窗，Ctrl+S 寫檔前會先備份。
    /// </summary>
    public sealed class EnemyEditorView : ForgeView
    {
        private readonly Label info;
        private readonly ListBox enemyList;
        private readonly ListBox skillList;
        private readonly TextBox idBox;
        private readonly TextBox nameBox;
        private readonly TextBox sourceBox;
        private readonly TextBox titleBox;
        private readonly TextBox descriptionBox;
        private readonly NumericUpDown hpBox;
        private readonly NumericUpDown maxHpBox;
        private readonly NumericUpDown manaBox;
        private readonly NumericUpDown attackBox;
        private readonly NumericUpDown defenseBox;
        private readonly NumericUpDown speedBox;
        private readonly NumericUpDown expBox;
        private readonly Label selectedInfo;

        private EnemyCatalogFile? catalog;
        private EnemyDef? current;
        private bool dirty;
        private bool loading;

        public EnemyEditorView(ForgeForm host) : base(host, "敵人編輯")
        {
            info = Ui.Label("", 54);

            var row = Ui.Row(
                DockStyle.Top,
                Ui.Button("新增敵人", "新增敵人", "建立一個新的敵人，接著編輯它的數值與招式", (_, _) => AddEnemy()),
                Ui.Button("複製敵人", "複製敵人", "以目前選取的敵人為模板複製一份，ID 會自動加後綴", (_, _) => DuplicateEnemy()),
                Ui.Button("刪除敵人", "刪除敵人", "刪除目前選取的敵人，刪除前會先詢問", (_, _) => DeleteEnemy()),
                Ui.Button("儲存 (Ctrl+S)", "儲存敵人資料", "把敵人與招式寫回 enemies.json，存檔前會先備份", (_, _) => OnSave()),
                Ui.Button("重新載入 (F2)", "重新載入敵人資料", "放棄未儲存的變更，重新讀取 enemies.json", (_, _) => OnRefresh()),
                Ui.Button("用 VS Code 開啟", "用 VS Code 開啟敵人資料", "直接檢視完整 enemies.json", (_, _) => Host.OpenInVsCode(Host.Project.EnemiesPath)));
            row.Height = 62;
            row.WrapContents = true;

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };

            enemyList = Ui.ListBox("敵人清單", "上下鍵選擇要編輯的敵人，按 Enter 跳到第一個欄位");
            enemyList.SelectedIndexChanged += (_, _) => ShowSelectedEnemy();

            var editor = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(18, 8, 8, 8) };

            selectedInfo = new Label
            {
                Location = new Point(18, 10),
                Size = new Size(640, 46),
                Font = Ui.TitleFont,
                Text = "先從左邊選一個敵人，或按「新增敵人」。",
                AccessibleName = "目前選取的敵人"
            };
            editor.Controls.Add(selectedInfo);

            editor.Controls.Add(Fields.Text("敵人 ID（英文底線，例如 three_eye_ice_worm）", 18, 64, 330));
            idBox = Fields.Input("敵人 ID", 18, 88, 330);
            editor.Controls.Add(idBox);
            Ui.EnableActivateKey(enemyList, () => idBox.Focus());

            editor.Controls.Add(Fields.Text("敵人名稱（NVDA 會念這個）", 366, 64, 300));
            nameBox = Fields.Input("敵人名稱", 366, 88, 300);
            editor.Controls.Add(nameBox);

            editor.Controls.Add(Fields.Text("出處（例如：小說原著）", 18, 132, 330));
            sourceBox = Fields.Input("敵人出處", 18, 156, 330);
            editor.Controls.Add(sourceBox);

            editor.Controls.Add(Fields.Text("稱號（例如：低階妖獸）", 366, 132, 300));
            titleBox = Fields.Input("敵人稱號", 366, 156, 300);
            editor.Controls.Add(titleBox);

            editor.Controls.Add(Fields.Text("描述", 18, 200, 640));
            descriptionBox = new TextBox
            {
                Location = new Point(18, 224),
                Size = new Size(646, 58),
                Multiline = true,
                Font = Ui.BaseFont,
                AccessibleName = "敵人描述"
            };
            editor.Controls.Add(descriptionBox);

            editor.Controls.Add(Fields.Text("HP", 18, 300, 110));
            hpBox = Fields.Number("敵人 HP", 18, 324, 1, 999999, 100);
            editor.Controls.Add(hpBox);

            editor.Controls.Add(Fields.Text("最大 HP", 144, 300, 110));
            maxHpBox = Fields.Number("敵人最大 HP", 144, 324, 1, 999999, 100);
            editor.Controls.Add(maxHpBox);

            editor.Controls.Add(Fields.Text("靈力", 270, 300, 110));
            manaBox = Fields.Number("敵人靈力", 270, 324, 0, 999999, 0);
            editor.Controls.Add(manaBox);

            editor.Controls.Add(Fields.Text("攻擊", 396, 300, 110));
            attackBox = Fields.Number("敵人攻擊", 396, 324, 0, 99999, 10);
            editor.Controls.Add(attackBox);

            editor.Controls.Add(Fields.Text("防禦", 522, 300, 110));
            defenseBox = Fields.Number("敵人防禦", 522, 324, 0, 99999, 0);
            editor.Controls.Add(defenseBox);

            editor.Controls.Add(Fields.Text("速度", 648, 300, 80));
            speedBox = Fields.Number("敵人速度", 648, 324, 0, 99, 1);
            speedBox.Width = 78;
            editor.Controls.Add(speedBox);

            editor.Controls.Add(Fields.Text("擊敗經驗值（地圖遭遇生效，純戰鬥模式不給）", 18, 368, 400));
            expBox = Fields.Number("敵人擊敗經驗值", 18, 392, 0, 999999, 10);
            expBox.Width = 180;
            editor.Controls.Add(expBox);

            var skillGroup = new GroupBox
            {
                Text = "招式（上下鍵選擇，Enter 編輯）",
                Location = new Point(18, 436),
                Size = new Size(650, 236),
                Font = Ui.BaseFont,
                AccessibleName = "敵人招式"
            };
            skillList = Ui.ListBox("敵人招式清單", "上下鍵選擇招式，按 Enter 編輯");
            skillList.Location = new Point(12, 24);
            skillList.Size = new Size(420, 196);
            Ui.EnableActivateKey(skillList, EditSkill);
            skillGroup.Controls.Add(skillList);

            var addSkill = Ui.Button("新增招式", "新增敵人招式", "為目前敵人新增一招", (_, _) => AddSkill());
            addSkill.Location = new Point(444, 26);
            skillGroup.Controls.Add(addSkill);
            var editSkill = Ui.Button("編輯招式", "編輯敵人招式", "編輯選取的招式", (_, _) => EditSkill());
            editSkill.Location = new Point(444, 74);
            skillGroup.Controls.Add(editSkill);
            var deleteSkill = Ui.Button("刪除招式", "刪除敵人招式", "刪除選取的招式，刪除前會先詢問", (_, _) => DeleteSkill());
            deleteSkill.Location = new Point(444, 122);
            skillGroup.Controls.Add(deleteSkill);
            skillGroup.Controls.Add(new Label
            {
                Text = "招式傷害、距離、冷卻都在這裡改；音效路徑也可以留白。",
                Location = new Point(444, 178),
                Size = new Size(196, 44),
                Font = Ui.BaseFont,
                ForeColor = Color.DimGray
            });
            editor.Controls.Add(skillGroup);

            WireText(idBox);
            WireText(nameBox);
            WireText(sourceBox);
            WireText(titleBox);
            WireText(descriptionBox);
            WireNumber(hpBox);
            WireNumber(maxHpBox);
            WireNumber(manaBox);
            WireNumber(attackBox);
            WireNumber(defenseBox);
            WireNumber(speedBox);
            WireNumber(expBox);

            body.Controls.Add(editor);
            body.Controls.Add(enemyList);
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
            enemyList.Focus();
            Host.Announce("敵人編輯。上下鍵選擇敵人，Ctrl S 儲存。");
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
                Host.SetStatus("敵人編輯。" + (dirty ? "有未儲存的變更。" : "目前沒有未儲存的變更。"));
            }
        }

        public override void OnRefresh()
        {
            if (dirty && !Ui.Confirm(this, "重新載入敵人資料", "目前有未儲存的變更，重新載入會放棄它們。要繼續嗎？"))
            {
                return;
            }

            LoadCatalog();
        }

        public override void OnSave()
        {
            if (catalog == null)
            {
                Host.Announce("尚未載入敵人資料，請先按 F2 重新載入。");
                return;
            }

            string[] ids = catalog.Enemies.Select(e => e.Id.Trim()).ToArray();
            if (ids.Any(string.IsNullOrWhiteSpace))
            {
                Host.Announce("有敵人沒有填 ID，無法儲存。");
                return;
            }
            if (ids.GroupBy(id => id, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            {
                Host.Announce("有重複的敵人 ID，無法儲存。");
                return;
            }

            if (!Host.Project.SaveEnemies(catalog, out string? error))
            {
                Host.Announce("儲存 enemies.json 失敗：" + error);
                return;
            }

            dirty = false;
            UpdateInfo();
            Host.Announce($"敵人資料已儲存：{catalog.Enemies.Count} 個敵人。");
        }

        private void LoadCatalog()
        {
            loading = true;
            EnemyCatalogFile? loaded = Host.Project.LoadEnemies(out string? error);
            if (loaded == null)
            {
                dirty = false;
                loading = false;
                selectedInfo.Text = error ?? "無法載入敵人資料。";
                enemyList.Items.Clear();
                skillList.Items.Clear();
                UpdateInfo();
                Host.Announce(error ?? "讀取 enemies.json 失敗。");
                return;
            }

            catalog = loaded;
            enemyList.Items.Clear();
            foreach (EnemyDef enemy in catalog.Enemies)
            {
                enemyList.Items.Add(enemy);
            }

            dirty = false;
            loading = false;
            if (enemyList.Items.Count > 0)
            {
                enemyList.SelectedIndex = 0;
            }
            else
            {
                current = null;
                selectedInfo.Text = "目前沒有敵人，按「新增敵人」建立一個。";
                skillList.Items.Clear();
            }

            UpdateInfo();
            Host.SetStatus($"敵人資料已載入：{catalog.Enemies.Count} 個敵人。");
        }

        private void ShowSelectedEnemy()
        {
            EnemyDef? enemy = enemyList.SelectedItem as EnemyDef;
            current = enemy;
            loading = true;

            if (enemy == null)
            {
                selectedInfo.Text = "沒有選取敵人。";
                idBox.Text = "";
                nameBox.Text = "";
                sourceBox.Text = "";
                titleBox.Text = "";
                descriptionBox.Text = "";
                expBox.Value = 10;
                skillList.Items.Clear();
                loading = false;
                return;
            }

            selectedInfo.Text = $"敵人：{enemy.Name}（{enemy.Id}）";
            selectedInfo.AccessibleName = selectedInfo.Text;
            idBox.Text = enemy.Id;
            nameBox.Text = enemy.Name;
            sourceBox.Text = enemy.Source;
            titleBox.Text = enemy.Title;
            descriptionBox.Text = enemy.Description;
            hpBox.Value = Math.Clamp(enemy.Hp, 1, 999999);
            maxHpBox.Value = Math.Clamp(enemy.MaxHp, 1, 999999);
            manaBox.Value = Math.Clamp(enemy.Mana, 0, 999999);
            attackBox.Value = Math.Clamp(enemy.Attack, 0, 99999);
            defenseBox.Value = Math.Clamp(enemy.Defense, 0, 99999);
            speedBox.Value = Math.Clamp(enemy.Speed, 0, 99);
            expBox.Value = Math.Clamp(enemy.Exp, 0, 999999);

            skillList.Items.Clear();
            foreach (EnemySkillDef skill in enemy.Skills)
            {
                skillList.Items.Add(skill);
            }
            if (skillList.Items.Count > 0)
            {
                skillList.SelectedIndex = 0;
            }

            loading = false;
            Host.Announce($"選取敵人 {enemy.Name}，{enemy.Skills.Count} 個招式。");
        }

        private void AddEnemy()
        {
            if (catalog == null)
            {
                Host.Announce("尚未載入敵人資料。");
                return;
            }

            string? id = TextPromptDialog.Ask(this, "新增敵人", "輸入敵人 ID（英文底線，例如 ice_goblin）", "new_enemy");
            if (string.IsNullOrWhiteSpace(id))
            {
                return;
            }
            id = id.Trim();
            if (catalog.Enemies.Any(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase)))
            {
                Host.Announce($"敵人 ID「{id}」已經存在。");
                return;
            }

            var enemy = new EnemyDef
            {
                Id = id,
                Name = id,
                Source = "原創",
                Title = "妖怪",
                Description = "",
                Hp = 100,
                MaxHp = 100,
                Attack = 10,
                Speed = 1
            };
            catalog.Enemies.Add(enemy);
            RefreshEnemyList(enemy);
            MarkDirty();
            Host.Announce($"已新增敵人 {id}。欄位準備好了，改完按 Ctrl S 儲存。");
            idBox.Focus();
        }

        private void DuplicateEnemy()
        {
            if (catalog == null || current == null)
            {
                Host.Announce("先選一個敵人再複製。");
                return;
            }

            EnemyDef copy = current.Clone();
            string baseId = copy.Id + "_copy";
            string id = baseId;
            int suffix = 2;
            while (catalog.Enemies.Any(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase)))
            {
                id = baseId + suffix++;
            }

            copy.Id = id;
            copy.Name = copy.Name + " 副本";
            catalog.Enemies.Add(copy);
            RefreshEnemyList(copy);
            MarkDirty();
            Host.Announce($"已複製成 {id}，包含 {copy.Skills.Count} 個招式。記得按 Ctrl S 儲存。");
        }

        private void DeleteEnemy()
        {
            if (catalog == null || current == null)
            {
                Host.Announce("先選一個敵人再刪除。");
                return;
            }

            EnemyDef enemy = current;
            if (!Ui.Confirm(this, "刪除敵人", $"確定要刪除敵人「{enemy.Name}（{enemy.Id}）」嗎？\n這個動作在按 Ctrl+S 前都還能重新載入復原。"))
            {
                return;
            }

            catalog.Enemies.Remove(enemy);
            RefreshEnemyList(null);
            MarkDirty();
            Host.Announce($"已刪除敵人 {enemy.Name}，還沒存檔。");
        }

        private void RefreshEnemyList(EnemyDef? select)
        {
            loading = true;
            int index = enemyList.SelectedIndex;
            enemyList.Items.Clear();
            foreach (EnemyDef enemy in catalog?.Enemies ?? new List<EnemyDef>())
            {
                enemyList.Items.Add(enemy);
            }
            loading = false;

            if (select != null)
            {
                enemyList.SelectedItem = select;
            }
            else if (index > 0 && index < enemyList.Items.Count)
            {
                enemyList.SelectedIndex = index;
            }
            else if (enemyList.Items.Count > 0)
            {
                enemyList.SelectedIndex = 0;
            }
            else
            {
                ShowSelectedEnemy();
            }
        }

        private void AddSkill()
        {
            if (current == null)
            {
                Host.Announce("先選一個敵人。");
                return;
            }

            var seed = new EnemySkillDef { Id = "new_skill", Name = "新招式", Damage = 10, Range = 1, CooldownMs = 1500 };
            EnemySkillDef? edited = EnemySkillEditDialog.Edit(this, Host.Project, seed, true);
            if (edited == null)
            {
                return;
            }

            if (current.Skills.Any(s => string.Equals(s.Id, edited.Id, StringComparison.OrdinalIgnoreCase)))
            {
                Host.Announce($"招式 ID「{edited.Id}」重複了。");
                return;
            }

            current.Skills.Add(edited);
            skillList.Items.Add(edited);
            skillList.SelectedItem = edited;
            MarkDirty();
            Host.Announce($"已新增招式 {edited.Name}。記得按 Ctrl S 儲存。");
        }

        private void EditSkill()
        {
            if (current == null || skillList.SelectedItem is not EnemySkillDef selected)
            {
                Host.Announce("先選一個招式。");
                return;
            }

            EnemySkillDef? edited = EnemySkillEditDialog.Edit(this, Host.Project, selected, false);
            if (edited == null)
            {
                return;
            }

            int index = current.Skills.IndexOf(selected);
            current.Skills[index] = edited;
            skillList.Items[index] = edited;
            skillList.SelectedIndex = index;
            MarkDirty();
            Host.Announce($"已修改招式 {edited.Name}。記得按 Ctrl S 儲存。");
        }

        private void DeleteSkill()
        {
            if (current == null || skillList.SelectedItem is not EnemySkillDef selected)
            {
                Host.Announce("先選一個招式。");
                return;
            }

            if (!Ui.Confirm(this, "刪除招式", $"確定要從 {current.Name} 刪除「{selected.Name}」嗎？"))
            {
                return;
            }

            int index = current.Skills.IndexOf(selected);
            current.Skills.RemoveAt(index);
            skillList.Items.RemoveAt(index);
            if (skillList.Items.Count > 0)
            {
                skillList.SelectedIndex = Math.Min(index, skillList.Items.Count - 1);
            }
            MarkDirty();
            Host.Announce($"已刪除招式 {selected.Name}，還沒存檔。");
        }

        private void WireText(TextBox box)
        {
            box.TextChanged += (_, _) =>
            {
                if (loading || current == null)
                {
                    return;
                }
                if (box == idBox) current.Id = box.Text.Trim();
                else if (box == nameBox) current.Name = box.Text.Trim();
                else if (box == sourceBox) current.Source = box.Text.Trim();
                else if (box == titleBox) current.Title = box.Text.Trim();
                else if (box == descriptionBox) current.Description = box.Text.Trim();
                MarkDirty();
            };
        }

        private void WireNumber(NumericUpDown box)
        {
            box.ValueChanged += (_, _) =>
            {
                if (loading || current == null)
                {
                    return;
                }
                if (box == hpBox) current.Hp = (int)box.Value;
                else if (box == maxHpBox) current.MaxHp = (int)box.Value;
                else if (box == manaBox) current.Mana = (int)box.Value;
                else if (box == attackBox) current.Attack = (int)box.Value;
                else if (box == defenseBox) current.Defense = (int)box.Value;
                else if (box == speedBox) current.Speed = (int)box.Value;
                else if (box == expBox) current.Exp = (int)box.Value;
                MarkDirty();
            };
        }

        private void MarkDirty()
        {
            dirty = true;
            UpdateInfo();
            Host.SetStatus(Host.Project.EnemiesPath + "　＊尚未儲存，按 Ctrl S 寫檔。");
        }

        private void UpdateInfo()
        {
            info.Text = "檔案：" + Host.Project.EnemiesPath
                        + (dirty ? "　＊尚未儲存" : "")
                        + "\n改完按 Ctrl S 寫回 enemies.json，寫檔前會自動備份舊檔。";
        }
    }
}
