using System;
using System.Drawing;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>
    /// 角色編輯器：圖形化編輯 character.json（姓名、境界、等級、HP、靈力、攻擊、防禦）。
    /// 以前這七個欄位只能開 VS Code 手改，現在改成欄位加減再按 Ctrl+S 就好。
    /// </summary>
    public sealed class CharacterEditorView : ForgeView
    {
        private readonly Label info;
        private readonly Label preview;
        private readonly TextBox nameBox;
        private readonly TextBox realmBox;
        private readonly NumericUpDown levelBox;
        private readonly NumericUpDown hpBox;
        private readonly NumericUpDown manaBox;
        private readonly NumericUpDown attackBox;
        private readonly NumericUpDown defenseBox;

        private CharacterData? current;
        private bool dirty;
        private bool loading;

        public CharacterEditorView(ForgeForm host) : base(host, "角色編輯")
        {
            info = Ui.Label("", 54);

            FlowLayoutPanel row = Ui.Row(
                DockStyle.Top,
                Ui.Button("儲存 (Ctrl+S)", "儲存角色", "把畫面欄位寫回 character.json（寫入前會先備份）", (_, _) => OnSave()),
                Ui.Button("重新載入 (F2)", "重新載入角色", "重新從磁碟讀取 character.json", (_, _) => LoadCharacter()),
                Ui.Button("還原預設值", "還原預設值", "把欄位填回遊戲預設的葉凌天數值，不會馬上存檔", (_, _) => ApplyDefaults()),
                Ui.Button("用 VS Code 開啟", "用 VS Code 開啟", "直接用 VS Code 開 character.json 手改", (_, _) => Host.OpenInVsCode(Host.Project.CharacterPath)),
                Ui.Button("啟動遊戲", "啟動遊戲", "啟動已經建置好的遊戲，到角色資訊確認數值", (_, _) => Host.StartGame()));
            row.Height = 96;
            row.WrapContents = true;

            var editor = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(12)
            };

            editor.Controls.Add(Fields.Text("姓名", 16, 6, 240));
            nameBox = Fields.Input("姓名", 16, 30, 240);
            editor.Controls.Add(nameBox);

            editor.Controls.Add(Fields.Text("境界（例如：開脈、築基、金丹）", 268, 6, 300));
            realmBox = Fields.Input("境界", 268, 30, 240);
            editor.Controls.Add(realmBox);

            editor.Controls.Add(Fields.Text("等級", 16, 78));
            levelBox = Fields.Number("等級", 16, 102, 0, 9999, 1);
            editor.Controls.Add(levelBox);

            editor.Controls.Add(Fields.Text("HP（生命）", 146, 78));
            hpBox = Fields.Number("HP 生命", 146, 102, 0, 999999, 100);
            editor.Controls.Add(hpBox);

            editor.Controls.Add(Fields.Text("靈力", 276, 78));
            manaBox = Fields.Number("靈力", 276, 102, 0, 999999, 50);
            editor.Controls.Add(manaBox);

            editor.Controls.Add(Fields.Text("攻擊", 406, 78));
            attackBox = Fields.Number("攻擊", 406, 102, 0, 99999, 20);
            editor.Controls.Add(attackBox);

            editor.Controls.Add(Fields.Text("防禦", 536, 78));
            defenseBox = Fields.Number("防禦", 536, 102, 0, 99999, 15);
            editor.Controls.Add(defenseBox);

            preview = new Label
            {
                Location = new Point(16, 158),
                Size = new Size(780, 96),
                Font = Ui.BaseFont,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(10),
                AccessibleName = "角色資訊預覽",
                AccessibleDescription = "跟遊戲角色資訊畫面大致相同的內容"
            };
            editor.Controls.Add(preview);

            var hint = new Label
            {
                Text = "Tab 移動欄位，數字欄位可直接輸入或按上下鍵調整。改完按 Ctrl+S 儲存，"
                       + "存檔前會自動備份舊檔；存好後按 F5 建置並啟動遊戲就能在角色資訊看到新數值。",
                Location = new Point(16, 262),
                Size = new Size(780, 76),
                Font = Ui.BaseFont,
                AccessibleName = "角色編輯操作說明"
            };

            editor.Controls.Add(hint);

            nameBox.TextChanged += (_, _) => MarkDirty();
            realmBox.TextChanged += (_, _) => MarkDirty();
            levelBox.ValueChanged += (_, _) => MarkDirty();
            hpBox.ValueChanged += (_, _) => MarkDirty();
            manaBox.ValueChanged += (_, _) => MarkDirty();
            attackBox.ValueChanged += (_, _) => MarkDirty();
            defenseBox.ValueChanged += (_, _) => MarkDirty();

            Controls.Add(editor);
            Ui.AddTop(this, info, row);
            UpdatePreview();
        }

        public override bool HasUnsavedChanges => dirty;

        public override void FocusFirst()
        {
            nameBox.Focus();
        }

        public override void OnActivate()
        {
            if (current == null)
            {
                LoadCharacter();
            }
            else
            {
                UpdateInfo();
                Host.SetStatus("角色編輯。" + (dirty ? "有未儲存的變更，按 Ctrl+S 儲存。" : "目前沒有未儲存的變更。"));
            }
        }

        public override void OnRefresh()
        {
            if (dirty && !Ui.Confirm(this, "重新載入", "目前有未儲存的角色變更，重新載入會放棄它們。要繼續嗎？"))
            {
                return;
            }

            LoadCharacter();
        }

        public override void OnSave()
        {
            if (current == null && !Ui.Confirm(this, "建立角色檔", "找不到角色資料，要建立一份預設的 character.json 嗎？"))
            {
                return;
            }

            string name = nameBox.Text.Trim();
            string realm = realmBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                Host.Announce("姓名不能留空。");
                nameBox.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(realm))
            {
                Host.Announce("境界不能留空，例如開脈或築基。");
                realmBox.Focus();
                return;
            }

            var data = new CharacterData
            {
                Name = name,
                Realm = realm,
                Level = (int)levelBox.Value,
                Hp = (int)hpBox.Value,
                Mana = (int)manaBox.Value,
                Attack = (int)attackBox.Value,
                Defense = (int)defenseBox.Value,
                Extra = current?.Extra
            };

            string? backup = Host.Project.Backup(Host.Project.CharacterPath);
            if (!Host.Project.SaveCharacter(data, out string? error))
            {
                Host.Announce("儲存 character.json 失敗：" + error);
                return;
            }

            current = data;
            dirty = false;
            UpdateInfo();
            UpdatePreview();
            Host.Announce("角色已儲存。" + data.Summary() + "。" + (backup != null ? "舊檔已備份。" : ""));
        }

        private void LoadCharacter()
        {
            loading = true;
            CharacterData? data = Host.Project.LoadCharacter(out string? error);
            if (data == null)
            {
                data = DefaultCharacter();
                Host.Announce(error == null
                    ? "找不到角色資料，已填入預設值。按 Ctrl+S 儲存就會建立檔案。"
                    : error + " 已填入預設值，按 Ctrl+S 可存成新檔。");
            }
            else
            {
                Host.SetStatus("角色資料已載入。");
            }

            current = data;
            nameBox.Text = data.Name;
            realmBox.Text = data.Realm;
            levelBox.Value = Math.Clamp(data.Level, 0, 9999);
            hpBox.Value = Math.Clamp(data.Hp, 0, 999999);
            manaBox.Value = Math.Clamp(data.Mana, 0, 999999);
            attackBox.Value = Math.Clamp(data.Attack, 0, 99999);
            defenseBox.Value = Math.Clamp(data.Defense, 0, 99999);

            dirty = false;
            loading = false;
            UpdateInfo();
            UpdatePreview();
        }

        private void ApplyDefaults()
        {
            CharacterData data = DefaultCharacter();
            loading = true;
            nameBox.Text = data.Name;
            realmBox.Text = data.Realm;
            levelBox.Value = data.Level;
            hpBox.Value = data.Hp;
            manaBox.Value = data.Mana;
            attackBox.Value = data.Attack;
            defenseBox.Value = data.Defense;
            loading = false;
            MarkDirty();
            Host.Announce("已填入預設值，還沒有存檔。按 Ctrl+S 才會寫進 character.json。");
        }

        private static CharacterData DefaultCharacter()
        {
            return new CharacterData
            {
                Name = "葉凌天",
                Realm = "開脈",
                Level = 1,
                Hp = 100,
                Mana = 50,
                Attack = 20,
                Defense = 15
            };
        }

        private void MarkDirty()
        {
            if (loading)
            {
                return;
            }

            dirty = true;
            UpdatePreview();
            UpdateInfo();
        }

        private void UpdatePreview()
        {
            preview.Text =
                $"姓名：{nameBox.Text}\n"
                + $"境界：{realmBox.Text}\n"
                + $"等級：{levelBox.Value}　　HP：{hpBox.Value}　　靈力：{manaBox.Value}\n"
                + $"攻擊：{attackBox.Value}　　防禦：{defenseBox.Value}";
            preview.AccessibleName = "角色資訊預覽：" + preview.Text.Replace("\n", "，");
        }

        private void UpdateInfo()
        {
            info.Text = $"檔案：{Host.Project.CharacterPath}"
                        + (dirty ? "　＊尚未儲存" : "")
                        + "\n這個檔案會影響角色資訊畫面；存檔前會自動備份到 DevForge 的備份資料夾。";
        }
    }
}
