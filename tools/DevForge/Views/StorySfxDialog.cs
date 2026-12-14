using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>音效對話框結果：要寫回的新清單，或要求把這章從音效表移除。</summary>
    internal sealed class StorySfxDialogResult
    {
        public List<StorySfxCueData>? Cues { get; set; }
        public bool RemoveAll { get; set; }
    }

    /// <summary>
    /// 幫單一章節挑「哪一句播哪個音效」。句子直接用本章清單下拉，
    /// 同一句可以疊好幾筆（例如雷聲＋開門聲），每一筆都能單獨調音量。
    /// </summary>
    internal sealed class StorySfxDialog : Form
    {
        private readonly ForgeProject project;
        private readonly IReadOnlyList<string> lines;
        private readonly List<StorySfxCueData> working;
        private readonly ListBox cueList;
        private readonly ComboBox lineCombo;
        private readonly TextBox soundBox;
        private readonly NumericUpDown volumeBox;
        private readonly Label status;
        private bool loading;

        private StorySfxDialog(
            ForgeProject project,
            string chapter,
            IReadOnlyList<string> lines,
            IReadOnlyList<StorySfxCueData>? existing)
        {
            this.project = project;
            this.lines = lines;
            working = existing == null
                ? new List<StorySfxCueData>()
                : existing.Select(cue => cue.Clone()).ToList();

            Text = $"劇情音效：{chapter}";
            Font = Ui.BaseFont;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(720, 560);

            Controls.Add(new Label
            {
                Text = $"章節「{chapter}」：同一句可以疊多個音效，Enter 走到那句才播，R／V 重聽不會再響。",
                Location = new Point(16, 12),
                Size = new Size(688, 24),
                Font = Ui.BaseFont
            });

            cueList = new ListBox
            {
                Location = new Point(16, 44),
                Size = new Size(330, 330),
                Font = Ui.BaseFont,
                AccessibleName = "本章音效清單",
                AccessibleDescription = "上下鍵選一筆音效，右邊欄位會顯示它的設定"
            };
            cueList.SelectedIndexChanged += (_, _) => LoadSelected();
            Controls.Add(cueList);

            Controls.Add(new Label
            {
                Text = "音效套用的句子（包含這段文字就播）",
                Location = new Point(360, 44),
                Size = new Size(344, 24),
                Font = Ui.BaseFont
            });
            lineCombo = MakeLineCombo(lines);
            lineCombo.Location = new Point(360, 68);
            Controls.Add(lineCombo);

            Controls.Add(new Label
            {
                Text = "音效檔路徑（留空 = 不播）",
                Location = new Point(360, 114),
                Size = new Size(344, 24),
                Font = Ui.BaseFont
            });
            soundBox = new TextBox
            {
                Location = new Point(360, 138),
                Size = new Size(248, 28),
                Font = Ui.BaseFont,
                AccessibleName = "音效檔路徑",
                AccessibleDescription = "相對於專案根目錄，例如 sounds/door.ogg"
            };
            Controls.Add(soundBox);

            var browse = new Button
            {
                Text = "瀏覽…",
                Location = new Point(616, 136),
                Size = new Size(88, 32),
                Font = Ui.BaseFont,
                AccessibleName = "瀏覽音效檔",
                AccessibleDescription = "挑選 wav、mp3 或 ogg，會自動轉成專案相對路徑"
            };
            browse.Click += (_, _) => BrowseSound();
            Controls.Add(browse);

            Controls.Add(new Label
            {
                Text = "音量倍率（100% = 原音量，最大 500%）",
                Location = new Point(360, 182),
                Size = new Size(344, 24),
                Font = Ui.BaseFont
            });
            volumeBox = new NumericUpDown
            {
                Location = new Point(360, 208),
                Size = new Size(150, 30),
                Font = Ui.BaseFont,
                Minimum = 0,
                Maximum = 500,
                DecimalPlaces = 0,
                Value = 100,
                AccessibleName = "音量倍率",
                AccessibleDescription = "100 是原音量，像 choice.ogg 太小聲可以拉到 300 或 400"
            };
            Controls.Add(volumeBox);

            var addButton = Ui.Button("加入／更新這筆", "加入或更新音效", "把右邊的設定寫入音效清單", (_, _) => AddOrUpdate());
            addButton.AutoSize = false;
            addButton.Location = new Point(360, 256);
            addButton.Size = new Size(168, 34);
            Controls.Add(addButton);

            var deleteButton = Ui.Button("刪除這筆", "刪除音效", "刪掉目前選取的音效設定", (_, _) => DeleteSelected());
            deleteButton.AutoSize = false;
            deleteButton.Location = new Point(536, 256);
            deleteButton.Size = new Size(168, 34);
            Controls.Add(deleteButton);

            var preview = Ui.Button("念出目前設定", "念出音效設定", "用 NVDA 念出右邊這筆設定的摘要", (_, _) => SpeakCurrent());
            preview.AutoSize = false;
            preview.Location = new Point(360, 302);
            preview.Size = new Size(344, 34);
            Controls.Add(preview);

            status = new Label
            {
                Location = new Point(360, 352),
                Size = new Size(344, 86),
                Font = Ui.BaseFont,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(8),
                AccessibleName = "操作結果",
                AccessibleDescription = "新增、刪除與檔案檢查的結果"
            };
            Controls.Add(status);

            var clearAll = new Button
            {
                Text = "清空本章音效",
                Location = new Point(16, 500),
                Size = new Size(160, 36),
                Font = Ui.BaseFont,
                AccessibleName = "清空本章音效",
                AccessibleDescription = "從 story_sfx.json 刪掉這章，之後這段劇情不會播句子音效"
            };
            clearAll.Click += (_, _) =>
            {
                Result = new StorySfxDialogResult { RemoveAll = true };
                DialogResult = DialogResult.OK;
            };
            Controls.Add(clearAll);

            var ok = new Button
            {
                Text = "確定(&O)",
                Location = new Point(466, 500),
                Size = new Size(120, 36),
                Font = Ui.BaseFont,
                AccessibleName = "確定",
                AccessibleDescription = "把音效清單交給劇情編輯器，記得還要按 Ctrl+S"
            };
            ok.Click += (_, _) => Confirm();
            Controls.Add(ok);

            var cancel = new Button
            {
                Text = "取消(&C)",
                DialogResult = DialogResult.Cancel,
                Location = new Point(596, 500),
                Size = new Size(108, 36),
                Font = Ui.BaseFont,
                AccessibleName = "取消"
            };
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
            ActiveControl = lineCombo;
            RefreshList(working.Count > 0 ? 0 : -1);
            Feedback(working.Count == 0
                ? "本章目前沒有音效。選句子、挑檔案、按加入，再加到確定。"
                : $"本章目前有 {working.Count} 筆音效。");
        }

        public StorySfxDialogResult? Result { get; private set; }

        public static StorySfxDialogResult? Edit(
            IWin32Window owner,
            ForgeProject project,
            string chapter,
            IReadOnlyList<string> lines,
            IReadOnlyList<StorySfxCueData>? existing)
        {
            using var dialog = new StorySfxDialog(project, chapter, lines, existing);
            return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Result : null;
        }

        private static ComboBox MakeLineCombo(IReadOnlyList<string> lines)
        {
            var combo = new ComboBox
            {
                Size = new Size(344, 30),
                Font = Ui.BaseFont,
                DropDownStyle = ComboBoxStyle.DropDown,
                AccessibleName = "音效套用的句子",
                AccessibleDescription = "可下拉選本章句子，也可以自己輸入其中一小段文字"
            };

            foreach (string line in lines)
            {
                combo.Items.Add(line);
            }

            return combo;
        }

        private void RefreshList(int select)
        {
            loading = true;
            cueList.BeginUpdate();
            cueList.Items.Clear();
            for (int i = 0; i < working.Count; i++)
            {
                cueList.Items.Add($"{i + 1}. {working[i].Summary()}");
            }

            if (working.Count > 0)
            {
                cueList.SelectedIndex = Math.Clamp(select, 0, working.Count - 1);
            }

            cueList.EndUpdate();
            loading = false;
            LoadSelected();
        }

        private void LoadSelected()
        {
            if (loading)
            {
                return;
            }

            int index = cueList.SelectedIndex;
            if (index < 0 || index >= working.Count)
            {
                return;
            }

            StorySfxCueData cue = working[index];
            lineCombo.Text = cue.Line ?? "";
            soundBox.Text = cue.Sound ?? "";
            volumeBox.Value = (decimal)Math.Clamp((cue.Volume ?? 1f) * 100f, 0f, 500f);
        }

        private void AddOrUpdate()
        {
            string line = lineCombo.Text.Trim();
            string sound = soundBox.Text.Trim();

            if (line.Length == 0)
            {
                Feedback("請先選一句，或輸入句子裡的一小段文字，否則音效不知道何時該響。");
                lineCombo.Focus();
                return;
            }

            if (sound.Length == 0)
            {
                Feedback("請先選音效檔。沒有檔案就沒有聲音，這點我幫不了你。");
                soundBox.Focus();
                return;
            }

            bool matched = lines.Any(text => text.IndexOf(line, StringComparison.Ordinal) >= 0);
            if (!matched && !Ui.Confirm(this, "句子標記找不到", $"這章找不到包含「{line}」的句子。仍然要存嗎？"))
            {
                lineCombo.Focus();
                return;
            }

            string fullPath = project.ResolvePath(sound);
            bool exists = File.Exists(fullPath);

            var cue = new StorySfxCueData
            {
                Line = line,
                Sound = sound,
                Volume = (float)volumeBox.Value / 100f
            };

            int index = cueList.SelectedIndex;
            if (index >= 0 && index < working.Count)
            {
                working[index] = cue;
            }
            else
            {
                working.Add(cue);
                index = working.Count - 1;
            }

            RefreshList(index);
            Feedback($"已加入：{cue.Summary()}。" + (exists ? "" : " 但檔案目前找不到，之後補上即可。"));
        }

        private void DeleteSelected()
        {
            int index = cueList.SelectedIndex;
            if (index < 0 || index >= working.Count)
            {
                Feedback("請先選一筆要刪的音效。");
                return;
            }

            string summary = working[index].Summary();
            working.RemoveAt(index);
            RefreshList(Math.Min(index, working.Count - 1));
            Feedback($"已刪除：{summary}。記得按確定，再回劇情編輯器按 Ctrl+S。");
        }

        private void SpeakCurrent()
        {
            var cue = new StorySfxCueData
            {
                Line = lineCombo.Text.Trim(),
                Sound = soundBox.Text.Trim(),
                Volume = (float)volumeBox.Value / 100f
            };
            Feedback(cue.Summary());
        }

        private void BrowseSound()
        {
            using var dialog = new OpenFileDialog
            {
                Title = "選擇音效檔",
                Filter = "音訊檔|*.wav;*.mp3;*.ogg|所有檔案|*.*",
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
                soundBox.Text = relative.StartsWith("..", StringComparison.Ordinal)
                    ? dialog.FileName
                    : relative.Replace('\\', '/');
            }
            catch
            {
                soundBox.Text = dialog.FileName;
            }

            Feedback("已選音效：" + soundBox.Text);
        }

        private void Confirm()
        {
            Result = new StorySfxDialogResult
            {
                Cues = working.Select(cue => cue.Clone()).ToList()
            };
            DialogResult = DialogResult.OK;
        }

        private void Feedback(string text)
        {
            status.Text = text;
            status.AccessibleName = "操作結果";
            status.AccessibleDescription = text;
            Speech.Speak(text);
        }
    }
}
