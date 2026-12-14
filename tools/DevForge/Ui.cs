using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>開發工坊共用的 UI 小工具：字型、按鈕、提示對話框。</summary>
    internal static class Ui
    {
        public static readonly Font BaseFont = new Font("微軟正黑體", 11f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font TitleFont = new Font("微軟正黑體", 13f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font MonoFont = new Font("Consolas", 9.5f, FontStyle.Regular, GraphicsUnit.Point);

        public static Label Label(string text, int height = 26, bool bold = false)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Top,
                Height = height,
                Font = bold ? TitleFont : BaseFont,
                Padding = new Padding(8, 4, 8, 0),
                AutoEllipsis = true
            };
        }

        public static Label WrappedLabel(string text, int height = 46)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Top,
                Height = height,
                Font = BaseFont,
                Padding = new Padding(8, 4, 8, 0)
            };
        }

        public static Button Button(string text, string accessibleName, string description, EventHandler onClick)
        {
            var button = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(82, 32),
                Margin = new Padding(4),
                Font = BaseFont,
                AccessibleName = accessibleName,
                AccessibleDescription = description
            };
            button.Click += onClick;
            return button;
        }

        public static FlowLayoutPanel Row(DockStyle dock, params Control[] controls)
        {
            var panel = new FlowLayoutPanel
            {
                Dock = dock,
                Height = 46,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(4, 2, 4, 2),
                AutoScroll = true
            };
            panel.Controls.AddRange(controls);
            return panel;
        }

        /// <summary>
        /// WinForms 的 Dock 排版是「最後加入的先佔邊」。
        /// 這個 helper 讓你可以照畫面由上到下的順序傳入，結果就會由上到下排列。
        /// </summary>
        public static void AddTop(Control parent, params Control[] topToBottom)
        {
            for (int i = topToBottom.Length - 1; i >= 0; i--)
            {
                parent.Controls.Add(topToBottom[i]);
            }
        }

        public static ListBox ListBox(string accessibleName, string description)
        {
            return new ListBox
            {
                Dock = DockStyle.Fill,
                Font = BaseFont,
                IntegralHeight = false,
                AccessibleName = accessibleName,
                AccessibleDescription = description
            };
        }

        public static TextBox TextBox(string accessibleName, string description, bool multiline = false)
        {
            return new TextBox
            {
                Font = multiline ? MonoFont : BaseFont,
                Multiline = multiline,
                AccessibleName = accessibleName,
                AccessibleDescription = description
            };
        }

        public static void EnableActivateKey(ListBox list, Action activate)
        {
            list.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Enter)
                {
                    return;
                }

                e.Handled = true;
                e.SuppressKeyPress = true;
                activate();
            };
        }

        public static bool Confirm(IWin32Window owner, string title, string message)
        {
            return MessageBox.Show(owner, message, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)
                == DialogResult.Yes;
        }

        public static void Info(IWin32Window owner, string title, string message)
        {
            MessageBox.Show(owner, message, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    /// <summary>單行文字輸入的無障礙小對話框（新增章節、重新命名、提交訊息）。</summary>
    internal sealed class TextPromptDialog : Form
    {
        private readonly TextBox input;

        private TextPromptDialog(string title, string prompt, string initial)
        {
            Text = title;
            Font = Ui.BaseFont;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(520, 170);

            var label = new Label
            {
                Text = prompt,
                Location = new Point(16, 16),
                Size = new Size(488, 46),
                Font = Ui.BaseFont,
                AccessibleName = prompt
            };

            input = new TextBox
            {
                Text = initial,
                Location = new Point(16, 66),
                Size = new Size(488, 28),
                Font = Ui.BaseFont,
                AccessibleName = "輸入內容",
                AccessibleDescription = prompt
            };

            var ok = new Button
            {
                Text = "確定(&O)",
                DialogResult = DialogResult.OK,
                Location = new Point(330, 112),
                Size = new Size(82, 32),
                Font = Ui.BaseFont,
                AccessibleName = "確定"
            };

            var cancel = new Button
            {
                Text = "取消(&C)",
                DialogResult = DialogResult.Cancel,
                Location = new Point(422, 112),
                Size = new Size(82, 32),
                Font = Ui.BaseFont,
                AccessibleName = "取消"
            };

            Controls.Add(label);
            Controls.Add(input);
            Controls.Add(ok);
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
            ActiveControl = input;
            input.SelectAll();
        }

        public string Value => input.Text;

        public static string? Ask(IWin32Window owner, string title, string prompt, string initial = "")
        {
            using var dialog = new TextPromptDialog(title, prompt, initial);
            return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Value : null;
        }
    }

    /// <summary>選單、下拉、數字欄位的統一建造器。</summary>
    internal static class Fields
    {
        public static Label Text(string text, int x, int y, int width = 460)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, 24),
                Font = Ui.BaseFont
            };
        }

        public static TextBox Input(string accessibleName, int x, int y, int width = 460)
        {
            return new TextBox
            {
                Location = new Point(x, y + 24),
                Size = new Size(width, 28),
                Font = Ui.BaseFont,
                AccessibleName = accessibleName
            };
        }

        public static NumericUpDown Number(string accessibleName, int x, int y, int min, int max, int value)
        {
            return new NumericUpDown
            {
                Location = new Point(x, y + 24),
                Size = new Size(110, 28),
                Minimum = min,
                Maximum = max,
                Value = Math.Clamp(value, min, max),
                Font = Ui.BaseFont,
                AccessibleName = accessibleName
            };
        }

        public static ComboBox Combo(string accessibleName, int x, int y, int width = 220)
        {
            return new ComboBox
            {
                Location = new Point(x, y + 24),
                Size = new Size(width, 28),
                Font = Ui.BaseFont,
                DropDownStyle = ComboBoxStyle.DropDownList,
                AccessibleName = accessibleName
            };
        }
    }
}
