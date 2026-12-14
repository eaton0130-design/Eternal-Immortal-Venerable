using System;
using System.Drawing;
using System.Windows.Forms;

namespace AccessibleGridGame
{
    /// <summary>
    /// 裝備畫面：上下鍵選已穿戴裝備，Enter 卸下，Esc 返回遊戲選單。
    /// </summary>
    public class EquipmentView : UserControl
    {
        private readonly Label lblTitle;
        private readonly Label lblDetail;
        private readonly ListBox listItems;
        private readonly Label lblHint;

        public event Action? BackRequested;
        public event Action? Changed;

        public EquipmentView()
        {
            this.BackColor = SystemColors.Control;

            lblTitle = new Label();
            lblTitle.Text = "裝備";
            lblTitle.Font = new Font("微軟正黑體", 18, FontStyle.Bold);
            lblTitle.Location = new Point(30, 20);
            lblTitle.AutoSize = true;
            lblTitle.TabIndex = 0;

            listItems = new ListBox();
            listItems.Location = new Point(30, 65);
            listItems.Size = new Size(220, 140);
            listItems.Font = new Font("微軟正黑體", 12);
            listItems.TabIndex = 1;
            listItems.AccessibleName = "已穿戴裝備清單";
            listItems.AccessibleDescription = "用上下鍵選擇裝備，Enter 卸下";
            listItems.SelectedIndexChanged += (_, _) => AnnounceCurrent();

            lblDetail = new Label();
            lblDetail.Location = new Point(270, 65);
            lblDetail.Size = new Size(250, 140);
            lblDetail.Font = new Font("微軟正黑體", 11);
            lblDetail.Text = "";
            lblDetail.AccessibleName = "裝備說明";

            lblHint = new Label();
            lblHint.Text = "操作提示：上下鍵選擇裝備，Enter 卸下，Esc 返回遊戲選單";
            lblHint.Location = new Point(30, 220);
            lblHint.AutoSize = true;
            lblHint.Font = new Font("微軟正黑體", 10);
            lblHint.ForeColor = Color.DimGray;

            this.Controls.Add(lblTitle);
            this.Controls.Add(listItems);
            this.Controls.Add(lblDetail);
            this.Controls.Add(lblHint);
        }

        public void Activate()
        {
            RefreshList();
            listItems.Focus();
            AnnounceCurrent();
        }

        public void HandleKey(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                UiSounds.Close();
                ScreenReader.Speak("返回遊戲選單。");
                BackRequested?.Invoke();
                return;
            }

            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                UnequipSelected();
            }
        }

        private void RefreshList()
        {
            listItems.BeginUpdate();
            listItems.Items.Clear();

            var equipped = PlayerInventory.GetEquipped();
            if (equipped == null)
            {
                listItems.Items.Add("（目前沒有穿戴裝備）");
                listItems.SelectedIndex = 0;
                listItems.EndUpdate();
                lblDetail.Text = "目前沒有穿戴任何裝備。";
                return;
            }

            listItems.Items.Add(equipped.Name);
            listItems.SelectedIndex = 0;
            listItems.EndUpdate();
            lblDetail.Text = $"{equipped.Name}。{equipped.Description}。按 Enter 卸下。";
        }

        private void AnnounceCurrent()
        {
            var equipped = PlayerInventory.GetEquipped();
            if (equipped == null)
            {
                string msg = "目前沒有穿戴裝備。";
                lblDetail.Text = msg;
                ScreenReader.Speak(msg);
                return;
            }

            string msg2 = $"{equipped.Name}。{equipped.Description}。按 Enter 卸下。";
            lblDetail.Text = msg2;
            ScreenReader.Speak(msg2);
        }

        private void UnequipSelected()
        {
            var equipped = PlayerInventory.GetEquipped();
            if (equipped == null)
            {
                UiSounds.Choice();
                ScreenReader.Speak("目前沒有穿戴裝備。");
                return;
            }

            string name = equipped.Name;
            PlayerInventory.Unequip();
            UiSounds.Configure();
            RefreshList();
            ScreenReader.Speak($"已卸下{name}。");
            Changed?.Invoke();
        }
    }
}
