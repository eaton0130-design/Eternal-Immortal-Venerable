using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>配樂對話框的結果：要存的新設定，或要求把這章從配樂表裡移除。</summary>
    internal sealed class StoryMusicDialogResult
    {
        public StoryMusicCueData? Cue { get; set; }
        public bool Remove { get; set; }
    }

    /// <summary>
    /// 幫單一章節挑背景音樂。起點／終點直接用「本章句子」下拉選，
    /// 不用研究者手打一字不差的文字——那是打字練習，不是開發工具。
    /// </summary>
    internal sealed class StoryMusicDialog : Form
    {
        private readonly ForgeProject project;
        private readonly TextBox musicBox;
        private readonly NumericUpDown volumeBox;
        private readonly CheckBox loopBox;
        private readonly ComboBox startCombo;
        private readonly ComboBox stopCombo;
        private readonly Label preview;

        private StoryMusicDialog(
            ForgeProject project,
            string chapter,
            IReadOnlyList<string> lines,
            StoryMusicCueData? existing)
        {
            this.project = project;

            Text = $"劇情配樂：{chapter}";
            Font = Ui.BaseFont;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(648, 560);

            Controls.Add(new Label
            {
                Text = "音樂檔路徑（留空 = 這章不播音樂）",
                Location = new Point(16, 10),
                Size = new Size(470, 24),
                Font = Ui.BaseFont
            });

            musicBox = new TextBox
            {
                Location = new Point(16, 36),
                Size = new Size(470, 28),
                Font = Ui.BaseFont,
                Text = existing?.Music ?? "music/opening.mp3",
                AccessibleName = "音樂檔路徑",
                AccessibleDescription = "相對於專案根目錄。留空代表這章不播放背景音樂"
            };
            Controls.Add(musicBox);

            var browse = new Button
            {
                Text = "瀏覽…",
                Location = new Point(494, 34),
                Size = new Size(138, 32),
                Font = Ui.BaseFont,
                AccessibleName = "瀏覽音樂檔",
                AccessibleDescription = "用檔案對話框挑選 mp3、wav 或 ogg，會自動轉成專案相對路徑"
            };
            browse.Click += (_, _) => BrowseMusic();
            Controls.Add(browse);

            Controls.Add(new Label
            {
                Text = "路徑相對於專案根目錄，例如 music/music_1.mp3；只寫檔名也可以。",
                Location = new Point(16, 68),
                Size = new Size(616, 22),
                Font = Ui.BaseFont,
                ForeColor = Color.DimGray
            });

            var range = new GroupBox
            {
                Text = "播放範圍",
                Location = new Point(12, 100),
                Size = new Size(620, 182),
                Font = Ui.BaseFont,
                AccessibleName = "播放範圍"
            };

            range.Controls.Add(new Label
            {
                Text = "從哪一句開始播（留空 = 從第一句）",
                Location = new Point(20, 24),
                Size = new Size(560, 24),
                Font = Ui.BaseFont
            });
            startCombo = MakeLineCombo(lines, "開始播的句子");
            startCombo.Location = new Point(20, 48);
            startCombo.Text = existing?.StartAt ?? "";
            range.Controls.Add(startCombo);

            range.Controls.Add(new Label
            {
                Text = "播到哪一句為止（留空 = 播到劇情結束）",
                Location = new Point(20, 94),
                Size = new Size(560, 24),
                Font = Ui.BaseFont
            });
            stopCombo = MakeLineCombo(lines, "停止播的句子");
            stopCombo.Location = new Point(20, 118);
            stopCombo.Text = existing?.StopAt ?? "";
            range.Controls.Add(stopCombo);

            range.Controls.Add(new Label
            {
                Text = "直接選句子就好；也可以自己輸入其中一小段文字當標記。",
                Location = new Point(20, 150),
                Size = new Size(560, 22),
                Font = Ui.BaseFont,
                ForeColor = Color.DimGray
            });
            Controls.Add(range);

            var audio = new GroupBox
            {
                Text = "音量與循環",
                Location = new Point(12, 292),
                Size = new Size(620, 120),
                Font = Ui.BaseFont,
                AccessibleName = "音量與循環"
            };

            audio.Controls.Add(new Label
            {
                Text = "音量（百分比，預設 20%）",
                Location = new Point(20, 24),
                Size = new Size(220, 24),
                Font = Ui.BaseFont
            });
            volumeBox = new NumericUpDown
            {
                Location = new Point(20, 50),
                Size = new Size(140, 30),
                Font = Ui.BaseFont,
                Minimum = 0,
                Maximum = 100,
                DecimalPlaces = 0,
                Value = existing?.Volume.HasValue == true
                    ? (decimal)Math.Clamp(existing.Volume.Value * 100f, 0f, 100f)
                    : 20m,
                AccessibleName = "音量百分比",
                AccessibleDescription = "0 到 100。預設 20，太大聲會蓋過 NVDA"
            };
            audio.Controls.Add(volumeBox);

            loopBox = new CheckBox
            {
                Location = new Point(200, 52),
                Size = new Size(390, 30),
                Font = Ui.BaseFont,
                Checked = existing?.Loop ?? true,
                Text = "循環播放（取消勾選 = 播完一次就安靜）",
                AccessibleName = "循環播放",
                AccessibleDescription = "勾選會一直重播；取消則播完一次就停"
            };
            audio.Controls.Add(loopBox);
            Controls.Add(audio);

            preview = new Label
            {
                Location = new Point(16, 424),
                Size = new Size(616, 64),
                Font = Ui.BaseFont,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(8),
                AccessibleName = "配樂設定預覽"
            };
            Controls.Add(preview);

            var remove = new Button
            {
                Text = "移除這章配樂",
                Location = new Point(16, 500),
                Size = new Size(140, 36),
                Font = Ui.BaseFont,
                AccessibleName = "移除這章配樂",
                AccessibleDescription = "從 story_music.json 刪掉這章，之後這段劇情不會播音樂"
            };
            remove.Click += (_, _) =>
            {
                Result = new StoryMusicDialogResult { Remove = true };
                DialogResult = DialogResult.OK;
            };
            Controls.Add(remove);

            var ok = new Button
            {
                Text = "確定(&O)",
                Location = new Point(374, 500),
                Size = new Size(120, 36),
                Font = Ui.BaseFont,
                AccessibleName = "確定",
                AccessibleDescription = "把這章的配樂設定交給劇情編輯器，記得還要按 Ctrl+S"
            };
            ok.Click += (_, _) => Confirm();
            Controls.Add(ok);

            var cancel = new Button
            {
                Text = "取消(&C)",
                DialogResult = DialogResult.Cancel,
                Location = new Point(506, 500),
                Size = new Size(126, 36),
                Font = Ui.BaseFont,
                AccessibleName = "取消"
            };
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
            ActiveControl = musicBox;

            musicBox.TextChanged += (_, _) => UpdatePreview();
            startCombo.TextChanged += (_, _) => UpdatePreview();
            stopCombo.TextChanged += (_, _) => UpdatePreview();
            volumeBox.ValueChanged += (_, _) => UpdatePreview();
            loopBox.CheckedChanged += (_, _) => UpdatePreview();
            UpdatePreview();
        }

        public StoryMusicDialogResult? Result { get; private set; }

        public static StoryMusicDialogResult? Edit(
            IWin32Window owner,
            ForgeProject project,
            string chapter,
            IReadOnlyList<string> lines,
            StoryMusicCueData? existing)
        {
            using var dialog = new StoryMusicDialog(project, chapter, lines, existing);
            return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Result : null;
        }

        private static ComboBox MakeLineCombo(IReadOnlyList<string> lines, string name)
        {
            var combo = new ComboBox
            {
                Size = new Size(560, 30),
                Font = Ui.BaseFont,
                DropDownStyle = ComboBoxStyle.DropDown,
                AccessibleName = name,
                AccessibleDescription = "可下拉選本章句子，也可以自己輸入一小段文字"
            };

            foreach (string line in lines)
            {
                combo.Items.Add(line);
            }

            return combo;
        }

        private void BrowseMusic()
        {
            using var dialog = new OpenFileDialog
            {
                Title = "選擇背景音樂",
                Filter = "音訊檔|*.mp3;*.wav;*.ogg|所有檔案|*.*",
                CheckFileExists = true,
                Multiselect = false,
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
                musicBox.Text = relative.StartsWith("..", StringComparison.Ordinal)
                    ? dialog.FileName
                    : relative.Replace('\\', '/');
            }
            catch
            {
                musicBox.Text = dialog.FileName;
            }
        }

        private void Confirm()
        {
            string? music = NullIfBlank(musicBox.Text);
            string? start = NullIfBlank(startCombo.Text);
            string? stop = NullIfBlank(stopCombo.Text);

            if (music != null)
            {
                string fullPath = project.ResolvePath(music);
                if (!File.Exists(fullPath)
                    && !Ui.Confirm(this, "音樂檔找不到", $"找不到檔案：{music}\n\n仍然要存這個路徑嗎？（之後補檔案也可以）"))
                {
                    musicBox.Focus();
                    return;
                }
            }

            if (start != null && !ContainsLine(start)
                && !Ui.Confirm(this, "開始標記找不到", $"這章找不到包含「{start}」的句子。仍然要存嗎？"))
            {
                startCombo.Focus();
                return;
            }

            if (stop != null && !ContainsLine(stop)
                && !Ui.Confirm(this, "停止標記找不到", $"這章找不到包含「{stop}」的句子。仍然要存嗎？"))
            {
                stopCombo.Focus();
                return;
            }

            var cue = new StoryMusicCueData
            {
                Music = music,
                Volume = (float)volumeBox.Value / 100f,
                Loop = loopBox.Checked,
                StartAt = start,
                StopAt = stop
            };

            Result = new StoryMusicDialogResult { Cue = cue };
            DialogResult = DialogResult.OK;
        }

        private bool ContainsLine(string marker)
        {
            return startCombo.Items.Cast<string>()
                .Any(line => line.IndexOf(marker, StringComparison.Ordinal) >= 0);
        }

        private void UpdatePreview()
        {
            var cue = new StoryMusicCueData
            {
                Music = NullIfBlank(musicBox.Text),
                Volume = (float)volumeBox.Value / 100f,
                Loop = loopBox.Checked,
                StartAt = NullIfBlank(startCombo.Text),
                StopAt = NullIfBlank(stopCombo.Text)
            };
            preview.Text = cue.Summary();
            preview.AccessibleName = "配樂設定預覽：" + preview.Text;
        }

        private static string? NullIfBlank(string text)
        {
            string trimmed = text.Trim().Replace('\\', '/');
            return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
        }
    }
}
