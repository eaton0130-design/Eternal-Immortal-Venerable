using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace AccessibleGridGame
{
    /// <summary>
    /// 任務畫面（F1 選單 -> 任務）。讀 quests.json，進度由已播章節推算，
    /// 不另開視窗、不改存檔格式；Esc 返回遊戲選單。
    /// </summary>
    public class QuestView : UserControl
    {
        private readonly ListBox lstQuests;
        private readonly Label lblDetail;
        private readonly Label lblHint;
        private readonly List<QuestDef> shownQuests = new List<QuestDef>();
        private readonly List<string> statusTexts = new List<string>();

        public event Action? BackRequested;

        public QuestView()
        {
            this.BackColor = SystemColors.Control;

            Label lblTitle = new Label
            {
                Text = "任務",
                Font = new Font("微軟正黑體", 18, FontStyle.Bold),
                Location = new Point(30, 20),
                AutoSize = true,
                TabIndex = 0
            };
            this.Controls.Add(lblTitle);

            lstQuests = new ListBox
            {
                AccessibleName = "任務清單",
                AccessibleDescription = "上下鍵選擇主線或支線任務，Enter 或 R 重聽詳細內容。Esc 返回遊戲選單。",
                Font = new Font("微軟正黑體", 12, FontStyle.Regular),
                Location = new Point(30, 65),
                Size = new Size(360, 320),
                TabIndex = 1
            };
            lstQuests.SelectedIndexChanged += LstQuests_SelectedIndexChanged;
            lstQuests.GotFocus += (_, _) => SpeakCurrent();
            this.Controls.Add(lstQuests);

            lblDetail = new Label
            {
                AccessibleName = "任務詳細資訊",
                AccessibleDescription = "顯示目前選取任務的狀態、目標、步驟與提示",
                Font = new Font("微軟正黑體", 11, FontStyle.Regular),
                Location = new Point(410, 65),
                Size = new Size(560, 320),
                AutoSize = false,
                TabIndex = 2
            };
            this.Controls.Add(lblDetail);

            lblHint = new Label
            {
                Text = "上下鍵選擇任務，Enter／R 重聽詳細內容，Esc 返回遊戲選單。",
                Font = new Font("微軟正黑體", 10, FontStyle.Regular),
                Location = new Point(30, 400),
                Size = new Size(940, 40),
                TabIndex = 3
            };
            this.Controls.Add(lblHint);
        }

        public void Activate()
        {
            RefreshList();
            if (this.Visible)
            {
                lstQuests.Focus();
            }
        }

        private void RefreshList()
        {
            HashSet<string> played = new HashSet<string>(
                StoryView.PlayedChapterNames.Where(name => !string.IsNullOrWhiteSpace(name)),
                StringComparer.Ordinal);

            QuestCatalogFile catalog = QuestCatalog.Load();
            shownQuests.Clear();
            statusTexts.Clear();

            lstQuests.BeginUpdate();
            lstQuests.Items.Clear();

            AppendQuests(catalog.Main, "主線", played);
            AppendQuests(catalog.Side, "支線", played);

            lstQuests.EndUpdate();

            if (shownQuests.Count == 0)
            {
                lblDetail.Text = "目前沒有可查看的任務資料。";
                ScreenReader.Speak("任務。目前沒有可查看的任務資料。按 Esc 返回遊戲選單。", true);
                return;
            }

            lstQuests.SelectedIndex = 0;
        }

        private void AppendQuests(List<QuestDef>? quests, string typeName, HashSet<string> played)
        {
            if (quests == null)
            {
                return;
            }

            foreach (QuestDef quest in quests)
            {
                string status = QuestStatus(quest, played);
                shownQuests.Add(quest);
                statusTexts.Add(status);
                lstQuests.Items.Add($"{typeName}：{quest.Title}（{status}）");
            }
        }

        private static string QuestStatus(QuestDef quest, HashSet<string> played)
        {
            if (!string.IsNullOrWhiteSpace(quest.CompleteAfterChapter)
                && played.Contains(quest.CompleteAfterChapter))
            {
                return "已完成";
            }

            if (string.IsNullOrWhiteSpace(quest.StartAfterChapter)
                || played.Contains(quest.StartAfterChapter))
            {
                return "進行中";
            }

            return "未開始";
        }

        private void LstQuests_SelectedIndexChanged(object? sender, EventArgs e)
        {
            SpeakCurrent();
        }

        private void SpeakCurrent()
        {
            if (lstQuests.SelectedIndex < 0 || lstQuests.SelectedIndex >= shownQuests.Count)
            {
                return;
            }

            QuestDef quest = shownQuests[lstQuests.SelectedIndex];
            string detail = BuildDetail(quest, statusTexts[lstQuests.SelectedIndex]);
            lblDetail.Text = detail;
            ScreenReader.Speak($"{quest.Title}。{detail}", true);
        }

        private static string BuildDetail(QuestDef quest, string status)
        {
            var parts = new List<string> { $"狀態：{status}" };

            if (!string.IsNullOrWhiteSpace(quest.Description))
            {
                parts.Add(quest.Description.Trim());
            }

            if (quest.Steps != null && quest.Steps.Count > 0)
            {
                IEnumerable<string> steps = quest.Steps
                    .Where(step => !string.IsNullOrWhiteSpace(step))
                    .Select((step, index) => $"第{index + 1}步，{step.Trim()}");
                string joined = string.Join("，", steps);
                if (joined.Length > 0)
                {
                    parts.Add("步驟：" + joined);
                }
            }

            if (!string.IsNullOrWhiteSpace(quest.Hint))
            {
                parts.Add("提示：" + quest.Hint.Trim());
            }

            if (!string.IsNullOrWhiteSpace(quest.StartAfterChapter))
            {
                parts.Add($"開始於：{quest.StartAfterChapter}");
            }

            if (!string.IsNullOrWhiteSpace(quest.CompleteAfterChapter))
            {
                parts.Add($"完成於：{quest.CompleteAfterChapter}");
            }

            return string.Join("。", parts);
        }

        public bool HandleKey(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                BackRequested?.Invoke();
                return true;
            }

            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.R)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                SpeakCurrent();
                return true;
            }

            return false;
        }
    }
}
