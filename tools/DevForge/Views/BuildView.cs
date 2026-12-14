using System;
using System.IO;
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
            Host.SetStatus("建置發佈。F5 建置並執行，F7 發佈單檔。");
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
