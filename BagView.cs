using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace AccessibleGridGame
{
    /// <summary>
    /// 背包畫面：上下鍵選物品，Enter 裝備，Esc 返回遊戲選單。
    /// </summary>
    public class BagView : UserControl
    {
        private readonly Label lblTitle;
        private readonly Label lblDetail;
        private readonly ListBox listItems;
        private readonly Label lblHint;

        public event Action? BackRequested;
        public event Action? Changed;

        public BagView()
        {
            this.BackColor = SystemColors.Control;

            lblTitle = new Label();
            lblTitle.Text = "背包";
            lblTitle.Font = new Font("微軟正黑體", 18, FontStyle.Bold);
            lblTitle.Location = new Point(30, 20);
            lblTitle.AutoSize = true;
            lblTitle.TabIndex = 0;

            listItems = new ListBox();
            listItems.Location = new Point(30, 65);
            listItems.Size = new Size(220, 140);
            listItems.Font = new Font("微軟正黑體", 12);
            listItems.TabIndex = 1;
            listItems.AccessibleName = "背包物品清單";
            listItems.AccessibleDescription = "用上下鍵選擇物品，Enter 執行操作";
            listItems.SelectedIndexChanged += (_, _) => AnnounceCurrent();

            lblDetail = new Label();
            lblDetail.Location = new Point(270, 65);
            lblDetail.Size = new Size(250, 140);
            lblDetail.Font = new Font("微軟正黑體", 11);
            lblDetail.Text = "";
            lblDetail.AccessibleName = "物品說明";

            lblHint = new Label();
            lblHint.Text = "操作提示：上下鍵選擇物品，Enter 裝備，Esc 返回遊戲選單";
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
                EquipSelected();
            }
        }

        private void RefreshList()
        {
            listItems.BeginUpdate();
            listItems.Items.Clear();

            var items = PlayerInventory.Items;
            if (items.Count == 0)
            {
                listItems.Items.Add("（背包是空的）");
                listItems.SelectedIndex = 0;
                listItems.EndUpdate();
                lblDetail.Text = "背包裡沒有物品。";
                return;
            }

            foreach (var item in items)
            {
                string suffix = PlayerInventory.IsEquipped(item.Id) ? "（已裝備）" : "";
                listItems.Items.Add(item.Name + suffix);
            }

            listItems.SelectedIndex = 0;
            listItems.EndUpdate();
        }

        private ItemDef? SelectedItem()
        {
            var items = PlayerInventory.Items;
            int index = listItems.SelectedIndex;
            if (index < 0 || index >= items.Count)
            {
                return null;
            }

            return items[index];
        }

        private void AnnounceCurrent()
        {
            var item = SelectedItem();
            if (item == null)
            {
                string msg = "背包是空的。";
                lblDetail.Text = msg;
                ScreenReader.Speak(msg);
                return;
            }

            string equipped = PlayerInventory.IsEquipped(item.Id) ? "，已裝備" : "";
            string msg2 = $"{item.Name}{equipped}。{item.Description}。按 Enter 裝備。";
            lblDetail.Text = msg2;
            ScreenReader.Speak(msg2);
        }

        private void EquipSelected()
        {
            var item = SelectedItem();
            if (item == null)
            {
                UiSounds.Choice();
                ScreenReader.Speak("背包是空的，沒有可以操作的物品。");
                return;
            }

            if (!item.CanEquip)
            {
                UiSounds.Choice();
                ScreenReader.Speak($"{item.Name}無法裝備。");
                return;
            }

            if (PlayerInventory.IsEquipped(item.Id))
            {
                UiSounds.Choice();
                ScreenReader.Speak($"{item.Name}已經裝備中了。");
                return;
            }

            PlayerInventory.Equip(item.Id);
            UiSounds.Configure();
            RefreshListPreserveSelection(item.Id);
            ScreenReader.Speak($"已裝備{item.Name}。");
            Changed?.Invoke();
        }

        private void RefreshListPreserveSelection(string id)
        {
            var items = PlayerInventory.Items;
            listItems.BeginUpdate();
            listItems.Items.Clear();
            int selected = 0;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                string suffix = PlayerInventory.IsEquipped(item.Id) ? "（已裝備）" : "";
                listItems.Items.Add(item.Name + suffix);
                if (item.Id == id)
                {
                    selected = i;
                }
            }
            if (items.Count > 0)
            {
                listItems.SelectedIndex = Math.Max(0, Math.Min(selected, items.Count - 1));
            }
            listItems.EndUpdate();

            var current = SelectedItem();
            if (current != null)
            {
                string equipped = PlayerInventory.IsEquipped(current.Id) ? "，已裝備" : "";
                lblDetail.Text = $"{current.Name}{equipped}。{current.Description}。按 Enter 裝備。";
            }
        }
    }
}
