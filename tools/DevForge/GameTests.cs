using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>一個可重複執行的遊戲煙霧測試：種存檔、送按鍵、讀畫面與存檔、還原玩家進度。</summary>
    public class GameTest
    {
        public string Name { get; init; } = "";
        public string Description { get; init; } = "";
        public string SeedMap { get; init; } = "";
        public int SeedX { get; init; }
        public int SeedY { get; init; }
        public string[] SeedChapters { get; init; } = Array.Empty<string>();
        public string[] SeedDefeatedEncounters { get; init; } = Array.Empty<string>();
        public bool SeedBag { get; init; }
        public bool SeedEquipment { get; init; }
        public string[] SeedItems { get; init; } = Array.Empty<string>();
        public string? SeedEquipped { get; init; }
        public Keys[] Steps { get; init; } = Array.Empty<Keys>();

        public string[] ExpectedText { get; init; } = Array.Empty<string>();
        public string[] UnexpectedText { get; init; } = Array.Empty<string>();
        public string? ExpectedMap { get; init; }
        public int? ExpectedX { get; init; }
        public int? ExpectedY { get; init; }
        public bool? ExpectedBag { get; init; }
        public bool? ExpectedEquipment { get; init; }
        public string[] ExpectedItems { get; init; } = Array.Empty<string>();
        public string[] ExpectedChapters { get; init; } = Array.Empty<string>();
        public string[] ExpectedDefeatedEncounters { get; init; } = Array.Empty<string>();
        public string[] UnexpectedChapters { get; init; } = Array.Empty<string>();

        public override string ToString() => $"{Name}：{Description}";
    }

    public sealed class GameTestResult
    {
        public bool Passed { get; init; }
        public string Summary { get; init; } = "";
        public List<string> Log { get; } = new List<string>();
        public List<string> Failures { get; } = new List<string>();
    }

    /// <summary>
    /// 測試跑車的引擎：用真實的遊戲執行檔跑一輪，按鍵用 Win32 訊息送進遊戲，
    /// 畫面文字用 UI Automation 讀，存檔用 SaveStore 驗證。跑完一定還原玩家原本的存檔與設定。
    /// </summary>
    public static class GameTests
    {
        private const int WmKeyDown = 0x0100;
        private const int WmKeyUp = 0x0101;
        private const int WmGetText = 0x000D;
        private const int WmClose = 0x0010;
        private const int ListBoxGetCount = 0x018B;
        private const int ListBoxGetTextLength = 0x018A;
        private const int ListBoxGetText = 0x0189;

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc callback, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, StringBuilder lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool GetGUIThreadInfo(uint threadId, ref GuiThreadInfo info);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint code, uint mapType);

        [DllImport("ole32.dll")]
        private static extern int CoInitializeEx(IntPtr reserved, uint flags);

        [DllImport("ole32.dll")]
        private static extern void CoUninitialize();

        [StructLayout(LayoutKind.Sequential)]
        private struct GuiThreadInfo
        {
            public int cbSize;
            public int flags;
            public IntPtr hwndActive;
            public IntPtr hwndFocus;
            public IntPtr hwndCapture;
            public IntPtr hwndMenuOwner;
            public IntPtr hwndMoveSize;
            public IntPtr hwndCaret;
            public NativeRect rcCaret;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        /// <summary>工坊內建的測試清單；地圖或劇情大改時，這裡要跟著更新。</summary>
        public static List<GameTest> Catalog { get; } = new List<GameTest>
        {
            new GameTest
            {
                Name = "讀檔與座標查詢",
                Description = "讀取凌虛峰存檔，按 C 查座標，確認讀檔位置正確",
                SeedMap = "凌虛峰",
                SeedX = 5,
                SeedY = 8,
                SeedChapters = new[] { "第一段", "第二段" },
                SeedDefeatedEncounters = new[] { "5,8:smoke_test_encounter::" },
                Steps = new[] { Keys.Space, Keys.C },
                ExpectedText = new[] { "目前位置：X 5，Y 8", "下山山道" },
                ExpectedMap = "凌虛峰",
                ExpectedX = 5,
                ExpectedY = 8,
                ExpectedChapters = new[] { "第一段", "第二段" },
                ExpectedDefeatedEncounters = new[] { "5,8:smoke_test_encounter::" }
            },
            new GameTest
            {
                Name = "牆壁阻擋",
                Description = "在凌虛峰往南撞牆，確認不會穿牆且存檔座標不變",
                SeedMap = "凌虛峰",
                SeedX = 5,
                SeedY = 8,
                SeedChapters = new[] { "第一段", "第二段" },
                Steps = new[] { Keys.Space, Keys.Down },
                ExpectedText = new[] { "前面有障礙物" },
                ExpectedMap = "凌虛峰",
                ExpectedX = 5,
                ExpectedY = 8
            },
            new GameTest
            {
                Name = "木屋桌上空章節與獎勵",
                Description = "走到桌上按 Enter，確認第四段佔位、飛劍與背包裝備解鎖",
                SeedMap = "葉凌天的木屋",
                SeedX = 2,
                SeedY = 2,
                SeedChapters = new[] { "第一段", "第二段", "第三段" },
                Steps = new[] { Keys.Space, Keys.Left, Keys.Up, Keys.Enter },
                ExpectedText = new[] { "獲得了飛劍", "已解鎖背包與裝備功能" },
                ExpectedMap = "葉凌天的木屋",
                ExpectedX = 1,
                ExpectedY = 1,
                ExpectedBag = true,
                ExpectedEquipment = true,
                ExpectedItems = new[] { "flying_sword" },
                ExpectedChapters = new[] { "第一段", "第二段", "第三段" },
                UnexpectedChapters = new[] { "第四段" }
            },
            new GameTest
            {
                Name = "木屋門口傳送回凌虛峰",
                Description = "站在木屋門口按 Enter，確認傳送目的地、提示訊息與存檔座標",
                SeedMap = "葉凌天的木屋",
                SeedX = 2,
                SeedY = 1,
                SeedChapters = new[] { "第一段", "第二段", "第三段" },
                Steps = new[] { Keys.Space, Keys.Down, Keys.Enter },
                ExpectedText = new[] { "你走出木屋，回到了凌虛峰", "目前位置：X 5，Y 3" },
                ExpectedMap = "凌虛峰",
                ExpectedX = 5,
                ExpectedY = 3
            },
            new GameTest
            {
                Name = "背包讀檔顯示飛劍",
                Description = "解鎖背包的存檔讀入後，F1 → 背包應看到飛劍與說明",
                SeedMap = "凌虛峰",
                SeedX = 5,
                SeedY = 3,
                SeedChapters = new[] { "第一段", "第二段", "第三段" },
                SeedBag = true,
                SeedEquipment = true,
                SeedItems = new[] { "flying_sword" },
                Steps = new[] { Keys.Space, Keys.F1, Keys.Down, Keys.Space },
                ExpectedText = new[] { "飛劍", "一把可御使的飛劍" },
                ExpectedBag = true,
                ExpectedEquipment = true,
                ExpectedItems = new[] { "flying_sword" }
            }
        };

        public static GameTestResult Run(ForgeProject project, GameTest test, string gameExe, Action<string> log)
        {
            var result = new GameTestResultBuilder();
            string savePath = project.SavePath;
            string settingsPath = Path.Combine(project.SaveDirectory, "settings.json");

            string? originalSave = ReadBytes(savePath);
            string? originalSettings = ReadBytes(settingsPath);
            Process? process = null;
            int comResult = CoInitializeEx(IntPtr.Zero, 0);

            try
            {
                Directory.CreateDirectory(project.SaveDirectory);

                var seed = new SaveData
                {
                    Version = 1,
                    Map = test.SeedMap,
                    X = test.SeedX,
                    Y = test.SeedY,
                    PlayedChapters = test.SeedChapters.ToList(),
                    DefeatedEncounters = test.SeedDefeatedEncounters.ToList(),
                    BagUnlocked = test.SeedBag,
                    EquipmentUnlocked = test.SeedEquipment,
                    InventoryItems = test.SeedItems.ToList(),
                    EquippedItemId = test.SeedEquipped
                };

                if (!SaveStore.Save(savePath, seed, out string? saveError))
                {
                    return result.Fail("無法寫入測試存檔：" + saveError);
                }

                // 測試時關掉配音與腳步聲，避免音效播放時間影響按鍵節奏。
                SettingsStore.Save(settingsPath, new SettingsData { VoiceEnabled = false, FootstepEnabled = false }, out _);

                result.Write($"已種測試存檔：{test.SeedMap} ({test.SeedX},{test.SeedY})");
                log(result.LastLog);

                var startInfo = new ProcessStartInfo
                {
                    FileName = gameExe,
                    WorkingDirectory = Path.GetDirectoryName(gameExe) ?? project.RootDirectory,
                    UseShellExecute = false
                };

                process = Process.Start(startInfo);
                if (process == null)
                {
                    return result.Fail("無法啟動遊戲執行檔。");
                }

                IntPtr window = WaitForMainWindow(process, 20000);
                if (window == IntPtr.Zero)
                {
                    return result.Fail("遊戲在 20 秒內沒有開出主視窗。");
                }

                result.Write("遊戲已啟動，開始送按鍵。");
                log(result.LastLog);

                Thread.Sleep(1500);

                foreach (Keys key in test.Steps)
                {
                    SendKey(window, key);
                    result.Write("送出按鍵：" + key);
                    log(result.LastLog);
                    Thread.Sleep(key == Keys.Enter || key == Keys.Space ? 500 : 300);
                }

                Thread.Sleep(1200);

                List<string> screenText = ReadScreenText(window);
                result.ScreenText = string.Join("\n", screenText);

                Thread.Sleep(500);

                CloseGame(process, window);
                process = null;

                SaveData? endSave = SaveStore.Load(savePath, out string? loadError);
                if (loadError != null)
                {
                    result.Write("讀取測試後存檔失敗：" + loadError);
                }

                Evaluate(test, result, screenText, endSave);
                return result.Build();
            }
            catch (Exception ex)
            {
                return result.Fail("測試過程發生例外：" + ex.Message);
            }
            finally
            {
                if (process != null)
                {
                    try
                    {
                        if (!process.HasExited)
                        {
                            process.Kill(true);
                        }
                    }
                    catch
                    {
                        // 收尾失敗不影響測試結果。
                    }
                    finally
                    {
                        process.Dispose();
                    }
                }

                Restore(savePath, originalSave);
                Restore(settingsPath, originalSettings);

                if (comResult >= 0)
                {
                    CoUninitialize();
                }
            }
        }

        private static void Evaluate(GameTest test, GameTestResultBuilder result, List<string> screenText, SaveData? save)
        {
            string joined = string.Join("\n", screenText);

            foreach (string expected in test.ExpectedText)
            {
                if (!joined.Contains(expected, StringComparison.Ordinal))
                {
                    result.Fail($"畫面上找不到「{expected}」。");
                }
            }

            foreach (string unexpected in test.UnexpectedText)
            {
                if (joined.Contains(unexpected, StringComparison.Ordinal))
                {
                    result.Fail($"畫面不該出現「{unexpected}」。");
                }
            }

            if (save == null)
            {
                result.Fail("測試後讀不到存檔。");
                return;
            }

            if (test.ExpectedMap != null && !string.Equals(save.Map, test.ExpectedMap, StringComparison.Ordinal))
            {
                result.Fail($"存檔地圖是「{save.Map}」，預期「{test.ExpectedMap}」。");
            }

            if (test.ExpectedX != null && save.X != test.ExpectedX)
            {
                result.Fail($"存檔 X 是 {save.X}，預期 {test.ExpectedX}。");
            }

            if (test.ExpectedY != null && save.Y != test.ExpectedY)
            {
                result.Fail($"存檔 Y 是 {save.Y}，預期 {test.ExpectedY}。");
            }

            if (test.ExpectedBag != null && save.BagUnlocked != test.ExpectedBag)
            {
                result.Fail($"背包解鎖是 {save.BagUnlocked}，預期 {test.ExpectedBag}。");
            }

            if (test.ExpectedEquipment != null && save.EquipmentUnlocked != test.ExpectedEquipment)
            {
                result.Fail($"裝備解鎖是 {save.EquipmentUnlocked}，預期 {test.ExpectedEquipment}。");
            }

            foreach (string item in test.ExpectedItems)
            {
                if (!save.InventoryItems.Contains(item, StringComparer.Ordinal))
                {
                    result.Fail($"存檔背包缺少道具「{item}」。");
                }
            }

            foreach (string chapter in test.ExpectedChapters)
            {
                if (!save.PlayedChapters.Contains(chapter, StringComparer.Ordinal))
                {
                    result.Fail($"存檔已播放章節缺少「{chapter}」。");
                }
            }

            foreach (string chapter in test.UnexpectedChapters)
            {
                if (save.PlayedChapters.Contains(chapter, StringComparer.Ordinal))
                {
                    result.Fail($"存檔不該標記「{chapter}」已播放。");
                }
            }

            foreach (string encounter in test.ExpectedDefeatedEncounters)
            {
                if (!save.DefeatedEncounters.Contains(encounter, StringComparer.OrdinalIgnoreCase))
                {
                    result.Fail($"存檔已擊敗遭遇缺少「{encounter}」。");
                }
            }
        }

        private static void CloseGame(Process process, IntPtr window)
        {
            try
            {
                PostMessage(window, WmClose, IntPtr.Zero, IntPtr.Zero);
                if (process.WaitForExit(5000))
                {
                    return;
                }

                process.Kill(true);
                process.WaitForExit(3000);
            }
            catch
            {
                // 關不掉就交給 finally 的 Kill。
            }
        }

        private static IntPtr WaitForMainWindow(Process process, int timeoutMs)
        {
            int waited = 0;
            while (waited < timeoutMs)
            {
                process.Refresh();
                if (process.HasExited)
                {
                    return IntPtr.Zero;
                }

                if (process.MainWindowHandle != IntPtr.Zero)
                {
                    return process.MainWindowHandle;
                }

                Thread.Sleep(200);
                waited += 200;
            }

            return IntPtr.Zero;
        }

        private static void SendKey(IntPtr mainWindow, Keys key)
        {
            IntPtr target = mainWindow;
            try
            {
                uint threadId = GetWindowThreadProcessId(mainWindow, out _);
                var info = new GuiThreadInfo { cbSize = Marshal.SizeOf<GuiThreadInfo>() };
                if (GetGUIThreadInfo(threadId, ref info) && info.hwndFocus != IntPtr.Zero)
                {
                    target = info.hwndFocus;
                }
            }
            catch
            {
                // 拿不到焦點就送回主視窗，KeyPreview 照樣會處理。
            }

            uint virtualKey = (uint)key;
            uint scan = MapVirtualKey(virtualKey, 0);
            int down = unchecked((int)(1u | (scan << 16)));
            int up = unchecked((int)(1u | (scan << 16) | (1u << 30) | (1u << 31)));

            PostMessage(target, WmKeyDown, (IntPtr)virtualKey, (IntPtr)down);
            Thread.Sleep(30);
            PostMessage(target, WmKeyUp, (IntPtr)virtualKey, (IntPtr)up);
        }

        /// <summary>先試 UI Automation 讀語意文字；失敗就退回 Win32 控制項文字。</summary>
        private static List<string> ReadScreenText(IntPtr window)
        {
            var texts = new List<string>();

            try
            {
                AutomationElement root = AutomationElement.FromHandle(window);
                AutomationElementCollection elements = root.FindAll(TreeScope.Descendants, Condition.TrueCondition);
                foreach (AutomationElement element in elements)
                {
                    try
                    {
                        string name = element.Current.Name;
                        if (!string.IsNullOrWhiteSpace(name))
                        {
                            texts.Add(name);
                        }
                    }
                    catch (ElementNotAvailableException)
                    {
                        // 畫面剛切換，元素一瞬間消失是正常的。
                    }
                }
            }
            catch
            {
                // UIA 失敗就走下面的 Win32 備援。
            }

            if (texts.Count == 0)
            {
                EnumChildWindows(window, (hWnd, _) =>
                {
                    string? text = ReadWindowText(hWnd);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        texts.Add(text);
                    }

                    return true;
                }, IntPtr.Zero);
            }

            return texts;
        }

        private static string? ReadWindowText(IntPtr hWnd)
        {
            var builder = new StringBuilder(1024);
            if (SendMessage(hWnd, WmGetText, (IntPtr)builder.Capacity, builder) != IntPtr.Zero)
            {
                return builder.ToString();
            }

            int count = (int)SendMessage(hWnd, ListBoxGetCount, IntPtr.Zero, IntPtr.Zero);
            if (count > 0)
            {
                var lines = new List<string>();
                for (int i = 0; i < count; i++)
                {
                    int length = (int)SendMessage(hWnd, ListBoxGetTextLength, (IntPtr)i, IntPtr.Zero);
                    if (length <= 0)
                    {
                        continue;
                    }

                    var item = new StringBuilder(length + 1);
                    SendMessage(hWnd, ListBoxGetText, (IntPtr)i, item);
                    lines.Add(item.ToString());
                }

                return string.Join("\n", lines);
            }

            return null;
        }

        private static string? ReadBytes(string path)
        {
            try
            {
                return File.Exists(path) ? Convert.ToBase64String(File.ReadAllBytes(path)) : null;
            }
            catch
            {
                return null;
            }
        }

        private static void Restore(string path, string? base64)
        {
            try
            {
                if (base64 == null)
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }

                    return;
                }

                File.WriteAllBytes(path, Convert.FromBase64String(base64));
            }
            catch
            {
                // 還原失敗時至少測試本身已經結束，工坊會在存檔實驗室手動處理。
            }
        }

        private sealed class GameTestResultBuilder
        {
            private readonly List<string> log = new List<string>();
            private readonly List<string> failures = new List<string>();

            public string ScreenText { get; set; } = "";

            public string LastLog => log.Count == 0 ? "" : log[log.Count - 1];

            public void Write(string line) => log.Add(line);

            public GameTestResult Fail(string message)
            {
                failures.Add(message);
                return Build();
            }

            public GameTestResult Build()
            {
                bool passed = failures.Count == 0;
                string summary = passed
                    ? "通過"
                    : "失敗：" + string.Join("；", failures);

                var result = new GameTestResult { Passed = passed, Summary = summary };
                result.Log.AddRange(log);
                if (!passed)
                {
                    result.Log.Add("畫面文字：" + ScreenText);
                }

                result.Failures.AddRange(failures);
                return result;
            }
        }
    }
}
