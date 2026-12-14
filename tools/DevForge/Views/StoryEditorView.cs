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

        private readonly List<string> chapterKeys = new List<string>();
        private JsonObject? story;
        private bool dirty;
        private int editingIndex = -1;

        public StoryEditorView(ForgeForm host) : base(host, "劇情編輯")
        {
            chapterInfo = Ui.Label("章節", 28, true);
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
            chapterButtons.Controls.Add(Ui.Button("新增章節", "新增章節", "在 story.json 新增一個章節", (_, _) => AddChapter()));
            chapterButtons.Controls.Add(Ui.Button("重新命名", "重新命名章節", "重新命名目前選取的章節", (_, _) => RenameChapter()));
            chapterButtons.Controls.Add(Ui.Button("刪除章節", "刪除章節", "刪除目前選取的章節（會先確認）", (_, _) => DeleteChapter()));

            var leftPanel = new Panel
            {
                Dock = DockStyle.Left,
                Width = 300,
                Padding = new Padding(6)
            };
            leftPanel.Controls.Add(chapterList);
            leftPanel.Controls.Add(chapterButtons);
            leftPanel.Controls.Add(chapterInfo);

            lineInfo = Ui.Label("句子", 28, true);
            lineList = Ui.ListBox("句子清單", "Enter 編輯，Space 朗讀，Delete 刪除");
            Ui.EnableActivateKey(chapterList, () => lineList.Focus());
            lineList.KeyDown += OnLineKeyDown;
            lineList.SelectedIndexChanged += (_, _) => UpdateLineInfo();

            var lineButtons = Ui.Row(
                DockStyle.Bottom,
                Ui.Button("編輯 (Enter)", "編輯句子", "編輯目前選取的句子", (_, _) => BeginEdit()),
                Ui.Button("新增句子", "新增句子", "在選取句子後面插入空句子", (_, _) => AddLine()),
                Ui.Button("刪除句子", "刪除句子", "刪除目前選取的句子", (_, _) => DeleteLine()),
                Ui.Button("上移", "上移句子", "把目前句子往前移", (_, _) => MoveLine(-1)),
                Ui.Button("下移", "下移句子", "把目前句子往後移", (_, _) => MoveLine(1)),
                Ui.Button("插入傳送", "插入傳送指令", "在章節最後插入一個傳送指令", (_, _) => InsertTeleport()));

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

        public override bool HasUnsavedChanges => dirty;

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
                Host.SetStatus($"劇情編輯：{chapterKeys.Count} 章。Ctrl+S 儲存。");
            }
        }

        public override void OnRefresh()
        {
            if (dirty && !Ui.Confirm(this, "重新載入", "目前有未儲存的變更，重新載入會放棄它們。要繼續嗎？"))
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

            if (!dirty)
            {
                Host.Announce("沒有需要儲存的變更。");
                return;
            }

            string? backup = Host.Project.Backup(Host.Project.StoryPath);
            if (!Host.Project.SaveStory(story, out string? error))
            {
                Host.Announce("儲存 story.json 失敗：" + error);
                return;
            }

            dirty = false;
            UpdateChapterInfo();
            Host.Announce($"劇情已儲存，共 {chapterKeys.Count} 章。" + (backup != null ? "舊檔已備份。" : ""));
        }

        private void LoadStory()
        {
            story = Host.Project.LoadStory(out string? error);
            if (story == null)
            {
                Host.Announce(error ?? "讀取 story.json 失敗。");
                return;
            }

            dirty = false;
            RefreshChapters(0);
            Host.SetStatus($"劇情已載入：{chapterKeys.Count} 章。Enter 編輯句子，Ctrl+S 儲存。");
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
                lineList.Items.Add($"{i + 1}. {StoryNode.Describe(array[i])}");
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
            chapterInfo.Text = dirty ? "章節（＊尚未儲存）" : "章節";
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

            Host.Announce(StoryNode.GetText(array[index]));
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
            MarkDirty();
            RefreshChapters(index);
            Host.Announce($"已把「{oldName}」改名為「{name}」。地圖事件若引用舊名稱要一起改。");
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
            MarkDirty();
            RefreshChapters(Math.Min(index, chapterKeys.Count - 1));
            Host.Announce($"已刪除章節「{name}」，記得按 Ctrl+S 儲存。");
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

            lineList.BeginUpdate();
            lineList.Items.Clear();
            for (int i = 0; i < array.Count; i++)
            {
                lineList.Items.Add($"{i + 1}. {StoryNode.Describe(array[i])}");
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
