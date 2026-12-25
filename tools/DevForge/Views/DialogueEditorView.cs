using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>
    /// 對話編輯器：圖形化編輯 dialogues.json，對話 ID、綁定支線任務、逐句台詞都能改。
    /// Ctrl+S 會同時把綁定關係同步到 quests.json 的 side 任務 completeAfterDialogue，
    /// 讓 NPC 對話講完就能直接結算支線任務經驗，不用再手改第二個檔案。
    /// </summary>
    public sealed class DialogueEditorView : ForgeView
    {
        private sealed class DialogueEntry
        {
            public string Id { get; set; } = "";
            public DialogueDef Value { get; set; } = new DialogueDef();

            public override string ToString()
            {
                return string.IsNullOrWhiteSpace(Value.QuestId)
                    ? Id
                    : $"{Id}（綁定 {Value.QuestId}）";
            }
        }

        private readonly Label info;
        private readonly ListBox dialogueList;
        private readonly TextBox idBox;
        private readonly ComboBox questCombo;
        private readonly TextBox linesBox;
        private readonly List<DialogueEntry> entries = new List<DialogueEntry>();
        private readonly Dictionary<string, string> sideQuestIdsByLabel = new Dictionary<string, string>(StringComparer.Ordinal);

        private DialogueEntry? current;
        private bool catalogLoaded;
        private bool dirty;
        private bool loading;
        private bool suppressListHandler;

        public DialogueEditorView(ForgeForm host) : base(host, "對話編輯")
        {
            info = Ui.Label("", 54);

            var row = Ui.Row(
                DockStyle.Top,
                Ui.Button("新增對話", "新增對話", "建立一組新對話，接著填台詞並綁定支線任務", (_, _) => AddDialogue()),
                Ui.Button("複製對話", "複製對話", "以目前對話為模板複製一份，ID 自動加後綴", (_, _) => DuplicateDialogue()),
                Ui.Button("刪除對話", "刪除對話", "刪除目前選取的對話，刪除前會先詢問", (_, _) => DeleteDialogue()),
                Ui.Button("試聽對話", "試聽對話", "用 NVDA 依序念出目前對話的每一句台詞", (_, _) => PreviewDialogue()),
                Ui.Button("儲存 (Ctrl+S)", "儲存對話資料", "寫回 dialogues.json 並同步 quests.json 的支線完成條件，存檔前會先備份", (_, _) => OnSave()),
                Ui.Button("重新載入 (F2)", "重新載入對話資料", "放棄未儲存的變更，重新讀取 dialogues.json", (_, _) => OnRefresh()),
                Ui.Button("用 VS Code 開啟", "用 VS Code 開啟對話資料", "直接檢視完整 dialogues.json", (_, _) => Host.OpenInVsCode(Host.Project.DialoguePath)));
            row.Height = 62;
            row.WrapContents = true;

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };

            dialogueList = Ui.ListBox("對話清單", "上下鍵選擇要編輯的對話，按 Enter 跳到對話 ID 欄");
            dialogueList.Width = 300;
            dialogueList.SelectedIndexChanged += (_, _) =>
            {
                if (!suppressListHandler)
                {
                    ShowSelectedDialogue();
                }
            };

            var editor = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(18, 8, 8, 8) };

            editor.Controls.Add(Fields.Text("對話 ID（給 NPC 下拉選用，例如 village_chat）", 18, 10, 360));
            idBox = Fields.Input("對話 ID", 18, 34, 360);
            editor.Controls.Add(idBox);
            Ui.EnableActivateKey(dialogueList, () => idBox.Focus());

            editor.Controls.Add(Fields.Text("綁定支線任務（下拉讀 quests.json 的 side 清單）", 18, 84, 520));
            questCombo = Fields.Combo("綁定支線任務", 18, 108, 520);
            questCombo.SelectedIndexChanged += (_, _) => ChangeQuest();
            editor.Controls.Add(questCombo);

            editor.Controls.Add(Fields.Text("台詞（一行一句，Enter 換句；講完最後一句會結算綁定的支線任務）", 18, 160, 680));
            linesBox = new TextBox
            {
                Location = new Point(18, 184),
                Size = new Size(680, 300),
                Multiline = true,
                AcceptsReturn = true,
                ScrollBars = ScrollBars.Vertical,
                Font = Ui.BaseFont,
                AccessibleName = "對話台詞",
                AccessibleDescription = "每一行算一句，存檔時會自動去掉空白行；不使用語音生成的純文字台詞"
            };
            editor.Controls.Add(linesBox);

            idBox.TextChanged += (_, _) =>
            {
                if (loading || current == null)
                {
                    return;
                }

                current.Id = idBox.Text.Trim();
                RefreshListText();
                MarkDirty();
            };
            linesBox.TextChanged += (_, _) =>
            {
                if (loading || current == null)
                {
                    return;
                }

                current.Value.Lines = ParseLines(linesBox.Text);
                MarkDirty();
            };

            body.Controls.Add(editor);
            body.Controls.Add(dialogueList);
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
            dialogueList.Focus();
            Host.Announce("對話編輯。上下鍵選擇對話，Ctrl S 儲存並同步支線任務。");
        }

        public override void OnActivate()
        {
            if (entries.Count == 0 && !dirty)
            {
                LoadCatalog();
            }
            else
            {
                UpdateInfo();
                Host.SetStatus("對話編輯。" + (dirty ? "有未儲存的變更。" : "目前沒有未儲存的變更。"));
            }
        }

        public override void OnRefresh()
        {
            if (dirty && !Ui.Confirm(this, "重新載入對話資料", "目前有未儲存的變更，重新載入會放棄它們。要繼續嗎？"))
            {
                return;
            }

            LoadCatalog();
        }

        public override void OnSave()
        {
            if (!catalogLoaded)
            {
                Host.Announce("尚未載入對話資料，請先按 F2 重新載入。");
                return;
            }

            if (entries.Any(e => string.IsNullOrWhiteSpace(e.Id)))
            {
                Host.Announce("有對話沒有填 ID，無法儲存。");
                return;
            }

            if (entries.GroupBy(e => e.Id.Trim(), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            {
                Host.Announce("有重複的對話 ID，無法儲存。");
                return;
            }

            if (entries.Any(e => e.Value.Lines.Count == 0))
            {
                Host.Announce("有對話沒有任何台詞，無法儲存。");
                return;
            }

            var unknownQuests = entries
                .Select(e => (e.Id, QuestId: (e.Value.QuestId ?? "").Trim()))
                .Where(x => x.QuestId.Length > 0 && !sideQuestIdsByLabel.Values.Contains(x.QuestId, StringComparer.OrdinalIgnoreCase))
                .ToList();
            if (unknownQuests.Count > 0)
            {
                Host.Announce($"對話「{unknownQuests[0].Id}」綁定的支線任務「{unknownQuests[0].QuestId}」不存在，請重新下拉選擇。");
                return;
            }

            var catalog = new Dictionary<string, DialogueDef>(StringComparer.Ordinal);
            foreach (DialogueEntry entry in entries)
            {
                DialogueDef copy = new DialogueDef
                {
                    QuestId = (entry.Value.QuestId ?? "").Trim(),
                    Lines = new List<string>(entry.Value.Lines)
                };
                catalog[entry.Id.Trim()] = copy;
            }

            if (!Host.Project.SaveDialogues(catalog, out string? error))
            {
                Host.Announce("儲存 dialogues.json 失敗：" + error);
                return;
            }

            int synced = SyncQuestBindings(catalog, out string? syncError);
            dirty = false;
            UpdateInfo();
            if (syncError != null)
            {
                Host.Announce($"對話已儲存，但同步 quests.json 失敗：{syncError}");
                return;
            }

            int lines = catalog.Values.Sum(d => d.Lines.Count);
            Host.Announce($"對話資料已儲存：{catalog.Count} 組對話、{lines} 句台詞，已同步 {synced} 個支線任務完成條件。");
        }

        /// <summary>把對話的 questId 寫進 quests.json 對應 side 任務的 completeAfterDialogue。</summary>
        private int SyncQuestBindings(Dictionary<string, DialogueDef> catalog, out string? error)
        {
            error = null;
            QuestCatalogFile? quests = Host.Project.LoadQuests(out string? loadError);
            if (quests == null)
            {
                error = loadError ?? "讀取 quests.json 失敗";
                return 0;
            }

            var dialogueIdByQuest = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in catalog)
            {
                string questId = (pair.Value.QuestId ?? "").Trim();
                if (questId.Length > 0 && !dialogueIdByQuest.ContainsKey(questId))
                {
                    dialogueIdByQuest[questId] = pair.Key;
                }
            }

            bool changed = false;
            int synced = 0;
            foreach (QuestDef quest in quests.Side)
            {
                if (dialogueIdByQuest.TryGetValue(quest.Id, out string? dialogueId))
                {
                    if (!string.Equals(quest.CompleteAfterDialogue, dialogueId, StringComparison.Ordinal))
                    {
                        quest.CompleteAfterDialogue = dialogueId;
                        changed = true;
                    }

                    synced++;
                }
                else if (!string.IsNullOrWhiteSpace(quest.CompleteAfterDialogue)
                         && catalog.ContainsKey(quest.CompleteAfterDialogue))
                {
                    // 對話還在，但已經改綁到別的任務；清掉舊任務的殘留連結。
                    quest.CompleteAfterDialogue = "";
                    changed = true;
                }
            }

            if (changed && !Host.Project.SaveQuests(quests, out string? saveError))
            {
                error = saveError ?? "寫入 quests.json 失敗";
                return 0;
            }

            return synced;
        }

        private void LoadCatalog()
        {
            loading = true;
            sideQuestIdsByLabel.Clear();
            QuestCatalogFile? quests = Host.Project.LoadQuests(out _);
            if (quests != null)
            {
                foreach (QuestDef quest in quests.Side)
                {
                    string label = string.IsNullOrWhiteSpace(quest.Title) ? quest.Id : $"{quest.Title}（{quest.Id}）";
                    sideQuestIdsByLabel[label] = quest.Id;
                }
            }

            Dictionary<string, DialogueDef>? loaded = Host.Project.LoadDialogues(out string? error);
            if (loaded == null)
            {
                entries.Clear();
                current = null;
                dialogueList.Items.Clear();
                ClearFields();
                catalogLoaded = false;
                dirty = false;
                loading = false;
                UpdateInfo();
                Host.Announce(error ?? "讀取 dialogues.json 失敗。");
                return;
            }

            entries.Clear();
            foreach (var pair in loaded.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(pair.Key) || pair.Value == null)
                {
                    continue;
                }

                DialogueDef def = pair.Value;
                def.Lines ??= new List<string>();
                entries.Add(new DialogueEntry
                {
                    Id = pair.Key.Trim(),
                    Value = def
                });
            }

            current = null;
            RebuildList();
            catalogLoaded = true;
            dirty = false;
            loading = false;
            if (dialogueList.Items.Count > 0)
            {
                dialogueList.SelectedIndex = 0;
            }
            else
            {
                ClearFields();
            }

            UpdateInfo();
            Host.SetStatus($"對話資料已載入：{entries.Count} 組對話，{sideQuestIdsByLabel.Count} 個支線任務可綁定。");
        }

        private void RebuildList()
        {
            loading = true;
            int selected = dialogueList.SelectedIndex;
            dialogueList.BeginUpdate();
            dialogueList.Items.Clear();
            foreach (DialogueEntry entry in entries)
            {
                dialogueList.Items.Add(entry);
            }
            dialogueList.EndUpdate();
            if (current != null)
            {
                int index = dialogueList.Items.IndexOf(current);
                dialogueList.SelectedIndex = index;
            }
            else if (selected >= 0 && selected < dialogueList.Items.Count)
            {
                dialogueList.SelectedIndex = selected;
            }
            loading = false;
        }

        private void RefreshListText()
        {
            if (current == null)
            {
                return;
            }

            int index = dialogueList.Items.IndexOf(current);
            if (index >= 0)
            {
                suppressListHandler = true;
                try
                {
                    dialogueList.Items[index] = current;
                }
                finally
                {
                    suppressListHandler = false;
                }
            }
        }

        private void ShowSelectedDialogue()
        {
            DialogueEntry? entry = dialogueList.SelectedItem as DialogueEntry;
            current = entry;
            loading = true;
            FillQuestCombo(entry?.Value.QuestId);
            if (entry == null)
            {
                idBox.Text = "";
                linesBox.Text = "";
                loading = false;
                return;
            }

            idBox.Text = entry.Id;
            linesBox.Text = string.Join(Environment.NewLine, entry.Value.Lines);
            loading = false;
            Host.Announce($"選取對話 {entry.Id}，{entry.Value.Lines.Count} 句。按 Ctrl S 前都還能修改。");
        }

        private void ClearFields()
        {
            loading = true;
            idBox.Text = "";
            FillQuestCombo("");
            linesBox.Text = "";
            loading = false;
        }

        private void FillQuestCombo(string? selectedQuestId)
        {
            questCombo.Items.Clear();
            questCombo.Items.Add("(不綁定任務)");
            foreach (string label in sideQuestIdsByLabel.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                questCombo.Items.Add(label);
            }

            string? match = string.IsNullOrWhiteSpace(selectedQuestId)
                ? null
                : sideQuestIdsByLabel.FirstOrDefault(pair =>
                    string.Equals(pair.Value, selectedQuestId, StringComparison.OrdinalIgnoreCase)).Key;

            questCombo.SelectedIndex = match == null ? 0 : questCombo.Items.IndexOf(match);
        }

        private void ChangeQuest()
        {
            if (loading || current == null)
            {
                return;
            }

            current.Value.QuestId = questCombo.SelectedIndex <= 0 || questCombo.SelectedItem == null
                ? ""
                : sideQuestIdsByLabel.TryGetValue(questCombo.SelectedItem.ToString() ?? "", out string? id)
                    ? id
                    : "";
            RefreshListText();
            MarkDirty();
        }

        private void AddDialogue()
        {
            string? id = TextPromptDialog.Ask(this, "新增對話", "輸入對話 ID（英文底線，例如 village_chat）", "new_dialogue");
            if (string.IsNullOrWhiteSpace(id))
            {
                return;
            }

            id = id.Trim();
            if (entries.Any(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase)))
            {
                Host.Announce($"對話 ID「{id}」已經存在。");
                return;
            }

            var entry = new DialogueEntry { Id = id };
            entries.Add(entry);
            current = entry;
            RebuildList();
            MarkDirty();
            linesBox.Focus();
            Host.Announce($"已新增對話 {id}，填入台詞並按 Ctrl S 儲存。");
        }

        private void DuplicateDialogue()
        {
            if (current == null)
            {
                Host.Announce("先選一個對話。");
                return;
            }

            string baseId = current.Id + "_copy";
            string id = baseId;
            int suffix = 2;
            while (entries.Any(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase)))
            {
                id = baseId + suffix++;
            }

            var copy = new DialogueEntry
            {
                Id = id,
                Value = new DialogueDef
                {
                    QuestId = current.Value.QuestId,
                    Lines = new List<string>(current.Value.Lines)
                }
            };
            entries.Add(copy);
            current = copy;
            RebuildList();
            MarkDirty();
            Host.Announce($"已複製為 {id}，記得按 Ctrl S 儲存。");
        }

        private void DeleteDialogue()
        {
            if (current == null)
            {
                Host.Announce("先選一個對話。");
                return;
            }

            if (!Ui.Confirm(this, "刪除對話", $"確定要刪除對話「{current.Id}」嗎？\n若有 NPC 指到它，記得改選其他對話。"))
            {
                return;
            }

            string id = current.Id;
            entries.Remove(current);
            current = null;
            RebuildList();
            if (dialogueList.Items.Count > 0)
            {
                dialogueList.SelectedIndex = 0;
            }
            else
            {
                ClearFields();
            }
            MarkDirty();
            Host.Announce($"對話「{id}」已刪除，還沒存檔。");
        }

        private void PreviewDialogue()
        {
            if (current == null)
            {
                Host.Announce("先選一個對話。");
                return;
            }

            string id = current.Id;
            List<string> lines = ParseLines(linesBox.Text);
            if (lines.Count == 0)
            {
                Host.Announce($"對話「{id}」沒有台詞可試聽。");
                return;
            }

            for (int i = 0; i < lines.Count; i++)
            {
                Speech.Speak(lines[i], i == 0);
            }

            Host.SetStatus($"正在試聽對話「{id}」，共 {lines.Count} 句。");
        }

        private static List<string> ParseLines(string text)
        {
            return text
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim())
                .Where(line => line.Length > 0)
                .ToList();
        }

        private void MarkDirty()
        {
            dirty = true;
            UpdateInfo();
            Host.SetStatus(Host.Project.DialoguePath + "　＊尚未儲存，按 Ctrl S 寫檔並同步支線任務。");
        }

        private void UpdateInfo()
        {
            info.Text = "檔案：" + Host.Project.DialoguePath
                        + (dirty ? "　＊尚未儲存" : "")
                        + "\n台詞一行一句；綁定 side 任務後，Ctrl S 會自動同步 quests.json 的 completeAfterDialogue。";
        }
    }
}
