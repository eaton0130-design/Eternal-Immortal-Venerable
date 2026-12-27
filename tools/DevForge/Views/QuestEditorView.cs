using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>
    /// 任務編輯器：圖形化編輯 quests.json，主線／支線可互相搬移，
    /// 章節下拉直接讀 story.json。Ctrl+S 寫檔前照樣先備份。
    /// </summary>
    public sealed class QuestEditorView : ForgeView
    {
        private readonly Label info;
        private readonly ListBox questList;
        private readonly ComboBox typeCombo;
        private readonly TextBox idBox;
        private readonly TextBox titleBox;
        private readonly TextBox descriptionBox;
        private readonly TextBox stepsBox;
        private readonly TextBox hintBox;
        private readonly ComboBox startCombo;
        private readonly ComboBox completeCombo;
        private readonly NumericUpDown expBox;
        private readonly ComboBox sideQuestTypeCombo;
        private readonly ComboBox startSideStoryCombo;
        private readonly ComboBox turnInSideStoryCombo;
        private readonly ComboBox challengeEnemyCombo;
        private readonly ComboBox requiredItemCombo;
        private readonly ComboBox sideQuestCategoryCombo;
        private readonly ComboBox recruitCompanionCombo;
        private readonly List<string> chapterNames = new List<string>();
        private readonly List<string> sideStoryChapterNames = new List<string>();
        private readonly Dictionary<string, string> enemyIdsByLabel = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> itemIdsByLabel = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> companionIdsByLabel = new Dictionary<string, string>(StringComparer.Ordinal);

        private QuestCatalogFile? catalog;
        private QuestDef? current;
        private bool dirty;
        private bool loading;

        public QuestEditorView(ForgeForm host) : base(host, "任務編輯")
        {
            info = Ui.Label("", 54);

            var row = Ui.Row(
                DockStyle.Top,
                Ui.Button("新增任務", "新增任務", "建立一張新任務，接著編輯標題、步驟與章節條件", (_, _) => AddQuest()),
                Ui.Button("複製任務", "複製任務", "以目前任務為模板複製一份，ID 自動加後綴", (_, _) => DuplicateQuest()),
                Ui.Button("刪除任務", "刪除任務", "刪除目前選取的任務，刪除前會先詢問", (_, _) => DeleteQuest()),
                Ui.Button("儲存 (Ctrl+S)", "儲存任務資料", "把任務寫回 quests.json，存檔前會先備份", (_, _) => OnSave()),
                Ui.Button("重新載入 (F2)", "重新載入任務資料", "放棄未儲存的變更，重新讀取 quests.json", (_, _) => OnRefresh()),
                Ui.Button("用 VS Code 開啟", "用 VS Code 開啟任務資料", "直接檢視完整 quests.json", (_, _) => Host.OpenInVsCode(Host.Project.QuestPath)));
            row.Height = 62;
            row.WrapContents = true;

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };

            questList = Ui.ListBox("任務清單", "上下鍵選擇要編輯的任務，按 Enter 跳到 ID 欄");
            questList.SelectedIndexChanged += (_, _) => ShowSelectedQuest();

            var editor = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(18, 8, 8, 8) };

            editor.Controls.Add(Fields.Text("所屬清單", 18, 10, 220));
            typeCombo = new ComboBox
            {
                Location = new Point(18, 34),
                Size = new Size(220, 28),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = Ui.BaseFont,
                AccessibleName = "所屬清單",
                AccessibleDescription = "選主線或支線；切換會把這張任務搬到另一張清單"
            };
            typeCombo.Items.Add("主線");
            typeCombo.Items.Add("支線");
            typeCombo.SelectedIndex = 0;
            typeCombo.SelectedIndexChanged += (_, _) => ChangeType();
            editor.Controls.Add(typeCombo);

            editor.Controls.Add(Fields.Text("任務 ID（英文底線，例如 q01_cage）", 18, 82, 330));
            idBox = Fields.Input("任務 ID", 18, 106, 330);
            editor.Controls.Add(idBox);
            Ui.EnableActivateKey(questList, () => idBox.Focus());

            editor.Controls.Add(Fields.Text("標題（NVDA 會念這個）", 366, 82, 300));
            titleBox = Fields.Input("任務標題", 366, 106, 300);
            editor.Controls.Add(titleBox);

            editor.Controls.Add(Fields.Text("任務描述", 18, 154, 646));
            descriptionBox = new TextBox
            {
                Location = new Point(18, 178),
                Size = new Size(646, 72),
                Multiline = true,
                AcceptsReturn = true,
                Font = Ui.BaseFont,
                AccessibleName = "任務描述",
                AccessibleDescription = "輸入一小段任務目標說明，NVDA 會跟著標題一起念"
            };
            editor.Controls.Add(descriptionBox);

            editor.Controls.Add(Fields.Text("步驟（一行一步，會自動編號）", 18, 268, 646));
            stepsBox = new TextBox
            {
                Location = new Point(18, 292),
                Size = new Size(646, 126),
                Multiline = true,
                AcceptsReturn = true,
                ScrollBars = ScrollBars.Vertical,
                Font = Ui.BaseFont,
                AccessibleName = "任務步驟",
                AccessibleDescription = "每一行算一步，存檔時會自動去掉空白行"
            };
            editor.Controls.Add(stepsBox);

            editor.Controls.Add(Fields.Text("提示（例如地圖與座標）", 18, 438, 646));
            hintBox = Fields.Input("任務提示", 18, 462, 646);
            editor.Controls.Add(hintBox);

            editor.Controls.Add(Fields.Text("開始於哪一章（空白代表一開始就有）", 18, 510, 320));
            startCombo = new ComboBox
            {
                Location = new Point(18, 534),
                Size = new Size(320, 28),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = Ui.BaseFont,
                AccessibleName = "任務開始章節",
                AccessibleDescription = "播完選取的章節後，這張任務才會出現在遊戲的任務清單"
            };
            startCombo.SelectedIndexChanged += (_, _) => ChangeChapter(startCombo, true);
            editor.Controls.Add(startCombo);

            editor.Controls.Add(Fields.Text("完成於哪一章", 366, 510, 300));
            completeCombo = new ComboBox
            {
                Location = new Point(366, 534),
                Size = new Size(300, 28),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = Ui.BaseFont,
                AccessibleName = "任務完成章節",
                AccessibleDescription = "播完選取的章節後，這張任務在遊戲裡會標成已完成"
            };
            completeCombo.SelectedIndexChanged += (_, _) => ChangeChapter(completeCombo, false);
            editor.Controls.Add(completeCombo);

            editor.Controls.Add(Fields.Text("完成經驗值（劇情播完發放，每張任務只領一次）", 18, 584, 400));
            expBox = Fields.Number("任務完成經驗值", 18, 608, 0, 999999, 0);
            expBox.Width = 180;
            editor.Controls.Add(expBox);

            editor.Controls.Add(Fields.Text("支線流程類型", 18, 650, 230));
            sideQuestTypeCombo = Fields.Combo("支線流程類型", 18, 674, 230);
            sideQuestTypeCombo.Items.AddRange(new[]
            {
                "單純聊天完成",
                "觸發地點事件後回來交付",
                "一次性對戰後回來交付",
                "觸發事件取得指定物品後回來交付"
            });
            sideQuestTypeCombo.SelectedIndex = 0;
            sideQuestTypeCombo.SelectedIndexChanged += (_, _) => ChangeSideQuestSettings();
            editor.Controls.Add(sideQuestTypeCombo);

            editor.Controls.Add(Fields.Text("接任務支線劇情（side_story.json）", 270, 650, 340));
            startSideStoryCombo = Fields.Combo("接任務支線劇情", 270, 674, 340);
            startSideStoryCombo.SelectedIndexChanged += (_, _) => ChangeSideQuestSettings();
            editor.Controls.Add(startSideStoryCombo);

            editor.Controls.Add(Fields.Text("回來交付劇情（event／battle／item 類型必填）", 18, 710, 280));
            turnInSideStoryCombo = Fields.Combo("支線任務交付劇情", 18, 734, 280);
            turnInSideStoryCombo.SelectedIndexChanged += (_, _) => ChangeSideQuestSettings();
            editor.Controls.Add(turnInSideStoryCombo);

            editor.Controls.Add(Fields.Text("對戰敵人（僅一次性對戰類型）", 320, 710, 290));
            challengeEnemyCombo = Fields.Combo("支線任務對戰敵人", 320, 734, 290);
            challengeEnemyCombo.SelectedIndexChanged += (_, _) => ChangeSideQuestSettings();
            editor.Controls.Add(challengeEnemyCombo);

            editor.Controls.Add(Fields.Text("必須帶回的物品（僅物品交付類型；事件觸發時要給予此物品）", 18, 770, 590));
            requiredItemCombo = Fields.Combo("必須帶回的物品", 18, 794, 590);
            requiredItemCombo.SelectedIndexChanged += (_, _) => ChangeSideQuestSettings();
            editor.Controls.Add(requiredItemCombo);

            editor.Controls.Add(Fields.Text("支線類別（普通支線／夥伴招募；不影響四種流程）", 18, 840, 270));
            sideQuestCategoryCombo = Fields.Combo("支線類別", 18, 864, 270);
            sideQuestCategoryCombo.Items.AddRange(new[] { "普通支線", "夥伴招募" });
            sideQuestCategoryCombo.SelectedIndex = 0;
            sideQuestCategoryCombo.SelectedIndexChanged += (_, _) => ChangeSideQuestSettings();
            editor.Controls.Add(sideQuestCategoryCombo);

            editor.Controls.Add(Fields.Text("招募夥伴（僅夥伴招募類別，來自 companions.json）", 310, 840, 370));
            recruitCompanionCombo = Fields.Combo("招募夥伴", 310, 864, 370);
            recruitCompanionCombo.SelectedIndexChanged += (_, _) => ChangeSideQuestSettings();
            editor.Controls.Add(recruitCompanionCombo);

            WireText(idBox);
            WireText(titleBox);
            WireText(descriptionBox);
            WireText(stepsBox);
            WireText(hintBox);
            WireNumber(expBox);

            body.Controls.Add(editor);
            body.Controls.Add(questList);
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
            questList.Focus();
            Host.Announce("任務編輯。上下鍵選擇任務，Ctrl S 儲存。");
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
                Host.SetStatus("任務編輯。" + (dirty ? "有未儲存的變更。" : "目前沒有未儲存的變更。"));
            }
        }

        public override void OnRefresh()
        {
            if (dirty && !Ui.Confirm(this, "重新載入任務資料", "目前有未儲存的變更，重新載入會放棄它們。要繼續嗎？"))
            {
                return;
            }

            LoadCatalog();
        }

        public override void OnSave()
        {
            if (catalog == null)
            {
                Host.Announce("尚未載入任務資料，請先按 F2 重新載入。");
                return;
            }

            List<QuestDef> all = catalog.Main.Concat(catalog.Side).ToList();
            if (all.Any(q => string.IsNullOrWhiteSpace(q.Id) || string.IsNullOrWhiteSpace(q.Title)))
            {
                Host.Announce("有任務沒有填 ID 或標題，無法儲存。");
                return;
            }

            if (all.GroupBy(q => q.Id.Trim(), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            {
                Host.Announce("有重複的任務 ID，無法儲存。");
                return;
            }

            foreach (QuestDef quest in all)
            {
                foreach (string chapter in new[] { quest.StartAfterChapter, quest.CompleteAfterChapter })
                {
                    if (!string.IsNullOrWhiteSpace(chapter) && !chapterNames.Contains(chapter))
                    {
                        Host.Announce($"任務「{quest.Title}」引用了不存在的主線章節「{chapter}」，無法儲存。");
                        return;
                    }
                }

                if (!string.Equals(quest.Type, "side", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(quest.StartSideStory)
                    || !sideStoryChapterNames.Contains(quest.StartSideStory))
                {
                    Host.Announce($"支線任務「{quest.Title}」的接任務章節不存在於 side_story.json，無法儲存。");
                    return;
                }

                if (quest.SideQuestType == "event_return"
                    || quest.SideQuestType == "battle_return"
                    || quest.SideQuestType == "item_return")
                {
                    if (string.IsNullOrWhiteSpace(quest.TurnInSideStory)
                        || !sideStoryChapterNames.Contains(quest.TurnInSideStory))
                    {
                        Host.Announce($"支線任務「{quest.Title}」的交付章節不存在於 side_story.json，無法儲存。");
                        return;
                    }
                }

                if (quest.SideQuestType == "battle_return"
                    && !enemyIdsByLabel.Values.Contains(quest.ChallengeEnemyId, StringComparer.OrdinalIgnoreCase))
                {
                    Host.Announce($"支線任務「{quest.Title}」的對戰敵人不存在於 enemies.json，無法儲存。");
                    return;
                }

                if (quest.SideQuestType == "item_return"
                    && !itemIdsByLabel.Values.Contains(quest.RequiredItemId, StringComparer.OrdinalIgnoreCase))
                {
                    Host.Announce($"支線任務「{quest.Title}」的必需物品不存在於 items.json，無法儲存。");
                    return;
                }

                if (quest.IsRecruitQuest)
                {
                    if (string.IsNullOrWhiteSpace(quest.RecruitCompanionId))
                    {
                        Host.Announce($"夥伴招募任務「{quest.Title}」尚未選擇招募夥伴，無法儲存。");
                        return;
                    }
                    if (!companionIdsByLabel.Values.Contains(quest.RecruitCompanionId, StringComparer.OrdinalIgnoreCase))
                    {
                        Host.Announce($"夥伴招募任務「{quest.Title}」指向的夥伴「{quest.RecruitCompanionId}」不存在於 companions.json，無法儲存。");
                        return;
                    }
                }
            }

            if (!Host.Project.SaveQuests(catalog, out string? error))
            {
                Host.Announce("儲存 quests.json 失敗：" + error);
                return;
            }

            dirty = false;
            UpdateInfo();
            Host.Announce($"任務資料已儲存：{catalog.Main.Count} 個主線、{catalog.Side.Count} 個支線。");
        }

        private void LoadCatalog()
        {
            loading = true;
            chapterNames.Clear();
            sideStoryChapterNames.Clear();
            enemyIdsByLabel.Clear();
            itemIdsByLabel.Clear();
            companionIdsByLabel.Clear();
            var story = Host.Project.LoadStory(out _);
            if (story != null)
            {
                chapterNames.AddRange(story.Select(pair => pair.Key));
            }
            var sideStory = Host.Project.LoadSideStory(out _);
            if (sideStory != null)
            {
                sideStoryChapterNames.AddRange(sideStory.Select(pair => pair.Key));
            }
            EnemyCatalogFile? enemyCatalog = Host.Project.LoadEnemies(out _);
            if (enemyCatalog != null)
            {
                foreach (EnemyDef enemy in enemyCatalog.Enemies)
                {
                    enemyIdsByLabel[enemy.ToString()] = enemy.Id;
                }
            }
            Dictionary<string, string> itemOptions = Host.Project.LoadItemOptions(out _);
            foreach (KeyValuePair<string, string> item in itemOptions)
            {
                itemIdsByLabel[item.Key] = item.Value;
            }
            CompanionCatalogFile companions = Host.Project.LoadCompanions(out _);
            foreach (CompanionDef companion in companions.Companions)
            {
                if (!string.IsNullOrWhiteSpace(companion.Id))
                {
                    companionIdsByLabel[companion.ToString()] = companion.Id;
                }
            }

            QuestCatalogFile? loaded = Host.Project.LoadQuests(out string? error);
            if (loaded == null)
            {
                dirty = false;
                loading = false;
                current = null;
                questList.Items.Clear();
                ClearFields();
                UpdateInfo();
                Host.Announce(error ?? "讀取 quests.json 失敗。");
                return;
            }

            catalog = loaded;
            RebuildList();
            dirty = false;
            loading = false;
            if (questList.Items.Count > 0)
            {
                questList.SelectedIndex = 0;
            }
            else
            {
                current = null;
                ClearFields();
            }

            UpdateInfo();
            Host.SetStatus($"任務資料已載入：{catalog.Main.Count} 個主線、{catalog.Side.Count} 個支線。");
        }

        private void RebuildList()
        {
            if (catalog == null)
            {
                return;
            }

            questList.BeginUpdate();
            questList.Items.Clear();
            foreach (QuestDef quest in catalog.Main)
            {
                quest.Type = "main";
                questList.Items.Add(quest);
            }
            foreach (QuestDef quest in catalog.Side)
            {
                quest.Type = "side";
                questList.Items.Add(quest);
            }
            questList.EndUpdate();

            if (current != null)
            {
                int index = questList.Items.IndexOf(current);
                if (index >= 0)
                {
                    questList.SelectedIndex = index;
                }
            }
        }

        private void ShowSelectedQuest()
        {
            QuestDef? quest = questList.SelectedItem as QuestDef;
            current = quest;
            loading = true;

            if (quest == null)
            {
                ClearFields();
                loading = false;
                return;
            }

            typeCombo.SelectedIndex = string.Equals(quest.Type, "side", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            idBox.Text = quest.Id;
            titleBox.Text = quest.Title;
            descriptionBox.Text = quest.Description;
            stepsBox.Text = string.Join("\n", quest.Steps ?? new List<string>());
            hintBox.Text = quest.Hint;
            expBox.Value = Math.Clamp(quest.Exp, 0, 999999);
            FillChapterCombo(startCombo, quest.StartAfterChapter);
            FillChapterCombo(completeCombo, quest.CompleteAfterChapter);
            FillSideStoryCombo(startSideStoryCombo, quest.StartSideStory);
            FillSideStoryCombo(turnInSideStoryCombo, quest.TurnInSideStory);
            FillEnemyCombo(quest.ChallengeEnemyId);
            FillItemCombo(quest.RequiredItemId);
            sideQuestTypeCombo.SelectedIndex = quest.SideQuestType switch
            {
                "event_return" => 1,
                "battle_return" => 2,
                "item_return" => 3,
                _ => 0
            };
            sideQuestCategoryCombo.SelectedIndex = quest.IsRecruitQuest ? 1 : 0;
            FillRecruitCompanionCombo(quest.RecruitCompanionId);
            SyncSideQuestFields();

            loading = false;
            Host.Announce($"選取任務 {quest.Title}。按 Ctrl S 前都還能修改。");
        }

        private void ClearFields()
        {
            typeCombo.SelectedIndex = 0;
            idBox.Text = "";
            titleBox.Text = "";
            descriptionBox.Text = "";
            stepsBox.Text = "";
            hintBox.Text = "";
            expBox.Value = 0;
            FillChapterCombo(startCombo, "");
            FillChapterCombo(completeCombo, "");
            FillSideStoryCombo(startSideStoryCombo, "");
            FillSideStoryCombo(turnInSideStoryCombo, "");
            FillEnemyCombo("");
            FillItemCombo("");
            sideQuestTypeCombo.SelectedIndex = 0;
            sideQuestCategoryCombo.SelectedIndex = 0;
            FillRecruitCompanionCombo("");
            SyncSideQuestFields();
        }

        private void FillChapterCombo(ComboBox combo, string? selected)
        {
            combo.Items.Clear();
            combo.Items.Add("(不使用)");
            foreach (string chapter in chapterNames)
            {
                combo.Items.Add(chapter);
            }

            if (!string.IsNullOrWhiteSpace(selected) && !chapterNames.Contains(selected))
            {
                // 資料本身有錯也要讓它顯示出來，交給 F9 健檢去罵。
                combo.Items.Add(selected);
            }

            int index = string.IsNullOrWhiteSpace(selected)
                ? 0
                : combo.Items.IndexOf(selected);
            combo.SelectedIndex = index < 0 ? 0 : index;
        }

        private static string? SelectedChapter(ComboBox combo)
        {
            return combo.SelectedIndex <= 0 || combo.SelectedItem == null
                ? null
                : combo.SelectedItem.ToString();
        }

        private void FillSideStoryCombo(ComboBox combo, string? selected)
        {
            combo.Items.Clear();
            combo.Items.Add("(不使用)");
            foreach (string chapter in sideStoryChapterNames)
            {
                combo.Items.Add(chapter);
            }
            if (!string.IsNullOrWhiteSpace(selected) && !sideStoryChapterNames.Contains(selected))
            {
                combo.Items.Add(selected);
            }
            int index = string.IsNullOrWhiteSpace(selected) ? 0 : combo.Items.IndexOf(selected);
            combo.SelectedIndex = index < 0 ? 0 : index;
        }

        private void FillEnemyCombo(string? selectedId)
        {
            challengeEnemyCombo.Items.Clear();
            challengeEnemyCombo.Items.Add("(不使用)");
            foreach (string enemyLabel in enemyIdsByLabel.Keys.OrderBy(value => value, StringComparer.Ordinal))
            {
                challengeEnemyCombo.Items.Add(enemyLabel);
            }
            string? selectedLabel = enemyIdsByLabel.FirstOrDefault(pair =>
                string.Equals(pair.Value, selectedId, StringComparison.OrdinalIgnoreCase)).Key;
            if (!string.IsNullOrWhiteSpace(selectedId) && selectedLabel == null)
            {
                selectedLabel = $"未知敵人（{selectedId}）";
                challengeEnemyCombo.Items.Add(selectedLabel);
            }
            challengeEnemyCombo.SelectedIndex = string.IsNullOrWhiteSpace(selectedLabel)
                ? 0
                : challengeEnemyCombo.Items.IndexOf(selectedLabel);
        }

        private void FillItemCombo(string? selectedId)
        {
            requiredItemCombo.Items.Clear();
            requiredItemCombo.Items.Add("(不使用)");
            foreach (string itemLabel in itemIdsByLabel.Keys.OrderBy(value => value, StringComparer.Ordinal))
            {
                requiredItemCombo.Items.Add(itemLabel);
            }
            string? selectedLabel = itemIdsByLabel.FirstOrDefault(pair =>
                string.Equals(pair.Value, selectedId, StringComparison.OrdinalIgnoreCase)).Key;
            if (!string.IsNullOrWhiteSpace(selectedId) && selectedLabel == null)
            {
                selectedLabel = $"未知物品（{selectedId}）";
                itemIdsByLabel[selectedLabel] = selectedId;
                requiredItemCombo.Items.Add(selectedLabel);
            }
            requiredItemCombo.SelectedIndex = string.IsNullOrWhiteSpace(selectedLabel)
                ? 0
                : requiredItemCombo.Items.IndexOf(selectedLabel);
        }

        private void FillRecruitCompanionCombo(string? selectedId)
        {
            recruitCompanionCombo.Items.Clear();
            recruitCompanionCombo.Items.Add("(不招募)");
            foreach (string label in companionIdsByLabel.Keys.OrderBy(value => value, StringComparer.Ordinal))
            {
                recruitCompanionCombo.Items.Add(label);
            }
            string? selectedLabel = companionIdsByLabel.FirstOrDefault(pair =>
                string.Equals(pair.Value, selectedId, StringComparison.OrdinalIgnoreCase)).Key;
            if (!string.IsNullOrWhiteSpace(selectedId) && selectedLabel == null)
            {
                selectedLabel = $"未知夥伴（{selectedId}）";
                recruitCompanionCombo.Items.Add(selectedLabel);
            }
            recruitCompanionCombo.SelectedIndex = string.IsNullOrWhiteSpace(selectedLabel)
                ? 0
                : recruitCompanionCombo.Items.IndexOf(selectedLabel);
        }

        private static string? SelectedComboValue(ComboBox combo)
        {
            return combo.SelectedIndex <= 0 || combo.SelectedItem == null
                ? null
                : combo.SelectedItem.ToString();
        }

        private void SyncSideQuestFields()
        {
            bool isSide = current != null && string.Equals(current.Type, "side", StringComparison.OrdinalIgnoreCase);
            sideQuestTypeCombo.Enabled = isSide;
            startSideStoryCombo.Enabled = isSide;
            bool needsTurnIn = isSide && sideQuestTypeCombo.SelectedIndex != 0;
            turnInSideStoryCombo.Enabled = needsTurnIn;
            challengeEnemyCombo.Enabled = isSide && sideQuestTypeCombo.SelectedIndex == 2;
            requiredItemCombo.Enabled = isSide && sideQuestTypeCombo.SelectedIndex == 3;
            sideQuestCategoryCombo.Enabled = isSide;
            recruitCompanionCombo.Enabled = isSide && sideQuestCategoryCombo.SelectedIndex == 1;
        }

        private void ChangeSideQuestSettings()
        {
            SyncSideQuestFields();
            if (loading || current == null || !string.Equals(current.Type, "side", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            current.SideQuestType = sideQuestTypeCombo.SelectedIndex switch
            {
                1 => "event_return",
                2 => "battle_return",
                3 => "item_return",
                _ => "talk"
            };
            current.StartSideStory = SelectedComboValue(startSideStoryCombo) ?? "";
            current.TurnInSideStory = SelectedComboValue(turnInSideStoryCombo) ?? "";
            string? enemyLabel = SelectedComboValue(challengeEnemyCombo);
            current.ChallengeEnemyId = enemyLabel != null && enemyIdsByLabel.TryGetValue(enemyLabel, out string? enemyId)
                ? enemyId
                : "";
            string? itemLabel = SelectedComboValue(requiredItemCombo);
            current.RequiredItemId = itemLabel != null && itemIdsByLabel.TryGetValue(itemLabel, out string? itemId)
                ? itemId
                : "";
            current.SideQuestCategory = sideQuestCategoryCombo.SelectedIndex == 1 ? "recruit" : "normal";
            string? companionLabel = SelectedComboValue(recruitCompanionCombo);
            current.RecruitCompanionId = companionLabel != null && companionIdsByLabel.TryGetValue(companionLabel, out string? companionId)
                ? companionId
                : "";
            MarkDirty();
        }

        private void ChangeChapter(ComboBox combo, bool isStart)
        {
            if (loading || current == null)
            {
                return;
            }

            string? chapter = SelectedChapter(combo);
            if (isStart)
            {
                current.StartAfterChapter = chapter ?? "";
            }
            else
            {
                current.CompleteAfterChapter = chapter ?? "";
            }
            MarkDirty();
        }

        private void ChangeType()
        {
            if (loading || current == null || catalog == null)
            {
                return;
            }

            string type = typeCombo.SelectedIndex == 1 ? "side" : "main";
            if (string.Equals(current.Type, type, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            List<QuestDef> from = string.Equals(current.Type, "side", StringComparison.OrdinalIgnoreCase)
                ? catalog.Side
                : catalog.Main;
            List<QuestDef> to = type == "side" ? catalog.Side : catalog.Main;
            from.Remove(current);
            to.Add(current);
            current.Type = type;
            RebuildList();
            SyncSideQuestFields();
            MarkDirty();
            Host.Announce(type == "side" ? "已搬到支線任務。" : "已搬到主線任務。");
        }

        private void AddQuest()
        {
            if (catalog == null)
            {
                Host.Announce("尚未載入任務資料。");
                return;
            }

            string? id = TextPromptDialog.Ask(this, "新增任務", "輸入任務 ID（英文底線，例如 q01_cage）", "new_quest");
            if (string.IsNullOrWhiteSpace(id))
            {
                return;
            }

            id = id.Trim();
            if (catalog.Main.Concat(catalog.Side).Any(q => string.Equals(q.Id, id, StringComparison.OrdinalIgnoreCase)))
            {
                Host.Announce($"任務 ID「{id}」已經存在。");
                return;
            }

            var quest = new QuestDef
            {
                Id = id,
                Title = id,
                Type = "main"
            };
            catalog.Main.Add(quest);
            current = quest;
            RebuildList();
            int index = questList.Items.IndexOf(quest);
            if (index >= 0)
            {
                questList.SelectedIndex = index;
            }
            MarkDirty();
            Host.Announce($"已新增任務 {id}，記得改標題並按 Ctrl S 儲存。");
        }

        private void DuplicateQuest()
        {
            if (catalog == null || current == null)
            {
                Host.Announce("先選一個任務。");
                return;
            }

            string baseId = current.Id + "_copy";
            string id = baseId;
            int suffix = 2;
            while (catalog.Main.Concat(catalog.Side).Any(q => string.Equals(q.Id, id, StringComparison.OrdinalIgnoreCase)))
            {
                id = baseId + suffix++;
            }

            QuestDef copy = current.Clone();
            copy.Id = id;
            copy.Type = current.Type;
            List<QuestDef> target = copy.Type == "side" ? catalog.Side : catalog.Main;
            target.Add(copy);
            current = copy;
            RebuildList();
            int index = questList.Items.IndexOf(copy);
            if (index >= 0)
            {
                questList.SelectedIndex = index;
            }
            MarkDirty();
            Host.Announce($"已複製為 {id}，記得按 Ctrl S 儲存。");
        }

        private void DeleteQuest()
        {
            if (catalog == null || current == null)
            {
                Host.Announce("先選一個任務。");
                return;
            }

            if (!Ui.Confirm(this, "刪除任務", $"確定要刪除「{current.Title}」嗎？"))
            {
                return;
            }

            List<QuestDef> target = current.Type == "side" ? catalog.Side : catalog.Main;
            target.Remove(current);
            current = null;
            RebuildList();
            if (questList.Items.Count > 0)
            {
                questList.SelectedIndex = 0;
            }
            else
            {
                ClearFields();
            }
            MarkDirty();
            Host.Announce("任務已刪除，還沒存檔。");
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
                else if (box == titleBox) current.Title = box.Text.Trim();
                else if (box == descriptionBox) current.Description = box.Text.Trim();
                else if (box == hintBox) current.Hint = box.Text.Trim();
                else if (box == stepsBox)
                {
                    current.Steps = box.Text
                        .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(step => step.Trim())
                        .Where(step => step.Length > 0)
                        .ToList();
                }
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

                if (box == expBox)
                {
                    current.Exp = (int)box.Value;
                }
                MarkDirty();
            };
        }

        private void MarkDirty()
        {
            dirty = true;
            UpdateInfo();
            Host.SetStatus(Host.Project.QuestPath + "　＊尚未儲存，按 Ctrl S 寫檔。");
        }

        private void UpdateInfo()
        {
            info.Text = "檔案：" + Host.Project.QuestPath
                        + (dirty ? "　＊尚未儲存" : "")
                        + "\n步驟一行一個；章節下拉來自 story.json，寫檔前會自動備份。";
        }
    }
}
