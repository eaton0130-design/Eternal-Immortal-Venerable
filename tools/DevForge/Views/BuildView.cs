using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>
    /// 建置與發佈：F5 建置並啟動、Ctrl+B 只建置、Shift+F5 停止、F7 發佈單檔 exe。
    /// 輸出直接顯示在畫面上，完成時用 NVDA 播報結果。
    /// </summary>
    public sealed class BuildView : ForgeView
    {
        private readonly Label info;
        private readonly TextBox logBox;
        private readonly CheckBox cleanCheck;
        private bool busy;

        public BuildView(ForgeForm host) : base(host, "建置發佈")
        {
            info = Ui.Label("", 56);

            cleanCheck = new CheckBox
            {
                Text = "發佈前先清空 publish\\app",
                AutoSize = true,
                Checked = true,
                Font = Ui.BaseFont,
                Margin = new Padding(10, 12, 4, 4),
                AccessibleName = "發佈前先清空輸出資料夾",
                AccessibleDescription = "勾選時，發佈前會刪除 publish\\app 裡所有舊檔案"
            };

            FlowLayoutPanel row = Ui.Row(
                DockStyle.Top,
                Ui.Button("建置並執行 (F5)", "建置並執行", "建置專案，成功後直接啟動遊戲", (_, _) => BuildAndRun()),
                Ui.Button("只建置 (Ctrl+B)", "只建置", "只建置專案，不啟動遊戲", (_, _) => BuildOnly()),
                Ui.Button("停止遊戲 (Shift+F5)", "停止遊戲", "關閉由工坊啟動的遊戲", (_, _) => Host.StopGame()),
                Ui.Button("發佈單檔 exe (F7)", "發佈單檔", "清理輸出資料夾並發佈 Windows 64 位元單一執行檔", (_, _) => Publish()),
                Ui.Button("打包 zip (F8)", "打包 zip", "把 publish\\app 壓成可直接上傳 GitHub Release 的壓縮檔", (_, _) => PackageZip()),
                Ui.Button("開啟輸出資料夾", "開啟輸出資料夾", "用檔案總管開啟 publish\\app", (_, _) => Host.OpenFolder(Host.Project.PublishDirectory)));
            row.Controls.Add(cleanCheck);
            row.Height = 96;
            row.WrapContents = true;

            logBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                Font = Ui.MonoFont,
                AccessibleName = "建置輸出",
                AccessibleDescription = "顯示建置與發佈的完整輸出"
            };

            Controls.Add(logBox);
            Ui.AddTop(this, info, row);
        }

        public override void FocusFirst()
        {
            logBox.Focus();
        }

        public override void OnActivate()
        {
            string? exe = Host.FindGameExe();
            info.Text = $"專案：{Host.Project.RootDirectory}\n"
                        + $"偵錯執行檔：{(exe == null ? "尚未建置" : exe)}\n"
                        + $"發佈資料夾：{Host.Project.PublishDirectory}";
            Host.SetStatus("建置發佈。F5 建置並執行，F7 發佈單檔，F8 打包 zip。");
        }

        public async void BuildOnly()
        {
            await BuildInternalAsync(false);
        }

        public async void BuildAndRun()
        {
            await BuildInternalAsync(true);
        }

        private async Task BuildInternalAsync(bool thenRun)
        {
            if (busy)
            {
                Host.Announce("已經有工作在進行中，請稍候。");
                return;
            }

            busy = true;
            Host.Announce("開始建置。");
            Append("> dotnet build -v minimal");

            try
            {
                var result = await Task.Run(() => Proc.Run(
                    "dotnet",
                    new[] { "build", "-v", "minimal", "--nologo" },
                    Host.Project.RootDirectory,
                    300000));

                Append(result.Output);

                if (result.ExitCode == 0)
                {
                    Host.Announce(thenRun ? "建置成功，正在啟動遊戲。" : "建置成功。");
                    if (thenRun)
                    {
                        Host.StartGame();
                    }
                }
                else
                {
                    Host.Announce($"建置失敗，結束代碼 {result.ExitCode}。完整輸出在畫面上。");
                }
            }
            catch (Exception ex)
            {
                Host.Announce("建置失敗：" + ex.Message);
            }
            finally
            {
                busy = false;
            }
        }

        public async void Publish()
        {
            if (busy)
            {
                Host.Announce("已經有工作在進行中，請稍候。");
                return;
            }

            if (!Host.Project.Found)
            {
                Host.Announce("找不到專案根目錄，無法發佈。");
                return;
            }

            string publishDirectory = Host.Project.PublishDirectory;

            if (cleanCheck.Checked)
            {
                if (!Ui.Confirm(
                        this,
                        "清空輸出資料夾",
                        "發佈前會刪除底下所有內容：\n" + publishDirectory + "\n\n確定要繼續嗎？"))
                {
                    return;
                }

                try
                {
                    if (Directory.Exists(publishDirectory))
                    {
                        Directory.Delete(publishDirectory, true);
                    }
                }
                catch (Exception ex)
                {
                    Host.Announce("清空輸出資料夾失敗：" + ex.Message);
                    return;
                }
            }

            busy = true;
            Host.Announce("開始發佈，這需要一點時間。");

            try
            {
                var arguments = new[]
                {
                    "publish",
                    "-c", "Release",
                    "-r", "win-x64",
                    "--self-contained", "true",
                    "-p:PublishSingleFile=true",
                    "-p:DebugType=none",
                    "-o", publishDirectory
                };

                Append("> dotnet " + string.Join(" ", arguments));

                var result = await Task.Run(() => Proc.Run(
                    "dotnet",
                    arguments,
                    Host.Project.RootDirectory,
                    600000));

                Append(result.Output);

                if (result.ExitCode != 0)
                {
                    Host.Announce($"發佈失敗，結束代碼 {result.ExitCode}。完整輸出在畫面上。");
                    return;
                }

                long bytes = 0;
                try
                {
                    if (Directory.Exists(publishDirectory))
                    {
                        bytes = Directory.GetFiles(publishDirectory, "*.exe")
                            .Sum(file => new FileInfo(file).Length);
                    }
                }
                catch
                {
                    // 檔案大小算不出來不影響發佈結果。
                }

                string sizeText = bytes > 0 ? $"約 {bytes / 1024 / 1024} MB，" : "";
                Host.Announce($"發佈完成，執行檔{sizeText}已放在 publish\\app。");
            }
            catch (Exception ex)
            {
                Host.Announce("發佈失敗：" + ex.Message);
            }
            finally
            {
                busy = false;
            }
        }

        /// <summary>
        /// 把 publish\app 壓成 publish\版本.zip，順便檢查幾個「忘了帶」的必要檔案。
        /// 無障礙重點：打包完會用 NVDA 說檔名、大小與缺少的東西。
        /// </summary>
        public async void PackageZip()
        {
            if (busy)
            {
                Host.Announce("已經有工作在進行中，請稍候。");
                return;
            }

            string publishDirectory = Host.Project.PublishDirectory;
            if (!Directory.Exists(publishDirectory)
                || Directory.GetFiles(publishDirectory, "*", SearchOption.AllDirectories).Length == 0)
            {
                Host.Announce("還沒有可打包的發佈內容。請先按 F7 發佈單檔，再回來按 F8。");
                return;
            }

            string defaultName = $"八荒大陸-{DateTime.Now:yyyyMMdd-HHmm}-win-x64";
            string? answer = TextPromptDialog.Ask(
                this,
                "打包 zip",
                "壓縮檔名稱（會放在 publish 資料夾；不用打 .zip）",
                defaultName);

            if (answer == null)
            {
                return;
            }

            string fileName = SanitizeFileName(answer.Trim());
            if (string.IsNullOrWhiteSpace(fileName))
            {
                fileName = defaultName;
            }

            if (!fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                fileName += ".zip";
            }

            string[] missing = FindMissingPublishFiles(publishDirectory);

            busy = true;
            Append("> 打包 " + publishDirectory + " → " + fileName);

            try
            {
                string zipPath = await Task.Run(() => CreateZip(publishDirectory, fileName));
                long bytes = new FileInfo(zipPath).Length;
                string missingText = missing.Length == 0
                    ? ""
                    : "　缺少：" + string.Join("、", missing) + "。";

                Append("打包完成：" + zipPath + $"（{bytes / 1024 / 1024} MB）" + missingText);
                Host.Announce($"打包完成：{fileName}，約 {bytes / 1024 / 1024} MB，已放在 publish 資料夾。" + missingText);
            }
            catch (Exception ex)
            {
                Append("打包失敗：" + ex.Message);
                Host.Announce("打包失敗：" + ex.Message);
            }
            finally
            {
                busy = false;
            }
        }

        private string CreateZip(string sourceDirectory, string fileName)
        {
            string trimmed = sourceDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string parent = Path.GetDirectoryName(trimmed) ?? Host.Project.RootDirectory;
            Directory.CreateDirectory(parent);

            string zipPath = Path.Combine(parent, fileName);
            if (File.Exists(zipPath))
            {
                File.Delete(zipPath);
            }

            ZipFile.CreateFromDirectory(sourceDirectory, zipPath, CompressionLevel.Optimal, false);
            return zipPath;
        }

        /// <summary>發佈內容缺檔時列出名字；只是提醒，不會阻止打包。</summary>
        private static string[] FindMissingPublishFiles(string publishDirectory)
        {
            var missing = new System.Collections.Generic.List<string>();

            foreach (string exe in Directory.GetFiles(publishDirectory, "*.exe"))
            {
                if (!Path.GetFileName(exe).StartsWith("DevForge", StringComparison.OrdinalIgnoreCase))
                {
                    return BuildMissingList(publishDirectory, missing);
                }
            }

            missing.Add("遊戲 exe");
            return BuildMissingList(publishDirectory, missing);
        }

        private static string[] BuildMissingList(string publishDirectory, System.Collections.Generic.List<string> missing)
        {
            if (!File.Exists(Path.Combine(publishDirectory, "story.json")))
            {
                missing.Add("story.json");
            }

            if (!File.Exists(Path.Combine(publishDirectory, "map.json")))
            {
                missing.Add("map.json");
            }

            if (!File.Exists(Path.Combine(publishDirectory, "character.json")))
            {
                missing.Add("character.json");
            }

            if (!File.Exists(Path.Combine(publishDirectory, "enemies.json")))
            {
                missing.Add("enemies.json");
            }

            if (!File.Exists(Path.Combine(publishDirectory, "skills.json")))
            {
                missing.Add("skills.json");
            }

            if (!File.Exists(Path.Combine(publishDirectory, "items.json")))
            {
                missing.Add("items.json");
            }

            if (!Directory.Exists(Path.Combine(publishDirectory, "sounds")))
            {
                missing.Add("sounds 資料夾");
            }

            if (!Directory.Exists(Path.Combine(publishDirectory, "music")))
            {
                missing.Add("music 資料夾");
            }

            return missing.ToArray();
        }

        private static string SanitizeFileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            var builder = new System.Text.StringBuilder(name.Length);
            foreach (char ch in name)
            {
                builder.Append(Array.IndexOf(invalid, ch) >= 0 ? '-' : ch);
            }

            return builder.ToString().Trim();
        }

        private void Append(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            if (logBox.TextLength > 60000)
            {
                logBox.Text = logBox.Text.Substring(logBox.TextLength - 40000);
            }

            logBox.SelectionStart = logBox.TextLength;
            logBox.SelectionLength = 0;
            logBox.AppendText(text.Replace("\r\n", "\n").Replace("\n", Environment.NewLine) + Environment.NewLine);
        }
    }
}
