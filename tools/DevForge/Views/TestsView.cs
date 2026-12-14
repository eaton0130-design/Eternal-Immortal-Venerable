using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>
    /// 測試跑車：對真正的遊戲執行檔跑煙霧測試。每個測試都先備份玩家存檔、
    /// 種入測試進度、送按鍵、讀畫面與存檔驗證，最後把玩家原本的存檔原封不動還原。
    /// </summary>
    public sealed class TestsView : ForgeView
    {
        private readonly Label info;
        private readonly ListBox testList;
        private readonly TextBox logBox;
        private readonly CheckBox buildCheck;
        private readonly List<GameTest> tests = GameTests.Catalog.ToList();
        private readonly Dictionary<int, string> outcomes = new Dictionary<int, string>();
        private bool running;

        public TestsView(ForgeForm host) : base(host, "測試跑車")
        {
            info = Ui.Label("", 54);

            buildCheck = new CheckBox
            {
                Text = "測試前先建置",
                AutoSize = true,
                Checked = true,
                Font = Ui.BaseFont,
                Margin = new Padding(10, 12, 4, 4),
                AccessibleName = "測試前先建置",
                AccessibleDescription = "勾選時會先執行 dotnet build，確保測到最新程式"
            };

            FlowLayoutPanel row = Ui.Row(
                DockStyle.Top,
                Ui.Button("跑選取的測試 (F6)", "跑選取的測試", "執行清單中選取的測試", (_, _) => RunSelected()),
                Ui.Button("跑全部", "跑全部測試", "依序執行所有測試，每個人都會備份與還原存檔", (_, _) => RunAll()),
                Ui.Button("清除紀錄", "清除測試紀錄", "清空下方輸出，不影響測試結果", (_, _) => ClearLog()),
                Ui.Button("開啟測試資料夾", "開啟測試資料夾", "用檔案總管開啟 tools\\DevForge", (_, _) => Host.OpenFolder(Path.Combine(Host.Project.RootDirectory, "tools", "DevForge"))));
            row.Controls.Add(buildCheck);
            row.Height = 96;
            row.WrapContents = true;

            testList = Ui.ListBox(
                "測試清單",
                "上下鍵選擇，Enter 執行選取的測試。通過的會標記通過，失敗的會標記失敗。");
            testList.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Enter)
                {
                    return;
                }

                e.Handled = true;
                e.SuppressKeyPress = true;
                RunSelected();
            };

            foreach (GameTest test in tests)
            {
                testList.Items.Add($"{test.Name}：{test.Description}");
            }
            if (testList.Items.Count > 0)
            {
                testList.SelectedIndex = 0;
            }

            logBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                Font = Ui.MonoFont,
                AccessibleName = "測試輸出",
                AccessibleDescription = "顯示建置與測試過程"
            };

            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 190,
                Panel1MinSize = 110,
                Panel2MinSize = 140
            };
            split.Panel1.Controls.Add(testList);
            split.Panel2.Controls.Add(logBox);

            Controls.Add(split);
            Ui.AddTop(this, info, row);
        }

        public override void FocusFirst()
        {
            testList.Focus();
        }

        public override void OnActivate()
        {
            info.Text = $"共 {tests.Count} 個測試。每個測試都會先備份玩家存檔，跑完自動還原。\n"
                        + $"存檔位置：{Host.Project.SavePath}";
            Host.SetStatus("測試跑車。F6 跑選取的測試。");
        }

        private void ClearLog()
        {
            logBox.Text = "";
        }

        public async void RunSelected()
        {
            int index = testList.SelectedIndex;
            if (index < 0 || index >= tests.Count)
            {
                Host.Announce("請先選一個測試。");
                return;
            }

            await RunTestsAsync(new List<int> { index });
        }

        public async void RunAll()
        {
            await RunTestsAsync(Enumerable.Range(0, tests.Count).ToList());
        }

        private async Task RunTestsAsync(List<int> indexes)
        {
            if (running)
            {
                Host.Announce("測試正在進行中，請等這一輪跑完。");
                return;
            }

            if (!Host.Project.Found)
            {
                Host.Announce("找不到專案根目錄，無法測試。");
                return;
            }

            running = true;
            try
            {
                await Task.Run(() => RunTestsCore(indexes));
            }
            catch (Exception ex)
            {
                Host.Announce("測試流程發生例外：" + ex.Message);
            }
            finally
            {
                running = false;
            }
        }

        private void RunTestsCore(List<int> indexes)
        {
            string? exe = Host.FindGameExe();

            if (buildCheck.Checked)
            {
                Append("=== dotnet build ===");
                var build = Proc.Run(
                    "dotnet",
                    new[] { "build", "-v", "minimal", "--nologo" },
                    Host.Project.RootDirectory,
                    300000);

                Append(build.Output);
                if (build.ExitCode != 0)
                {
                    AnnounceOnUi("建置失敗，測試沒有執行。詳細輸出在畫面上。");
                    return;
                }

                exe = Host.FindGameExe();
            }

            if (exe == null)
            {
                AnnounceOnUi("找不到遊戲執行檔。請先建置，或勾選「測試前先建置」。");
                return;
            }

            Append("使用執行檔：" + exe);
            int passed = 0;
            int failed = 0;

            foreach (int index in indexes)
            {
                GameTest test = tests[index];
                Append("");
                Append("=== " + test.Name + " ===");
                Append(test.Description);
                AnnounceOnUi("開始測試：" + test.Name);

                GameTestResult result = GameTests.Run(
                    Host.Project,
                    test,
                    exe,
                    line => Append("  " + line));

                foreach (string line in result.Log)
                {
                    Append("  " + line);
                }

                string outcome = result.Passed ? "通過" : "失敗";
                outcomes[index] = outcome;

                if (result.Passed)
                {
                    passed++;
                    Append("結果：通過。");
                }
                else
                {
                    failed++;
                    Append("結果：失敗。");
                    foreach (string failure in result.Failures)
                    {
                        Append("  ✗ " + failure);
                    }
                }

                UpdateListItem(index, outcome);
            }

            Append("");
            Append($"=== 總計：通過 {passed}，失敗 {failed} ===");
            AnnounceOnUi(failed == 0
                ? $"測試完成，{passed} 個全部通過。"
                : $"測試完成，通過 {passed} 個，失敗 {failed} 個。");
        }

        private void UpdateListItem(int index, string outcome)
        {
            void Update()
            {
                if (index < 0 || index >= testList.Items.Count)
                {
                    return;
                }

                string description = tests[index].Description;
                testList.Items[index] = $"[{outcome}] {tests[index].Name}：{description}";
            }

            if (InvokeRequired)
            {
                BeginInvoke(new Action(Update));
            }
            else
            {
                Update();
            }
        }

        private void Append(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            void AppendCore()
            {
                if (logBox.TextLength > 120000)
                {
                    logBox.Text = logBox.Text.Substring(logBox.TextLength - 80000);
                }

                logBox.SelectionStart = logBox.TextLength;
                logBox.SelectionLength = 0;
                logBox.AppendText(text.Replace("\r\n", "\n").Replace("\n", Environment.NewLine) + Environment.NewLine);
            }

            if (InvokeRequired)
            {
                BeginInvoke(new Action(AppendCore));
            }
            else
            {
                AppendCore();
            }
        }

        private void AnnounceOnUi(string message)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => Host.Announce(message)));
            }
            else
            {
                Host.Announce(message);
            }
        }
    }
}
