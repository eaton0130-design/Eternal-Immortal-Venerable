using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace DevForge
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            ApplicationConfiguration.Initialize();
            Speech.Initialize();

            // 開工坊就先比對原始碼與 publish\DevForge 的 exe；有改就接力重包，不碰遊戲 exe。
            bool justUpdated = SelfUpdater.ConsumeUpdatedFlag();
            try
            {
                if (SelfUpdater.TryBeginUpdate())
                {
                    Speech.Speak("發現工坊原始碼有更新，正在重新打包並重新啟動，請稍候。");
                    // NVDA 是非同步念的，給它一秒半把話講完再退場，別讓更新把提示吞掉。
                    System.Threading.Thread.Sleep(1500);
                    return;
                }

                if (justUpdated)
                {
                    Speech.Speak("工坊已更新到最新版本。");
                }

                Application.Run(new ForgeForm());
            }
            finally
            {
                Speech.Shutdown();
            }
        }
    }

    /// <summary>
    /// 唯一的視窗「八荒開發工坊」。左邊模組清單、右邊內容、底部狀態列，
    /// 所有模組都是 UserControl，只靠 Visible + BringToFront 切換。
    /// </summary>
    public sealed class ForgeForm : Form
    {
        private readonly ForgeProject project;
        private readonly ListBox moduleList;
        private readonly Panel hostPanel;
        private readonly Label statusLabel;
        private readonly List<ForgeView> views = new List<ForgeView>();

        private readonly HomeView homeView;
        private readonly StoryEditorView storyView;
        private readonly MapEditorView mapView;
        private readonly VoiceView voiceView;
        private readonly TestsView testsView;
        private readonly BuildView buildView;
        private readonly GitView gitView;
        private readonly SaveLabView saveLabView;
        private readonly CharacterEditorView characterView;
        private readonly BattleAudioEditorView battleAudioView;
        private readonly EnemyEditorView enemyView;
        private readonly SkillEditorView skillView;
        private readonly QuestEditorView questView;
        private readonly DialogueEditorView dialogueView;
        private readonly StoryEditorView sideStoryView;
        private readonly CompanionEditorView companionView;

        private ForgeView? currentView;
        private Process? gameProcess;

        public ForgeProject Project => project;

        public ForgeForm()
        {
            project = ForgeProject.Locate();

            Text = "八荒開發工坊";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1140, 780);
            MinimumSize = new Size(920, 620);
            KeyPreview = true;
            Font = Ui.BaseFont;

            moduleList = new ListBox
            {
                Dock = DockStyle.Fill,
                Font = Ui.BaseFont,
                IntegralHeight = false,
                AccessibleName = "模組清單，共 16 項，上下鍵選擇，Enter 開啟",
                AccessibleDescription = "Alt 加 1 到 9 或 Alt 加 0 跳到前十項；Alt Shift 加 1 到 6 直達敵人、技能、任務、對話、支線劇情與夥伴編輯"
            };

            hostPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6) };

            statusLabel = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 58,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(10, 0, 10, 0),
                Font = Ui.BaseFont,
                AutoEllipsis = true,
                Text = "八荒開發工坊已就緒。按 F1 聽操作說明。"
            };
            statusLabel.AccessibleName = statusLabel.Text;

            homeView = new HomeView(this);
            storyView = new StoryEditorView(this);
            mapView = new MapEditorView(this);
            voiceView = new VoiceView(this);
            testsView = new TestsView(this);
            buildView = new BuildView(this);
            gitView = new GitView(this);
            saveLabView = new SaveLabView(this);
            characterView = new CharacterEditorView(this);
            battleAudioView = new BattleAudioEditorView(this);
            enemyView = new EnemyEditorView(this);
            skillView = new SkillEditorView(this);
            questView = new QuestEditorView(this);
            dialogueView = new DialogueEditorView(this);
            sideStoryView = new StoryEditorView(this, true);
            companionView = new CompanionEditorView(this);

            views.Add(homeView);
            views.Add(storyView);
            views.Add(mapView);
            views.Add(voiceView);
            views.Add(testsView);
            views.Add(buildView);
            views.Add(gitView);
            views.Add(saveLabView);
            views.Add(characterView);
            views.Add(battleAudioView);
            views.Add(enemyView);
            views.Add(skillView);
            views.Add(questView);
            views.Add(dialogueView);
            views.Add(sideStoryView);
            views.Add(companionView);

            string[] moduleNames =
            {
                "首頁健檢",
                "劇情編輯",
                "地圖編輯",
                "語音工坊",
                "測試跑車",
                "建置發佈",
                "版本控制",
                "存檔實驗室",
                "角色編輯",
                "戰鬥音效",
                "敵人編輯",
                "技能編輯",
                "任務編輯",
                "對話編輯",
                "支線劇情編輯",
                "夥伴編輯"
            };

            for (int i = 0; i < moduleNames.Length; i++)
            {
                moduleList.Items.Add($"{i + 1}. {moduleNames[i]}");
            }

            moduleList.SelectedIndex = 0;
            moduleList.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Enter)
                {
                    return;
                }

                e.Handled = true;
                e.SuppressKeyPress = true;
                ActivateModule(moduleList.SelectedIndex);
            };
            moduleList.DoubleClick += (_, _) => ActivateModule(moduleList.SelectedIndex);

            var openButton = Ui.Button(
                "開啟 (&Enter)",
                "開啟模組",
                "開啟清單中選取的模組",
                (_, _) => ActivateModule(moduleList.SelectedIndex));
            var leftButtons = Ui.Row(DockStyle.Bottom, openButton);

            var leftPanel = new Panel
            {
                Dock = DockStyle.Left,
                Width = 250,
                Padding = new Padding(8),
                Font = Ui.BaseFont
            };
            leftPanel.Controls.Add(moduleList);
            leftPanel.Controls.Add(leftButtons);
            leftPanel.Controls.Add(Ui.Label("模組（Alt+1～9、Alt+0、Alt+Shift+1～6）", 32, true));

            foreach (ForgeView view in views)
            {
                view.Visible = false;
                hostPanel.Controls.Add(view);
            }

            Controls.Add(hostPanel);
            Controls.Add(leftPanel);
            Controls.Add(statusLabel);

            if (!project.Found)
            {
                SetStatus("警告：找不到專案根目錄，請確認工坊放在《八荒大陸》專案內的 tools\\DevForge。目前位置：" + project.RootDirectory);
            }
            else
            {
                SetStatus(project.QuickStats());
            }

            FormClosing += OnFormClosing;
            Shown += (_, _) => ActivateModule(0);
        }

        private void OnFormClosing(object? sender, FormClosingEventArgs e)
        {
            if (views.Any(view => view.HasUnsavedChanges))
            {
                if (!Ui.Confirm(this, "尚未儲存", "有模組還有未儲存的變更，確定要關閉工坊嗎？"))
                {
                    e.Cancel = true;
                    return;
                }
            }

            StopGame();
        }

        public void ActivateModule(int index)
        {
            if (index < 0 || index >= views.Count)
            {
                return;
            }

            ForgeView view = views[index];
            if (currentView != null)
            {
                currentView.Visible = false;
            }

            currentView = view;
            view.Visible = true;
            view.BringToFront();
            moduleList.SelectedIndex = index;
            SetStatus(view.ModuleName + "。");
            view.OnActivate();
            view.FocusFirst();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            Keys modifiers = keyData & Keys.Modifiers;

            // 新模組用 Alt+Shift+1～6 直達；一定要放在 Alt+數字之前攔截，
            // 否則 Alt+Shift+1 會被下面的 Alt+1 吃掉，跑回首頁。
            if ((modifiers & Keys.Alt) != 0 && (modifiers & Keys.Shift) != 0)
            {
                if (key == Keys.D1 || key == Keys.NumPad1)
                {
                    ActivateModule(10);
                    return true;
                }
                if (key == Keys.D2 || key == Keys.NumPad2)
                {
                    ActivateModule(11);
                    return true;
                }
                if (key == Keys.D3 || key == Keys.NumPad3)
                {
                    ActivateModule(12);
                    return true;
                }
                if (key == Keys.D4 || key == Keys.NumPad4)
                {
                    ActivateModule(13);
                    return true;
                }
                if (key == Keys.D5 || key == Keys.NumPad5)
                {
                    ActivateModule(14);
                    return true;
                }
                if (key == Keys.D6 || key == Keys.NumPad6)
                {
                    ActivateModule(15);
                    return true;
                }
            }

            if ((modifiers & (Keys.Alt | Keys.Shift | Keys.Control)) == Keys.Alt
                && key >= Keys.D1 && key <= Keys.D9)
            {
                ActivateModule(key - Keys.D1);
                return true;
            }

            if ((modifiers & (Keys.Alt | Keys.Shift | Keys.Control)) == Keys.Alt && key == Keys.D0)
            {
                ActivateModule(9);
                return true;
            }

            if (key == Keys.F5 && (modifiers & Keys.Shift) != 0)
            {
                StopGame();
                return true;
            }

            switch (key)
            {
                case Keys.F1:
                    SpeakHelp();
                    return true;
                case Keys.F2:
                    currentView?.OnRefresh();
                    return true;
                case Keys.F5:
                    ActivateModule(5);
                    buildView.BuildAndRun();
                    return true;
                case Keys.F6:
                    ActivateModule(4);
                    testsView.RunSelected();
                    return true;
                case Keys.F7:
                    ActivateModule(5);
                    buildView.Publish();
                    return true;
                case Keys.F8:
                    ActivateModule(5);
                    buildView.PackageZip();
                    return true;
                case Keys.F9:
                    ActivateModule(0);
                    homeView.RunChecks();
                    return true;
                case Keys.S when (modifiers & Keys.Control) != 0:
                    currentView?.OnSave();
                    return true;
                case Keys.U when (modifiers & Keys.Control) != 0:
                    ShowUnsavedModules();
                    return true;
                case Keys.B when (modifiers & Keys.Control) != 0:
                    ActivateModule(5);
                    buildView.BuildOnly();
                    return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void SpeakHelp()
        {
            string helpPath = Path.Combine(Project.RootDirectory, "devforge help", "00-總覽與快捷鍵.txt");
            if (File.Exists(helpPath))
            {
                try
                {
                    string text = File.ReadAllText(helpPath).Trim();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        Announce("已開啟工坊說明。詳細 TXT 在專案根目錄 devforge help 資料夾。" + text);
                        return;
                    }
                }
                catch
                {
                    // 讀不到就退回內建簡短提示，至少 F1 不會啞巴。
                }
            }

            Announce("找不到 devforge help 說明檔。請確認專案根目錄有 devforge help 資料夾。");
        }

        private void ShowUnsavedModules()
        {
            var dirty = new List<string>();
            for (int i = 0; i < views.Count; i++)
            {
                if (views[i].HasUnsavedChanges)
                {
                    dirty.Add($"{i + 1} {views[i].ModuleName}");
                }
            }

            if (dirty.Count == 0)
            {
                Announce("目前沒有未儲存的模組，全部都很乖。");
                return;
            }

            string list = string.Join("、", dirty);
            Announce($"有 {dirty.Count} 個模組尚未儲存：{list}。按 Ctrl+S 可儲存目前模組。");
        }

        public void Announce(string message)
        {
            SetStatus(message);
            Speech.Speak(message);
        }

        public void SetStatus(string message)
        {
            statusLabel.Text = message;
            statusLabel.AccessibleName = message;
        }

        public void OpenInVsCode(string? path, int line = 1)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                Announce("檔案不存在：" + path);
                return;
            }

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c code -g \"{path}:{line}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                Process.Start(psi);
                SetStatus($"已在 VS Code 開啟 {Path.GetFileName(path)} 第 {line} 行。");
            }
            catch (Exception ex)
            {
                Announce("開啟 VS Code 失敗：" + ex.Message + "。請確認 code 指令已加入 PATH。");
            }
        }

        public void OpenFolder(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
                SetStatus("已在檔案總管開啟：" + path);
            }
            catch (Exception ex)
            {
                Announce("開啟資料夾失敗：" + ex.Message);
            }
        }

        public string? FindGameExe()
        {
            if (!Directory.Exists(project.DebugDirectory))
            {
                return null;
            }

            return Directory.GetFiles(project.DebugDirectory, "*.exe")
                .FirstOrDefault(file => !Path.GetFileName(file).StartsWith("DevForge", StringComparison.OrdinalIgnoreCase));
        }

        public void StartGame()
        {
            string? exe = FindGameExe();
            if (exe == null)
            {
                Announce("找不到遊戲執行檔，請先建置。");
                return;
            }

            StopGame();
            try
            {
                gameProcess = Process.Start(new ProcessStartInfo
                {
                    FileName = exe,
                    WorkingDirectory = Path.GetDirectoryName(exe) ?? project.RootDirectory
                });
                Announce("遊戲已啟動。");
            }
            catch (Exception ex)
            {
                Announce("啟動遊戲失敗：" + ex.Message);
            }
        }

        public void StopGame()
        {
            if (gameProcess == null)
            {
                return;
            }

            try
            {
                if (!gameProcess.HasExited)
                {
                    gameProcess.Kill(true);
                    Announce("已停止遊戲。");
                }
            }
            catch
            {
                // 關不掉就算了。
            }
            finally
            {
                gameProcess.Dispose();
                gameProcess = null;
            }
        }
    }
}
