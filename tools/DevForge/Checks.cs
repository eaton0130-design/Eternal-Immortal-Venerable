using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace DevForge
{
    public enum CheckSeverity
    {
        Info,
        Warning,
        Error
    }

    public sealed class CheckResult
    {
        public CheckSeverity Severity { get; init; }
        public string Text { get; init; } = "";
        public string? FilePath { get; init; }
        public int Line { get; init; }

        public string SeverityLabel => Severity switch
        {
            CheckSeverity.Error => "錯誤",
            CheckSeverity.Warning => "警告",
            _ => "資訊"
        };

        public string Display => $"[{SeverityLabel}] {Text}";

        public override string ToString() => Display;
    }

    /// <summary>
    /// 專案健檢：JSON 合法性、章節引用、事件座標、傳送目標、配音與音效檔、
    /// Git 狀態、編譯結果。全部回傳成清單，讓首頁逐條念。
    /// </summary>
    public static class Checks
    {
        public static List<CheckResult> RunAll(ForgeProject project)
        {
            var results = new List<CheckResult>();

            if (!project.Found)
            {
                results.Add(new CheckResult
                {
                    Severity = CheckSeverity.Error,
                    Text = "找不到專案根目錄（需要同時存在 map.json 與 story.json）。"
                });
                return results;
            }

            JsonObject? story = LoadStory(project, results);
            MapFile? maps = LoadMaps(project, results);

            if (story != null)
            {
                CheckStory(project, story, results);
            }

            if (maps != null)
            {
                CheckMaps(project, maps, story, results);
                CheckMediaFiles(project, maps, results);
            }

            if (story != null)
            {
                CheckVoiceFiles(project, story, results);
            }

            CheckGit(project, results);
            CheckBuild(project, results);

            return results
                .OrderBy(r => r.Severity)
                .ThenBy(r => r.Text, StringComparer.Ordinal)
                .ToList();
        }

        private static JsonObject? LoadStory(ForgeProject project, List<CheckResult> results)
        {
            JsonObject? story = project.LoadStory(out string? error);
            if (error != null)
            {
                results.Add(Error(project, error, project.StoryPath));
            }
            else if (story != null)
            {
                int lines = story.Sum(pair => pair.Value is JsonArray array ? array.Count : 0);
                results.Add(Info(project, $"story.json 正常：{story.Count} 章、{lines} 句。", project.StoryPath));
            }

            return story;
        }

        private static MapFile? LoadMaps(ForgeProject project, List<CheckResult> results)
        {
            MapFile? maps = project.LoadMaps(out string? error);
            if (error != null)
            {
                results.Add(Error(project, error, project.MapPath));
            }
            else if (maps != null)
            {
                results.Add(Info(project, $"map.json 正常：{maps.Maps.Count} 張地圖。", project.MapPath));
            }

            return maps;
        }

        private static void CheckStory(ForgeProject project, JsonObject story, List<CheckResult> results)
        {
            if (story.Count == 0)
            {
                results.Add(Error(project, "story.json 沒有任何章節。", project.StoryPath));
                return;
            }

            foreach (KeyValuePair<string, JsonNode?> pair in story)
            {
                string chapter = pair.Key;
                if (pair.Value is not JsonArray array)
                {
                    results.Add(Error(project, $"章節「{chapter}」的值不是陣列。", project.StoryPath));
                    continue;
                }

                if (array.Count == 0)
                {
                    results.Add(Warning(project, $"章節「{chapter}」是空的，遊戲會顯示「劇情尚未撰寫」。", project.StoryPath));
                    continue;
                }

                int teleports = 0;
                bool seenPlain = false;
                bool warnedVoiceOrder = false;

                for (int i = 0; i < array.Count; i++)
                {
                    JsonNode? entry = array[i];
                    int lineNumber = i + 1;

                    if (entry is JsonValue value && value.TryGetValue<string>(out string? plain))
                    {
                        seenPlain = true;
                        if (string.IsNullOrWhiteSpace(plain))
                        {
                            results.Add(Warning(project, $"「{chapter}」第 {lineNumber} 句是空字串。", project.StoryPath));
                        }

                        continue;
                    }

                    if (entry is not JsonObject obj)
                    {
                        results.Add(Warning(project, $"「{chapter}」第 {lineNumber} 句格式無法辨識（既不是字串也不是物件）。", project.StoryPath));
                        continue;
                    }

                    if (obj["teleport"] is JsonObject)
                    {
                        teleports++;
                        continue;
                    }

                    if (obj["text"] is not JsonValue)
                    {
                        results.Add(Warning(project, $"「{chapter}」第 {lineNumber} 句缺少 text 欄位。", project.StoryPath));
                        continue;
                    }

                    bool hasVoice = obj["voice"] is JsonValue;
                    if (hasVoice)
                    {
                        if (!string.Equals(chapter, "第一段", StringComparison.Ordinal))
                        {
                            results.Add(Warning(project, $"「{chapter}」第 {lineNumber} 句有配音，但配音政策只允許第一段開場。", project.StoryPath));
                        }
                        else if (seenPlain && !warnedVoiceOrder)
                        {
                            warnedVoiceOrder = true;
                            results.Add(Warning(project, $"「{chapter}」第 {lineNumber} 句之後才出現配音，開場配音應該集中在最前面。", project.StoryPath));
                        }
                    }
                    else
                    {
                        seenPlain = true;
                    }
                }

                if (teleports > 1)
                {
                    results.Add(Warning(project, $"「{chapter}」有 {teleports} 個傳送指令，遊戲只會採用最後一個。", project.StoryPath));
                }
            }
        }

        private static void CheckMaps(ForgeProject project, MapFile maps, JsonObject? story, List<CheckResult> results)
        {
            HashSet<string> chapterNames = story == null
                ? new HashSet<string>(StringComparer.Ordinal)
                : new HashSet<string>(story.Select(pair => pair.Key), StringComparer.Ordinal);

            var duplicateNames = maps.Maps
                .GroupBy(m => m.Name, StringComparer.Ordinal)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key);

            foreach (string name in duplicateNames)
            {
                results.Add(Error(project, $"地圖名稱重複：「{name}」。", project.MapPath));
            }

            foreach (MapDef map in maps.Maps)
            {
                if (string.IsNullOrWhiteSpace(map.Name))
                {
                    results.Add(Error(project, "有一張地圖沒有名稱。", project.MapPath));
                    continue;
                }

                if (map.Width < 1 || map.Height < 1)
                {
                    results.Add(Error(project, $"地圖「{map.Name}」尺寸不合法（{map.Width} × {map.Height}）。", project.MapPath));
                    continue;
                }

                if (!InBounds(map, map.Start.X, map.Start.Y))
                {
                    results.Add(Error(project, $"地圖「{map.Name}」的起點 ({map.Start.X},{map.Start.Y}) 在地圖外。", project.MapPath));
                }
                else if (map.IsWall(map.Start.X, map.Start.Y))
                {
                    results.Add(Error(project, $"地圖「{map.Name}」的起點剛好是牆壁。", project.MapPath));
                }

                foreach (CellCoord wall in map.Walls)
                {
                    if (!InBounds(map, wall.X, wall.Y))
                    {
                        results.Add(Error(project, $"地圖「{map.Name}」的牆 ({wall.X},{wall.Y}) 在地圖外。", project.MapPath));
                    }
                }

                foreach (LocationDef location in map.Locations)
                {
                    if (!InBounds(map, location.X, location.Y))
                    {
                        results.Add(Error(project, $"地圖「{map.Name}」的地點「{location.Name}」({location.X},{location.Y}) 在地圖外。", project.MapPath));
                    }
                    else if (map.IsWall(location.X, location.Y))
                    {
                        results.Add(Warning(project, $"地圖「{map.Name}」的地點「{location.Name}」位在牆上。", project.MapPath));
                    }

                    if (string.IsNullOrWhiteSpace(location.Name))
                    {
                        results.Add(Warning(project, $"地圖「{map.Name}」有一個地點沒有名稱 ({location.X},{location.Y})。", project.MapPath));
                    }
                }

                var duplicateLocations = map.Locations
                    .GroupBy(l => (l.X, l.Y))
                    .Where(g => g.Count() > 1);
                foreach (var group in duplicateLocations)
                {
                    results.Add(Warning(project, $"地圖「{map.Name}」在 ({group.Key.X},{group.Key.Y}) 有多個地點，遊戲只會顯示第一個。", project.MapPath));
                }

                var duplicateEvents = map.Events
                    .GroupBy(e => (e.X, e.Y))
                    .Where(g => g.Count() > 1);
                foreach (var group in duplicateEvents)
                {
                    results.Add(Warning(project, $"地圖「{map.Name}」在 ({group.Key.X},{group.Key.Y}) 有多個事件，遊戲只會處理第一個。", project.MapPath));
                }

                foreach (EventDef ev in map.Events)
                {
                    if (!InBounds(map, ev.X, ev.Y))
                    {
                        results.Add(Error(project, $"地圖「{map.Name}」的事件 ({ev.X},{ev.Y}) 在地圖外。", project.MapPath));
                        continue;
                    }

                    if (map.IsWall(ev.X, ev.Y))
                    {
                        results.Add(Error(project, $"地圖「{map.Name}」的事件 ({ev.X},{ev.Y}) 位在牆上，玩家永遠踩不到。", project.MapPath));
                    }

                    if (!string.IsNullOrWhiteSpace(ev.Chapter))
                    {
                        if (story != null && !chapterNames.Contains(ev.Chapter!))
                        {
                            results.Add(Error(project, $"地圖「{map.Name}」({ev.X},{ev.Y}) 引用不存在的章節「{ev.Chapter}」。", project.MapPath));
                        }
                        else if (story != null
                                 && story[ev.Chapter!] is JsonArray chapterArray
                                 && chapterArray.Count == 0)
                        {
                            results.Add(Warning(project, $"地圖「{map.Name}」({ev.X},{ev.Y}) 的章節「{ev.Chapter}」目前沒有內容。", project.MapPath));
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(ev.Chapter) && !string.IsNullOrWhiteSpace(ev.Message))
                    {
                        results.Add(Warning(project, $"地圖「{map.Name}」({ev.X},{ev.Y}) 同時設定了章節與對話訊息，遊戲只會播劇情。", project.MapPath));
                    }

                    if (string.IsNullOrWhiteSpace(ev.Chapter)
                        && string.IsNullOrWhiteSpace(ev.Message)
                        && ev.Teleport == null
                        && ev.PlayedTeleport == null
                        && string.IsNullOrWhiteSpace(ev.GiveItem)
                        && !ev.UnlockBag
                        && !ev.UnlockEquipment)
                    {
                        results.Add(Warning(project, $"地圖「{map.Name}」({ev.X},{ev.Y}) 的事件沒有做任何事。", project.MapPath));
                    }

                    ValidateTeleport(project, maps, map, ev.Teleport, $"({ev.X},{ev.Y}) 的 teleport", results);
                    ValidateTeleport(project, maps, map, ev.PlayedTeleport, $"({ev.X},{ev.Y}) 的 playedTeleport", results);
                }
            }
        }

        private static void ValidateTeleport(
            ForgeProject project,
            MapFile maps,
            MapDef from,
            TeleportDef? teleport,
            string label,
            List<CheckResult> results)
        {
            if (teleport == null)
            {
                return;
            }

            MapDef? target = maps.Maps.FirstOrDefault(m =>
                string.Equals(m.Name, teleport.Map, StringComparison.OrdinalIgnoreCase));

            if (target == null)
            {
                results.Add(Error(project, $"地圖「{from.Name}」{label} 指向不存在的地圖「{teleport.Map}」。", project.MapPath));
                return;
            }

            if (!InBounds(target, teleport.X, teleport.Y))
            {
                results.Add(Error(project, $"地圖「{from.Name}」{label} 的目標 ({teleport.X},{teleport.Y}) 在「{target.Name}」範圍外。", project.MapPath));
                return;
            }

            if (target.IsWall(teleport.X, teleport.Y))
            {
                results.Add(Error(project, $"地圖「{from.Name}」{label} 的目標 ({teleport.X},{teleport.Y}) 在「{target.Name}」是牆壁。", project.MapPath));
            }
        }

        private static void CheckMediaFiles(ForgeProject project, MapFile maps, List<CheckResult> results)
        {
            foreach (MapDef map in maps.Maps)
            {
                CheckFile(project, map.Footstep, $"地圖「{map.Name}」的腳步聲", results);
                CheckFile(project, map.Music, $"地圖「{map.Name}」的背景音樂", results);
            }
        }

        private static void CheckVoiceFiles(ForgeProject project, JsonObject story, List<CheckResult> results)
        {
            int voiced = 0;
            int missing = 0;

            foreach (KeyValuePair<string, JsonNode?> pair in story)
            {
                if (pair.Value is not JsonArray array)
                {
                    continue;
                }

                foreach (JsonNode? entry in array)
                {
                    string? voice = StoryNode.GetVoice(entry);
                    if (string.IsNullOrWhiteSpace(voice))
                    {
                        continue;
                    }

                    voiced++;
                    string path = project.ResolvePath(voice);
                    if (!File.Exists(path))
                    {
                        missing++;
                        results.Add(Warning(project, $"配音檔缺少：{voice}（句子：{Trim(StoryNode.GetText(entry), 24)}）", path));
                    }
                }
            }

            if (voiced > 0)
            {
                results.Add(Info(project, $"配音綁定 {voiced} 句，缺少檔案 {missing} 個。", project.VoiceDirectory));
            }
        }

        private static void CheckFile(ForgeProject project, string? relativePath, string label, List<CheckResult> results)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                return;
            }

            if (!File.Exists(project.ResolvePath(relativePath)))
            {
                results.Add(Warning(project, $"{label} 檔案不存在：{relativePath}", project.ResolvePath(relativePath)));
            }
        }

        private static void CheckGit(ForgeProject project, List<CheckResult> results)
        {
            var (code, output) = Proc.Run("git", new[] { "status", "--porcelain" }, project.RootDirectory, 10000);
            if (code != 0)
            {
                results.Add(Info(project, "Git 狀態讀取失敗（可能不是 Git 儲存庫）。", project.RootDirectory));
                return;
            }

            int changes = output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Count(line => line.Trim().Length > 0);

            results.Add(changes == 0
                ? Info(project, "Git 工作區乾淨。", project.RootDirectory)
                : Info(project, $"Git 有 {changes} 個未提交的變更。", project.RootDirectory));
        }

        private static void CheckBuild(ForgeProject project, List<CheckResult> results)
        {
            if (!File.Exists(project.GameProjectPath))
            {
                results.Add(Warning(project, "找不到遊戲專案檔，跳過編譯檢查。", project.GameProjectPath));
                return;
            }

            var (code, output) = Proc.Run(
                "dotnet",
                new[] { "build", "-v", "minimal", "--nologo" },
                project.RootDirectory,
                300000);

            int warnings = ParseCount(output, @"(\d+)\s*個警告", @"(\d+) Warning");
            int errors = ParseCount(output, @"(\d+)\s*個錯誤", @"(\d+) Error");

            if (code == 0)
            {
                results.Add(warnings == 0
                    ? Info(project, "編譯成功，0 個警告。", project.GameProjectPath)
                    : Warning(project, $"編譯成功，但有 {warnings} 個警告。", project.GameProjectPath));
            }
            else
            {
                results.Add(Error(project, $"編譯失敗（結束代碼 {code}，{errors} 個錯誤）。{LastLines(output, 6)}", project.GameProjectPath));
            }
        }

        private static int ParseCount(string output, string chinesePattern, string englishPattern)
        {
            Match match = Regex.Match(output, chinesePattern);
            if (match.Success && int.TryParse(match.Groups[1].Value, out int count))
            {
                return count;
            }

            match = Regex.Match(output, englishPattern, RegexOptions.IgnoreCase);
            return match.Success && int.TryParse(match.Groups[1].Value, out int englishCount) ? englishCount : 0;
        }

        private static string LastLines(string text, int count)
        {
            string[] lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            string joined = string.Join(" ", lines.TakeLast(count)).Trim();
            return Trim(joined, 260);
        }

        private static string Trim(string text, int max)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }

            return text.Length <= max ? text : text.Substring(0, max) + "…";
        }

        private static bool InBounds(MapDef map, int x, int y)
        {
            return x >= 0 && y >= 0 && x < map.Width && y < map.Height;
        }

        private static CheckResult Info(ForgeProject project, string text, string? path = null)
        {
            return new CheckResult
            {
                Severity = CheckSeverity.Info,
                Text = text,
                FilePath = path ?? project.RootDirectory
            };
        }

        private static CheckResult Warning(ForgeProject project, string text, string? path = null)
        {
            return new CheckResult
            {
                Severity = CheckSeverity.Warning,
                Text = text,
                FilePath = path ?? project.RootDirectory
            };
        }

        private static CheckResult Error(ForgeProject project, string text, string? path = null)
        {
            return new CheckResult
            {
                Severity = CheckSeverity.Error,
                Text = text,
                FilePath = path ?? project.RootDirectory
            };
        }
    }
}
