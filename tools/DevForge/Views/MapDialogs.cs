using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>傳送指令編輯：目標地圖、座標、提示訊息。</summary>
    internal sealed class TeleportEditDialog : Form
    {
        private readonly ComboBox mapCombo;
        private readonly NumericUpDown xBox;
        private readonly NumericUpDown yBox;
        private readonly TextBox announcementBox;
        private readonly TeleportDef working;

        private TeleportEditDialog(TeleportDef? current, IReadOnlyList<string> mapNames, string title)
        {
            working = current?.Clone() ?? new TeleportDef();
            Text = title;
            Font = Ui.BaseFont;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(520, 320);

            Controls.Add(Fields.Text("目標地圖", 16, 10, 460));
            mapCombo = Fields.Combo("目標地圖", 16, 10, 320);
            mapCombo.Items.AddRange(mapNames.Cast<object>().ToArray());
            if (!string.IsNullOrWhiteSpace(working.Map))
            {
                mapCombo.SelectedItem = working.Map;
            }
            if (mapCombo.SelectedIndex < 0 && mapCombo.Items.Count > 0)
            {
                mapCombo.SelectedIndex = 0;
            }
            Controls.Add(mapCombo);

            Controls.Add(Fields.Text("目標 X 座標", 16, 78));
            xBox = Fields.Number("目標 X 座標", 16, 78, 0, 999, working.X);
            Controls.Add(xBox);

            Controls.Add(Fields.Text("目標 Y 座標", 140, 78));
            yBox = Fields.Number("目標 Y 座標", 140, 78, 0, 999, working.Y);
            Controls.Add(yBox);

            Controls.Add(Fields.Text("傳送後的播報訊息", 16, 148, 460));
            announcementBox = Fields.Input("傳送後的播報訊息", 16, 148, 476);
            announcementBox.Text = working.Announcement ?? "";
            Controls.Add(announcementBox);

            var ok = new Button
            {
                Text = "確定(&O)",
                Location = new Point(292, 250),
                Size = new Size(96, 34),
                Font = Ui.BaseFont,
                AccessibleName = "確定"
            };
            ok.Click += (_, _) => Confirm();

            var cancel = new Button
            {
                Text = "取消(&C)",
                DialogResult = DialogResult.Cancel,
                Location = new Point(474, 668),
                Size = new Size(96, 34),
                Font = Ui.BaseFont,
                AccessibleName = "取消"
            };

            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            ActiveControl = mapCombo;
        }

        public TeleportDef? Result { get; private set; }

        public static TeleportDef? Edit(IWin32Window owner, TeleportDef? current, IReadOnlyList<string> mapNames, string title)
        {
            using var dialog = new TeleportEditDialog(current, mapNames, title);
            return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Result : null;
        }

        private void Confirm()
        {
            if (mapCombo.SelectedItem is not string map || string.IsNullOrWhiteSpace(map))
            {
                Ui.Info(this, "缺少目標", "請先選擇目標地圖。");
                mapCombo.Focus();
                return;
            }

            Result = new TeleportDef
            {
                Map = map,
                X = (int)xBox.Value,
                Y = (int)yBox.Value,
                Announcement = announcementBox.Text.Trim()
            };
            DialogResult = DialogResult.OK;
        }
    }

    /// <summary>地點編輯：名稱與描述。</summary>
    internal sealed class LocationEditDialog : Form
    {
        private readonly TextBox nameBox;
        private readonly TextBox descriptionBox;
        private readonly LocationDef working;

        private LocationEditDialog(LocationDef source, string title)
        {
            working = source.Clone();
            Text = title;
            Font = Ui.BaseFont;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(540, 320);

            Controls.Add(Fields.Text("地點名稱", 16, 10, 480));
            nameBox = Fields.Input("地點名稱", 16, 34, 480);
            nameBox.Text = working.Name;
            Controls.Add(nameBox);

            Controls.Add(Fields.Text("地點描述（游標停在這格時會一起播報）", 16, 74, 480));
            descriptionBox = new TextBox
            {
                Location = new Point(16, 122),
                Size = new Size(496, 110),
                Multiline = true,
                Font = Ui.BaseFont,
                AccessibleName = "地點描述",
                Text = working.Description ?? ""
            };
            Controls.Add(descriptionBox);

            var ok = new Button
            {
                Text = "確定(&O)",
                Location = new Point(312, 250),
                Size = new Size(96, 34),
                Font = Ui.BaseFont,
                AccessibleName = "確定"
            };
            ok.Click += (_, _) => Confirm();

            var cancel = new Button
            {
                Text = "取消(&C)",
                DialogResult = DialogResult.Cancel,
                Location = new Point(418, 250),
                Size = new Size(96, 34),
                Font = Ui.BaseFont,
                AccessibleName = "取消"
            };

            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            ActiveControl = nameBox;
        }

        public LocationDef? Result { get; private set; }

        public static LocationDef? Edit(IWin32Window owner, LocationDef source, string title)
        {
            using var dialog = new LocationEditDialog(source, title);
            return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Result : null;
        }

        private void Confirm()
        {
            if (string.IsNullOrWhiteSpace(nameBox.Text))
            {
                Ui.Info(this, "缺少名稱", "地點一定要有名稱。");
                nameBox.Focus();
                return;
            }

            Result = new LocationDef
            {
                X = working.X,
                Y = working.Y,
                Name = nameBox.Text.Trim(),
                Description = string.IsNullOrWhiteSpace(descriptionBox.Text) ? null : descriptionBox.Text.Trim()
            };
            DialogResult = DialogResult.OK;
        }
    }

    /// <summary>
    /// 地圖 NPC 編輯：互動類型、劇情章節、支線對話、挑戰敵人全部用下拉式清單選擇。
    /// 五種類型：chapter / dialogue / side_quest / challenge_unlimited / challenge_once。
    /// </summary>
    internal sealed class NpcEditDialog : Form
    {
        private static readonly string[] ActionLabels =
        {
            "觸發劇情章節（播完不重播）",
            "一般對話（逐句播放）",
            "支線任務（依任務階段播放 side_story.json）",
            "無限挑戰（不給經驗）",
            "挑戰一次（勝利給經驗）"
        };

        private static readonly string[] ActionValues =
        {
            "chapter",
            "dialogue",
            "side_quest",
            "challenge_unlimited",
            "challenge_once"
        };

        private readonly TextBox nameBox;
        private readonly TextBox descriptionBox;
        private readonly ComboBox actionCombo;
        private readonly ComboBox questCombo;
        private readonly ComboBox missingItemDialogueCombo;
        private readonly Dictionary<string, string> questIdsByLabel = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> questTypesById = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> missingItemDialogueIdsByLabel = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly ComboBox chapterCombo;
        private readonly ComboBox dialogueCombo;
        private readonly ComboBox enemyCombo;
        private readonly TextBox introBox;
        private readonly TextBox winBox;
        private readonly Dictionary<string, string> enemyIdsByLabel = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> dialogueIdsByLabel = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly NpcDef working;

        private NpcEditDialog(NpcDef source, ForgeProject project, string title)
        {
            working = source.Clone();
            Text = title;
            Font = Ui.BaseFont;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(620, 660);

            int tab = 0;

            Controls.Add(Fields.Text("NPC 名稱（NVDA 會念這個）", 16, 10, 280));
            nameBox = Fields.Input("NPC 名稱", 16, 34, 280);
            nameBox.Text = working.Name;
            nameBox.TabIndex = tab++;
            Controls.Add(nameBox);

            Controls.Add(Fields.Text("出場描述（走到這格時會一起播報）", 310, 10, 290));
            descriptionBox = Fields.Input("NPC 描述", 310, 34, 290);
            descriptionBox.Text = working.Description ?? "";
            descriptionBox.TabIndex = tab++;
            Controls.Add(descriptionBox);

            Controls.Add(Fields.Text("互動類型（下拉選擇，決定下面要用哪一組設定）", 16, 76, 580));
            actionCombo = Fields.Combo("NPC 互動類型", 16, 100, 580);
            actionCombo.Items.AddRange(ActionLabels);
            int actionIndex = Array.IndexOf(ActionValues, working.ActionType ?? "chapter");
            actionCombo.SelectedIndex = actionIndex < 0 ? 0 : actionIndex;
            actionCombo.AccessibleDescription = "下拉選擇：觸發主線劇情、一般閒聊、支線任務流程、無限挑戰不給經驗、一般一次性挑戰勝利給經驗";
            actionCombo.TabIndex = tab++;
            actionCombo.SelectedIndexChanged += (_, _) => SyncEnabled();
            Controls.Add(actionCombo);

            Controls.Add(Fields.Text("支線任務（互動類型＝支線任務時生效）", 16, 152, 580));
            questCombo = Fields.Combo("NPC 支線任務", 16, 176, 580);
            questCombo.Items.Add("(不使用)");
            QuestCatalogFile? questCatalog = project.LoadQuests(out _);
            if (questCatalog != null)
            {
                foreach (QuestDef quest in questCatalog.Side)
                {
                    string label = $"{quest.Title}（{quest.Id}）";
                    questIdsByLabel[label] = quest.Id;
                    questTypesById[quest.Id] = quest.SideQuestType;
                    questCombo.Items.Add(label);
                }
            }
            string? questLabel = questIdsByLabel.FirstOrDefault(pair =>
                string.Equals(pair.Value, working.QuestId, StringComparison.OrdinalIgnoreCase)).Key;
            if (!string.IsNullOrWhiteSpace(working.QuestId) && questLabel == null)
            {
                questLabel = $"未知任務（{working.QuestId}）";
                questIdsByLabel[questLabel] = working.QuestId;
                questCombo.Items.Add(questLabel);
            }
            questCombo.SelectedIndex = string.IsNullOrWhiteSpace(questLabel) ? 0 : questCombo.Items.IndexOf(questLabel);
            questCombo.AccessibleDescription = "下拉選擇 quests.json 的支線任務；接取、目標和交付階段由該任務設定決定";
            questCombo.TabIndex = tab++;
            questCombo.SelectedIndexChanged += (_, _) => SyncEnabled();
            Controls.Add(questCombo);

            Controls.Add(Fields.Text("物品不足時的 NPC 回應（item_return 類型必填，台詞在 dialogues.json 編）", 16, 208, 580));
            missingItemDialogueCombo = Fields.Combo("NPC 物品不足回應", 16, 232, 580);
            missingItemDialogueCombo.Items.Add("(不使用)");
            Dictionary<string, DialogueDef>? fallbackDialogues = project.LoadDialogues(out _);
            if (fallbackDialogues != null)
            {
                foreach (string dialogueId in fallbackDialogues.Keys.OrderBy(id => id, StringComparer.Ordinal))
                {
                    // 物品不足回應用獨立的 label 表；跟一般對話共用會讓兩個下拉的選取互相污染。
                    if (!missingItemDialogueIdsByLabel.ContainsKey(dialogueId))
                    {
                        missingItemDialogueIdsByLabel[dialogueId] = dialogueId;
                        missingItemDialogueCombo.Items.Add(dialogueId);
                    }
                }
            }
            string? missingDialogueLabel = missingItemDialogueIdsByLabel.FirstOrDefault(pair =>
                string.Equals(pair.Value, working.MissingItemDialogueId, StringComparison.Ordinal)).Key;
            if (!string.IsNullOrWhiteSpace(working.MissingItemDialogueId) && missingDialogueLabel == null)
            {
                missingDialogueLabel = $"未知對話（{working.MissingItemDialogueId}）";
                missingItemDialogueIdsByLabel[missingDialogueLabel] = working.MissingItemDialogueId;
                missingItemDialogueCombo.Items.Add(missingDialogueLabel);
            }
            missingItemDialogueCombo.SelectedIndex = string.IsNullOrWhiteSpace(missingDialogueLabel)
                ? 0
                : missingItemDialogueCombo.Items.IndexOf(missingDialogueLabel);
            missingItemDialogueCombo.AccessibleDescription = "選擇背包缺少任務物品時 NPC 要播放的一般對話；對話內容由 dialogues.json 編輯";
            missingItemDialogueCombo.TabIndex = tab++;
            Controls.Add(missingItemDialogueCombo);

            Controls.Add(Fields.Text("主線劇情章節（chapter 類型生效）", 16, 264, 580));
            chapterCombo = Fields.Combo("NPC 劇情章節", 16, 288, 580);
            chapterCombo.Items.Add("(不使用)");
            JsonObject? story = project.LoadStory(out _);
            if (story != null)
            {
                foreach (string chapter in story.Select(pair => pair.Key))
                {
                    chapterCombo.Items.Add(chapter);
                }
            }
            SetComboValue(chapterCombo, working.Chapter);
            chapterCombo.AccessibleDescription = "播完選取的章節後，這個 NPC 的劇情就視為已觸發，不會重播";
            chapterCombo.TabIndex = tab++;
            Controls.Add(chapterCombo);

            Controls.Add(Fields.Text("一般對話（互動類型＝一般對話時生效，來自 dialogues.json）", 16, 340, 580));
            dialogueCombo = Fields.Combo("NPC 對話", 16, 364, 580);
            dialogueCombo.Items.Add("(不使用)");
            Dictionary<string, DialogueDef>? dialogues = project.LoadDialogues(out _);
            if (dialogues != null)
            {
                foreach (string id in dialogues.Keys.OrderBy(k => k, StringComparer.Ordinal))
                {
                    DialogueDef def = dialogues[id];
                    string label = string.IsNullOrWhiteSpace(def.QuestId)
                        ? id
                        : $"{id}（綁定任務 {def.QuestId}）";
                    dialogueIdsByLabel[label] = id;
                    dialogueCombo.Items.Add(label);
                }
            }
            if (!string.IsNullOrWhiteSpace(working.DialogueId))
            {
                string? match = dialogueIdsByLabel.FirstOrDefault(pair =>
                    string.Equals(pair.Value, working.DialogueId, StringComparison.Ordinal)).Key;
                dialogueCombo.SelectedIndex = match == null ? 0 : dialogueCombo.Items.IndexOf(match);
            }
            else
            {
                dialogueCombo.SelectedIndex = 0;
            }
            dialogueCombo.AccessibleDescription = "下拉選擇 NPC 要講的一般對話；支線任務流程請改用支線任務互動類型";
            dialogueCombo.TabIndex = tab++;
            Controls.Add(dialogueCombo);

            Controls.Add(Fields.Text("挑戰敵人（互動類型＝無限挑戰或挑戰一次時生效）", 16, 416, 580));
            enemyCombo = Fields.Combo("NPC 挑戰敵人", 16, 440, 580);
            enemyCombo.Items.Add("(不使用)");
            EnemyCatalogFile? enemies = project.LoadEnemies(out _);
            if (enemies != null)
            {
                foreach (EnemyDef enemy in enemies.Enemies)
                {
                    string label = enemy.ToString();
                    enemyIdsByLabel[label] = enemy.Id;
                    enemyCombo.Items.Add(label);
                }
            }
            if (!string.IsNullOrWhiteSpace(working.EnemyId))
            {
                string? match = enemyIdsByLabel.FirstOrDefault(pair =>
                    string.Equals(pair.Value, working.EnemyId, StringComparison.OrdinalIgnoreCase)).Key;
                enemyCombo.SelectedIndex = match == null ? 0 : enemyCombo.Items.IndexOf(match);
            }
            else
            {
                enemyCombo.SelectedIndex = 0;
            }
            enemyCombo.AccessibleDescription = "下拉選擇 enemies.json 的敵人；無限挑戰不發經驗，挑戰一次勝利才發";
            enemyCombo.TabIndex = tab++;
            Controls.Add(enemyCombo);

            Controls.Add(Fields.Text("開場提示（留空自動套用預設句）", 16, 472, 580));
            introBox = Fields.Input("挑戰開場提示", 16, 496, 580);
            introBox.Text = working.Intro ?? "";
            introBox.TabIndex = tab++;
            Controls.Add(introBox);

            Controls.Add(Fields.Text("勝利訊息（留空自動套用預設句）", 16, 524, 580));
            winBox = Fields.Input("挑戰勝利訊息", 16, 548, 580);
            winBox.Text = working.WinMessage ?? "";
            winBox.TabIndex = tab++;
            Controls.Add(winBox);

            var ok = new Button
            {
                Text = "確定(&O)",
                Location = new Point(400, 600),
                Size = new Size(96, 34),
                Font = Ui.BaseFont,
                AccessibleName = "確定",
                TabIndex = tab++
            };
            ok.Click += (_, _) => Confirm();

            var cancel = new Button
            {
                Text = "取消(&C)",
                DialogResult = DialogResult.Cancel,
                Location = new Point(508, 600),
                Size = new Size(96, 34),
                Font = Ui.BaseFont,
                AccessibleName = "取消",
                TabIndex = tab++
            };

            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            ActiveControl = nameBox;
            SyncEnabled();
        }

        public NpcDef? Result { get; private set; }

        public static NpcDef? Edit(IWin32Window owner, NpcDef source, ForgeProject project, string title)
        {
            using var dialog = new NpcEditDialog(source, project, title);
            return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Result : null;
        }

        private void SyncEnabled()
        {
            string action = SelectedAction();
            chapterCombo.Enabled = action == "chapter";
            dialogueCombo.Enabled = action == "dialogue";
            questCombo.Enabled = action == "side_quest";
            missingItemDialogueCombo.Enabled = action == "side_quest" && SelectedQuestType() == "item_return";
            bool challenge = action == "challenge_unlimited" || action == "challenge_once";
            enemyCombo.Enabled = challenge;
            introBox.Enabled = challenge;
            winBox.Enabled = challenge;
        }

        private string SelectedAction()
        {
            int index = actionCombo.SelectedIndex;
            return index >= 0 && index < ActionValues.Length ? ActionValues[index] : "chapter";
        }

        private string SelectedQuestType()
        {
            if (questCombo.SelectedIndex <= 0 || questCombo.SelectedItem == null
                || !questIdsByLabel.TryGetValue(questCombo.SelectedItem.ToString() ?? "", out string? questId))
            {
                return "";
            }

            return questTypesById.TryGetValue(questId, out string? type) ? type : "";
        }

        private static void SetComboValue(ComboBox combo, string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                combo.SelectedIndex = 0;
                return;
            }

            int index = combo.Items.IndexOf(value.Trim());
            combo.SelectedIndex = index < 0 ? 0 : index;
        }

        private static string? SelectedValue(ComboBox combo)
        {
            return combo.SelectedIndex <= 0 || combo.SelectedItem == null
                ? null
                : combo.SelectedItem.ToString();
        }

        private void Confirm()
        {
            if (string.IsNullOrWhiteSpace(nameBox.Text))
            {
                Ui.Info(this, "缺少名稱", "NPC 一定要有名稱，NVDA 才念得出來。");
                nameBox.Focus();
                return;
            }

            string action = SelectedAction();
            string? chapter = chapterCombo.Enabled ? SelectedValue(chapterCombo) : null;
            string? questId = questCombo.Enabled && questCombo.SelectedIndex > 0
                ? questIdsByLabel.TryGetValue(questCombo.SelectedItem?.ToString() ?? "", out string? selectedQuestId)
                    ? selectedQuestId
                    : null
                : null;
            string? dialogueId = dialogueCombo.Enabled && dialogueCombo.SelectedIndex > 0
                ? dialogueIdsByLabel.TryGetValue(dialogueCombo.SelectedItem?.ToString() ?? "", out string? id)
                    ? id
                    : null
                : null;
            string? missingItemDialogueId = missingItemDialogueCombo.Enabled && missingItemDialogueCombo.SelectedIndex > 0
                ? missingItemDialogueIdsByLabel.TryGetValue(missingItemDialogueCombo.SelectedItem?.ToString() ?? "", out string? fallbackId)
                    ? fallbackId
                    : null
                : null;
            string? enemyId = enemyCombo.Enabled && enemyCombo.SelectedIndex > 0
                ? enemyIdsByLabel.TryGetValue(enemyCombo.SelectedItem?.ToString() ?? "", out string? enemyKey)
                    ? enemyKey
                    : null
                : null;

            if (action == "chapter" && string.IsNullOrWhiteSpace(chapter))
            {
                Ui.Info(this, "缺少劇情章節", "互動類型是「觸發劇情章節」時，請從下拉選一個章節。");
                chapterCombo.Focus();
                return;
            }

            if (action == "dialogue" && string.IsNullOrWhiteSpace(dialogueId))
            {
                Ui.Info(this, "缺少對話", "互動類型是「一般對話」時，請先在工作坊建立對話並從下拉選擇。");
                dialogueCombo.Focus();
                return;
            }

            if (action == "side_quest" && string.IsNullOrWhiteSpace(questId))
            {
                Ui.Info(this, "缺少支線任務", "請先在任務編輯模組建立支線任務，再從下拉選擇。");
                questCombo.Focus();
                return;
            }

            if (action == "side_quest" && SelectedQuestType() == "item_return"
                && string.IsNullOrWhiteSpace(missingItemDialogueId))
            {
                Ui.Info(this, "缺少物品不足回應", "物品交付型支線需要設定物品不足時的 NPC 對話；請先在 dialogues.json 建立回應。");
                missingItemDialogueCombo.Focus();
                return;
            }

            if ((action == "challenge_unlimited" || action == "challenge_once")
                && string.IsNullOrWhiteSpace(enemyId))
            {
                Ui.Info(this, "缺少挑戰敵人", "互動類型是挑戰時，請從下拉選一個敵人。");
                enemyCombo.Focus();
                return;
            }

            Result = new NpcDef
            {
                X = working.X,
                Y = working.Y,
                Name = nameBox.Text.Trim(),
                Description = string.IsNullOrWhiteSpace(descriptionBox.Text) ? null : descriptionBox.Text.Trim(),
                ActionType = action,
                Chapter = chapter,
                DialogueId = dialogueId,
                QuestId = questId,
                MissingItemDialogueId = missingItemDialogueId,
                EnemyId = enemyId,
                Intro = string.IsNullOrWhiteSpace(introBox.Text) ? null : introBox.Text.Trim(),
                WinMessage = string.IsNullOrWhiteSpace(winBox.Text) ? null : winBox.Text.Trim()
            };
            DialogResult = DialogResult.OK;
        }
    }

    /// <summary>地圖事件編輯：章節、提示、觸發方式（踩到自動／按 Enter）、訊息、獎勵、傳送。</summary>
    internal sealed class EventEditDialog : Form
    {
        private readonly ComboBox chapterCombo;
        private readonly TextBox hintBox;
        private readonly TextBox sfxBox;
        private readonly NumericUpDown sfxVolumeBox;
        private readonly ComboBox triggerModeCombo;
        private readonly ComboBox objectiveQuestCombo;
        private readonly Dictionary<string, string> objectiveQuestIdsByLabel = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly TextBox messageBox;
        private readonly TextBox playedMessageBox;
        private readonly TextBox itemBox;
        private readonly CheckBox bagCheck;
        private readonly CheckBox equipCheck;
        private readonly ComboBox unlockSkillCombo;
        private readonly ComboBox winUnlockSkillCombo;
        private readonly Dictionary<string, string> skillIdsByLabel = new Dictionary<string, string>();
        private readonly Label teleportLabel;
        private readonly Label playedTeleportLabel;
        private readonly TextBox enemyIdBox;
        private readonly ComboBox encounterTypeCombo;
        private readonly ComboBox encounterModeCombo;
        private readonly TextBox encounterIntroBox;
        private readonly TextBox winMessageBox;
        private readonly TextBox loseMessageBox;
        private readonly ComboBox winChapterCombo;
        private readonly TextBox winItemBox;
        private readonly CheckBox winBagCheck;
        private readonly CheckBox winEquipCheck;
        private readonly CheckBox removeAfterWinCheck;
        private readonly Label winTeleportLabel;
        private readonly Label loseTeleportLabel;
        private readonly IReadOnlyList<string> mapNames;
        private readonly EventDef working;
        private readonly ForgeProject project;

        private EventEditDialog(
            ForgeProject project,
            EventDef source,
            IReadOnlyList<string> chapters,
            IReadOnlyList<string> mapNames,
            string title)
        {
            this.project = project;
            working = source.Clone();
            this.mapNames = mapNames;

            // 技能下拉直接讀 skills.json；工坊剛新增的技能不用重開就能選。
            SkillCatalogFile? skillCatalog = project.LoadSkills(out _);
            if (skillCatalog != null)
            {
                foreach (SkillDef skill in skillCatalog.Skills)
                {
                    string label = skill.ToString();
                    skillIdsByLabel[label] = skill.Id;
                }
            }

            Text = title;
            Font = Ui.BaseFont;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(760, 980);

            // 基本
            var basic = new GroupBox
            {
                Text = "基本設定",
                Location = new Point(12, 8),
                Size = new Size(720, 340),
                Font = Ui.BaseFont,
                AccessibleName = "基本設定"
            };

            basic.Controls.Add(Fields.Text("章節（選「不使用」= 純事件）", 16, 22, 210));
            chapterCombo = Fields.Combo("章節", 16, 46, 210);
            chapterCombo.Items.Add("（不使用）");
            foreach (string chapter in chapters)
            {
                chapterCombo.Items.Add(chapter);
            }
            int selected = string.IsNullOrWhiteSpace(working.Chapter) ? 0 : chapterCombo.Items.IndexOf(working.Chapter) is int i && i > 0 ? i : 0;
            chapterCombo.SelectedIndex = selected;
            basic.Controls.Add(chapterCombo);

            basic.Controls.Add(Fields.Text("提示文字（存檔用，多半等於地點名）", 240, 22, 260));
            hintBox = Fields.Input("提示文字", 240, 46, 260);
            hintBox.Text = working.Hint ?? "";
            basic.Controls.Add(hintBox);

            basic.Controls.Add(Fields.Text("支線任務事件目標（觸發後推進）", 530, 22, 174));
            objectiveQuestCombo = Fields.Combo("支線任務事件目標", 530, 46, 174);
            objectiveQuestCombo.Items.Add("(不使用)");
            QuestCatalogFile? sideQuests = project.LoadQuests(out _);
            if (sideQuests != null)
            {
                foreach (QuestDef quest in sideQuests.Side)
                {
                    string label = $"{quest.Title}（{quest.Id}）";
                    objectiveQuestIdsByLabel[label] = quest.Id;
                    objectiveQuestCombo.Items.Add(label);
                }
            }
            string? objectiveLabel = objectiveQuestIdsByLabel.FirstOrDefault(pair =>
                string.Equals(pair.Value, working.QuestObjectiveQuestId, StringComparison.OrdinalIgnoreCase)).Key;
            if (!string.IsNullOrWhiteSpace(working.QuestObjectiveQuestId) && objectiveLabel == null)
            {
                objectiveLabel = $"未知任務（{working.QuestObjectiveQuestId}）";
                objectiveQuestIdsByLabel[objectiveLabel] = working.QuestObjectiveQuestId;
                objectiveQuestCombo.Items.Add(objectiveLabel);
            }
            objectiveQuestCombo.SelectedIndex = string.IsNullOrWhiteSpace(objectiveLabel)
                ? 0
                : objectiveQuestCombo.Items.IndexOf(objectiveLabel);
            objectiveQuestCombo.AccessibleDescription = "選擇支線任務；玩家觸發此事件後，會記錄該任務的事件目標完成";
            basic.Controls.Add(objectiveQuestCombo);

            basic.Controls.Add(Fields.Text("觸發方式（下拉選，兩選一）", 16, 76, 480));
            triggerModeCombo = Fields.Combo("觸發方式", 16, 76, 484);
            triggerModeCombo.Items.Add("踩到這格就自動觸發（不用按 Enter）");
            triggerModeCombo.Items.Add("走到這格後，按 Enter 才觸發");
            triggerModeCombo.SelectedIndex = working.AutoTrigger ? 0 : 1;
            triggerModeCombo.AccessibleDescription =
                "踩到自動觸發適合一定要經過的劇情；按 Enter 才觸發適合家具、可選互動，避免玩家踩到就被劇情轟炸";
            basic.Controls.Add(triggerModeCombo);

            basic.Controls.Add(Fields.Text("對話訊息（只說話、不播章節）", 16, 134, 480));
            messageBox = Fields.Input("對話訊息", 16, 134, 484);
            messageBox.Text = working.Message ?? "";
            basic.Controls.Add(messageBox);

            basic.Controls.Add(Fields.Text("章節播完後的訊息（例如「桌上已經空了」）", 16, 190, 480));
            playedMessageBox = Fields.Input("章節播完後的訊息", 16, 190, 484);
            playedMessageBox.Text = working.PlayedMessage ?? "";
            basic.Controls.Add(playedMessageBox);

            basic.Controls.Add(Fields.Text("事件音效（上山、下山、推門…留空 = 安靜）", 16, 248, 300));
            sfxBox = Fields.Input("事件音效檔", 16, 272, 300);
            sfxBox.Text = working.Sfx ?? "";
            basic.Controls.Add(sfxBox);

            var browseSfx = new Button
            {
                Text = "瀏覽…",
                Location = new Point(324, 294),
                Size = new Size(84, 28),
                Font = Ui.BaseFont,
                AccessibleName = "瀏覽事件音效檔",
                AccessibleDescription = "挑選 wav、mp3 或 ogg，會自動轉成專案相對路徑"
            };
            browseSfx.Click += (_, _) => BrowseSfx();
            basic.Controls.Add(browseSfx);

            basic.Controls.Add(Fields.Text("音量倍率（100 = 原音量）", 420, 248, 104));
            sfxVolumeBox = new NumericUpDown
            {
                Location = new Point(420, 296),
                Size = new Size(100, 28),
                Font = Ui.BaseFont,
                Minimum = 0,
                Maximum = 500,
                DecimalPlaces = 0,
                Value = (decimal)Math.Clamp((working.SfxVolume ?? 1f) * 100f, 0f, 500f),
                AccessibleName = "事件音效音量倍率",
                AccessibleDescription = "100 是原音量，太小聲可以拉到 200 或 300"
            };
            basic.Controls.Add(sfxVolumeBox);

            // 獎勵
            var reward = new GroupBox
            {
                Text = "獎勵與解鎖",
                Location = new Point(12, 356),
                Size = new Size(720, 140),
                Font = Ui.BaseFont,
                AccessibleName = "獎勵與解鎖"
            };

            reward.Controls.Add(Fields.Text("獲得道具 ID（例如 flying_sword）", 16, 22, 300));
            itemBox = Fields.Input("獲得道具 ID", 16, 44, 200);
            itemBox.Text = working.GiveItem ?? "";
            reward.Controls.Add(itemBox);

            bagCheck = new CheckBox
            {
                Text = "解鎖背包",
                Location = new Point(240, 40),
                AutoSize = true,
                Font = Ui.BaseFont,
                Checked = working.UnlockBag,
                AccessibleName = "解鎖背包"
            };
            reward.Controls.Add(bagCheck);

            equipCheck = new CheckBox
            {
                Text = "解鎖裝備",
                Location = new Point(240, 68),
                AutoSize = true,
                Font = Ui.BaseFont,
                Checked = working.UnlockEquipment,
                AccessibleName = "解鎖裝備"
            };
            reward.Controls.Add(equipCheck);

            reward.Controls.Add(Fields.Text("踩到事件時解鎖的技能", 16, 70, 280));
            unlockSkillCombo = new ComboBox
            {
                Location = new Point(16, 96),
                Size = new Size(280, 28),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = Ui.BaseFont,
                AccessibleName = "踩到事件時解鎖的技能",
                AccessibleDescription = "沒有 RequiresItem 的技能本來就會；選這裡可以額外領悟技能"
            };
            FillSkillCombo(unlockSkillCombo, "(不使用)", working.UnlockSkill);
            reward.Controls.Add(unlockSkillCombo);

            reward.Controls.Add(Fields.Text("戰鬥勝利時解鎖的技能", 312, 70, 280));
            winUnlockSkillCombo = new ComboBox
            {
                Location = new Point(312, 96),
                Size = new Size(280, 28),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = Ui.BaseFont,
                AccessibleName = "戰鬥勝利時解鎖的技能",
                AccessibleDescription = "打贏這格的敵人後領悟技能，跟勝利後章節可以同時使用"
            };
            FillSkillCombo(winUnlockSkillCombo, "(不使用)", working.WinUnlockSkill);
            reward.Controls.Add(winUnlockSkillCombo);

            // 地圖戰鬥
            var encounter = new GroupBox
            {
                Text = "地圖戰鬥（A1）",
                Location = new Point(12, 504),
                Size = new Size(720, 244),
                Font = Ui.BaseFont,
                AccessibleName = "地圖戰鬥設定"
            };

            encounter.Controls.Add(Fields.Text("敵人ID（多個用逗號分隔，enemies.json）", 16, 22, 260));
            enemyIdBox = Fields.Input("敵人ID（多個可用逗號或分號分隔）", 16, 46, 210);
            enemyIdBox.AccessibleDescription = "可輸入一個或多個敵人ID，用逗號、分號或換行分隔；同場會一起出現";
            enemyIdBox.Text = FormatEnemyIds(working);
            encounter.Controls.Add(enemyIdBox);

            encounter.Controls.Add(Fields.Text("遭遇類型", 240, 22, 120));
            encounterTypeCombo = Fields.Combo("遭遇類型", 240, 46, 120);
            encounterTypeCombo.Items.AddRange(new object[] { "", "normal", "boss", "story" });
            encounterTypeCombo.Text = working.EncounterType ?? "";
            encounter.Controls.Add(encounterTypeCombo);

            encounter.Controls.Add(Fields.Text("觸發模式", 374, 22, 120));
            encounterModeCombo = Fields.Combo("觸發模式", 374, 46, 120);
            encounterModeCombo.Items.AddRange(new object[] { "", "auto", "optional" });
            encounterModeCombo.Text = working.EncounterMode ?? "";
            encounter.Controls.Add(encounterModeCombo);

            removeAfterWinCheck = new CheckBox
            {
                Text = "勝利後移除遭遇",
                Location = new Point(510, 48),
                AutoSize = true,
                Checked = working.RemoveAfterWin,
                Font = Ui.BaseFont,
                AccessibleName = "勝利後移除遭遇"
            };
            encounter.Controls.Add(removeAfterWinCheck);

            encounter.Controls.Add(Fields.Text("開戰提示", 16, 80, 220));
            encounterIntroBox = Fields.Input("開戰提示", 16, 104, 320);
            encounterIntroBox.Text = working.EncounterIntro ?? "";
            encounter.Controls.Add(encounterIntroBox);

            encounter.Controls.Add(Fields.Text("勝利訊息", 350, 80, 170));
            winMessageBox = Fields.Input("勝利訊息", 350, 104, 170);
            winMessageBox.Text = working.WinMessage ?? "";
            encounter.Controls.Add(winMessageBox);

            encounter.Controls.Add(Fields.Text("失敗訊息", 534, 80, 170));
            loseMessageBox = Fields.Input("失敗訊息", 534, 104, 170);
            loseMessageBox.Text = working.LoseMessage ?? "";
            encounter.Controls.Add(loseMessageBox);

            encounter.Controls.Add(Fields.Text("勝利後章節（可空白）", 16, 138, 220));
            winChapterCombo = Fields.Combo("勝利後章節", 16, 162, 220);
            winChapterCombo.Items.Add("(不使用)");
            foreach (string chapter in chapters)
            {
                winChapterCombo.Items.Add(chapter);
            }
            int winChapterIndex = string.IsNullOrWhiteSpace(working.WinChapter) ? 0 : winChapterCombo.Items.IndexOf(working.WinChapter);
            winChapterCombo.SelectedIndex = winChapterIndex >= 0 ? winChapterIndex : 0;
            encounter.Controls.Add(winChapterCombo);

            encounter.Controls.Add(Fields.Text("勝利獎勵物品ID", 250, 138, 170));
            winItemBox = Fields.Input("勝利獎勵物品ID", 250, 162, 170);
            winItemBox.Text = working.WinGiveItem ?? "";
            encounter.Controls.Add(winItemBox);

            winBagCheck = new CheckBox
            {
                Text = "勝利解鎖背包",
                Location = new Point(434, 164),
                AutoSize = true,
                Checked = working.WinUnlockBag,
                Font = Ui.BaseFont,
                AccessibleName = "勝利解鎖背包"
            };
            encounter.Controls.Add(winBagCheck);

            winEquipCheck = new CheckBox
            {
                Text = "勝利解鎖裝備",
                Location = new Point(560, 164),
                AutoSize = true,
                Checked = working.WinUnlockEquipment,
                Font = Ui.BaseFont,
                AccessibleName = "勝利解鎖裝備"
            };
            encounter.Controls.Add(winEquipCheck);

            winTeleportLabel = new Label
            {
                Location = new Point(16, 196),
                Size = new Size(520, 22),
                Font = Ui.BaseFont,
                Text = "",
                AccessibleName = "勝利後傳送"
            };
            encounter.Controls.Add(winTeleportLabel);

            var setWinTeleport = new Button
            {
                Text = "設定勝利傳送...",
                Location = new Point(16, 218),
                Size = new Size(130, 28),
                Font = Ui.BaseFont,
                AccessibleName = "設定勝利傳送"
            };
            setWinTeleport.Click += (_, _) =>
            {
                TeleportDef? edited = TeleportEditDialog.Edit(this, working.WinTeleport, mapNames, "設定勝利後傳送");
                if (edited != null)
                {
                    working.WinTeleport = edited;
                    UpdateTeleportLabels();
                }
            };
            encounter.Controls.Add(setWinTeleport);

            var clearWinTeleport = new Button
            {
                Text = "清除",
                Location = new Point(152, 218),
                Size = new Size(70, 28),
                Font = Ui.BaseFont,
                AccessibleName = "清除勝利傳送"
            };
            clearWinTeleport.Click += (_, _) => { working.WinTeleport = null; UpdateTeleportLabels(); };
            encounter.Controls.Add(clearWinTeleport);

            loseTeleportLabel = new Label
            {
                Location = new Point(280, 196),
                Size = new Size(420, 22),
                Font = Ui.BaseFont,
                Text = "",
                AccessibleName = "失敗後傳送"
            };
            encounter.Controls.Add(loseTeleportLabel);

            var setLoseTeleport = new Button
            {
                Text = "設定失敗傳送...",
                Location = new Point(280, 218),
                Size = new Size(130, 28),
                Font = Ui.BaseFont,
                AccessibleName = "設定失敗傳送"
            };
            setLoseTeleport.Click += (_, _) =>
            {
                TeleportDef? edited = TeleportEditDialog.Edit(this, working.LoseTeleport, mapNames, "設定失敗後傳送");
                if (edited != null)
                {
                    working.LoseTeleport = edited;
                    UpdateTeleportLabels();
                }
            };
            encounter.Controls.Add(setLoseTeleport);

            var clearLoseTeleport = new Button
            {
                Text = "清除",
                Location = new Point(416, 218),
                Size = new Size(70, 28),
                Font = Ui.BaseFont,
                AccessibleName = "清除失敗傳送"
            };
            clearLoseTeleport.Click += (_, _) => { working.LoseTeleport = null; UpdateTeleportLabels(); };
            encounter.Controls.Add(clearLoseTeleport);

            var teleport = new GroupBox
            {
                Text = "傳送",
                Location = new Point(12, 756),
                Size = new Size(720, 166),
                Font = Ui.BaseFont,
                AccessibleName = "傳送"
            };

            teleportLabel = new Label
            {
                Location = new Point(16, 22),
                Size = new Size(490, 24),
                Font = Ui.BaseFont,
                Text = "",
                AccessibleName = "目前傳送設定"
            };
            teleport.Controls.Add(teleportLabel);

            var setTeleport = new Button
            {
                Text = "設定傳送…",
                Location = new Point(16, 50),
                Size = new Size(120, 32),
                Font = Ui.BaseFont,
                AccessibleName = "設定傳送"
            };
            setTeleport.Click += (_, _) =>
            {
                TeleportDef? edited = TeleportEditDialog.Edit(this, working.Teleport, mapNames, "設定事件傳送");
                if (edited != null)
                {
                    working.Teleport = edited;
                    UpdateTeleportLabels();
                }
            };
            teleport.Controls.Add(setTeleport);

            var clearTeleport = new Button
            {
                Text = "清除",
                Location = new Point(144, 50),
                Size = new Size(80, 32),
                Font = Ui.BaseFont,
                AccessibleName = "清除傳送"
            };
            clearTeleport.Click += (_, _) =>
            {
                working.Teleport = null;
                UpdateTeleportLabels();
            };
            teleport.Controls.Add(clearTeleport);

            playedTeleportLabel = new Label
            {
                Location = new Point(16, 92),
                Size = new Size(490, 24),
                Font = Ui.BaseFont,
                Text = "",
                AccessibleName = "目前播畢後傳送設定"
            };
            teleport.Controls.Add(playedTeleportLabel);

            var setPlayed = new Button
            {
                Text = "設定播畢後傳送…",
                Location = new Point(16, 120),
                Size = new Size(160, 32),
                Font = Ui.BaseFont,
                AccessibleName = "設定播畢後傳送"
            };
            setPlayed.Click += (_, _) =>
            {
                TeleportDef? edited = TeleportEditDialog.Edit(this, working.PlayedTeleport, mapNames, "設定章節播畢後的傳送");
                if (edited != null)
                {
                    working.PlayedTeleport = edited;
                    UpdateTeleportLabels();
                }
            };
            teleport.Controls.Add(setPlayed);

            var clearPlayed = new Button
            {
                Text = "清除",
                Location = new Point(184, 120),
                Size = new Size(80, 32),
                Font = Ui.BaseFont,
                AccessibleName = "清除播畢後傳送"
            };
            clearPlayed.Click += (_, _) =>
            {
                working.PlayedTeleport = null;
                UpdateTeleportLabels();
            };
            teleport.Controls.Add(clearPlayed);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 54,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(8)
            };

            var ok = new Button
            {
                Text = "確定(&O)",
                Size = new Size(96, 34),
                Font = Ui.BaseFont,
                AccessibleName = "確定"
            };
            ok.Click += (_, _) => Confirm();

            var cancel = new Button
            {
                Text = "取消(&C)",
                DialogResult = DialogResult.Cancel,
                Size = new Size(96, 34),
                Font = Ui.BaseFont,
                AccessibleName = "取消"
            };

            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);

            Controls.Add(basic);
            Controls.Add(reward);
            Controls.Add(encounter);
            Controls.Add(teleport);
            Controls.Add(buttons);

            AcceptButton = ok;
            CancelButton = cancel;
            ActiveControl = chapterCombo;
            UpdateTeleportLabels();
        }

        public EventDef? Result { get; private set; }

        public static EventDef? Edit(
            IWin32Window owner,
            ForgeProject project,
            EventDef source,
            IReadOnlyList<string> chapters,
            IReadOnlyList<string> mapNames)
        {
            string title = source.Chapter == null && source.Message == null
                ? $"新增事件（X {source.X}，Y {source.Y}）"
                : $"編輯事件（X {source.X}，Y {source.Y}）";

            using var dialog = new EventEditDialog(project, source, chapters, mapNames, title);
            return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Result : null;
        }

        private void FillSkillCombo(ComboBox combo, string noneLabel, string? selectedId)
        {
            combo.Items.Add(noneLabel);
            foreach (string skillLabel in skillIdsByLabel.Keys)
            {
                combo.Items.Add(skillLabel);
            }

            string? label = string.IsNullOrWhiteSpace(selectedId)
                ? null
                : skillIdsByLabel.FirstOrDefault(pair => string.Equals(pair.Value, selectedId, StringComparison.OrdinalIgnoreCase)).Key;
            combo.SelectedIndex = label == null ? 0 : combo.Items.IndexOf(label);
            if (combo.SelectedIndex < 0)
            {
                combo.SelectedIndex = 0;
            }
        }

        private string? SelectedSkillId(ComboBox combo)
        {
            if (combo.SelectedIndex <= 0 || combo.SelectedItem == null)
            {
                return null;
            }
            return skillIdsByLabel.TryGetValue(combo.SelectedItem.ToString() ?? "", out string? id) ? id : null;
        }

        private void BrowseSfx()
        {
            using var dialog = new OpenFileDialog
            {
                Title = "選擇事件音效",
                Filter = "音訊檔|*.wav;*.mp3;*.ogg|所有檔案|*.*",
                CheckFileExists = true,
                Multiselect = false,
                InitialDirectory = Directory.Exists(project.RootDirectory)
                    ? project.RootDirectory
                    : Environment.CurrentDirectory
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                string relative = Path.GetRelativePath(project.RootDirectory, dialog.FileName);
                sfxBox.Text = relative.StartsWith("..", StringComparison.Ordinal)
                    ? dialog.FileName
                    : relative.Replace('\\', '/');
            }
            catch
            {
                sfxBox.Text = dialog.FileName;
            }
        }

                private void UpdateTeleportLabels()
        {
            teleportLabel.Text = working.Teleport == null
                ? "未設定傳送"
                : $"傳送到：{working.Teleport.Map}（{working.Teleport.X}，{working.Teleport.Y}）";
            playedTeleportLabel.Text = working.PlayedTeleport == null
                ? "未設定播畢後傳送"
                : $"播畢後傳送到：{working.PlayedTeleport.Map}（{working.PlayedTeleport.X}，{working.PlayedTeleport.Y}）";
            if (winTeleportLabel != null)
            {
                winTeleportLabel.Text = working.WinTeleport == null
                    ? "勝利後傳送：未設定"
                    : $"勝利後傳送：{working.WinTeleport.Map}（{working.WinTeleport.X}，{working.WinTeleport.Y}）";
            }
            if (loseTeleportLabel != null)
            {
                loseTeleportLabel.Text = working.LoseTeleport == null
                    ? "失敗後傳送：未設定"
                    : $"失敗後傳送：{working.LoseTeleport.Map}（{working.LoseTeleport.X}，{working.LoseTeleport.Y}）";
            }
        }

        private void Confirm()
        {
            working.Chapter = chapterCombo.SelectedIndex <= 0 ? null : chapterCombo.SelectedItem?.ToString();
            working.Hint = EmptyToNull(hintBox.Text);
            working.AutoTrigger = triggerModeCombo.SelectedIndex == 0;
            string? objectiveLabel = objectiveQuestCombo.SelectedItem?.ToString();
            working.QuestObjectiveQuestId = objectiveLabel != null
                && objectiveQuestIdsByLabel.TryGetValue(objectiveLabel, out string? objectiveQuestId)
                    ? objectiveQuestId
                    : null;
            working.Message = EmptyToNull(messageBox.Text);
            working.PlayedMessage = EmptyToNull(playedMessageBox.Text);
            working.GiveItem = EmptyToNull(itemBox.Text);
            working.Sfx = EmptyToNull(sfxBox.Text);
            working.SfxVolume = (float)sfxVolumeBox.Value / 100f;
            working.UnlockBag = bagCheck.Checked;
            working.UnlockEquipment = equipCheck.Checked;
            working.UnlockSkill = SelectedSkillId(unlockSkillCombo);

            ApplyEnemyIds(working, enemyIdBox.Text);
            working.EncounterType = EmptyToNull(encounterTypeCombo.Text);
            working.EncounterMode = EmptyToNull(encounterModeCombo.Text);
            working.EncounterIntro = EmptyToNull(encounterIntroBox.Text);
            working.WinMessage = EmptyToNull(winMessageBox.Text);
            working.LoseMessage = EmptyToNull(loseMessageBox.Text);
            working.WinChapter = winChapterCombo.SelectedIndex <= 0 ? null : winChapterCombo.SelectedItem?.ToString();
            working.WinGiveItem = EmptyToNull(winItemBox.Text);
            working.WinUnlockBag = winBagCheck.Checked;
            working.WinUnlockEquipment = winEquipCheck.Checked;
            working.WinUnlockSkill = SelectedSkillId(winUnlockSkillCombo);
            working.RemoveAfterWin = removeAfterWinCheck.Checked;
            Result = working;
            DialogResult = DialogResult.OK;
        }

        private static string FormatEnemyIds(EventDef ev)
        {
            if (ev.EnemyIds != null && ev.EnemyIds.Count > 0)
            {
                return string.Join(", ", ev.EnemyIds.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id.Trim()));
            }
            return ev.EnemyId ?? "";
        }

        private static void ApplyEnemyIds(EventDef ev, string text)
        {
            var ids = new List<string>();
            if (!string.IsNullOrWhiteSpace(text))
            {
                string[] parts = text.Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string part in parts)
                {
                    string id = part.Trim();
                    if (!string.IsNullOrWhiteSpace(id))
                    {
                        ids.Add(id);
                    }
                }
            }

            ev.EnemyIds = ids.Count > 0 ? ids : null;
            ev.EnemyId = ids.Count > 0 ? ids[0] : null;
        }

        private static string? EmptyToNull(string text)
        {
            return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        }
    }

    /// <summary>新增地圖時詢問尺寸。</summary>
    internal sealed class SizePromptDialog : Form
    {
        private readonly NumericUpDown widthBox;
        private readonly NumericUpDown heightBox;

        private SizePromptDialog(string mapName)
        {
            Text = "新增地圖";
            Font = Ui.BaseFont;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(420, 220);

            Controls.Add(new Label
            {
                Text = $"地圖「{mapName}」的尺寸（外框會自動補牆）",
                Location = new Point(16, 14),
                Size = new Size(390, 44),
                Font = Ui.BaseFont
            });

            Controls.Add(Fields.Text("寬度（X）", 16, 65, 140));
            widthBox = Fields.Number("地圖寬度", 16, 89, 2, 60, 10);
            Controls.Add(widthBox);

            Controls.Add(Fields.Text("高度（Y）", 150, 65, 140));
            heightBox = Fields.Number("地圖高度", 150, 89, 2, 60, 10);
            Controls.Add(heightBox);

            var ok = new Button
            {
                Text = "建立(&O)",
                DialogResult = DialogResult.OK,
                Location = new Point(200, 154),
                Size = new Size(96, 34),
                Font = Ui.BaseFont,
                AccessibleName = "建立地圖"
            };

            var cancel = new Button
            {
                Text = "取消(&C)",
                DialogResult = DialogResult.Cancel,
                Location = new Point(306, 154),
                Size = new Size(96, 34),
                Font = Ui.BaseFont,
                AccessibleName = "取消"
            };

            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            ActiveControl = widthBox;
        }

        public static (int Width, int Height)? Ask(IWin32Window owner, string mapName)
        {
            using var dialog = new SizePromptDialog(mapName);
            if (dialog.ShowDialog(owner) != DialogResult.OK)
            {
                return null;
            }

            return ((int)dialog.widthBox.Value, (int)dialog.heightBox.Value);
        }
    }

    /// <summary>地圖屬性編輯的結果；MapEditorView 拿到後負責套用與清掉超出範圍的資料。</summary>
    internal sealed class MapPropertiesResult
    {
        public string Name { get; set; } = "";
        public int Width { get; set; }
        public int Height { get; set; }
        public int StartX { get; set; }
        public int StartY { get; set; }
        public string? Music { get; set; }
        public string? Footstep { get; set; }
        public bool TrimOutOfBounds { get; set; }
        public int TrimmedWalls { get; set; }
        public int TrimmedLocations { get; set; }
        public int TrimmedNpcs { get; set; }
        public int TrimmedEvents { get; set; }
        public bool StartAdjusted { get; set; }
        public int RandomEncounterRate { get; set; }
        public List<RandomEncounterDef> RandomEncounters { get; set; } = new List<RandomEncounterDef>();
    }

    /// <summary>
    /// 地圖屬性：名稱、尺寸、起點、背景音樂、腳步聲。
    /// 以前這些只能開 map.json 手改，現在一個對話框解決。
    /// </summary>
    internal sealed class MapPropertiesDialog : Form
    {
        private readonly ForgeProject project;
        private readonly MapDef source;
        private readonly IReadOnlyList<string> otherNames;
        private readonly TextBox nameBox;
        private readonly NumericUpDown widthBox;
        private readonly NumericUpDown heightBox;
        private readonly NumericUpDown startXBox;
        private readonly NumericUpDown startYBox;
        private readonly TextBox musicBox;
        private readonly TextBox footstepBox;
        private readonly NumericUpDown randomRateBox;
        private readonly TextBox randomEncountersBox;

        private MapPropertiesDialog(MapDef source, IReadOnlyList<string> otherNames, ForgeProject project)
        {
            this.source = source;
            this.otherNames = otherNames;
            this.project = project;

            Text = $"地圖屬性：{source.Name}";
            Font = Ui.BaseFont;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(600, 720);

            Controls.Add(Fields.Text("地圖名稱（傳送指令靠這個名字找人，改了要順便改傳送）", 16, 8, 560));
            nameBox = Fields.Input("地圖名稱", 16, 32, 520);
            nameBox.Text = source.Name;
            Controls.Add(nameBox);

            var shape = new GroupBox
            {
                Text = "尺寸與起點",
                Location = new Point(12, 76),
                Size = new Size(570, 150),
                Font = Ui.BaseFont,
                AccessibleName = "尺寸與起點"
            };

            shape.Controls.Add(Fields.Text("寬度（X）", 20, 24, 120));
            widthBox = Fields.Number("地圖寬度", 20, 48, 2, 200, source.Width);
            shape.Controls.Add(widthBox);

            shape.Controls.Add(Fields.Text("高度（Y）", 148, 24, 120));
            heightBox = Fields.Number("地圖高度", 148, 48, 2, 200, source.Height);
            shape.Controls.Add(heightBox);

            shape.Controls.Add(Fields.Text("起點 X", 276, 24, 120));
            startXBox = Fields.Number("起點 X 座標", 276, 48, 0, 199, source.Start.X);
            shape.Controls.Add(startXBox);

            shape.Controls.Add(Fields.Text("起點 Y", 404, 24, 120));
            startYBox = Fields.Number("起點 Y 座標", 404, 48, 0, 199, source.Start.Y);
            shape.Controls.Add(startYBox);

            shape.Controls.Add(new Label
            {
                Text = "縮小地圖時，超出範圍的牆壁、地點與事件會先詢問是否自動移除。起點若落在牆上會自動挪到最近的空地。",
                Location = new Point(20, 96),
                Size = new Size(528, 40),
                Font = Ui.BaseFont,
                ForeColor = Color.DimGray
            });

            Controls.Add(shape);

            var audio = new GroupBox
            {
                Text = "音效",
                Location = new Point(12, 236),
                Size = new Size(570, 200),
                Font = Ui.BaseFont,
                AccessibleName = "音效"
            };

            audio.Controls.Add(Fields.Text("背景音樂（留空 = 安靜）", 20, 22, 200));
            musicBox = Fields.Input("背景音樂路徑", 20, 46, 390);
            musicBox.Text = source.Music ?? "";
            audio.Controls.Add(musicBox);

            var browseMusic = new Button
            {
                Text = "瀏覽…",
                Location = new Point(420, 44),
                Size = new Size(110, 32),
                Font = Ui.BaseFont,
                AccessibleName = "瀏覽背景音樂",
                AccessibleDescription = "用檔案對話框挑選 mp3、wav 或 ogg"
            };
            browseMusic.Click += (_, _) => BrowseInto(musicBox, "選擇背景音樂", "音訊檔|*.mp3;*.wav;*.ogg|所有檔案|*.*");
            audio.Controls.Add(browseMusic);

            audio.Controls.Add(new Label
            {
                Text = "路徑相對於專案根目錄，所以打 music/music_1.mp3 就好；空白代表這張地圖不播音樂。",
                Location = new Point(20, 78),
                Size = new Size(520, 24),
                Font = Ui.BaseFont,
                ForeColor = Color.DimGray
            });

            audio.Controls.Add(Fields.Text("腳步聲（留空 = 沒有腳步聲）", 20, 104, 260));
            footstepBox = Fields.Input("腳步聲路徑", 20, 128, 390);
            footstepBox.Text = source.Footstep ?? "";
            audio.Controls.Add(footstepBox);

            var browseFootstep = new Button
            {
                Text = "瀏覽…",
                Location = new Point(420, 126),
                Size = new Size(110, 32),
                Font = Ui.BaseFont,
                AccessibleName = "瀏覽腳步聲",
                AccessibleDescription = "用檔案對話框挑選 ogg、wav 或 mp3"
            };
            browseFootstep.Click += (_, _) => BrowseInto(footstepBox, "選擇腳步聲", "音訊檔|*.ogg;*.wav;*.mp3|所有檔案|*.*");
            audio.Controls.Add(browseFootstep);

            audio.Controls.Add(new Label
            {
                Text = "只寫檔名（例如 footstep01.ogg）也可以，遊戲會自己到 sounds 與 sounds/footsteps 找。",
                Location = new Point(20, 160),
                Size = new Size(520, 24),
                Font = Ui.BaseFont,
                ForeColor = Color.DimGray
            });

            Controls.Add(audio);

            var randomGroup = new GroupBox
            {
                Text = "隨機遇敵",
                Location = new Point(12, 446),
                Size = new Size(570, 210),
                Font = Ui.BaseFont,
                AccessibleName = "隨機遇敵"
            };

            randomGroup.Controls.Add(Fields.Text("每步遇敵機率（0-100，0=關閉）", 20, 22, 260));
            randomRateBox = Fields.Number("隨機遇敵機率", 20, 46, 0, 100, Math.Clamp(source.RandomEncounterRate, 0, 100));
            randomGroup.Controls.Add(randomRateBox);

            randomGroup.Controls.Add(new Label
            {
                Text = "每行一組：敵人ID(多隻用+分隔) | 權重 | auto/optional | normal/boss/story | 開場白",
                Location = new Point(150, 22),
                Size = new Size(400, 40),
                Font = Ui.BaseFont,
                ForeColor = Color.DimGray
            });

            randomEncountersBox = new TextBox
            {
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                AcceptsReturn = true,
                Location = new Point(20, 82),
                Size = new Size(530, 112),
                Font = Ui.BaseFont,
                AccessibleName = "隨機遇敵清單",
                AccessibleDescription = "每行一組隨機遇敵。格式：敵人ID(多隻用+分隔) | 權重 | auto或optional | normal或boss或story | 開場白。留空代表不設定。"
            };
            randomEncountersBox.Text = FormatRandomEncounters(source.RandomEncounters);
            randomGroup.Controls.Add(randomEncountersBox);

            Controls.Add(randomGroup);

            ClientSize = new Size(600, 720);

            var ok = new Button
            {
                Text = "確定(&O)",
                Location = new Point(368, 668),
                Size = new Size(96, 34),
                Font = Ui.BaseFont,
                AccessibleName = "確定",
                AccessibleDescription = "套用地圖屬性設定"
            };
            ok.Click += (_, _) => Confirm();

            var cancel = new Button
            {
                Text = "取消(&C)",
                DialogResult = DialogResult.Cancel,
                Location = new Point(474, 668),
                Size = new Size(96, 34),
                Font = Ui.BaseFont,
                AccessibleName = "取消",
                AccessibleDescription = "放棄變更並關閉對話框"
            };

            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            ActiveControl = nameBox;
        }

        public MapPropertiesResult? Result { get; private set; }

        public static MapPropertiesResult? Edit(
            IWin32Window owner,
            MapDef source,
            IReadOnlyList<string> otherNames,
            ForgeProject project)
        {
            using var dialog = new MapPropertiesDialog(source, otherNames, project);
            return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Result : null;
        }

        private void BrowseInto(TextBox target, string title, string filter)
        {
            using var dialog = new OpenFileDialog
            {
                Title = title,
                Filter = filter,
                InitialDirectory = Directory.Exists(project.RootDirectory)
                    ? project.RootDirectory
                    : Environment.CurrentDirectory,
                CheckFileExists = true,
                Multiselect = false
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            target.Text = ToRelative(dialog.FileName);
        }

        private string ToRelative(string path)
        {
            try
            {
                string relative = Path.GetRelativePath(project.RootDirectory, path);
                return relative.StartsWith("..", StringComparison.Ordinal)
                    ? path
                    : relative.Replace('\\', '/');
            }
            catch
            {
                return path;
            }
        }

        private void Confirm()
        {
            string name = nameBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                Ui.Info(this, "缺少名稱", "地圖一定要有名稱。");
                nameBox.Focus();
                return;
            }

            if (otherNames.Any(existing => string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)))
            {
                Ui.Info(this, "名稱重複", $"已經有另一張地圖叫「{name}」，請換一個名字。");
                nameBox.Focus();
                return;
            }

            int width = (int)widthBox.Value;
            int height = (int)heightBox.Value;
            int startX = (int)startXBox.Value;
            int startY = (int)startYBox.Value;

            int wallsOut = source.Walls.Count(w => w.X >= width || w.Y >= height || w.X < 0 || w.Y < 0);
            int locationsOut = source.Locations.Count(l => l.X >= width || l.Y >= height || l.X < 0 || l.Y < 0);
            int npcsOut = source.Npcs?.Count(n => n.X >= width || n.Y >= height || n.X < 0 || n.Y < 0) ?? 0;
            int eventsOut = source.Events.Count(e => e.X >= width || e.Y >= height || e.X < 0 || e.Y < 0);

            bool trim = false;
            if (wallsOut + locationsOut + npcsOut + eventsOut > 0)
            {
                string message = $"新尺寸 {width} × {height} 會讓以下資料超出範圍：\n"
                                 + $"牆壁 {wallsOut} 格、地點 {locationsOut} 個、NPC {npcsOut} 個、事件 {eventsOut} 個。\n\n"
                                 + "按「是」自動移除它們，按「否」回到對話框再改。";

                if (!Ui.Confirm(this, "超出範圍的資料", message))
                {
                    return;
                }

                trim = true;
            }

            bool adjusted = false;
            startX = Math.Clamp(startX, 0, width - 1);
            startY = Math.Clamp(startY, 0, height - 1);
            if (IsKeptWall(startX, startY, width, height, trim))
            {
                for (int y = 0; y < height && !adjusted; y++)
                {
                    for (int x = 0; x < width && !adjusted; x++)
                    {
                        if (!IsKeptWall(x, y, width, height, trim))
                        {
                            startX = x;
                            startY = y;
                            adjusted = true;
                        }
                    }
                }
            }
            else if (startX != (int)startXBox.Value || startY != (int)startYBox.Value)
            {
                adjusted = true;
            }

            string? music = NormalizePath(musicBox.Text);
            string? footstep = NormalizePath(footstepBox.Text);

            if (!ConfirmExists(music, "背景音樂", musicBox))
            {
                return;
            }

            if (!ConfirmExists(footstep, "腳步聲", footstepBox))
            {
                return;
            }

            

            if (!TryParseRandomEncounters(randomEncountersBox.Text, out List<RandomEncounterDef> randomEncounters, out string randomError))
            {
                Ui.Info(this, "隨機遇敵格式錯誤", randomError);
                randomEncountersBox.Focus();
                return;
            }

            int randomRate = (int)randomRateBox.Value;
            if (randomRate > 0 && randomEncounters.Count == 0)
            {
                Ui.Info(this, "隨機遇敵清單", "機率大於 0 時，請至少設定一組隨機遇敵；或把機率設回 0。");
                randomEncountersBox.Focus();
                return;
            }
            Result = new MapPropertiesResult
            {
                Name = name,
                Width = width,
                Height = height,
                StartX = startX,
                StartY = startY,
                Music = music,
                Footstep = footstep,
                TrimOutOfBounds = trim,
                TrimmedWalls = trim ? wallsOut : 0,
                TrimmedLocations = trim ? locationsOut : 0,
                TrimmedNpcs = trim ? npcsOut : 0,
                TrimmedEvents = trim ? eventsOut : 0,
                StartAdjusted = adjusted,
                RandomEncounterRate = randomRate,
                RandomEncounters = randomEncounters
            };
            DialogResult = DialogResult.OK;
        }
        private static string FormatRandomEncounters(List<RandomEncounterDef>? entries)
        {
            if (entries == null || entries.Count == 0)
            {
                return string.Empty;
            }

            var lines = new List<string>();
            foreach (RandomEncounterDef entry in entries)
            {
                if (entry == null) continue;
                List<string> ids = entry.GetEnemyIds();
                if (ids.Count == 0) continue;
                string enemyPart = string.Join("+", ids);
                int weight = entry.Weight <= 0 ? 1 : entry.Weight;
                string mode = string.IsNullOrWhiteSpace(entry.EncounterMode) ? "auto" : entry.EncounterMode.Trim();
                string type = string.IsNullOrWhiteSpace(entry.EncounterType) ? "normal" : entry.EncounterType.Trim();
                string intro = (entry.Intro ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();
                lines.Add(string.IsNullOrEmpty(intro)
                    ? $"{enemyPart} | {weight} | {mode} | {type}"
                    : $"{enemyPart} | {weight} | {mode} | {type} | {intro}");
            }
            return string.Join(Environment.NewLine, lines);
        }

        private static bool TryParseRandomEncounters(string text, out List<RandomEncounterDef> result, out string error)
        {
            result = new List<RandomEncounterDef>();
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(text))
            {
                return true;
            }

            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            int lineNo = 0;
            foreach (string raw in lines)
            {
                lineNo++;
                string line = (raw ?? string.Empty).Trim();
                if (line.Length == 0)
                {
                    continue;
                }

                string[] parts = line.Split('|');
                string enemyPart = parts.Length > 0 ? parts[0].Trim() : "";
                List<string> enemyIds = ParseEnemyIds(enemyPart);
                if (enemyIds.Count == 0)
                {
                    error = $"第 {lineNo} 行：請填入敵人 ID。格式：敵人ID(多隻用+分隔) | 權重 | auto/optional | normal/boss/story | 開場白";
                    return false;
                }

                int weight = 1;
                if (parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]))
                {
                    if (!int.TryParse(parts[1].Trim(), out weight) || weight <= 0)
                    {
                        error = $"第 {lineNo} 行：權重必須是大於 0 的整數。";
                        return false;
                    }
                }

                string mode = parts.Length > 2 ? parts[2].Trim() : "auto";
                string type = parts.Length > 3 ? parts[3].Trim() : "normal";
                string intro = parts.Length > 4 ? string.Join("|", parts.Skip(4)).Trim() : "";

                result.Add(new RandomEncounterDef
                {
                    EnemyIds = enemyIds,
                    EnemyId = enemyIds.Count == 1 ? enemyIds[0] : null,
                    Weight = weight,
                    EncounterMode = string.IsNullOrWhiteSpace(mode) ? "auto" : mode,
                    EncounterType = string.IsNullOrWhiteSpace(type) ? "normal" : type,
                    Intro = intro
                });
            }

            return true;
        }

        private static List<string> ParseEnemyIds(string text)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(text))
            {
                return result;
            }

            string[] parts = text.Split(new[] { '+', ',', '?', ';', '?', '?', ' ' , '\t' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in parts)
            {
                string id = raw.Trim();
                if (id.Length == 0) continue;
                if (!result.Contains(id, StringComparer.Ordinal))
                {
                    result.Add(id);
                }
            }
            return result;
        }


        private bool ConfirmExists(string? relativePath, string label, TextBox box)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                return true;
            }

            if (File.Exists(project.ResolvePath(relativePath)))
            {
                return true;
            }

            if (Ui.Confirm(this, $"{label}找不到", $"找不到檔案：\n{relativePath}\n\n仍然要儲存這個路徑嗎？（之後補檔案也可以）"))
            {
                return true;
            }

            box.Focus();
            return false;
        }

        private bool IsKeptWall(int x, int y, int width, int height, bool trim)
        {
            bool inside = x >= 0 && y >= 0 && x < width && y < height;
            if (trim && !inside)
            {
                return false;
            }

            return source.IsWall(x, y);
        }

        private static string? NormalizePath(string text)
        {
            string trimmed = text.Trim().Replace('\\', '/');
            return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
        }
    }
}
