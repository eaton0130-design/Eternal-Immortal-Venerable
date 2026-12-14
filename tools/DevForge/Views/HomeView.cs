using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>首頁：專案概況 + 一鍵健檢結果。</summary>
    public sealed class HomeView : ForgeView
    {
        private readonly Label summary;
        private readonly Label hint;
        private readonly ListBox resultList;
        private readonly List<CheckResult> results = new List<CheckResult>();
        private bool running;

        public HomeView(ForgeForm host) : base(host, "首頁健檢")
        {
            summary = Ui.Label("", 54);

            var buttons = Ui.Row(
                DockStyle.Top,
                Ui.Button("重新健檢 (F9)", "重新健檢", "檢查劇情、地圖、配音、Git 與編譯狀態", (_, _) => RunChecks()),
                Ui.Button("開啟專案資料夾", "開啟專案資料夾", "用檔案總管開啟《八荒大陸》專案根目錄", (_, _) => Host.OpenFolder(Host.Project.RootDirectory)),
                Ui.Button("用 VS Code 開啟", "用 VS Code 開啟", "用 VS Code 開啟目前專案", (_, _) => Host.OpenInVsCode(Host.Project.GameProjectPath)));

            resultList = Ui.ListBox(
                "健檢結果清單",
                "上下鍵逐條閱讀，Enter 跳到有問題的檔案。錯誤會排在最前面。");
            resultList.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Enter)
                {
                    return;
                }

                e.Handled = true;
                e.SuppressKeyPress = true;
                OpenSelected();
            };
            resultList.DoubleClick += (_, _) => OpenSelected();

            hint = Ui.Label("Enter 跳到有問題的檔案；F9 重新健檢；F5 建置並啟動遊戲。", 28);

            Controls.Add(resultList);
            Controls.Add(hint);
            Ui.AddTop(this, summary, buttons);
        }

        public override void FocusFirst()
        {
            resultList.Focus();
        }

        public override void OnActivate()
        {
            summary.Text = Host.Project.Found
                ? Host.Project.QuickStats() + "　（F9 開始健檢）"
                : "找不到專案根目錄：" + Host.Project.RootDirectory;
            Host.SetStatus(summary.Text);
        }

        public async void RunChecks()
        {
            if (running)
            {
                Host.Announce("健檢正在進行中，請稍候。");
                return;
            }

            if (!Host.Project.Found)
            {
                Host.Announce("找不到專案根目錄，無法健檢。");
                return;
            }

            running = true;
            Host.Announce("開始健檢，正在檢查劇情、地圖、配音、Git 與編譯，請稍候。");

            try
            {
                List<CheckResult> list = await Task.Run(() => Checks.RunAll(Host.Project));

                results.Clear();
                results.AddRange(list);

                resultList.BeginUpdate();
                resultList.Items.Clear();
                foreach (CheckResult result in results)
                {
                    resultList.Items.Add(result.Display);
                }
                resultList.EndUpdate();

                int errors = results.Count(r => r.Severity == CheckSeverity.Error);
                int warnings = results.Count(r => r.Severity == CheckSeverity.Warning);

                summary.Text = Host.Project.QuickStats()
                    + $"　檢查結果：{errors} 個錯誤、{warnings} 個警告、{results.Count} 條訊息。";

                if (errors > 0)
                {
                    Host.Announce($"健檢完成，發現 {errors} 個錯誤、{warnings} 個警告。清單已按嚴重度排序。");
                }
                else if (warnings > 0)
                {
                    Host.Announce($"健檢完成，沒有錯誤，有 {warnings} 個警告。");
                }
                else
                {
                    Host.Announce("健檢完成，一切正常。");
                }
            }
            catch (Exception ex)
            {
                Host.Announce("健檢失敗：" + ex.Message);
            }
            finally
            {
                running = false;
            }
        }

        private void OpenSelected()
        {
            int index = resultList.SelectedIndex;
            if (index < 0 || index >= results.Count)
            {
                return;
            }

            CheckResult result = results[index];
            if (!string.IsNullOrWhiteSpace(result.FilePath))
            {
                Host.OpenInVsCode(result.FilePath, Math.Max(1, result.Line));
            }

            Host.SetStatus(result.Display);
        }
    }
}
