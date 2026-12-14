using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>
    /// 語音工坊：左邊列出還沒配音的句子，右邊列出已綁定的配音。
    /// Enter/Space 播放、可綁定或解除綁定，缺少檔案的會標出來。
    /// </summary>
    public sealed class VoiceView : ForgeView
    {
        private readonly Label summary;
        private readonly ListBox candidateList;
        private readonly ListBox voicedList;
        private readonly List<(string Chapter, int Index, string Text)> candidates = new List<(string, int, string)>();
        private readonly List<(string Chapter, int Index, string Voice, string Text)> voiced = new List<(string, int, string, string)>();

        private JsonObject? story;
        private bool dirty;
        private SoundPlayer? player;

        public VoiceView(ForgeForm host) : base(host, "語音工坊")
        {
            summary = Ui.Label("", 30);

            FlowLayoutPanel row = Ui.Row(
                DockStyle.Top,
                Ui.Button("重新掃描 (F2)", "重新掃描配音", "重新讀取 story.json 與配音檔", (_, _) => OnRefresh()),
                Ui.Button("播放 / 朗讀", "播放配音", "已配音的句子播放音檔；未配音的句子用 NVDA 朗讀", (_, _) => PlayOrSpeak()),
                Ui.Button("綁定配音", "綁定配音", "把選取的未配音句子綁定到一個配音檔", (_, _) => BindVoice()),
                Ui.Button("解除綁定", "解除綁定", "移除選取句子的配音", (_, _) => UnbindVoice()),
                Ui.Button("開啟語音資料夾", "開啟語音資料夾", "用檔案總管開啟 sounds\\voice", (_, _) => Host.OpenFolder(Host.Project.VoiceDirectory)));

            candidateList = Ui.ListBox("尚未配音的句子", "Enter 或 Space 試聽文字，選好後按「綁定配音」");
            candidateList.KeyDown += (_, e) => HandleListKey(e, false);
            candidateList.DoubleClick += (_, _) => PlayOrSpeak();

            voicedList = Ui.ListBox("已綁定配音的句子", "Enter 或 Space 播放配音，按「解除綁定」可移除");
            voicedList.KeyDown += (_, e) => HandleListKey(e, true);
            voicedList.DoubleClick += (_, _) => PlayOrSpeak();

            var candidatePanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 300,
                Padding = new Padding(6)
            };
            candidatePanel.Controls.Add(candidateList);
            candidatePanel.Controls.Add(Ui.Label("尚未配音的句子（選一句後按「綁定配音」）", 28, true));

            var voicedPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(6)
            };
            voicedPanel.Controls.Add(voicedList);
            voicedPanel.Controls.Add(Ui.Label("已綁定配音（Enter 播放，缺少檔案的會標示）", 28, true));

            Controls.Add(voicedPanel);
            Controls.Add(candidatePanel);
            Ui.AddTop(this, summary, row);
        }

        public override bool HasUnsavedChanges => dirty;

        public override void FocusFirst()
        {
            candidateList.Focus();
        }

        public override void OnActivate()
        {
            if (story == null)
            {
                LoadStory();
            }
            else
            {
                Host.SetStatus($"語音工坊：綁定 {voiced.Count} 句" + (dirty ? "，有未儲存的變更。" : "。"));
            }
        }

        public override void OnRefresh()
        {
            if (dirty && !Ui.Confirm(this, "重新掃描", "目前有未儲存的配音變更，重新掃描會放棄它們。要繼續嗎？"))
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
            Host.Announce("配音綁定已儲存。" + (backup != null ? "舊檔已備份。" : ""));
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
            BuildLists(-1, -1);
            Host.SetStatus($"語音工坊：綁定 {voiced.Count} 句，缺少檔案 {MissingCount()} 個。");
        }

        private void BuildLists(int candidateSelect, int voicedSelect)
        {
            if (story == null)
            {
                return;
            }

            candidates.Clear();
            voiced.Clear();

            foreach (KeyValuePair<string, JsonNode?> pair in story)
            {
                if (pair.Value is not JsonArray array)
                {
                    continue;
                }

                for (int i = 0; i < array.Count; i++)
                {
                    string text = StoryNode.GetText(array[i]);
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        continue;
                    }

                    string? voice = StoryNode.GetVoice(array[i]);
                    if (string.IsNullOrWhiteSpace(voice))
                    {
                        candidates.Add((pair.Key, i, text));
                    }
                    else
                    {
                        voiced.Add((pair.Key, i, voice!, text));
                    }
                }
            }

            candidateList.BeginUpdate();
            candidateList.Items.Clear();
            foreach ((string chapter, int index, string text) in candidates)
            {
                candidateList.Items.Add($"{chapter} 第 {index + 1} 句：{Trim(text, 46)}");
            }
            candidateList.EndUpdate();

            voicedList.BeginUpdate();
            voicedList.Items.Clear();
            foreach ((string _, int index, string voice, string text) in voiced)
            {
                bool exists = File.Exists(Host.Project.ResolvePath(voice));
                string flag = exists ? "" : "（檔案缺少）";
                voicedList.Items.Add($"{Path.GetFileName(voice)}{flag}　第 {index + 1} 句：{Trim(text, 40)}");
            }
            voicedList.EndUpdate();

            if (candidateSelect >= 0 && candidates.Count > 0)
            {
                candidateList.SelectedIndex = Math.Clamp(candidateSelect, 0, candidates.Count - 1);
            }

            if (voicedSelect >= 0 && voiced.Count > 0)
            {
                voicedList.SelectedIndex = Math.Clamp(voicedSelect, 0, voiced.Count - 1);
            }

            summary.Text = $"配音綁定 {voiced.Count} 句，缺少檔案 {MissingCount()} 個；尚未配音 {candidates.Count} 句。";
        }

        private int MissingCount()
        {
            return voiced.Count(item => !File.Exists(Host.Project.ResolvePath(item.Voice)));
        }

        private void HandleListKey(KeyEventArgs e, bool fromVoiced)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                PlayOrSpeak();
            }
            else if (e.KeyCode == Keys.Delete && fromVoiced)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                UnbindVoice();
            }
        }

        private void PlayOrSpeak()
        {
            if (voicedList.Focused || (voicedList.SelectedIndex >= 0 && !candidateList.Focused))
            {
                PlayVoiced();
                return;
            }

            int index = candidateList.SelectedIndex;
            if (index < 0 || index >= candidates.Count)
            {
                Host.Announce("請先選一句。");
                return;
            }

            Host.Announce(candidates[index].Text);
        }

        private void PlayVoiced()
        {
            int index = voicedList.SelectedIndex;
            if (index < 0 || index >= voiced.Count)
            {
                Host.Announce("請先選一句已配音的句子。");
                return;
            }

            string voice = voiced[index].Voice;
            string fullPath = Host.Project.ResolvePath(voice);
            if (!File.Exists(fullPath))
            {
                Host.Announce("檔案不存在：" + voice);
                return;
            }

            if (!string.Equals(Path.GetExtension(fullPath), ".wav", StringComparison.OrdinalIgnoreCase))
            {
                Host.Announce("目前只支援播放 wav 配音檔。");
                return;
            }

            try
            {
                StopPlayer();
                player = new SoundPlayer(fullPath);
                player.Play();
                Host.SetStatus("播放：" + Path.GetFileName(fullPath));
            }
            catch (Exception ex)
            {
                Host.Announce("播放失敗：" + ex.Message);
            }
        }

        private void BindVoice()
        {
            if (story == null)
            {
                return;
            }

            int index = candidateList.SelectedIndex;
            if (index < 0 || index >= candidates.Count)
            {
                Host.Announce("請先在「尚未配音」清單選一句。");
                return;
            }

            (string chapter, int lineIndex, string text) = candidates[index];
            string? path = TextPromptDialog.Ask(
                this,
                "綁定配音",
                "配音檔路徑（相對於專案根目錄，例如 sounds\\voice\\01_8.wav）",
                SuggestName());

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            path = path.Trim().Replace('\\', '/');
            if (story[chapter] is not JsonArray array || lineIndex >= array.Count)
            {
                Host.Announce("找不到原本的句子，請按 F2 重新掃描。");
                return;
            }

            array[lineIndex] = new JsonObject
            {
                ["text"] = text,
                ["voice"] = path
            };

            dirty = true;
            int voicedIndex = voiced.Count;
            BuildLists(-1, -1);
            Host.Announce($"第 {lineIndex + 1} 句已綁定到 {Path.GetFileName(path)}。記得按 Ctrl+S 儲存。");

            if (voicedIndex >= 0 && voicedList.Items.Count > 0)
            {
                voicedList.SelectedIndex = Math.Min(voicedIndex, voicedList.Items.Count - 1);
            }
        }

        private void UnbindVoice()
        {
            if (story == null)
            {
                return;
            }

            int index = voicedList.SelectedIndex;
            if (index < 0 || index >= voiced.Count)
            {
                Host.Announce("請先在「已綁定配音」清單選一句。");
                return;
            }

            (string chapter, int lineIndex, string voice, string text) = voiced[index];
            if (story[chapter] is not JsonArray array || lineIndex >= array.Count)
            {
                Host.Announce("找不到原本的句子，請按 F2 重新掃描。");
                return;
            }

            if (!Ui.Confirm(this, "解除綁定", $"確定移除第 {lineIndex + 1} 句的配音 {Path.GetFileName(voice)}？"))
            {
                return;
            }

            array[lineIndex] = JsonValue.Create(text);
            dirty = true;
            BuildLists(-1, Math.Max(0, index - 1));
            Host.Announce($"已移除第 {lineIndex + 1} 句的配音。記得按 Ctrl+S 儲存。");
        }

        private string SuggestName()
        {
            int max = 0;
            foreach ((string _, int _, string voice, string _) in voiced)
            {
                string name = Path.GetFileNameWithoutExtension(voice);
                Match match = Regex.Match(name, @"^01_(\d+)$");
                if (match.Success && int.TryParse(match.Groups[1].Value, out int number))
                {
                    max = Math.Max(max, number);
                }
            }

            return $"sounds/voice/01_{max + 1}.wav";
        }

        private static string Trim(string text, int max)
        {
            return text.Length <= max ? text : text.Substring(0, max) + "…";
        }

        private void StopPlayer()
        {
            try
            {
                player?.Stop();
                player?.Dispose();
            }
            catch
            {
                // 播放器關不掉也不影響。
            }
            finally
            {
                player = null;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                StopPlayer();
            }

            base.Dispose(disposing);
        }
    }
}
