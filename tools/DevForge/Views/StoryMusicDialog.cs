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
    /// 幫單一章節挑背景 music。主曲和附加多音軌各自有開始／結束句與音量，
    /// 句子用下拉選，不逼研究者手打一字不差——那是打字練習，不是開發工具。
    /// </summary>
    internal sealed class StoryMusicDialog : Form
    {
        private readonly ForgeProject project;
        private readonly IReadOnlyList<string> lines;
        private readonly TextBox musicBox;
        private readonly NumericUpDown volumeBox;
        private readonly CheckBox loopBox;
        private readonly ComboBox startCombo;
        private readonly ComboBox stopCombo;
        private readonly ListBox layersList;
        private readonly Button addLayerButton;
        private readonly Button editLayerButton;
        private readonly Button removeLayerButton;
        private readonly Label preview;
        private List<StoryMusicCueData> layers = new List<StoryMusicCueData>();

        private StoryMusicDialog(
            ForgeProject project,
            string chapter,
            IReadOnlyList<string> lines,
            StoryMusicCueData? existing)
        {
            this.project = project;
            this.lines = lines;
            layers = existing?.Layers.Select(layer => layer.Clone()).ToList()
                ?? new List<StoryMusicCueData>();

            Text = $"劇情配樂：{chapter}";
            Font = Ui.BaseFont;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(648, 670);

            Controls.Add(new Label
            {
                Text = "主配樂路徑（留空 = 這章不播主曲，但仍可疊加附加音軌）",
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
                AccessibleName = "主配樂路徑",
                AccessibleDescription = "相對於專案 root。留空代表這章不播放主配樂"
            };
            Controls.Add(musicBox);

            var browse = new Button
            {
                Text = "瀏覽…",
                Location = new Point(494, 34),
                Size = new Size(138, 32),
                Font = Ui.BaseFont,
                AccessibleName = "瀏覽主配樂檔",
                AccessibleDescription = "用檔案對話框挑選 mp3、wav 或 ogg，會自動轉成專案相對路徑"
            };
            browse.Click += (_, _) => BrowseMusic(this, project, musicBox, "選擇主配樂");
            Controls.Add(browse);

            Controls.Add(new Label
            {
                Text = "路徑相對於專案 root，例如 music/music_1.mp3；只寫檔名也可以。",
                Location = new Point(16, 68),
                Size = new Size(616, 22),
                Font = Ui.BaseFont,
                ForeColor = Color.DimGray
            });

            var range = new GroupBox
            {
                Text = "主配樂播放範圍",
                Location = new Point(12, 100),
                Size = new Size(620, 182),
                Font = Ui.BaseFont,
                AccessibleName = "主配樂播放範圍"
            };

            range.Controls.Add(new Label
            {
                Text = "從哪一句開始播（留空 = 從第一句）",
                Location = new Point(20, 24),
                Size = new Size(560, 24),
                Font = Ui.BaseFont
            });
            startCombo = MakeLineCombo(lines, "主配樂開始播的句子");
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
            stopCombo = MakeLineCombo(lines, "主配樂停止播的句子");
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
                Text = "主配樂音量與循環",
                Location = new Point(12, 292),
                Size = new Size(620, 120),
                Font = Ui.BaseFont,
                AccessibleName = "主配樂音量與循環"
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
                AccessibleName = "主配樂音量百分比",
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
                AccessibleName = "主配樂循環播放",
                AccessibleDescription = "勾選會一直重播；取消則播完一次就停"
            };
            audio.Controls.Add(loopBox);
            Controls.Add(audio);

            var layerGroup = new GroupBox
            {
                Text = "疊加音軌（環境音、砍殺聲、第二旋律，可和主曲同時響）",
                Location = new Point(12, 422),
                Size = new Size(620, 150),
                Font = Ui.BaseFont,
                AccessibleName = "疊加音軌"
            };
            layersList = new ListBox
            {
                Location = new Point(20, 24),
                Size = new Size(400, 116),
                Font = Ui.BaseFont,
                AccessibleName = "疊加音軌清單",
                AccessibleDescription = "用新增、編輯、刪除按鈕管理疊加音軌"
            };
            layersList.SelectedIndexChanged += (_, _) => UpdateLayerButtons();
            layerGroup.Controls.Add(layersList);

            addLayerButton = new Button
            {
                Text = "新增(&A)",
                Location = new Point(430, 26),
                Size = new Size(172, 30),
                Font = Ui.BaseFont,
                AccessibleName = "新增疊加音軌",
                AccessibleDescription = "新增一條可和主曲同時播放的附加音軌"
            };
            addLayerButton.Click += (_, _) => AddLayer();
            layerGroup.Controls.Add(addLayerButton);

            editLayerButton = new Button
            {
                Text = "編輯(&E)",
                Location = new Point(430, 64),
                Size = new Size(172, 30),
                Font = Ui.BaseFont,
                AccessibleName = "編輯疊加音軌",
                AccessibleDescription = "編輯選中的附加音軌之路徑、音量、範圍與循環"
            };
            editLayerButton.Click += (_, _) => EditLayer();
            layerGroup.Controls.Add(editLayerButton);

            removeLayerButton = new Button
            {
                Text = "刪除(&D)",
                Location = new Point(430, 102),
                Size = new Size(172, 30),
                Font = Ui.BaseFont,
                AccessibleName = "刪除疊加音軌",
                AccessibleDescription = "移除選中的附加音軌"
            };
            removeLayerButton.Click += (_, _) => RemoveLayer();
            layerGroup.Controls.Add(removeLayerButton);
            Controls.Add(layerGroup);

            preview = new Label
            {
                Location = new Point(16, 580),
                Size = new Size(616, 48),
                Font = Ui.BaseFont,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(8),
                AccessibleName = "配樂設定預覽"
            };
            Controls.Add(preview);

            var remove = new Button
            {
                Text = "移除這章配樂",
                Location = new Point(16, 634),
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
                Location = new Point(374, 634),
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
                Location = new Point(506, 634),
                Size = new Size(126, 36),
                Font = Ui.BaseFont,
                AccessibleName = "取消"
            };
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
            ActiveControl = musicBox;

            RefreshLayersList();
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

        private static void BrowseMusic(IWin32Window owner, ForgeProject project, TextBox target, string title)
        {
            using var dialog = new OpenFileDialog
            {
                Title = title,
                Filter = "音訊檔|*.mp3;*.wav;*.ogg|所有檔案|*.*",
                CheckFileExists = true,
                Multiselect = false,
                InitialDirectory = Directory.Exists(project.RootDirectory)
                    ? project.RootDirectory
                    : Environment.CurrentDirectory
            };

            if (dialog.ShowDialog(owner) != DialogResult.OK)
            {
                return;
            }

            try
            {
                string relative = Path.GetRelativePath(project.RootDirectory, dialog.FileName);
                target.Text = relative.StartsWith("..", StringComparison.Ordinal)
                    ? dialog.FileName
                    : relative.Replace('\\', '/');
            }
            catch
            {
                target.Text = dialog.FileName;
            }
        }

        private void AddLayer()
        {
            StoryMusicDialogResult? result = MusicLayerDialog.Edit(this, project, lines, null);
            if (result?.Cue == null)
            {
                return;
            }

            layers.Add(result.Cue);
            RefreshLayersList();
        }

        private void EditLayer()
        {
            int index = layersList.SelectedIndex;
            if (index < 0 || index >= layers.Count)
            {
                return;
            }

            StoryMusicDialogResult? result = MusicLayerDialog.Edit(this, project, lines, layers[index]);
            if (result?.Cue == null)
            {
                return;
            }

            layers[index] = result.Cue;
            RefreshLayersList();
        }

        private void RemoveLayer()
        {
            int index = layersList.SelectedIndex;
            if (index < 0 || index >= layers.Count)
            {
                return;
            }

            layers.RemoveAt(index);
            RefreshLayersList();
        }

        private void RefreshLayersList()
        {
            layersList.Items.Clear();
            foreach (StoryMusicCueData layer in layers)
            {
                layersList.Items.Add(layer.Summary());
            }

            if (layers.Count > 0)
            {
                layersList.SelectedIndex = 0;
            }

            UpdateLayerButtons();
            UpdatePreview();
        }

        private void UpdateLayerButtons()
        {
            bool selected = layersList.SelectedIndex >= 0;
            editLayerButton.Enabled = selected;
            removeLayerButton.Enabled = selected;
        }

        private void Confirm()
        {
            string? music = NullIfBlank(musicBox.Text);
            string? start = NullIfBlank(startCombo.Text);
            string? stop = NullIfBlank(stopCombo.Text);

            if (!ValidateCue(music, start, stop, "主配樂", musicBox, startCombo, stopCombo))
            {
                return;
            }

            var cue = new StoryMusicCueData
            {
                Music = music,
                Volume = (float)volumeBox.Value / 100f,
                Loop = loopBox.Checked,
                StartAt = start,
                StopAt = stop,
                Layers = layers.Select(layer => layer.Clone()).ToList()
            };

            Result = new StoryMusicDialogResult { Cue = cue };
            DialogResult = DialogResult.OK;
        }

        private bool ValidateCue(
            string? music,
            string? start,
            string? stop,
            string label,
            TextBox musicTarget,
            ComboBox startTarget,
            ComboBox stopTarget)
        {
            if (music != null)
            {
                string fullPath = project.ResolvePath(music);
                if (!File.Exists(fullPath)
                    && !Ui.Confirm(this, $"{label}檔找不到", $"找不到檔案：{music}\n\n仍然要存這個路徑嗎？（之後補檔案也可以）"))
                {
                    musicTarget.Focus();
                    return false;
                }
            }

            if (start != null && !ContainsLine(start)
                && !Ui.Confirm(this, $"{label}開始標記找不到", $"這章找不到包含「{start}」的句子。仍然要存嗎？"))
            {
                startTarget.Focus();
                return false;
            }

            if (stop != null && !ContainsLine(stop)
                && !Ui.Confirm(this, $"{label}停止標記找不到", $"這章找不到包含「{stop}」的句子。仍然要存嗎？"))
            {
                stopTarget.Focus();
                return false;
            }

            return true;
        }

        private bool ContainsLine(string marker)
        {
            return lines.Any(line => line.IndexOf(marker, StringComparison.Ordinal) >= 0);
        }

        private void UpdatePreview()
        {
            var cue = CurrentCue();
            string[] portions = { cue.Summary(), cue.LayersSummary() };
            preview.Text = string.Join(Environment.NewLine, portions);
            preview.AccessibleName = "配樂設定預覽：" + cue.Summary() + "；" + cue.LayersSummary();
        }

        private StoryMusicCueData CurrentCue()
        {
            return new StoryMusicCueData
            {
                Music = NullIfBlank(musicBox.Text),
                Volume = (float)volumeBox.Value / 100f,
                Loop = loopBox.Checked,
                StartAt = NullIfBlank(startCombo.Text),
                StopAt = NullIfBlank(stopCombo.Text),
                Layers = layers
            };
        }

        private static string? NullIfBlank(string text)
        {
            string trimmed = text.Trim().Replace('\\', '/');
            return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
        }

        /// <summary>疊加音軌的小對話框：路徑、範圍、音量三件事，不玩交響樂譜。</summary>
        private sealed class MusicLayerDialog : Form
        {
            private readonly ForgeProject project;
            private readonly IReadOnlyList<string> lines;
            private readonly TextBox musicBox;
            private readonly NumericUpDown volumeBox;
            private readonly CheckBox loopBox;
            private readonly ComboBox startCombo;
            private readonly ComboBox stopCombo;

            private MusicLayerDialog(
                ForgeProject project,
                IReadOnlyList<string> lines,
                StoryMusicCueData? existing)
            {
                this.project = project;
                this.lines = lines;

                Text = existing == null ? "新增疊加音軌" : "編輯疊加音軌";
                Font = Ui.BaseFont;
                StartPosition = FormStartPosition.CenterParent;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MinimizeBox = false;
                MaximizeBox = false;
                ShowInTaskbar = false;
                ClientSize = new Size(620, 470);

                Controls.Add(new Label
                {
                    Text = "音軌路徑（例如 sounds/battle.ogg、music/ambient.mp3）",
                    Location = new Point(16, 10),
                    Size = new Size(460, 24),
                    Font = Ui.BaseFont
                });

                musicBox = new TextBox
                {
                    Location = new Point(16, 36),
                    Size = new Size(460, 28),
                    Font = Ui.BaseFont,
                    Text = existing?.Music ?? "",
                    AccessibleName = "疊加音軌路徑",
                    AccessibleDescription = "相對於專案 root，這條音軌會和主配樂同時播"
                };
                Controls.Add(musicBox);

                var browse = new Button
                {
                    Text = "瀏覽…",
                    Location = new Point(486, 34),
                    Size = new Size(118, 32),
                    Font = Ui.BaseFont,
                    AccessibleName = "瀏覽疊加音軌檔",
                    AccessibleDescription = "挑選環境音、砍殺聲或其他可循環音訊"
                };
                browse.Click += (_, _) => BrowseMusic(this, project, musicBox, "選擇疊加音軌");
                Controls.Add(browse);

                var range = new GroupBox
                {
                    Text = "這條音軌的播放範圍",
                    Location = new Point(12, 84),
                    Size = new Size(592, 180),
                    Font = Ui.BaseFont,
                    AccessibleName = "疊加音軌播放範圍"
                };
                range.Controls.Add(new Label
                {
                    Text = "從哪一句開始疊上來（留空 = 從第一句）",
                    Location = new Point(18, 22),
                    Size = new Size(550, 24),
                    Font = Ui.BaseFont
                });
                startCombo = MakeLineCombo(lines, "疊加音軌開始句");
                startCombo.Location = new Point(18, 46);
                startCombo.Text = existing?.StartAt ?? "";
                range.Controls.Add(startCombo);

                range.Controls.Add(new Label
                {
                    Text = "播到哪一句為止（留空 = 到這章結束）",
                    Location = new Point(18, 92),
                    Size = new Size(550, 24),
                    Font = Ui.BaseFont
                });
                stopCombo = MakeLineCombo(lines, "疊加音軌停止句");
                stopCombo.Location = new Point(18, 116);
                stopCombo.Text = existing?.StopAt ?? "";
                range.Controls.Add(stopCombo);
                Controls.Add(range);

                var audio = new GroupBox
                {
                    Text = "這條音軌的音量與循環",
                    Location = new Point(12, 274),
                    Size = new Size(592, 112),
                    Font = Ui.BaseFont,
                    AccessibleName = "疊加音軌音量與循環"
                };
                audio.Controls.Add(new Label
                {
                    Text = "音量（百分比，預設 20%）",
                    Location = new Point(18, 22),
                    Size = new Size(220, 24),
                    Font = Ui.BaseFont
                });
                volumeBox = new NumericUpDown
                {
                    Location = new Point(18, 50),
                    Size = new Size(130, 30),
                    Font = Ui.BaseFont,
                    Minimum = 0,
                    Maximum = 100,
                    DecimalPlaces = 0,
                    Value = existing?.Volume.HasValue == true
                        ? (decimal)Math.Clamp(existing.Volume.Value * 100f, 0f, 100f)
                        : 20m,
                    AccessibleName = "疊加音軌音量百分比",
                    AccessibleDescription = "0 到 100，別把 NVDA 蓋住"
                };
                audio.Controls.Add(volumeBox);

                loopBox = new CheckBox
                {
                    Location = new Point(176, 52),
                    Size = new Size(380, 30),
                    Font = Ui.BaseFont,
                    Checked = existing?.Loop ?? true,
                    Text = "循環播放（背景音通常要勾）",
                    AccessibleName = "疊加音軌循環播放",
                    AccessibleDescription = "勾選會一直重播；取消則播完一次就停"
                };
                audio.Controls.Add(loopBox);
                Controls.Add(audio);

                var ok = new Button
                {
                    Text = "確定(&O)",
                    Location = new Point(354, 406),
                    Size = new Size(120, 36),
                    Font = Ui.BaseFont,
                    DialogResult = DialogResult.None,
                    AccessibleName = "確定疊加音軌"
                };
                ok.Click += (_, _) => Confirm();
                Controls.Add(ok);

                var cancel = new Button
                {
                    Text = "取消(&C)",
                    DialogResult = DialogResult.Cancel,
                    Location = new Point(486, 406),
                    Size = new Size(118, 36),
                    Font = Ui.BaseFont,
                    AccessibleName = "取消"
                };
                Controls.Add(cancel);

                AcceptButton = ok;
                CancelButton = cancel;
                ActiveControl = musicBox;
            }

            public StoryMusicDialogResult? Result { get; private set; }

            public static StoryMusicDialogResult? Edit(
                IWin32Window owner,
                ForgeProject project,
                IReadOnlyList<string> lines,
                StoryMusicCueData? existing)
            {
                using var dialog = new MusicLayerDialog(project, lines, existing);
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Result : null;
            }

            private void Confirm()
            {
                string? music = NullIfBlank(musicBox.Text);
                string? start = NullIfBlank(startCombo.Text);
                string? stop = NullIfBlank(stopCombo.Text);

                if (string.IsNullOrWhiteSpace(music))
                {
                    Ui.Info(this, "音軌路徑不能空白", "疊加音軌一定要有檔案路徑。");
                    musicBox.Focus();
                    return;
                }

                if (!File.Exists(project.ResolvePath(music))
                    && !Ui.Confirm(this, "音軌檔找不到", $"找不到檔案：{music}\n\n仍然要存這個路徑嗎？"))
                {
                    musicBox.Focus();
                    return;
                }

                if (start != null && !lines.Any(line => line.IndexOf(start, StringComparison.Ordinal) >= 0)
                    && !Ui.Confirm(this, "開始標記找不到", $"這章找不到包含「{start}」的句子。仍然要存嗎？"))
                {
                    startCombo.Focus();
                    return;
                }

                if (stop != null && !lines.Any(line => line.IndexOf(stop, StringComparison.Ordinal) >= 0)
                    && !Ui.Confirm(this, "停止標記找不到", $"這章找不到包含「{stop}」的句子。仍然要存嗎？"))
                {
                    stopCombo.Focus();
                    return;
                }

                Result = new StoryMusicDialogResult
                {
                    Cue = new StoryMusicCueData
                    {
                        Music = music,
                        Volume = (float)volumeBox.Value / 100f,
                        Loop = loopBox.Checked,
                        StartAt = start,
                        StopAt = stop
                    }
                };
                DialogResult = DialogResult.OK;
            }
        }
    }
}
