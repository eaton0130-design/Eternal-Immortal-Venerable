using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>新增／編輯劇情選項：最多四個分支，每個分支可寫多句結果與持久旗標。</summary>
    internal sealed class StoryChoiceDialog : Form
    {
        private sealed class OptionFields
        {
            public TextBox Id { get; init; } = null!;
            public TextBox Text { get; init; } = null!;
            public TextBox Result { get; init; } = null!;
            public TextBox Flags { get; init; } = null!;
        }

        private readonly TextBox idBox;
        private readonly TextBox promptBox;
        private readonly OptionFields[] optionFields = new OptionFields[4];
        private readonly HashSet<string> existingIds;
        private readonly string? originalId;

        private StoryChoiceDialog(JsonObject? source, IEnumerable<string> existingChoiceIds)
        {
            existingIds = new HashSet<string>(existingChoiceIds, StringComparer.OrdinalIgnoreCase);
            Text = source == null ? "新增劇情選項" : "編輯劇情選項";
            Font = Ui.BaseFont;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(760, 650);

            JsonObject choice = source?["choice"] as JsonObject ?? source ?? new JsonObject();
            originalId = choice["id"]?.GetValue<string>();

            Controls.Add(Fields.Text("選項 ID（同一個 story.json 內不可重複）", 16, 10, 340));
            idBox = Fields.Input("劇情選項 ID", 16, 34, 340);
            idBox.Text = originalId ?? "choice_new";
            idBox.TabIndex = 0;
            idBox.AccessibleDescription = "用來保存玩家選擇的識別碼；請使用唯一 ID，例如 herb_decision";
            Controls.Add(idBox);

            Controls.Add(Fields.Text("問題／提示（NVDA 會先朗讀）", 16, 76, 700));
            promptBox = new TextBox
            {
                Location = new Point(16, 100),
                Size = new Size(700, 58),
                Multiline = true,
                AcceptsReturn = true,
                Font = Ui.BaseFont,
                AccessibleName = "選項問題",
                AccessibleDescription = "玩家到達這個劇情步驟時先聽到的問題或情境說明",
                TabIndex = 1,
                Text = choice["prompt"]?.GetValue<string>() ?? ""
            };
            Controls.Add(promptBox);

            var tabs = new TabControl
            {
                Location = new Point(16, 172),
                Size = new Size(728, 412),
                Font = Ui.BaseFont,
                AccessibleName = "最多四個劇情選項",
                AccessibleDescription = "每個分頁是一個選項；空白的選項文字代表不使用該分頁",
                TabIndex = 2
            };

            JsonArray? sourceOptions = choice["options"] as JsonArray;
            for (int i = 0; i < optionFields.Length; i++)
            {
                JsonObject? option = i < (sourceOptions?.Count ?? 0)
                    ? sourceOptions![i] as JsonObject
                    : null;
                string defaultId = $"option_{i + 1}";
                var page = new TabPage($"選項 {i + 1}")
                {
                    AccessibleName = $"第 {i + 1} 個選項設定"
                };

                page.Controls.Add(Fields.Text("選項 ID", 12, 10, 320));
                TextBox optionId = Fields.Input($"第 {i + 1} 個選項 ID", 12, 34, 320);
                optionId.Text = option?["id"]?.GetValue<string>() ?? defaultId;
                optionId.TabIndex = 0;
                page.Controls.Add(optionId);

                page.Controls.Add(Fields.Text("玩家聽到的選項文字", 12, 78, 650));
                TextBox optionText = Fields.Input($"第 {i + 1} 個選項文字", 12, 102, 650);
                optionText.Text = option?["text"]?.GetValue<string>() ?? "";
                optionText.TabIndex = 1;
                page.Controls.Add(optionText);

                page.Controls.Add(Fields.Text("選擇後的結果（一行一句；播完會接回共同劇情）", 12, 146, 650));
                TextBox result = new TextBox
                {
                    Location = new Point(12, 170),
                    Size = new Size(650, 122),
                    Multiline = true,
                    AcceptsReturn = true,
                    ScrollBars = ScrollBars.Vertical,
                    Font = Ui.BaseFont,
                    AccessibleName = $"第 {i + 1} 個選項結果",
                    AccessibleDescription = "一行一句；這些句子只在玩家選中本選項時播放，播完繼續共同劇情",
                    TabIndex = 2,
                    Text = ReadLines(option?["result"])
                };
                page.Controls.Add(result);

                page.Controls.Add(Fields.Text("設定旗標（可留空；多個以逗號分隔，供後續 ifFlag 分支使用）", 12, 302, 650));
                TextBox flags = Fields.Input($"第 {i + 1} 個選項旗標", 12, 326, 650);
                flags.Text = ReadFlags(option?["setFlags"]);
                flags.TabIndex = 3;
                flags.AccessibleDescription = "選擇本項後永久寫入存檔的旗標；後續劇情可用 ifFlag 讀取，例如 gave_herb_to_healer";
                page.Controls.Add(flags);

                optionFields[i] = new OptionFields { Id = optionId, Text = optionText, Result = result, Flags = flags };
                tabs.TabPages.Add(page);
            }
            Controls.Add(tabs);

            var ok = new Button
            {
                Text = "確定(&O)",
                Location = new Point(520, 600),
                Size = new Size(100, 34),
                Font = Ui.BaseFont,
                AccessibleName = "確定劇情選項",
                TabIndex = 3
            };
            ok.Click += (_, _) => Confirm();

            var cancel = new Button
            {
                Text = "取消(&C)",
                DialogResult = DialogResult.Cancel,
                Location = new Point(636, 600),
                Size = new Size(100, 34),
                Font = Ui.BaseFont,
                AccessibleName = "取消劇情選項",
                TabIndex = 4
            };
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            ActiveControl = idBox;
        }

        public JsonObject? Result { get; private set; }

        public static JsonObject? Edit(IWin32Window owner, JsonObject? source, IEnumerable<string> existingChoiceIds)
        {
            using var dialog = new StoryChoiceDialog(source, existingChoiceIds);
            return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Result : null;
        }

        private void Confirm()
        {
            string id = idBox.Text.Trim();
            string prompt = promptBox.Text.Trim();
            if (id.Length == 0 || prompt.Length == 0)
            {
                Ui.Info(this, "資料未填完整", "請填選項 ID 和問題／提示文字。");
                (id.Length == 0 ? idBox : promptBox).Focus();
                return;
            }

            if (existingIds.Contains(id) && !string.Equals(id, originalId, StringComparison.OrdinalIgnoreCase))
            {
                Ui.Info(this, "選項 ID 重複", $"story.json 已有選項 ID「{id}」，請換一個 ID。");
                idBox.Focus();
                return;
            }

            var options = new JsonArray();
            var optionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < optionFields.Length; i++)
            {
                OptionFields fields = optionFields[i];
                string text = fields.Text.Text.Trim();
                if (text.Length == 0)
                {
                    continue;
                }

                string optionId = fields.Id.Text.Trim();
                if (optionId.Length == 0)
                {
                    Ui.Info(this, "選項 ID 未填", $"第 {i + 1} 個選項有文字，請填選項 ID。");
                    fields.Id.Focus();
                    return;
                }
                if (!optionIds.Add(optionId))
                {
                    Ui.Info(this, "選項 ID 重複", $"這個選項裡有重複的 ID「{optionId}」。");
                    fields.Id.Focus();
                    return;
                }

                List<string> resultLines = ParseLines(fields.Result.Text);
                List<string> resultFlags = ParseFlags(fields.Flags.Text);
                if (resultLines.Count == 0 && resultFlags.Count == 0)
                {
                    Ui.Info(this, "缺少選項結果", $"第 {i + 1} 個選項至少要有一行結果文字，或設定一個旗標供後續劇情分支使用。");
                    fields.Result.Focus();
                    return;
                }

                var result = new JsonArray();
                foreach (string line in resultLines)
                {
                    result.Add(line);
                }

                var setFlags = new JsonArray();
                foreach (string flag in resultFlags)
                {
                    setFlags.Add(flag);
                }

                options.Add(new JsonObject
                {
                    ["id"] = optionId,
                    ["text"] = text,
                    ["result"] = result,
                    ["setFlags"] = setFlags
                });
            }

            if (options.Count < 2 || options.Count > 4)
            {
                Ui.Info(this, "選項數量不合法", "請設定 2 到 4 個有文字的選項；空白分頁不會算入選項數量。");
                return;
            }

            Result = new JsonObject
            {
                ["choice"] = new JsonObject
                {
                    ["id"] = id,
                    ["prompt"] = prompt,
                    ["options"] = options
                }
            };
            DialogResult = DialogResult.OK;
        }

        private static List<string> ParseLines(string text)
        {
            return text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim())
                .Where(line => line.Length > 0)
                .ToList();
        }

        private static List<string> ParseFlags(string text)
        {
            return text.Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(flag => flag.Trim())
                .Where(flag => flag.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static string ReadLines(JsonNode? node)
        {
            if (node is not JsonArray array)
            {
                return "";
            }

            return string.Join(Environment.NewLine, array.Select(entry =>
                entry is JsonValue value && value.TryGetValue<string>(out string? text)
                    ? text ?? ""
                    : entry is JsonObject obj ? obj["text"]?.GetValue<string>() ?? "" : ""));
        }

        private static string ReadFlags(JsonNode? node)
        {
            return node is JsonArray array
                ? string.Join(", ", array.Select(entry => entry?.GetValue<string>() ?? "").Where(value => value.Length > 0))
                : "";
        }
    }

    /// <summary>編輯依照先前選項旗標播放的文字分支。</summary>
    internal sealed class StoryConditionDialog : Form
    {
        private readonly TextBox flagBox;
        private readonly TextBox thenBox;
        private readonly TextBox elseBox;

        private StoryConditionDialog(JsonObject? source, IReadOnlyList<string> knownFlags)
        {
            Text = source == null ? "新增劇情旗標條件" : "編輯劇情旗標條件";
            Font = Ui.BaseFont;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(680, 560);

            Controls.Add(Fields.Text("旗標 ID（由某個選項的「設定旗標」寫入）", 16, 12, 640));
            flagBox = Fields.Input("條件旗標 ID", 16, 36, 640);
            flagBox.Text = source?["ifFlag"]?.GetValue<string>() ?? knownFlags.FirstOrDefault() ?? "";
            flagBox.AccessibleDescription = "輸入選項設定過的旗標 ID；有旗標時播放 then，沒有時播放 else";
            Controls.Add(flagBox);

            Controls.Add(Fields.Text("旗標存在時播放（then，一行一句）", 16, 84, 640));
            thenBox = MakeLinesBox("旗標存在時的結果", 16, 108, 640, 150,
                ReadLines(source?["then"]));
            Controls.Add(thenBox);

            Controls.Add(Fields.Text("旗標不存在時播放（else，一行一句，可留空）", 16, 276, 640));
            elseBox = MakeLinesBox("旗標不存在時的結果", 16, 300, 640, 150,
                ReadLines(source?["else"]));
            Controls.Add(elseBox);

            var ok = new Button
            {
                Text = "確定(&O)",
                Location = new Point(440, 500),
                Size = new Size(100, 34),
                Font = Ui.BaseFont,
                AccessibleName = "確定旗標條件"
            };
            ok.Click += (_, _) => Confirm();
            var cancel = new Button
            {
                Text = "取消(&C)",
                DialogResult = DialogResult.Cancel,
                Location = new Point(556, 500),
                Size = new Size(100, 34),
                Font = Ui.BaseFont,
                AccessibleName = "取消旗標條件"
            };
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            ActiveControl = flagBox;
        }

        public JsonObject? Result { get; private set; }

        public static JsonObject? Edit(IWin32Window owner, JsonObject? source, IReadOnlyList<string> knownFlags)
        {
            using var dialog = new StoryConditionDialog(source, knownFlags);
            return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Result : null;
        }

        private void Confirm()
        {
            string flag = flagBox.Text.Trim();
            List<string> thenLines = ParseLines(thenBox.Text);
            if (flag.Length == 0 || thenLines.Count == 0)
            {
                Ui.Info(this, "資料未填完整", "請填旗標 ID，並至少提供一行 then 結果。");
                (flag.Length == 0 ? flagBox : thenBox).Focus();
                return;
            }

            Result = new JsonObject
            {
                ["ifFlag"] = flag,
                ["then"] = ToJsonArray(thenLines),
                ["else"] = ToJsonArray(ParseLines(elseBox.Text))
            };
            DialogResult = DialogResult.OK;
        }

        private static TextBox MakeLinesBox(string name, int x, int y, int width, int height, string text)
        {
            return new TextBox
            {
                Location = new Point(x, y),
                Size = new Size(width, height),
                Multiline = true,
                AcceptsReturn = true,
                ScrollBars = ScrollBars.Vertical,
                Font = Ui.BaseFont,
                AccessibleName = name,
                AccessibleDescription = "每行一句，只在條件符合時播放",
                Text = text
            };
        }

        private static List<string> ParseLines(string text)
        {
            return text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim())
                .Where(line => line.Length > 0)
                .ToList();
        }

        private static JsonArray ToJsonArray(IEnumerable<string> lines)
        {
            var array = new JsonArray();
            foreach (string line in lines) array.Add(line);
            return array;
        }

        private static string ReadLines(JsonNode? node)
        {
            return node is JsonArray array
                ? string.Join(Environment.NewLine, array.Select(item =>
                    item is JsonValue value && value.TryGetValue<string>(out string? text) ? text ?? "" : ""))
                : "";
        }
    }
}
