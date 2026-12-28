using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>編輯玩家技能、敵方招式與夥伴招式的音效路徑；空白路徑代表不播放。</summary>
    public sealed class BattleAudioEditorView : ForgeView
    {
        private readonly Label info;
        private readonly ListBox entryList;
        private readonly TextBox sfxBox;
        private readonly NumericUpDown volumeBox;
        private readonly Label selectedInfo;
        private readonly List<AudioEntry> entries = new List<AudioEntry>();
        private JsonObject? enemiesDocument;
        private JsonObject? skillsDocument;
        private JsonObject? companionsDocument;
        private bool dirty;
        private bool loading;

        public BattleAudioEditorView(ForgeForm host) : base(host, "戰鬥音效")
        {
            info = Ui.Label("", 54);
            FlowLayoutPanel row = Ui.Row(
                DockStyle.Top,
                Ui.Button("儲存 (Ctrl+S)", "儲存戰鬥音效", "把音效路徑與音量寫回 enemies.json、skills.json、companions.json，存檔前會先備份", (_, _) => OnSave()),
                Ui.Button("重新載入 (F2)", "重新載入戰鬥資料", "重新讀取 enemies.json、skills.json 與 companions.json", (_, _) => OnRefresh()),
                Ui.Button("用 VS Code 開啟技能資料", "開啟 skills.json", "直接檢視或編輯完整技能資料", (_, _) => Host.OpenInVsCode(Host.Project.SkillsPath)),
                Ui.Button("用 VS Code 開啟敵人資料", "開啟 enemies.json", "直接檢視或編輯完整敵人資料", (_, _) => Host.OpenInVsCode(Host.Project.EnemiesPath)),
                Ui.Button("用 VS Code 開啟夥伴資料", "開啟 companions.json", "直接檢視或編輯完整夥伴資料", (_, _) => Host.OpenInVsCode(Host.Project.CompanionsPath)));
            row.Height = 62;
            row.WrapContents = true;

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };
            entryList = new ListBox
            {
                Dock = DockStyle.Left,
                Width = 360,
                Font = Ui.BaseFont,
                IntegralHeight = false,
                AccessibleName = "戰鬥招式清單",
                AccessibleDescription = "包含普通攻擊、玩家技能、敵人招式與夥伴招式；上下鍵選擇要編輯的音效"
            };
            entryList.SelectedIndexChanged += (_, _) => ShowSelectedEntry();

            var editor = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18, 8, 8, 8) };
            selectedInfo = new Label
            {
                Location = new Point(18, 12),
                Size = new Size(620, 52),
                Font = Ui.BaseFont,
                Text = "先從左側選擇一個玩家技能、敵方招式或夥伴招式。",
                AccessibleName = "目前選取的戰鬥招式"
            };
            editor.Controls.Add(selectedInfo);

            editor.Controls.Add(Fields.Text("音效檔路徑（留空不播放；例如 sounds/combat/slash.ogg）", 18, 78, 620));
            sfxBox = Fields.Input("音效檔路徑", 18, 102, 500);
            sfxBox.TextChanged += (_, _) =>
            {
                if (!loading && SelectedEntry() is AudioEntry entry)
                {
                    entry.Node["sfx"] = sfxBox.Text.Trim();
                    MarkDirty();
                }
            };
            editor.Controls.Add(sfxBox);

            var browseButton = Ui.Button(
                "瀏覽…",
                "瀏覽戰鬥音效檔",
                "使用傳統檔案選擇視窗挑選 wav、mp3 或 ogg 音效，並轉成專案相對路徑",
                (_, _) => BrowseSound());
            browseButton.Location = new Point(528, 100);
            editor.Controls.Add(browseButton);

            editor.Controls.Add(Fields.Text("音效音量倍率（1.00 為原音量）", 18, 150, 300));
            volumeBox = new NumericUpDown
            {
                Location = new Point(18, 174),
                Size = new Size(140, 28),
                Minimum = 0,
                Maximum = 3,
                DecimalPlaces = 2,
                Increment = 0.1m,
                Value = 1,
                Font = Ui.BaseFont,
                AccessibleName = "音效音量倍率",
                AccessibleDescription = "零代表靜音，一代表原音量，最大三倍"
            };
            volumeBox.ValueChanged += (_, _) =>
            {
                if (!loading && SelectedEntry() is AudioEntry entry)
                {
                    entry.Node["sfxVolume"] = (double)volumeBox.Value;
                    MarkDirty();
                }
            };
            editor.Controls.Add(volumeBox);

            var hint = new Label
            {
                Location = new Point(18, 226),
                Size = new Size(620, 112),
                Font = Ui.BaseFont,
                Text = "普通攻擊就是「玩家技能」中的 basic_slash。玩家技能、敵方招式與夥伴招式分別使用 skills.json、enemies.json、companions.json。"
                       + "音檔路徑可以留白，等你準備好音效再填；相對路徑以遊戲資料夾為基準。Ctrl+S 儲存，F2 重新載入。",
                AccessibleName = "戰鬥音效編輯說明"
            };
            editor.Controls.Add(hint);

            body.Controls.Add(editor);
            body.Controls.Add(entryList);
            Controls.Add(body);
            Ui.AddTop(this, info, row);
        }

        public override bool HasUnsavedChanges => dirty;

        public override void FocusFirst()
        {
            entryList.Focus();
        }

        public override void OnActivate()
        {
            if (!dirty)
            {
                LoadCatalogs();
            }
            else
            {
                UpdateInfo();
            }
        }

        public override void OnRefresh()
        {
            if (dirty && !Ui.Confirm(this, "重新載入戰鬥資料", "目前有未儲存的音效設定，重新載入會放棄它們。要繼續嗎？"))
            {
                return;
            }

            LoadCatalogs();
        }

        public override void OnSave()
        {
            if (enemiesDocument == null || skillsDocument == null)
            {
                Host.Announce("尚未載入戰鬥資料，無法儲存。請先按 F2 重新載入。");
                return;
            }

            if (!Host.Project.SaveBattleAudioCatalogs(enemiesDocument, skillsDocument, companionsDocument, out string? error))
            {
                Host.Announce("儲存戰鬥音效失敗：" + error);
                return;
            }

            dirty = false;
            UpdateInfo();
            Host.Announce("戰鬥音效設定已儲存。音效路徑留白的項目會保持靜音。");
        }

        private void LoadCatalogs()
        {
            loading = true;
            entries.Clear();
            entryList.Items.Clear();

            if (!Host.Project.LoadBattleAudioCatalogs(out enemiesDocument, out skillsDocument, out companionsDocument, out string? error)
                || enemiesDocument == null || skillsDocument == null || companionsDocument == null)
            {
                dirty = false;
                loading = false;
                selectedInfo.Text = "無法載入戰鬥資料。";
                Host.Announce(error ?? "戰鬥資料格式錯誤。");
                UpdateInfo();
                return;
            }

            if (skillsDocument["skills"] is JsonArray playerSkills)
            {
                foreach (JsonNode? node in playerSkills)
                {
                    if (node is JsonObject skill)
                    {
                        entries.Add(new AudioEntry(
                            "玩家技能｜" + ReadString(skill, "name") + "（" + ReadString(skill, "id") + "）",
                            skill,
                            "玩家技能"));
                    }
                }
            }

            if (enemiesDocument["enemies"] is JsonArray enemyList)
            {
                foreach (JsonNode? enemyNode in enemyList)
                {
                    if (enemyNode is not JsonObject enemy || enemy["skills"] is not JsonArray enemySkills)
                    {
                        continue;
                    }

                    string enemyName = ReadString(enemy, "name");
                    foreach (JsonNode? node in enemySkills)
                    {
                        if (node is JsonObject skill)
                        {
                            entries.Add(new AudioEntry(
                                "敵方招式｜" + enemyName + "・" + ReadString(skill, "name") + "（" + ReadString(skill, "id") + "）",
                                skill,
                                "敵方招式"));
                        }
                    }
                }
            }

            if (companionsDocument["companions"] is JsonArray companionList)
            {
                foreach (JsonNode? companionNode in companionList)
                {
                    if (companionNode is not JsonObject companion)
                    {
                        continue;
                    }

                    string companionName = ReadString(companion, "name");
                    if (companion["skills"] is JsonArray companionSkills)
                    {
                        foreach (JsonNode? node in companionSkills)
                        {
                            if (node is JsonObject skill)
                            {
                                entries.Add(new AudioEntry(
                                    "夥伴招式｜" + companionName + "・" + ReadString(skill, "name") + "（" + ReadString(skill, "id") + "）",
                                    skill,
                                    "夥伴招式"));
                            }
                        }
                    }
                    else
                    {
                        // 舊版單招欄位：沒有 skills 陣列時仍可編輯頂層 sfx。
                        entries.Add(new AudioEntry(
                            "夥伴舊版出手｜" + companionName + "・" + ReadString(companion, "attackName"),
                            companion,
                            "夥伴招式"));
                    }
                }
            }

            foreach (AudioEntry entry in entries)
            {
                entryList.Items.Add(entry);
            }

            dirty = false;
            if (entryList.Items.Count > 0)
            {
                entryList.SelectedIndex = 0;
            }
            else
            {
                selectedInfo.Text = "目前沒有可編輯的玩家技能、敵方招式或夥伴招式。";
            }

            loading = false;
            UpdateInfo();
            Host.SetStatus("戰鬥音效資料已載入：玩家技能 "
                           + CountEntries("玩家技能") + " 項、敵方招式 " + CountEntries("敵方招式")
                           + " 項、夥伴招式 " + CountEntries("夥伴招式") + " 項。");
        }

        private void ShowSelectedEntry()
        {
            if (SelectedEntry() is not AudioEntry entry)
            {
                return;
            }

            loading = true;
            selectedInfo.Text = entry.Category + "：" + entry.Label;
            selectedInfo.AccessibleName = selectedInfo.Text;
            sfxBox.Text = ReadString(entry.Node, "sfx");
            volumeBox.Value = ReadVolume(entry.Node);
            loading = false;
        }

        private AudioEntry? SelectedEntry()
        {
            return entryList.SelectedItem as AudioEntry;
        }

        private void BrowseSound()
        {
            using var dialog = new OpenFileDialog
            {
                Title = "選擇戰鬥音效檔",
                Filter = "音訊檔|*.wav;*.mp3;*.ogg|所有檔案|*.*",
                CheckFileExists = true,
                Multiselect = false,
                AutoUpgradeEnabled = false,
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

            Host.Announce("已選擇戰鬥音效：" + sfxBox.Text);
        }

        private int CountEntries(string category)
        {
            int count = 0;
            foreach (AudioEntry entry in entries)
            {
                if (entry.Category == category)
                {
                    count++;
                }
            }

            return count;
        }

        private void MarkDirty()
        {
            dirty = true;
            UpdateInfo();
        }

        private void UpdateInfo()
        {
            info.Text = "技能資料：" + Host.Project.SkillsPath + "\n敵人資料：" + Host.Project.EnemiesPath
                        + "\n夥伴資料：" + Host.Project.CompanionsPath
                        + (dirty ? "　＊尚未儲存" : "");
        }

        private static string ReadString(JsonObject node, string key)
        {
            try
            {
                return node[key]?.GetValue<string>() ?? "";
            }
            catch
            {
                return "";
            }
        }

        private static decimal ReadVolume(JsonObject node)
        {
            try
            {
                double value = node["sfxVolume"]?.GetValue<double>() ?? 1d;
                return Math.Clamp((decimal)value, 0m, 3m);
            }
            catch
            {
                return 1m;
            }
        }

        private sealed class AudioEntry
        {
            public AudioEntry(string label, JsonObject node, string category)
            {
                Label = label;
                Node = node;
                Category = category;
            }

            public string Label { get; }
            public JsonObject Node { get; }
            public string Category { get; }

            public override string ToString() => Label;
        }
    }
}
