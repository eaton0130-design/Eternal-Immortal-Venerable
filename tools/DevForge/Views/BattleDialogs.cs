using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>敵人招式編輯對話框：一個敵人可以有很多招式，這裡編輯其中一招。</summary>
    internal sealed class EnemySkillEditDialog : Form
    {
        private readonly ForgeProject project;
        private readonly EnemySkillDef working;
        private readonly TextBox idBox;
        private readonly TextBox nameBox;
        private readonly ComboBox typeCombo;
        private readonly NumericUpDown damageBox;
        private readonly NumericUpDown manaBox;
        private readonly NumericUpDown cooldownBox;
        private readonly NumericUpDown rangeBox;
        private readonly NumericUpDown telegraphBox;
        private readonly TextBox messageBox;
        private readonly TextBox sfxBox;
        private readonly NumericUpDown volumeBox;

        private EnemySkillEditDialog(ForgeProject project, EnemySkillDef source, bool isNew)
        {
            this.project = project;
            working = source.Clone();
            Text = isNew ? "新增敵人招式" : "編輯敵人招式：" + working.Name;
            Font = Ui.BaseFont;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(620, 540);

            Controls.Add(Fields.Text("招式 ID（英文底線，例如 ice_bite）", 16, 10, 280));
            idBox = Fields.Input("招式 ID", 16, 34, 280);
            idBox.Text = working.Id;
            Controls.Add(idBox);

            Controls.Add(Fields.Text("招式名稱（NVDA 會念這個）", 312, 10, 280));
            nameBox = Fields.Input("招式名稱", 312, 34, 280);
            nameBox.Text = working.Name;
            Controls.Add(nameBox);

            Controls.Add(Fields.Text("招式類型", 16, 78, 220));
            typeCombo = Fields.Combo("招式類型", 16, 102, 220);
            typeCombo.Items.AddRange(new object[] { "melee", "ranged", "dash" });
            typeCombo.SelectedItem = string.IsNullOrWhiteSpace(working.Type) ? "melee" : working.Type;
            if (typeCombo.SelectedIndex < 0)
            {
                typeCombo.SelectedIndex = 0;
            }
            typeCombo.AccessibleDescription = "melee 近戰、ranged 遠程、dash 衝鋒";
            Controls.Add(typeCombo);

            Controls.Add(Fields.Text("傷害", 16, 146, 120));
            damageBox = Fields.Number("招式傷害", 16, 170, 0, 99999, working.Damage);
            Controls.Add(damageBox);

            Controls.Add(Fields.Text("消耗靈力", 152, 146, 120));
            manaBox = Fields.Number("招式消耗靈力", 152, 170, 0, 99999, working.ManaCost);
            Controls.Add(manaBox);

            Controls.Add(Fields.Text("冷卻（毫秒）", 288, 146, 150));
            cooldownBox = Fields.Number("招式冷卻毫秒", 288, 170, 0, 999999, working.CooldownMs);
            Controls.Add(cooldownBox);

            Controls.Add(Fields.Text("距離（格）", 454, 146, 120));
            rangeBox = Fields.Number("招式距離", 454, 170, 0, 99, working.Range);
            Controls.Add(rangeBox);

            Controls.Add(Fields.Text("前搖（毫秒，0 = 立即）", 16, 214, 260));
            telegraphBox = Fields.Number("招式前搖毫秒", 16, 238, 0, 999999, working.TelegraphMs);
            Controls.Add(telegraphBox);

            Controls.Add(Fields.Text("施放訊息（NVDA 會念）", 16, 286, 560));
            messageBox = Fields.Input("施放訊息", 16, 310, 560);
            messageBox.Text = working.Message;
            Controls.Add(messageBox);

            Controls.Add(Fields.Text("音效檔路徑（留空不播放）", 16, 358, 400));
            sfxBox = Fields.Input("招式音效檔", 16, 382, 400);
            sfxBox.Text = working.Sfx;
            Controls.Add(sfxBox);

            var browse = new Button
            {
                Text = "瀏覽…",
                Location = new Point(428, 404),
                Size = new Size(84, 28),
                Font = Ui.BaseFont,
                AccessibleName = "瀏覽招式音效檔"
            };
            browse.Click += (_, _) => BrowseSound();
            Controls.Add(browse);

            Controls.Add(Fields.Text("音量倍率（100 = 原音量）", 526, 358, 80));
            volumeBox = new NumericUpDown
            {
                Location = new Point(526, 404),
                Size = new Size(78, 28),
                Minimum = 0,
                Maximum = 500,
                Value = (decimal)Math.Clamp((working.SfxVolume ?? 1f) * 100f, 0f, 500f),
                Font = Ui.BaseFont,
                AccessibleName = "招式音量倍率"
            };
            Controls.Add(volumeBox);

            var ok = new Button
            {
                Text = "確定(&O)",
                Location = new Point(368, 474),
                Size = new Size(100, 34),
                Font = Ui.BaseFont,
                AccessibleName = "確定"
            };
            ok.Click += (_, _) => Confirm();

            var cancel = new Button
            {
                Text = "取消(&C)",
                DialogResult = DialogResult.Cancel,
                Location = new Point(480, 474),
                Size = new Size(100, 34),
                Font = Ui.BaseFont,
                AccessibleName = "取消"
            };

            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            ActiveControl = idBox;
        }

        public EnemySkillDef? Result { get; private set; }

        public static EnemySkillDef? Edit(IWin32Window owner, ForgeProject project, EnemySkillDef source, bool isNew)
        {
            using var dialog = new EnemySkillEditDialog(project, source, isNew);
            return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Result : null;
        }

        private void BrowseSound()
        {
            using var dialog = new OpenFileDialog
            {
                Title = "選擇招式音效",
                Filter = "音訊檔|*.wav;*.mp3;*.ogg|所有檔案|*.*",
                CheckFileExists = true,
                InitialDirectory = Directory.Exists(project.RootDirectory)
                    ? project.RootDirectory
                    : Environment.CurrentDirectory
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                string relative = Path.GetRelativePath(project.RootDirectory, dialog.FileName);
                sfxBox.Text = relative.StartsWith("..", StringComparison.Ordinal)
                    ? dialog.FileName
                    : relative.Replace('\\', '/');
            }
            catch
            {
                sfxBox.Text = dialog.FileName;
            }
        }

        private void Confirm()
        {
            if (string.IsNullOrWhiteSpace(idBox.Text))
            {
                Ui.Info(this, "缺少 ID", "招式一定要有 ID。");
                idBox.Focus();
                return;
            }
            if (string.IsNullOrWhiteSpace(nameBox.Text))
            {
                Ui.Info(this, "缺少名稱", "招式一定要有名稱，NVDA 才念得出來。");
                nameBox.Focus();
                return;
            }

            Result = new EnemySkillDef
            {
                Id = idBox.Text.Trim(),
                Name = nameBox.Text.Trim(),
                Type = typeCombo.SelectedItem?.ToString() ?? "melee",
                Damage = (int)damageBox.Value,
                ManaCost = (int)manaBox.Value,
                CooldownMs = (int)cooldownBox.Value,
                Range = (int)rangeBox.Value,
                TelegraphMs = (int)telegraphBox.Value,
                Message = messageBox.Text.Trim(),
                Sfx = sfxBox.Text.Trim(),
                SfxVolume = (float)volumeBox.Value / 100f,
                Extra = working.Extra
            };
            DialogResult = DialogResult.OK;
        }
    }

    /// <summary>夥伴招式編輯對話框；一名夥伴可以有很多招，每招各自傷害、距離、冷卻與音效。</summary>
    internal sealed class CompanionSkillEditDialog : Form
    {
        private readonly ForgeProject project;
        private readonly CompanionSkillDef working;
        private readonly TextBox idBox;
        private readonly TextBox nameBox;
        private readonly ComboBox typeCombo;
        private readonly NumericUpDown damageBox;
        private readonly NumericUpDown cooldownBox;
        private readonly NumericUpDown rangeBox;
        private readonly TextBox messageBox;
        private readonly TextBox sfxBox;
        private readonly NumericUpDown volumeBox;

        private CompanionSkillEditDialog(ForgeProject project, CompanionSkillDef source, bool isNew)
        {
            this.project = project;
            working = source.Clone();
            Text = isNew ? "新增夥伴招式" : "編輯夥伴招式：" + working.Name;
            Font = Ui.BaseFont;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(620, 470);

            Controls.Add(Fields.Text("招式 ID（英文底線，例：sword_qi）", 16, 10, 280));
            idBox = Fields.Input("招式 ID", 16, 34, 280);
            idBox.Text = working.Id;
            Controls.Add(idBox);

            Controls.Add(Fields.Text("招式名稱（NVDA 會念這個）", 312, 10, 280));
            nameBox = Fields.Input("招式名稱", 312, 34, 280);
            nameBox.Text = working.Name;
            Controls.Add(nameBox);

            Controls.Add(Fields.Text("招式類型", 16, 78, 220));
            typeCombo = Fields.Combo("招式類型", 16, 102, 220);
            typeCombo.Items.AddRange(new object[] { "melee", "ranged", "dash" });
            typeCombo.SelectedItem = string.IsNullOrWhiteSpace(working.Type) ? "melee" : working.Type;
            if (typeCombo.SelectedIndex < 0)
            {
                typeCombo.SelectedIndex = 0;
            }
            typeCombo.AccessibleDescription = "melee 近戰，ranged 遠程，dash 衝刺";
            Controls.Add(typeCombo);

            Controls.Add(Fields.Text("傷害", 16, 146, 120));
            damageBox = Fields.Number("招式傷害", 16, 170, 0, 99999, working.Damage);
            Controls.Add(damageBox);

            Controls.Add(Fields.Text("冷卻（毫秒）", 152, 146, 150));
            cooldownBox = Fields.Number("招式冷卻毫秒", 152, 170, 300, 999999, working.CooldownMs <= 0 ? 1600 : working.CooldownMs);
            Controls.Add(cooldownBox);

            Controls.Add(Fields.Text("距離（格）", 318, 146, 120));
            rangeBox = Fields.Number("招式距離", 318, 170, 1, 99, working.Range <= 0 ? 1 : working.Range);
            Controls.Add(rangeBox);

            Controls.Add(Fields.Text("釋放訊息（NVDA 會念；留空-auto 用「使出招式名」）", 16, 214, 560));
            messageBox = Fields.Input("釋放訊息", 16, 238, 560);
            messageBox.Text = working.Message;
            Controls.Add(messageBox);

            Controls.Add(Fields.Text("音效檔路徑（留空不播；例如 sounds/sword_qi.wav）", 16, 286, 400));
            sfxBox = Fields.Input("招式音效路徑", 16, 310, 400);
            sfxBox.Text = working.Sfx;
            Controls.Add(sfxBox);

            var browse = new Button
            {
                Text = "瀏覽…",
                Location = new Point(428, 332),
                Size = new Size(84, 28),
                Font = Ui.BaseFont,
                AccessibleName = "瀏覽招式音效"
            };
            browse.Click += (_, _) => BrowseSound();
            Controls.Add(browse);

            Controls.Add(Fields.Text("音量%", 526, 286, 80));
            volumeBox = new NumericUpDown
            {
                Location = new Point(526, 332),
                Size = new Size(78, 28),
                Minimum = 0,
                Maximum = 500,
                Value = (decimal)Math.Clamp((working.SfxVolume ?? 1f) * 100f, 0f, 500f),
                Font = Ui.BaseFont,
                AccessibleName = "招式音效音量百分比"
            };
            Controls.Add(volumeBox);

            var ok = new Button
            {
                Text = "確定(&O)",
                Location = new Point(368, 404),
                Size = new Size(100, 34),
                Font = Ui.BaseFont,
                AccessibleName = "確定"
            };
            ok.Click += (_, _) => Confirm();

            var cancel = new Button
            {
                Text = "取消(&C)",
                DialogResult = DialogResult.Cancel,
                Location = new Point(480, 404),
                Size = new Size(100, 34),
                Font = Ui.BaseFont,
                AccessibleName = "取消"
            };

            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            ActiveControl = idBox;
        }

        public CompanionSkillDef? Result { get; private set; }

        public static CompanionSkillDef? Edit(IWin32Window owner, ForgeProject project, CompanionSkillDef source, bool isNew)
        {
            using var dialog = new CompanionSkillEditDialog(project, source, isNew);
            return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Result : null;
        }

        private void BrowseSound()
        {
            using var dialog = new OpenFileDialog
            {
                Title = "選擇招式音效",
                Filter = "音效檔|*.wav;*.mp3;*.ogg|所有檔案|*.*",
                CheckFileExists = true,
                InitialDirectory = Directory.Exists(project.RootDirectory)
                    ? project.RootDirectory
                    : Environment.CurrentDirectory
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                string relative = Path.GetRelativePath(project.RootDirectory, dialog.FileName);
                sfxBox.Text = relative.StartsWith("..", StringComparison.Ordinal)
                    ? dialog.FileName
                    : relative.Replace('\\', '/');
            }
            catch
            {
                sfxBox.Text = dialog.FileName;
            }
        }

        private void Confirm()
        {
            if (string.IsNullOrWhiteSpace(idBox.Text))
            {
                Ui.Info(this, "缺少 ID", "招式一定要有 ID。");
                idBox.Focus();
                return;
            }
            if (string.IsNullOrWhiteSpace(nameBox.Text))
            {
                Ui.Info(this, "缺少名稱", "招式一定要有名稱，NVDA 才念得出來。");
                nameBox.Focus();
                return;
            }

            Result = new CompanionSkillDef
            {
                Id = idBox.Text.Trim(),
                Name = nameBox.Text.Trim(),
                Type = typeCombo.SelectedItem?.ToString() ?? "melee",
                Damage = (int)damageBox.Value,
                Range = (int)rangeBox.Value,
                CooldownMs = (int)cooldownBox.Value,
                Message = messageBox.Text.Trim(),
                Sfx = sfxBox.Text.Trim(),
                SfxVolume = (float)volumeBox.Value / 100f
            };
            DialogResult = DialogResult.OK;
        }
    }
}
