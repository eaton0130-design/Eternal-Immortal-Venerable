using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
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
            ClientSize = new Size(520, 330);

            Controls.Add(Fields.Text("目標地圖", 16, 10, 460));
            mapCombo = Fields.Combo("目標地圖", 16, 34, 320);
            mapCombo.Items.AddRange(mapNames.Cast<object>().ToArray());
            if (!string.IsNullOrWhiteSpace(working.Map))
            {
                mapCombo.SelectedItem = working.Map;
            }
            if (mapCombo.SelectedIndex < 0 && mapCombo.Items.Count > 0)
            {
                mapCombo.SelectedIndex = 0;
            }

            Controls.Add(Fields.Text("目標 X 座標", 16, 80));
            xBox = Fields.Number("目標 X 座標", 16, 104, 0, 999, working.X);
            Controls.Add(xBox);

            Controls.Add(Fields.Text("目標 Y 座標", 140, 80));
            yBox = Fields.Number("目標 Y 座標", 140, 104, 0, 999, working.Y);
            Controls.Add(yBox);

            Controls.Add(Fields.Text("傳送後的提示訊息", 16, 150, 460));
            announcementBox = Fields.Input("傳送後的提示訊息", 16, 174, 476);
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
                Location = new Point(398, 250),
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

    /// <summary>地圖事件編輯：章節、提示、自動觸發、訊息、獎勵、傳送。</summary>
    internal sealed class EventEditDialog : Form
    {
        private readonly ComboBox chapterCombo;
        private readonly TextBox hintBox;
        private readonly CheckBox autoCheck;
        private readonly TextBox messageBox;
        private readonly TextBox playedMessageBox;
        private readonly TextBox itemBox;
        private readonly CheckBox bagCheck;
        private readonly CheckBox equipCheck;
        private readonly Label teleportLabel;
        private readonly Label playedTeleportLabel;
        private readonly IReadOnlyList<string> mapNames;
        private readonly EventDef working;

        private EventEditDialog(EventDef source, IReadOnlyList<string> chapters, IReadOnlyList<string> mapNames, string title)
        {
            working = source.Clone();
            this.mapNames = mapNames;

            Text = title;
            Font = Ui.BaseFont;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(566, 610);

            // 基本
            var basic = new GroupBox
            {
                Text = "基本設定",
                Location = new Point(12, 8),
                Size = new Size(528, 218),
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

            autoCheck = new CheckBox
            {
                Text = "自動觸發（走過去就播，不用按 Enter）",
                Location = new Point(16, 82),
                AutoSize = true,
                Font = Ui.BaseFont,
                Checked = working.AutoTrigger,
                AccessibleName = "自動觸發"
            };
            basic.Controls.Add(autoCheck);

            basic.Controls.Add(Fields.Text("對話訊息（只說話、不播章節）", 16, 110, 480));
            messageBox = Fields.Input("對話訊息", 16, 132, 484);
            messageBox.Text = working.Message ?? "";
            basic.Controls.Add(messageBox);

            basic.Controls.Add(Fields.Text("章節播完後的訊息（例如「桌上已經空了」）", 16, 166, 480));
            playedMessageBox = Fields.Input("章節播完後的訊息", 16, 188, 484);
            playedMessageBox.Text = working.PlayedMessage ?? "";
            basic.Controls.Add(playedMessageBox);

            // 獎勵
            var reward = new GroupBox
            {
                Text = "獎勵與解鎖",
                Location = new Point(12, 234),
                Size = new Size(528, 102),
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

            // 傳送
            var teleport = new GroupBox
            {
                Text = "傳送",
                Location = new Point(12, 344),
                Size = new Size(528, 166),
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
            EventDef source,
            IReadOnlyList<string> chapters,
            IReadOnlyList<string> mapNames)
        {
            string title = source.Chapter == null && source.Message == null
                ? $"新增事件（X {source.X}，Y {source.Y}）"
                : $"編輯事件（X {source.X}，Y {source.Y}）";

            using var dialog = new EventEditDialog(source, chapters, mapNames, title);
            return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Result : null;
        }

        private void UpdateTeleportLabels()
        {
            teleportLabel.Text = working.Teleport == null
                ? "互動後傳送：未設定"
                : "互動後傳送：" + working.Teleport;
            playedTeleportLabel.Text = working.PlayedTeleport == null
                ? "章節播畢後傳送：未設定"
                : "章節播畢後傳送：" + working.PlayedTeleport;
        }

        private void Confirm()
        {
            working.Chapter = chapterCombo.SelectedIndex <= 0 ? null : chapterCombo.SelectedItem?.ToString();
            working.Hint = EmptyToNull(hintBox.Text);
            working.AutoTrigger = autoCheck.Checked;
            working.Message = EmptyToNull(messageBox.Text);
            working.PlayedMessage = EmptyToNull(playedMessageBox.Text);
            working.GiveItem = EmptyToNull(itemBox.Text);
            working.UnlockBag = bagCheck.Checked;
            working.UnlockEquipment = equipCheck.Checked;
            Result = working;
            DialogResult = DialogResult.OK;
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
}
