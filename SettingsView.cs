using System;
using System.Drawing;
using System.Windows.Forms;

namespace AccessibleGridGame
{
    /// <summary>
    /// 設定畫面（UserControl）：目前提供配音開關，之後可繼續往下擴充。
    /// 上下鍵選擇、Enter 切換、Esc 回主選單；不另開視窗。
    /// </summary>
    public class SettingsView : UserControl
    {
        private readonly Button btnVoice;
        private readonly Button btnBack;
        private readonly Button[] buttons;
        private int focusedIndex;

        /// <summary>玩家按 Esc 或選擇「返回主選單」時通知主 Form。</summary>
        public event Action? BackRequested;

        public SettingsView()
        {
            this.BackColor = SystemColors.Control;

            Label lblTitle = new Label();
            lblTitle.Text = "設定";
            lblTitle.Font = new Font("微軟正黑體", 18, FontStyle.Bold);
            lblTitle.Location = new Point(30, 20);
            lblTitle.AutoSize = true;
            lblTitle.TabIndex = 0;

            btnVoice = new Button();
            btnVoice.Location = new Point(80, 80);
            btnVoice.Size = new Size(200, 44);
            btnVoice.Font = new Font("微軟正黑體", 12);
            btnVoice.TabIndex = 1;
            btnVoice.GotFocus += (_, _) =>
            {
                focusedIndex = 0;
                ScreenReader.Speak($"{btnVoice.AccessibleName}。{btnVoice.AccessibleDescription}");
            };
            btnVoice.Click += (_, _) => ToggleVoice();

            btnBack = new Button();
            btnBack.Text = "返回主選單(&B)";
            btnBack.Location = new Point(80, 140);
            btnBack.Size = new Size(200, 44);
            btnBack.Font = new Font("微軟正黑體", 12);
            btnBack.TabIndex = 2;
            btnBack.AccessibleName = "返回主選單";
            btnBack.AccessibleDescription = "按下 Enter 回到主選單，按 Esc 也可以返回";
            btnBack.GotFocus += (_, _) =>
            {
                focusedIndex = 1;
                ScreenReader.Speak($"{btnBack.AccessibleName}。{btnBack.AccessibleDescription}");
            };
            btnBack.Click += (_, _) =>
            {
                UiSounds.Configure();
                BackRequested?.Invoke();
            };

            Label lblHint = new Label();
            lblHint.Text = "操作提示：上下方向鍵選擇，Enter 切換或返回，Esc 返回主選單";
            lblHint.Location = new Point(30, 210);
            lblHint.AutoSize = true;
            lblHint.Font = new Font("微軟正黑體", 10);
            lblHint.ForeColor = Color.DimGray;
            lblHint.AccessibleName = "設定操作提示";
            lblHint.AccessibleDescription = lblHint.Text;

            buttons = new[] { btnVoice, btnBack };

            this.Controls.Add(lblTitle);
            this.Controls.Add(btnVoice);
            this.Controls.Add(btnBack);
            this.Controls.Add(lblHint);

            UpdateVoiceButton();
        }

        /// <summary>由主 Form 切換到本畫面後呼叫：把焦點放回配音選項並朗讀目前狀態。</summary>
        public void Activate()
        {
            focusedIndex = 0;
            btnVoice.Focus();
        }

        /// <summary>由唯一的 Form 統一轉送鍵盤事件。</summary>
        public void HandleKey(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;

                int delta = e.KeyCode == Keys.Up ? -1 : 1;
                focusedIndex = (focusedIndex + delta + buttons.Length) % buttons.Length;
                buttons[focusedIndex].Focus();
                UiSounds.Choice();
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                UiSounds.Close();
                ScreenReader.Speak("返回主選單。");
                BackRequested?.Invoke();
            }
            // Enter 留給按鈕自己觸發 Click，跟其他選單一致。
        }

        /// <summary>切換配音開關：立即生效並存檔，再用 NVDA 播報目前狀態。</summary>
        private void ToggleVoice()
        {
            bool enabled = !GameSettings.VoiceEnabled;
            GameSettings.VoiceEnabled = enabled;
            UiSounds.Configure();
            UpdateVoiceButton();

            ScreenReader.Speak(enabled
                ? "配音已開啟。劇情會優先播放角色配音。"
                : "配音已關閉。劇情將只使用 NVDA 朗讀。");
        }

        /// <summary>按鈕文字與無障礙說明跟著目前設定更新，NVDA 才不會報錯狀態。</summary>
        private void UpdateVoiceButton()
        {
            if (GameSettings.VoiceEnabled)
            {
                btnVoice.Text = "配音：開啟(&V)";
                btnVoice.AccessibleName = "配音，目前開啟";
                btnVoice.AccessibleDescription = "按下 Enter 關閉配音，劇情改為只使用 NVDA 朗讀";
            }
            else
            {
                btnVoice.Text = "配音：關閉(&V)";
                btnVoice.AccessibleName = "配音，目前關閉";
                btnVoice.AccessibleDescription = "按下 Enter 開啟配音，劇情優先播放角色配音";
            }
        }
    }
}
