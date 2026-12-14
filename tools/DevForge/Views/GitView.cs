using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>
    /// 版本控制：顯示 git 狀態、差異統計、加入全部變更與提交。
    /// 不做重置或強制切換這種一按就後悔的操作，那些留給命令列。
    /// </summary>
    public sealed class GitView : ForgeView
    {
        private readonly Label info;
        private readonly ListBox changeList;
        private readonly TextBox detailBox;
        private readonly List<string> paths = new List<string>();
        private bool busy;

        public GitView(ForgeForm host) : base(host, "版本控制")
        {
            info = Ui.Label("", 54);

            FlowLayoutPanel row = Ui.Row(
                DockStyle.Top,
                Ui.Button("重新整理 (F2)", "重新整理 Git 狀態", "重新讀取分支與未提交的變更", (_, _) => RefreshStatus()),
                Ui.Button("顯示差異統計", "顯示差異統計", "顯示 git diff 與已暫存變更的統計", (_, _) => ShowDiff()),
                Ui.Button("全部加入", "全部加入", "執行 git add -A，把目前所有變更加入暫存區", (_, _) => StageAll()),
                Ui.Button("提交…", "提交變更", "輸入提交訊息並建立 commit", (_, _) => Commit()),
                Ui.Button("最近紀錄", "最近提交紀錄", "顯示最近 10 筆提交", (_, _) => ShowLog()),
                Ui.Button("開啟專案資料夾", "開啟專案資料夾", "用檔案總管開啟專案根目錄", (_, _) => Host.OpenFolder(Host.Project.RootDirectory)));
            row.Height = 96;
            row.WrapContents = true;

            changeList = Ui.ListBox("變更檔案清單", "上下鍵閱讀，Enter 用 VS Code 開啟選取的檔案");
            changeList.SelectedIndexChanged += (_, _) => UpdateDetailForSelection();
            changeList.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Enter)
                {
                    return;
                }

                e.Handled = true;
                e.SuppressKeyPress = true;
                OpenSelected();
            };
            changeList.DoubleClick += (_, _) => OpenSelected();

            detailBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                Font = Ui.MonoFont,
                AccessibleName = "Git 詳細輸出",
                AccessibleDescription = "顯示差異統計、提交結果或最近紀錄"
            };

            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 300,
                Panel1MinSize = 140,
                Panel2MinSize = 120
            };
            split.Panel1.Controls.Add(changeList);
            split.Panel2.Controls.Add(detailBox);

            Controls.Add(split);
            Ui.AddTop(this, info, row);
        }

        public override void FocusFirst()
        {
            changeList.Focus();
        }

        public override void OnActivate()
        {
            RefreshStatus();
        }

        private bool EnsureRepo()
        {
            if (!Host.Project.Found)
            {
                Host.Announce("找不到專案根目錄，無法使用版本控制。");
                return false;
            }

            if (!Directory.Exists(Path.Combine(Host.Project.RootDirectory, ".git")))
            {
                Host.Announce("這個資料夾不是 Git 儲存庫。");
                return false;
            }

            return true;
        }

        private void RefreshStatus()
        {
            if (busy || !EnsureRepo())
            {
                return;
            }

            busy = true;
            try
            {
                var (branchCode, branch) = Proc.Run("git", new[] { "rev-parse", "--abbrev-ref", "HEAD" }, Host.Project.RootDirectory, 10000);
                var (logCode, lastLog) = Proc.Run("git", new[] { "log", "-1", "--pretty=%h %s" }, Host.Project.RootDirectory, 10000);
                var (statusCode, status) = Proc.Run("git", new[] { "status", "--porcelain" }, Host.Project.RootDirectory, 15000);

                if (statusCode != 0)
                {
                    info.Text = "讀取 Git 狀態失敗。";
                    detailBox.Text = status;
                    Host.Announce("讀取 Git 狀態失敗，詳細輸出在畫面上。");
                    return;
                }

                string branchName = branchCode == 0 ? branch.Trim() : "（未知分支）";
                string lastCommit = logCode == 0 ? lastLog.Trim() : "（還沒有提交）";

                paths.Clear();
                changeList.BeginUpdate();
                changeList.Items.Clear();
                foreach (string line in status.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (line.Trim().Length == 0)
                    {
                        continue;
                    }

                    string code = line.Length >= 2 ? line.Substring(0, 2) : "??";
                    string path = line.Length > 3 ? line.Substring(3).Trim() : line.Trim();
                    paths.Add(path);
                    changeList.Items.Add($"[{DescribeCode(code)}] {path}");
                }
                changeList.EndUpdate();

                if (changeList.Items.Count > 0)
                {
                    changeList.SelectedIndex = 0;
                }

                info.Text = $"分支：{branchName}　最近提交：{lastCommit}　未提交變更：{paths.Count} 個";
                Host.SetStatus(info.Text);
            }
            finally
            {
                busy = false;
            }
        }

        private static string DescribeCode(string code)
        {
            string trimmed = code.Trim();
            return trimmed switch
            {
                "??" => "新檔案",
                "M" => "修改",
                "A" => "新增",
                "D" => "刪除",
                "R" => "改名",
                "C" => "複製",
                "UU" => "衝突",
                _ => string.IsNullOrEmpty(trimmed) ? "變更" : trimmed
            };
        }

        private void UpdateDetailForSelection()
        {
            int index = changeList.SelectedIndex;
            if (index < 0 || index >= paths.Count)
            {
                return;
            }

            string path = paths[index];
            string full = Host.Project.ResolvePath(path);
            detailBox.Text = $"檔案：{full}{Environment.NewLine}{Environment.NewLine}"
                             + "按 Enter 用 VS Code 開啟；按「顯示差異統計」看整體變更量。";
        }

        private void OpenSelected()
        {
            int index = changeList.SelectedIndex;
            if (index < 0 || index >= paths.Count)
            {
                Host.Announce("請先選一個檔案。");
                return;
            }

            string path = paths[index];
            // 改名或刪除的檔案可能不存在，VS Code 開不起來時就只播報路徑。
            if (File.Exists(Host.Project.ResolvePath(path)))
            {
                Host.OpenInVsCode(Host.Project.ResolvePath(path));
            }
            else
            {
                Host.Announce("檔案不存在（可能已刪除）：" + path);
            }
        }

        private void ShowDiff()
        {
            if (busy || !EnsureRepo())
            {
                return;
            }

            busy = true;
            try
            {
                var (_, unstaged) = Proc.Run("git", new[] { "diff", "--stat" }, Host.Project.RootDirectory, 20000);
                var (_, staged) = Proc.Run("git", new[] { "diff", "--cached", "--stat" }, Host.Project.RootDirectory, 20000);

                detailBox.Text = "=== 未暫存的變更 ===\r\n"
                                 + (string.IsNullOrWhiteSpace(unstaged) ? "（無）" : unstaged)
                                 + "\r\n=== 已暫存的變更 ===\r\n"
                                 + (string.IsNullOrWhiteSpace(staged) ? "（無）" : staged);

                Host.Announce("差異統計已更新，詳細內容在畫面上。");
            }
            finally
            {
                busy = false;
            }
        }

        private void ShowLog()
        {
            if (busy || !EnsureRepo())
            {
                return;
            }

            busy = true;
            try
            {
                var (code, output) = Proc.Run(
                    "git",
                    new[] { "log", "-10", "--pretty=format:%h %ad %s", "--date=short" },
                    Host.Project.RootDirectory,
                    15000);

                detailBox.Text = code == 0 ? output : "讀取紀錄失敗：\r\n" + output;
                Host.Announce(code == 0 ? "最近 10 筆提交紀錄在畫面上。" : "讀取提交紀錄失敗。");
            }
            finally
            {
                busy = false;
            }
        }

        private void StageAll()
        {
            if (busy || !EnsureRepo())
            {
                return;
            }

            busy = true;
            try
            {
                var (code, output) = Proc.Run("git", new[] { "add", "-A" }, Host.Project.RootDirectory, 30000);
                detailBox.Text = output;
                Host.Announce(code == 0 ? "已把所有變更加入暫存區。" : "加入暫存區失敗：" + FirstLine(output));
                RefreshStatus();
            }
            finally
            {
                busy = false;
            }
        }

        private void Commit()
        {
            if (busy || !EnsureRepo())
            {
                return;
            }

            if (!Ui.Confirm(
                    this,
                    "提交變更",
                    "提交前會先執行 git add -A，把所有變更一起加入。要繼續嗎？"))
            {
                return;
            }

            string? message = TextPromptDialog.Ask(this, "提交訊息", "輸入這次提交的說明（例如：新增木屋事件）");
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            busy = true;
            try
            {
                var (addCode, addOutput) = Proc.Run("git", new[] { "add", "-A" }, Host.Project.RootDirectory, 30000);
                if (addCode != 0)
                {
                    detailBox.Text = addOutput;
                    Host.Announce("加入暫存區失敗：" + FirstLine(addOutput));
                    return;
                }

                var (code, output) = Proc.Run(
                    "git",
                    new[] { "commit", "-m", message.Trim() },
                    Host.Project.RootDirectory,
                    60000);

                detailBox.Text = output;
                Host.Announce(code == 0 ? "提交成功。 " + FirstLine(output) : "提交失敗：" + FirstLine(output));
                RefreshStatus();
            }
            finally
            {
                busy = false;
            }
        }

        private static string FirstLine(string text)
        {
            string line = text.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
            line = line.Trim();
            return line.Length <= 160 ? line : line.Substring(0, 160) + "…";
        }
    }
}
