using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace AccessibleGridGame
{
    /// <summary>
    /// F1 選單最後一項「夥伴」畫面（UserControl）。
    /// 上下鍵切換夥伴，Enter 切換出戰／休息，R 重聽，Esc 回遊戲選單。
    /// 全鍵盤操作、單視窗 Visible + BringToFront 切換，所有播報走 ScreenReader.Speak。
    /// </summary>
    public class CompanionView : UserControl
    {
        private readonly ListBox lstCompanions;
        private readonly Label lblDetail;
        private readonly Label lblHint;
        private readonly List<CompanionDef> shown = new List<CompanionDef>();
        private readonly List<string> statusTexts = new List<string>();
        private bool suppressSpeak;

        public event Action? BackRequested;
        public event Action? ProgressChanged;

        public CompanionView()
        {
            BackColor = SystemColors.Control;

            Label title = new Label
            {
                Text = "夥伴",
                Font = new Font("微軟正黑體", 18, FontStyle.Bold),
                Location = new Point(30, 20),
                AutoSize = true,
                TabIndex = 0
            };
            Controls.Add(title);

            lstCompanions = new ListBox
            {
                AccessibleName = "夥伴清單",
                AccessibleDescription = "上下鍵選擇夥伴，Enter 切換出戰或休息，R 重聽詳細內容，Esc 返回遊戲選單。",
                Font = new Font("微軟正黑體", 12),
                Location = new Point(30, 65),
                Size = new Size(360, 320),
                TabIndex = 1
            };
            lstCompanions.SelectedIndexChanged += (_, _) => SpeakCurrent();
            lstCompanions.GotFocus += (_, _) => SpeakCurrent();
            Controls.Add(lstCompanions);

            lblDetail = new Label
            {
                AccessibleName = "夥伴詳細資訊",
                AccessibleDescription = "顯示目前選取夥伴的招募狀態、數值與招募提示",
                Font = new Font("微軟正黑體", 11),
                Location = new Point(410, 65),
                Size = new Size(560, 320),
                AutoSize = false,
                TabIndex = 2
            };
            Controls.Add(lblDetail);

            lblHint = new Label
            {
                Text = "上下鍵選擇夥伴，Enter 切換出戰／休息，R 重聽，Esc 返回遊戲選單。",
                Font = new Font("微軟正黑體", 10),
                Location = new Point(30, 400),
                Size = new Size(940, 40),
                TabIndex = 3
            };
            Controls.Add(lblHint);
        }

        public void Activate()
        {
            CompanionCatalog.Reload();
            suppressSpeak = true;
            RefreshList();
            if (Visible)
            {
                lstCompanions.Focus();
            }
            suppressSpeak = false;
            SpeakCurrent();
        }

        private void RefreshList()
        {
            shown.Clear();
            statusTexts.Clear();
            lstCompanions.BeginUpdate();
            lstCompanions.Items.Clear();

            foreach (CompanionDef def in CompanionCatalog.Companions)
            {
                shown.Add(def);
                string status = CompanionProgress.IsDeployed(def.Id)
                    ? "出戰中"
                    : CompanionProgress.IsRecruited(def.Id)
                        ? "休息中"
                        : "未招募";
                statusTexts.Add(status);
                lstCompanions.Items.Add($"{def.Name}（{status}）");
            }

            lstCompanions.EndUpdate();
            if (shown.Count == 0)
            {
                lblDetail.Text = "目前沒有夥伴資料。完成「夥伴招募」類別的支線任務即可招募夥伴，或到開發工坊的夥伴編輯器新增。";
                ScreenReader.Speak("夥伴。目前沒有夥伴資料。按 Esc 返回遊戲選單。", true);
                return;
            }

            lstCompanions.SelectedIndex = 0;
        }

        private void SpeakCurrent()
        {
            if (suppressSpeak || lstCompanions.SelectedIndex < 0 || lstCompanions.SelectedIndex >= shown.Count)
            {
                return;
            }

            CompanionDef def = shown[lstCompanions.SelectedIndex];
            string detail = BuildDetail(def, statusTexts[lstCompanions.SelectedIndex]);
            lblDetail.Text = detail;
            ScreenReader.Speak($"{def.Name}。{detail}", true);
        }

        private static string BuildDetail(CompanionDef def, string status)
        {
            var parts = new List<string> { $"狀態：{status}" };
            if (!string.IsNullOrWhiteSpace(def.Title))
            {
                parts.Add(def.Title.Trim());
            }
            if (!string.IsNullOrWhiteSpace(def.Description))
            {
                parts.Add(def.Description.Trim());
            }

            parts.Add($"最大 HP {def.MaxHp}，攻擊 {def.Attack}，防禦 {def.Defense}，速度 {def.Speed}，出手間隔 {def.AttackIntervalMs / 1000.0:0.0} 秒，招式{def.AttackName}。");

            if (status == "未招募")
            {
                if (!string.IsNullOrWhiteSpace(def.RecruitQuestId))
                {
                    parts.Add($"招募任務 ID：{def.RecruitQuestId}。請完成對應的夥伴招募支線。");
                }
                else
                {
                    parts.Add("請完成「夥伴招募」類別的支線任務來招募。");
                }
            }
            else
            {
                parts.Add(status == "出戰中" ? "戰鬥時會自動出戰幫忙。按 Enter 讓他休息。" : "按 Enter 讓他出戰。");
            }

            return string.Join("。", parts);
        }

        public bool HandleKey(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                UiSounds.Close();
                ScreenReader.Speak("返回遊戲選單。");
                BackRequested?.Invoke();
                return true;
            }

            if (shown.Count == 0)
            {
                return false;
            }

            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                int delta = e.KeyCode == Keys.Up ? -1 : 1;
                int index = Math.Max(0, lstCompanions.SelectedIndex);
                lstCompanions.SelectedIndex = (index + delta + shown.Count) % shown.Count;
                UiSounds.Choice();
                return true;
            }

            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                ToggleSelected();
                return true;
            }

            if (e.KeyCode == Keys.R)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                SpeakCurrent();
                return true;
            }

            return false;
        }

        private void ToggleSelected()
        {
            int index = lstCompanions.SelectedIndex;
            if (index < 0 || index >= shown.Count)
            {
                return;
            }

            CompanionDef def = shown[index];
            if (!CompanionProgress.IsRecruited(def.Id))
            {
                ScreenReader.Speak($"{def.Name}尚未招募，請先完成對應的夥伴招募支線任務。", true);
                return;
            }

            bool changed = CompanionProgress.ToggleDeployed(def.Id, out bool nowDeployed);
            if (!changed)
            {
                return;
            }

            UiSounds.Configure();
            string status = nowDeployed ? "出戰中" : "休息中";
            statusTexts[index] = status;
            lstCompanions.Items[index] = $"{def.Name}（{status}）";
            lblDetail.Text = BuildDetail(def, status);
            ProgressChanged?.Invoke();
            ScreenReader.Speak($"{def.Name}現在{status}。{BuildDetail(def, status)}", true);
        }
    }
}
