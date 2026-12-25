using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>
    /// 劇情編輯器：左邊章節、右邊句子。Enter 編輯、Space 朗讀、
    /// 可新增／刪除／上下移動句子，也能插入傳送指令。Ctrl+S 存檔（自動備份）。
    /// </summary>
    public sealed class StoryEditorView : ForgeView
    {
        private readonly ListBox chapterList;
        private readonly ListBox lineList;
        private readonly Label chapterInfo;
        private readonly Label lineInfo;
        private readonly Panel editPanel;
        private readonly TextBox editBox;
        private readonly bool sideStory;
        private string StoryFileName => sideStory ? "side_story.json" : "story.json";
        private string StoryFilePath => sideStory ? Host.Project.SideStoryPath : Host.Project.StoryPath;
        private readonly Label musicInfo;
        private readonly Label sfxInfo;

        private readonly List<string> chapterKeys = new List<string>();
        private JsonObject? story;
        private Dictionary<string, StoryMusicCueData> musicTable =
            new Dictionary<string, StoryMusicCueData>(StringComparer.Ordinal);
        private Dictionary<string, List<StorySfxCueData>> sfxTable =
            new Dictionary<string, List<StorySfxCueData>>(StringComparer.Ordinal);
        private bool dirty;
        private bool musicDirty;
        private bool sfxDirty;
        private int editingIndex = -1;

        public StoryEditorView(ForgeForm host, bool sideStory = false) : base(host, sideStory ? "支線劇情編輯" : "劇情編輯")
        {
            this.sideStory = sideStory;
            chapterInfo = Ui.Label("章節", 28, true);
            musicInfo = Ui.Label("配樂：無", 28);
            musicInfo.AccessibleName = "本章配樂狀態";
            sfxInfo = Ui.Label("音效：無", 28);
            sfxInfo.AccessibleName = "本章音效狀態";
            chapterList = Ui.ListBox("章節清單", "上下鍵選擇章節，Enter 跳到句子清單");
            chapterList.SelectedIndexChanged += (_, _) =>
            {
                HideEditor();
                LoadChapter(chapterList.SelectedIndex);
            };

            var chapterButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 96,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(2)
            };
            chapterButtons.Controls.Add(Ui.Button("新增章節", "新增章節", $"在 {StoryFileName} 新增一個章節", (_, _) => AddChapter()));
            chapterButtons.Controls.Add(Ui.Button("重新命名", "重新命名章節", "重新命名目前選取的章節", (_, _) => RenameChapter()));
            chapterButtons.Controls.Add(Ui.Button("刪除章節", "刪除章節", "刪除目前選取的章節（會先確認）", (_, _) => DeleteChapter()));
            chapterButtons.Controls.Add(Ui.Button("配樂… (B)", "章節配樂", "設定目前章節的背景音樂、開始句、結束句與音量", (_, _) => EditMusic()));
            chapterButtons.Controls.Add(Ui.Button("音效… (S)", "章節音效", "設定目前章節哪些句子要播音效、各自的音量", (_, _) => EditSfx()));

            var leftPanel = new Panel
            {
                Dock = DockStyle.Left,
                Width = 300,
                Padding = new Padding(6)
            };
            leftPanel.Controls.Add(chapterList);
            leftPanel.Controls.Add(chapterButtons);
            leftPanel.Controls.Add(musicInfo);
            leftPanel.Controls.Add(sfxInfo);
            leftPanel.Controls.Add(chapterInfo);

            lineInfo = Ui.Label("句子", 28, true);
            lineList = Ui.ListBox("劇情步驟清單", "Enter 編輯句子、選項或旗標條件；Space 朗讀／摘要；Delete 刪除，Ctrl+V 貼上文字");
            Ui.EnableActivateKey(chapterList, () => lineList.Focus());
            chapterList.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.B)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    EditMusic();
                }
                else if (e.KeyCode == Keys.S)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    EditSfx();
                }
            };
            lineList.KeyDown += OnLineKeyDown;
            lineList.SelectedIndexChanged += (_, _) => UpdateLineInfo();

            var lineButtons = Ui.Row(
                DockStyle.Bottom,
                Ui.Button("編輯 (Enter)", "編輯句子", "編輯目前選取的句子", (_, _) => BeginEdit()),
                Ui.Button("新增句子", "新增句子", "在選取句子後面插入空句子", (_, _) => AddLine()),
                Ui.Button("刪除句子", "刪除句子", "刪除目前選取的句子", (_, _) => DeleteLine()),
                Ui.Button("上移", "上移句子", "把目前句子往前移", (_, _) => MoveLine(-1)),
                Ui.Button("下移", "下移句子", "把目前句子往後移", (_, _) => MoveLine(1)),
                Ui.Button("插入傳送", "插入傳送指令", "在目前位置插入傳送指令", (_, _) => InsertTeleport()),
                Ui.Button("插入選項", "插入劇情選項", "在目前位置插入最多四個分支選項", (_, _) => InsertChoice()),
                Ui.Button("插入旗標條件", "插入旗標條件", "依玩家先前選過的劇情旗標插入 then／else 分支", (_, _) => InsertFlagCondition()));

            editPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 130,
                Visible = false,
                Padding = new Padding(6)
            };
            var editLabel = new Label
            {
                Dock = DockStyle.Top,
                Height = 24,
                Text = "句子內容（Ctrl+Enter 套用，Esc 取消）",
                Font = Ui.BaseFont
            };
            editBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                Font = Ui.MonoFont,
                AccessibleName = "句子內容",
                AccessibleDescription = "Ctrl 加 Enter 套用，Esc 取消"
            };
            editBox.KeyDown += (_, e) =>
            {
                if (e.Control && e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    ApplyEdit();
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    CancelEdit();
                }
            };

            var editButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 42,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(0)
            };
            editButtons.Controls.Add(Ui.Button("套用 (Ctrl+Enter)", "套用句子", "把編輯後的文字寫回句子", (_, _) => ApplyEdit()));
            editButtons.Controls.Add(Ui.Button("取消 (Esc)", "取消編輯", "放棄這次編輯", (_, _) => CancelEdit()));

            editPanel.Controls.Add(editBox);
            editPanel.Controls.Add(editButtons);
            editPanel.Controls.Add(editLabel);

            var rightPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6) };
            rightPanel.Controls.Add(lineList);
            rightPanel.Controls.Add(lineButtons);
            rightPanel.Controls.Add(editPanel);
            rightPanel.Controls.Add(lineInfo);

            Controls.Add(rightPanel);
            Controls.Add(leftPanel);
        }

        public override bool HasUnsavedChanges => dirty || musicDirty || sfxDirty;

        public override void FocusFirst()
        {
            chapterList.Focus();
        }

        public override void OnActivate()
        {
            if (story == null)
            {
                LoadStory();
            }
            else
            {
                Host.SetStatus($"劇情編輯：{chapterKeys.Count} 章，{musicTable.Count} 章有配樂，{sfxTable.Count} 章有音效。B 設配樂，S 設音效，Ctrl+S 儲存。");
            }
        }

        public override void OnRefresh()
        {
            if (HasUnsavedChanges && !Ui.Confirm(this, "重新載入", "目前有未儲存的變更，重新載入會放棄它們。要繼續嗎？"))
            {
                return;
            }

            story = null;
            LoadStory();
        }

        public override void OnSave()
        {
            if (story == null)
            {
                Host.Announce("沒有已載入的劇情。");
                return;
            }

            if (!dirty && !musicDirty && !sfxDirty)
            {
                Host.Announce("沒有需要儲存的變更。");
                return;
            }

            var notes = new List<string>();

            if (dirty)
            {
                string? backup = Host.Project.Backup(StoryFilePath);
                string? error;
                bool saved = sideStory
                    ? Host.Project.SaveSideStory(story, out error)
                    : Host.Project.SaveStory(story, out error);
                if (!saved)
                {
                    Host.Announce($"儲存 {StoryFileName} 失敗：" + error);
                    return;
                }

                notes.Add($"劇情已儲存，共 {chapterKeys.Count} 章" + (backup != null ? "，舊檔已備份" : ""));
                dirty = false;
            }

            if (musicDirty)
            {
                string? backup = Host.Project.Backup(Host.Project.StoryMusicPath);
                if (!Host.Project.SaveStoryMusic(musicTable, out string? error))
                {
                    Host.Announce("儲存 story_music.json 失敗：" + error + "。劇情本身已經存好了。");
                    return;
                }

                notes.Add($"配樂已儲存，共 {musicTable.Count} 章有設定" + (backup != null ? "，舊檔已備份" : ""));
                musicDirty = false;
            }

            if (sfxDirty)
            {
                string? backup = Host.Project.Backup(Host.Project.StorySfxPath);
                if (!Host.Project.SaveStorySfx(sfxTable, out string? error))
                {
                    Host.Announce("儲存 story_sfx.json 失敗：" + error + "。前面的變更已經存好了。");
                    return;
                }

                notes.Add($"音效已儲存，共 {sfxTable.Count} 章有設定" + (backup != null ? "，舊檔已備份" : ""));
                sfxDirty = false;
            }

            UpdateChapterInfo();
            Host.Announce(string.Join("。", notes) + "。");
        }

        private void LoadStory()
        {
            string? error;
            story = sideStory
                ? Host.Project.LoadSideStory(out error)
                : Host.Project.LoadStory(out error);
            if (story == null)
            {
                Host.Announce(error ?? $"讀取 {StoryFileName} 失敗。");
                return;
            }

            musicTable = Host.Project.LoadStoryMusic(out string? musicError);
            if (musicError != null)
            {
                Host.Announce(musicError + " 配樂設定先當作空白。");
            }

            sfxTable = Host.Project.LoadStorySfx(out string? sfxError);
            if (sfxError != null)
            {
                Host.Announce(sfxError + " 音效設定先當作空白。");
            }

            dirty = false;
            musicDirty = false;
            sfxDirty = false;
            RefreshChapters(0);
            Host.SetStatus($"劇情已載入：{chapterKeys.Count} 章，{musicTable.Count} 章有配樂，{sfxTable.Count} 章有音效。Enter 編輯句子，B 設配樂，S 設音效，Ctrl+S 儲存。");
        }

        private void RefreshChapters(int select)
        {
            if (story == null)
            {
                return;
            }

            chapterKeys.Clear();
            chapterKeys.AddRange(story.Select(pair => pair.Key));

            chapterList.BeginUpdate();
            chapterList.Items.Clear();
            foreach (string key in chapterKeys)
            {
                int count = story[key] is JsonArray array ? array.Count : 0;
                chapterList.Items.Add($"{key}（{count} 句）");
            }
            chapterList.EndUpdate();

            if (chapterKeys.Count > 0)
            {
                chapterList.SelectedIndex = Math.Clamp(select, 0, chapterKeys.Count - 1);
                LoadChapter(chapterList.SelectedIndex);
            }
            else
            {
                lineList.Items.Clear();
            }

            UpdateChapterInfo();
        }

        private void LoadChapter(int index)
        {
            UpdateMusicInfo();
            UpdateSfxInfo();

            if (story == null || index < 0 || index >= chapterKeys.Count)
            {
                lineList.Items.Clear();
                return;
            }

            string chapter = chapterKeys[index];
            if (story[chapter] is not JsonArray array)
            {
                lineList.Items.Clear();
                return;
            }

            lineList.BeginUpdate();
            lineList.Items.Clear();
            for (int i = 0; i < array.Count; i++)
            {
                JsonNode? node = array[i];
                lineList.Items.Add($"{i + 1}. {StoryNode.Describe(node)}{SfxTag(chapter, StoryNode.GetText(node))}");
            }
            lineList.EndUpdate();

            lineList.AccessibleName = $"句子清單：{chapter}，共 {array.Count} 句";
            if (array.Count > 0)
            {
                lineList.SelectedIndex = 0;
            }

            UpdateLineInfo();
        }

        private void UpdateLineInfo()
        {
            string chapter = CurrentChapter;
            int count = CurrentArray?.Count ?? 0;
            int selected = lineList.SelectedIndex;
            lineInfo.Text = string.IsNullOrEmpty(chapter)
                ? "句子"
                : $"句子：{chapter}　共 {count} 句" + (selected >= 0 ? $"　目前第 {selected + 1} 句" : "");
        }

        private void UpdateChapterInfo()
        {
            chapterInfo.Text = dirty || musicDirty || sfxDirty ? "章節（＊尚未儲存）" : "章節";
        }

        /// <summary>B 鍵／按鈕：為目前章節挑配樂。句子直接從本章清單下拉，不用手打標記。</summary>
        private void EditMusic()
        {
            string chapter = CurrentChapter;
            if (string.IsNullOrEmpty(chapter))
            {
                Host.Announce("請先選一個章節。");
                return;
            }

            var lines = new List<string>();
            JsonArray? array = CurrentArray;
            if (array != null)
            {
                foreach (JsonNode? node in array)
                {
                    if (StoryNode.TryGetTeleport(node, out _))
                    {
                        continue;
                    }

                    string text = StoryNode.GetText(node);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        lines.Add(text);
                    }
                }
            }

            musicTable.TryGetValue(chapter, out StoryMusicCueData? existing);
            StoryMusicDialogResult? result = StoryMusicDialog.Edit(
                this, Host.Project, chapter, lines, existing?.Clone());

            if (result == null)
            {
                return;
            }

            if (result.Remove)
            {
                if (musicTable.Remove(chapter))
                {
                    musicDirty = true;
                    UpdateMusicInfo();
                    UpdateChapterInfo();
                    Host.Announce($"已移除「{chapter}」的配樂，記得按 Ctrl+S 儲存。");
                }
                return;
            }

            if (result.Cue == null)
            {
                return;
            }

            musicTable[chapter] = result.Cue;
            musicDirty = true;
            UpdateMusicInfo();
            UpdateChapterInfo();
            Host.Announce($"「{chapter}」的配樂：{result.Cue.Summary()}。記得按 Ctrl+S 儲存。");
        }

        private void UpdateMusicInfo()
        {
            string chapter = CurrentChapter;
            if (string.IsNullOrEmpty(chapter))
            {
                musicInfo.Text = "配樂：無（請先選章節）";
                musicInfo.AccessibleDescription = musicInfo.Text;
                return;
            }

            musicInfo.Text = musicTable.TryGetValue(chapter, out StoryMusicCueData? cue)
                ? "配樂：" + cue.Summary()
                : "配樂：無（按 B 設定）";
            musicInfo.AccessibleDescription = musicInfo.Text;
        }

        /// <summary>S 鍵／按鈕：為目前章節挑句子音效。音效用隨身碟概念——資料在 JSON，耳朵在 NVDA。</summary>
        private void EditSfx()
        {
            string chapter = CurrentChapter;
            if (string.IsNullOrEmpty(chapter))
            {
                Host.Announce("請先選一個章節。");
                return;
            }

            var lines = new List<string>();
            JsonArray? array = CurrentArray;
            if (array != null)
            {
                foreach (JsonNode? node in array)
                {
                    if (StoryNode.TryGetTeleport(node, out _))
                    {
                        continue;
                    }

                    string text = StoryNode.GetText(node);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        lines.Add(text);
                    }
                }
            }

            sfxTable.TryGetValue(chapter, out List<StorySfxCueData>? existing);
            StorySfxDialogResult? result = StorySfxDialog.Edit(
                this, Host.Project, chapter, lines, existing);

            if (result == null)
            {
                return;
            }

            if (result.RemoveAll || result.Cues == null || result.Cues.Count == 0)
            {
                if (sfxTable.Remove(chapter))
                {
                    sfxDirty = true;
                }

                UpdateSfxInfo();
                RefreshLines(lineList.SelectedIndex);
                UpdateChapterInfo();
                Host.Announce($"已清空「{chapter}」的音效，記得按 Ctrl+S 儲存。");
                return;
            }

            sfxTable[chapter] = result.Cues;
            sfxDirty = true;
            UpdateSfxInfo();
            RefreshLines(lineList.SelectedIndex);
            UpdateChapterInfo();
            Host.Announce($"「{chapter}」有 {result.Cues.Count} 筆音效。記得按 Ctrl+S 儲存。");
        }

        private void UpdateSfxInfo()
        {
            string chapter = CurrentChapter;
            if (string.IsNullOrEmpty(chapter))
            {
                sfxInfo.Text = "音效：無（請先選章節）";
                sfxInfo.AccessibleDescription = sfxInfo.Text;
                return;
            }

            if (!sfxTable.TryGetValue(chapter, out List<StorySfxCueData>? cues) || cues.Count == 0)
            {
                sfxInfo.Text = "音效：無（按 S 設定）";
            }
            else
            {
                sfxInfo.Text = $"音效：{cues.Count} 筆　" + string.Join("；", cues.Select(cue => cue.Summary()));
            }

            sfxInfo.AccessibleDescription = sfxInfo.Text;
        }

        /// <summary>句子清單後面掛的音效標記，讓盲友不用另開對話框就知道哪句會響。</summary>
        private string SfxTag(string chapter, string text)
        {
            if (!sfxTable.TryGetValue(chapter, out List<StorySfxCueData>? cues))
            {
                return "";
            }

            var names = new List<string>();
            foreach (StorySfxCueData cue in cues)
            {
                if (!string.IsNullOrWhiteSpace(cue.Line)
                    && text.IndexOf(cue.Line, StringComparison.Ordinal) >= 0)
                {
                    string name = string.IsNullOrWhiteSpace(cue.Sound)
                        ? "無音效"
                        : System.IO.Path.GetFileName(cue.Sound);
                    if (!names.Contains(name, StringComparer.Ordinal))
                    {
                        names.Add(name);
                    }
                }
            }

            return names.Count == 0 ? "" : "　[音效：" + string.Join("、", names) + "]";
        }

        private string CurrentChapter =>
            chapterList.SelectedIndex >= 0 && chapterList.SelectedIndex < chapterKeys.Count
                ? chapterKeys[chapterList.SelectedIndex]
                : "";

        private JsonArray? CurrentArray
        {
            get
            {
                if (story == null)
                {
                    return null;
                }

                string chapter = CurrentChapter;
                return !string.IsNullOrEmpty(chapter) && story[chapter] is JsonArray array ? array : null;
            }
        }

        private void OnLineKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.V)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                PasteLinesFromClipboard();
                return;
            }

            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                BeginEdit();
            }
            else if (e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                SpeakSelectedLine();
            }
            else if (e.KeyCode == Keys.Delete)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                DeleteLine();
            }
            else if (e.KeyCode == Keys.B)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                EditMusic();
            }
            else if (e.KeyCode == Keys.S)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                EditSfx();
            }
        }

        private void SpeakSelectedLine()
        {
            JsonArray? array = CurrentArray;
            int index = lineList.SelectedIndex;
            if (array == null || index < 0 || index >= array.Count)
            {
                return;
            }

            if (StoryNode.TryGetTeleport(array[index], out TeleportDef? teleport) && teleport != null)
            {
                Host.Announce($"傳送指令：{teleport.Map}，X {teleport.X}，Y {teleport.Y}。{teleport.Announcement}");
                return;
            }

            if (StoryNode.TryGetChoice(array[index], out JsonObject? choice) && choice != null)
            {
                string[] options = choice["options"] is JsonArray choiceOptions
                    ? choiceOptions.Select((option, optionIndex) =>
                        $"第 {optionIndex + 1} 個，{(option as JsonObject)?["text"]?.GetValue<string>() ?? "未填文字"}").ToArray()
                    : Array.Empty<string>();
                Host.Announce($"劇情選項：{choice["prompt"]?.GetValue<string>() ?? "未填問題"}。{string.Join("。", options)}");
                return;
            }

            Host.Announce(StoryNode.Describe(array[index]));
        }

        private void BeginEdit()
        {
            JsonArray? array = CurrentArray;
            int index = lineList.SelectedIndex;
            if (array == null || index < 0 || index >= array.Count)
            {
                Host.Announce("請先選一句。");
                return;
            }

            if (StoryNode.TryGetChoice(array[index], out JsonObject? choice) && choice != null)
            {
                JsonObject? editedChoice = StoryChoiceDialog.Edit(this, choice, CollectChoiceIds());
                if (editedChoice != null)
                {
                    array[index] = editedChoice;
                    MarkDirty();
                    RefreshLines(index);
                    Host.Announce("劇情選項已更新，記得按 Ctrl+S 儲存。");
                }
                return;
            }

            if (StoryNode.TryGetFlagCondition(array[index], out JsonObject? condition) && condition != null)
            {
                JsonObject? editedCondition = StoryConditionDialog.Edit(this, condition, CollectFlags());
                if (editedCondition != null)
                {
                    array[index] = editedCondition;
                    MarkDirty();
                    RefreshLines(index);
                    Host.Announce("旗標條件已更新，記得按 Ctrl+S 儲存。");
                }
                return;
            }

            if (StoryNode.TryGetTeleport(array[index], out TeleportDef? teleport) && teleport != null)
            {
                TeleportDef? edited = TeleportEditDialog.Edit(
                    this,
                    teleport,
                    MapNames(),
                    $"編輯第 {index + 1} 句的傳送指令");

                if (edited == null)
                {
                    return;
                }

                array[index] = new JsonObject { ["teleport"] = StoryNode.ToJson(edited) };
                MarkDirty();
                RefreshLines(index);
                Host.Announce("傳送指令已更新，記得按 Ctrl+S 儲存。");
                return;
            }

            editingIndex = index;
            editBox.Text = StoryNode.GetText(array[index]);
            editPanel.Visible = true;
            editBox.Focus();
            editBox.SelectAll();
        }

        private void ApplyEdit()
        {
            JsonArray? array = CurrentArray;
            if (array == null || editingIndex < 0 || editingIndex >= array.Count)
            {
                HideEditor();
                return;
            }

            array[editingIndex] = StoryNode.MakeTextNode(array[editingIndex], editBox.Text);
            MarkDirty();
            int index = editingIndex;
            HideEditor();
            RefreshLines(index);
            lineList.Focus();
        }

        private void CancelEdit()
        {
            HideEditor();
            lineList.Focus();
        }

        private void HideEditor()
        {
            editPanel.Visible = false;
            editingIndex = -1;
        }

        private void PasteLinesFromClipboard()
        {
            JsonArray? array = CurrentArray;
            if (story == null || array == null)
            {
                Host.Announce("請先選一個章節。");
                return;
            }

            string text;
            try
            {
                text = Clipboard.ContainsText() ? Clipboard.GetText() : string.Empty;
            }
            catch
            {
                Host.Announce("讀取剪貼簿失敗。");
                return;
            }

            if (string.IsNullOrEmpty(text))
            {
                Host.Announce("剪貼簿沒有文字。");
                return;
            }

            string normalized = text.Replace("\r\n", "\n").Replace("\r", "\n");
            string[] rawLines = normalized.Split('\n');
            var lines = new List<string>();
            foreach (string raw in rawLines)
            {
                string line = raw.TrimEnd();
                if (line.Length == 0)
                {
                    continue;
                }

                lines.Add(line);
            }

            if (lines.Count == 0)
            {
                Host.Announce("剪貼簿裡沒有可貼上的句子。");
                return;
            }

            int insertAt = lineList.SelectedIndex >= 0 ? lineList.SelectedIndex + 1 : array.Count;
            for (int i = 0; i < lines.Count; i++)
            {
                array.Insert(insertAt + i, JsonValue.Create(lines[i]));
            }

            MarkDirty();
            RefreshLines(insertAt + lines.Count - 1);
            Host.Announce($"已貼上 {lines.Count} 句，記得按 Ctrl+S 儲存。");
        }

        private void AddLine()
        {
            JsonArray? array = CurrentArray;
            if (array == null)
            {
                return;
            }

            int index = lineList.SelectedIndex >= 0 ? lineList.SelectedIndex + 1 : array.Count;
            array.Insert(index, JsonValue.Create(""));
            MarkDirty();
            RefreshLines(index);
            BeginEdit();
        }

        private void DeleteLine()
        {
            JsonArray? array = CurrentArray;
            int index = lineList.SelectedIndex;
            if (array == null || index < 0 || index >= array.Count)
            {
                return;
            }

            string preview = StoryNode.Describe(array[index], 30);
            if (!string.IsNullOrWhiteSpace(preview)
                && !Ui.Confirm(this, "刪除句子", $"確定刪除第 {index + 1} 句？\n\n{preview}"))
            {
                return;
            }

            array.RemoveAt(index);
            MarkDirty();
            RefreshLines(Math.Min(index, array.Count - 1));
            Host.Announce($"已刪除第 {index + 1} 句，記得按 Ctrl+S 儲存。");
        }

        private void MoveLine(int delta)
        {
            JsonArray? array = CurrentArray;
            int index = lineList.SelectedIndex;
            int target = index + delta;
            if (array == null || index < 0 || index >= array.Count || target < 0 || target >= array.Count)
            {
                return;
            }

            JsonNode? node = array[index]?.DeepClone();
            array.RemoveAt(index);
            array.Insert(target, node);
            MarkDirty();
            RefreshLines(target);
            Host.SetStatus($"第 {index + 1} 句已移到第 {target + 1} 句。");
        }

        private void InsertChoice()
        {
            JsonArray? array = CurrentArray;
            if (array == null)
            {
                return;
            }

            JsonObject? choice = StoryChoiceDialog.Edit(this, null, CollectChoiceIds());
            if (choice == null)
            {
                return;
            }

            int index = lineList.SelectedIndex >= 0 ? lineList.SelectedIndex + 1 : array.Count;
            array.Insert(index, choice);
            MarkDirty();
            RefreshLines(index);
            Host.Announce("已插入劇情選項。選項最多四個，記得按 Ctrl+S 儲存。");
        }

        private void InsertFlagCondition()
        {
            JsonArray? array = CurrentArray;
            if (array == null)
            {
                return;
            }

            JsonObject? condition = StoryConditionDialog.Edit(this, null, CollectFlags());
            if (condition == null)
            {
                return;
            }

            int index = lineList.SelectedIndex >= 0 ? lineList.SelectedIndex + 1 : array.Count;
            array.Insert(index, condition);
            MarkDirty();
            RefreshLines(index);
            Host.Announce("已插入旗標條件分支，記得 Ctrl+S 儲存。");
        }

        private List<string> CollectChoiceIds()
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CollectStoryMetadata(story, ids, null);
            return ids.ToList();
        }

        private List<string> CollectFlags()
        {
            var flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CollectStoryMetadata(story, null, flags);
            JsonObject? otherStory = sideStory
                ? Host.Project.LoadStory(out _)
                : Host.Project.LoadSideStory(out _);
            CollectStoryMetadata(otherStory, null, flags);
            return flags.OrderBy(flag => flag, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static void CollectStoryMetadata(JsonNode? node, HashSet<string>? choiceIds, HashSet<string>? flags)
        {
            if (node is JsonObject obj)
            {
                if (obj["choice"] is JsonObject choice)
                {
                    string id = choice["id"]?.GetValue<string>() ?? "";
                    if (id.Length > 0) choiceIds?.Add(id);
                    if (choice["options"] is JsonArray options)
                    {
                        foreach (JsonNode? optionNode in options)
                        {
                            if (optionNode is JsonObject option && option["setFlags"] is JsonArray setFlags)
                            {
                                foreach (JsonNode? flagNode in setFlags)
                                {
                                    string flag = flagNode?.GetValue<string>() ?? "";
                                    if (flag.Length > 0) flags?.Add(flag);
                                }
                            }
                        }
                    }
                }
                if (obj["ifFlag"] is JsonValue flagValue && flagValue.TryGetValue<string>(out string? flagName)
                    && !string.IsNullOrWhiteSpace(flagName))
                {
                    flags?.Add(flagName.Trim());
                }
                foreach (KeyValuePair<string, JsonNode?> pair in obj)
                {
                    CollectStoryMetadata(pair.Value, choiceIds, flags);
                }
            }
            else if (node is JsonArray array)
            {
                foreach (JsonNode? item in array)
                {
                    CollectStoryMetadata(item, choiceIds, flags);
                }
            }
        }

        private void InsertTeleport()
        {
            JsonArray? array = CurrentArray;
            if (array == null)
            {
                return;
            }

            TeleportDef? teleport = TeleportEditDialog.Edit(
                this,
                new TeleportDef { Map = MapNames().FirstOrDefault() ?? "", Announcement = "" },
                MapNames(),
                "插入傳送指令");

            if (teleport == null)
            {
                return;
            }

            array.Add(new JsonObject { ["teleport"] = StoryNode.ToJson(teleport) });
            MarkDirty();
            RefreshLines(array.Count - 1);
            Host.Announce("已插入傳送指令，記得按 Ctrl+S 儲存。");
        }

        private void AddChapter()
        {
            if (story == null)
            {
                return;
            }

            string? name = TextPromptDialog.Ask(this, "新增章節", "章節名稱（例如：第五段）");
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            name = name.Trim();
            if (story.ContainsKey(name))
            {
                Host.Announce("已經有同名章節了。");
                return;
            }

            story[name] = new JsonArray();
            MarkDirty();
            RefreshChapters(chapterKeys.Count);
            Host.Announce($"已新增章節「{name}」，記得按 Ctrl+S 儲存。");
        }

        private void RenameChapter()
        {
            if (story == null || chapterList.SelectedIndex < 0)
            {
                return;
            }

            string oldName = chapterKeys[chapterList.SelectedIndex];
            string? name = TextPromptDialog.Ask(this, "重新命名章節", "新的章節名稱", oldName);
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            name = name.Trim();
            if (name == oldName)
            {
                return;
            }

            if (story.ContainsKey(name))
            {
                Host.Announce("已經有同名章節了。");
                return;
            }

            var rebuilt = new JsonObject();
            foreach (KeyValuePair<string, JsonNode?> pair in story)
            {
                if (pair.Key == oldName)
                {
                    rebuilt[name] = pair.Value?.DeepClone();
                }
                else
                {
                    rebuilt[pair.Key] = pair.Value;
                }
            }

            int index = chapterList.SelectedIndex;
            story = rebuilt;

            // 配樂表跟著改名，不然新章節會靜音、舊章節留一筆孤兒設定。
            if (musicTable.Remove(oldName, out StoryMusicCueData? movedCue))
            {
                musicTable[name] = movedCue;
                musicDirty = true;
            }

            // 音效表也要跟著搬家，不然改完名字音效就集體失業。
            if (sfxTable.Remove(oldName, out List<StorySfxCueData>? movedSfx))
            {
                sfxTable[name] = movedSfx;
                sfxDirty = true;
            }

            MarkDirty();
            RefreshChapters(index);
            Host.Announce($"已把「{oldName}」改名為「{name}」。地圖事件若引用舊名稱要一起改；配樂與音效已跟著搬家。");
        }

        private void DeleteChapter()
        {
            if (story == null || chapterList.SelectedIndex < 0)
            {
                return;
            }

            string name = chapterKeys[chapterList.SelectedIndex];
            if (!Ui.Confirm(this, "刪除章節", $"確定刪除章節「{name}」？\n\n這會把整個章節的句子一起刪掉。"))
            {
                return;
            }

            int index = chapterList.SelectedIndex;
            story.Remove(name);
            if (musicTable.Remove(name))
            {
                musicDirty = true;
            }

            if (sfxTable.Remove(name))
            {
                sfxDirty = true;
            }

            MarkDirty();
            RefreshChapters(Math.Min(index, chapterKeys.Count - 1));
            Host.Announce($"已刪除章節「{name}」，它的配樂與音效設定也一併清掉，記得按 Ctrl+S 儲存。");
        }

        private void MarkDirty()
        {
            dirty = true;
            UpdateChapterInfo();
        }

        private void RefreshLines(int select)
        {
            JsonArray? array = CurrentArray;
            if (array == null)
            {
                return;
            }

            string chapter = CurrentChapter;
            lineList.BeginUpdate();
            lineList.Items.Clear();
            for (int i = 0; i < array.Count; i++)
            {
                JsonNode? node = array[i];
                lineList.Items.Add($"{i + 1}. {StoryNode.Describe(node)}{SfxTag(chapter, StoryNode.GetText(node))}");
            }
            lineList.EndUpdate();

            if (lineList.Items.Count > 0)
            {
                lineList.SelectedIndex = Math.Clamp(select, 0, lineList.Items.Count - 1);
            }

            UpdateLineInfo();
            UpdateChaptersCountOnly();
        }

        /// <summary>句子數量改變時，左邊章節清單的「（N 句）」也要跟著更新，但不要重設選取。</summary>
        private void UpdateChaptersCountOnly()
        {
            if (story == null)
            {
                return;
            }

            int selected = chapterList.SelectedIndex;
            for (int i = 0; i < chapterKeys.Count; i++)
            {
                int count = story[chapterKeys[i]] is JsonArray array ? array.Count : 0;
                chapterList.Items[i] = $"{chapterKeys[i]}（{count} 句）";
            }

            if (selected >= 0)
            {
                chapterList.SelectedIndex = selected;
            }
        }

        private List<string> MapNames()
        {
            MapFile? maps = Host.Project.LoadMaps(out _);
            return maps?.Maps.Select(map => map.Name).ToList() ?? new List<string>();
        }
    }
}
