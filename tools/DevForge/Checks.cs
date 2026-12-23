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
                CheckStoryMusic(project, story, results);
                CheckStorySfx(project, story, results);
                CheckQuests(project, story, results);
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

            CheckCharacter(project, results);
            CheckBattleCatalogs(project, results);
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

            int emptyChapters = 0;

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
                    results.Add(Warning(
                        project,
                        $"章節「{chapter}」是空的，遊戲會顯示「劇情尚未撰寫」。如果只是佔位，建議在章節名稱後面加「（未撰寫）」，免得玩家以為劇情壞了。",
                        project.StoryPath));
                    emptyChapters++;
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

            if (emptyChapters > 0)
            {
                results.Add(Info(project, $"story.json 有 {emptyChapters} 個空章節，發佈前記得補內容或標成佔位。", project.StoryPath));
            }
        }

        /// <summary>
        /// 劇情配樂健檢：章節是否存在、音樂檔在不在、音量是否 0～1、
        /// startAt／stopAt 是否真的找得到句子。找不到標記時遊戲會退回合理預設，所以是警告不是錯誤。
        /// </summary>
        private static void CheckStoryMusic(ForgeProject project, JsonObject story, List<CheckResult> results)
        {
            if (!File.Exists(project.StoryMusicPath))
            {
                results.Add(Info(project, "還沒有 story_music.json，所有劇情目前都不配樂（不影響播放）。", project.StoryMusicPath));
                return;
            }

            Dictionary<string, StoryMusicCueData> table = project.LoadStoryMusic(out string? error);
            if (error != null)
            {
                results.Add(Error(project, error, project.StoryMusicPath));
                return;
            }

            int configured = 0;
            foreach (KeyValuePair<string, StoryMusicCueData> pair in table)
            {
                string chapter = pair.Key;
                StoryMusicCueData cue = pair.Value;

                if (!story.ContainsKey(chapter))
                {
                    results.Add(Warning(project, $"story_music.json 的章節「{chapter}」在 story.json 不存在。", project.StoryMusicPath));
                }

                JsonArray? array = story[chapter] as JsonArray;

                bool hasAnyTrack = !string.IsNullOrWhiteSpace(cue.Music);
                if (hasAnyTrack)
                {
                    configured++;
                    CheckMusicCue(project, chapter, array, cue, "背景音樂", results);
                }
                else if (cue.Layers.Count == 0)
                {
                    results.Add(Warning(project, $"章節「{chapter}」的配樂資料沒有 music 路徑也沒有疊加音軌，等於沒配樂。", project.StoryMusicPath));
                }

                for (int i = 0; i < cue.Layers.Count; i++)
                {
                    StoryMusicCueData layer = cue.Layers[i];
                    string label = $"第 {i + 1} 條疊加音軌";
                    if (string.IsNullOrWhiteSpace(layer.Music))
                    {
                        results.Add(Warning(project, $"章節「{chapter}」的{label}沒有 music 路徑，會被忽略。", project.StoryMusicPath));
                        continue;
                    }

                    CheckMusicCue(project, chapter, array, layer, label, results);
                }
            }

            results.Add(Info(project, $"story_music.json 正常：{configured} 章有主配樂（疊加音軌另計）。", project.StoryMusicPath));
        }

        private static void CheckMusicCue(
            ForgeProject project,
            string chapter,
            JsonArray? array,
            StoryMusicCueData cue,
            string label,
            List<CheckResult> results)
        {
            CheckFile(project, cue.Music, $"章節「{chapter}」的{label}", results);

            if (cue.Volume.HasValue && (cue.Volume.Value < 0f || cue.Volume.Value > 1f))
            {
                results.Add(Warning(
                    project,
                    $"章節「{chapter}」的{label}音量 {cue.Volume.Value} 超出 0～1，遊戲會自動縮到範圍內。",
                    project.StoryMusicPath));
            }

            CheckMusicMarker(project, chapter, array, cue.StartAt, "開始", "從頭播", results);
            CheckMusicMarker(project, chapter, array, cue.StopAt, "停止", "播到結束", results);
        }

        private static void CheckMusicMarker(
            ForgeProject project,
            string chapter,
            JsonArray? array,
            string? marker,
            string label,
            string fallback,
            List<CheckResult> results)
        {
            if (string.IsNullOrWhiteSpace(marker) || array == null)
            {
                return;
            }

            bool found = false;
            foreach (JsonNode? node in array)
            {
                if (StoryNode.GetText(node).IndexOf(marker, StringComparison.Ordinal) >= 0)
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                results.Add(Warning(
                    project,
                    $"章節「{chapter}」的{label}標記「{marker}」找不到句子，會退回「{fallback}」。",
                    project.StoryMusicPath));
            }
        }

        /// <summary>
        /// 劇情音效健檢：章節是否存在、音效檔是否存在、音量倍率是否合理、
        /// 「哪一句播」的標記是否真的找得到句子。找不到時遊戲只是不播，所以是警告。
        /// </summary>
        private static void CheckStorySfx(ForgeProject project, JsonObject story, List<CheckResult> results)
        {
            if (!File.Exists(project.StorySfxPath))
            {
                results.Add(Info(project, "還沒有 story_sfx.json，劇情句子目前沒有音效（不影響播放）。", project.StorySfxPath));
                return;
            }

            Dictionary<string, List<StorySfxCueData>> table = project.LoadStorySfx(out string? error);
            if (error != null)
            {
                results.Add(Error(project, error, project.StorySfxPath));
                return;
            }

            int cues = 0;
            foreach (KeyValuePair<string, List<StorySfxCueData>> pair in table)
            {
                string chapter = pair.Key;
                JsonArray? array = story[chapter] as JsonArray;

                if (!story.ContainsKey(chapter))
                {
                    results.Add(Warning(project, $"story_sfx.json 的章節「{chapter}」在 story.json 不存在。", project.StorySfxPath));
                }

                foreach (StorySfxCueData cue in pair.Value)
                {
                    cues++;
                    if (string.IsNullOrWhiteSpace(cue.Sound))
                    {
                        results.Add(Warning(project, $"章節「{chapter}」有一筆音效沒有檔案路徑。", project.StorySfxPath));
                    }
                    else
                    {
                        CheckFile(project, cue.Sound, $"章節「{chapter}」的句子音效", results);
                    }

                    if (string.IsNullOrWhiteSpace(cue.Line))
                    {
                        results.Add(Warning(project, $"章節「{chapter}」有一筆音效沒指定句子，遊戲不會播它。", project.StorySfxPath));
                    }
                    else if (array != null && !array.Any(node =>
                        StoryNode.GetText(node).IndexOf(cue.Line, StringComparison.Ordinal) >= 0))
                    {
                        results.Add(Warning(
                            project,
                            $"章節「{chapter}」的音效標記「{cue.Line}」找不到句子，這筆音效不會響。",
                            project.StorySfxPath));
                    }

                    if (cue.Volume.HasValue && (cue.Volume.Value < 0f || cue.Volume.Value > 5f))
                    {
                        results.Add(Warning(
                            project,
                            $"章節「{chapter}」的音效音量 {cue.Volume.Value} 倍超出 0～5，遊戲會自動限縮。",
                            project.StorySfxPath));
                    }
                }
            }

            results.Add(Info(project, $"story_sfx.json 正常：{cues} 筆句子音效。", project.StorySfxPath));
        }

        private static void CheckMaps(ForgeProject project, MapFile maps, JsonObject? story, List<CheckResult> results)
        {
            HashSet<string> chapterNames = story == null
                ? new HashSet<string>(StringComparer.Ordinal)
                : new HashSet<string>(story.Select(pair => pair.Key), StringComparer.Ordinal);

            // 事件會引用技能與敵人 ID；檔案本身的健康檢查在別的地方做，這裡只管引用是否找得到人。
            SkillCatalogFile? skillCatalog = project.LoadSkills(out _);
            HashSet<string> skillIds = new HashSet<string>(
                skillCatalog?.Skills.Select(s => s.Id) ?? Enumerable.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);
            EnemyCatalogFile? enemyCatalog = project.LoadEnemies(out _);
            HashSet<string> enemyIds = new HashSet<string>(
                enemyCatalog?.Enemies.Select(e => e.Id) ?? Enumerable.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);

            if (enemyCatalog != null)
            {
                foreach (EnemyDef enemy in enemyCatalog.Enemies)
                {
                    if (enemy.Exp < 0)
                    {
                        results.Add(Error(project, $"敵人「{enemy.Name}」的擊敗經驗值為負數：{enemy.Exp}。", project.EnemiesPath));
                    }
                }
            }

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

                    string?[] unlockRefs = { ev.UnlockSkill, ev.WinUnlockSkill };
                    foreach (string? refId in unlockRefs)
                    {
                        if (!string.IsNullOrWhiteSpace(refId) && !skillIds.Contains(refId!))
                        {
                            results.Add(Error(project, $"地圖「{map.Name}」({ev.X},{ev.Y}) 引用不存在的技能「{refId}」。", project.MapPath));
                        }
                    }

                    if (ev.EnemyIds != null)
                    {
                        foreach (string enemyId in ev.EnemyIds)
                        {
                            if (!string.IsNullOrWhiteSpace(enemyId) && !enemyIds.Contains(enemyId))
                            {
                                results.Add(Error(project, $"地圖「{map.Name}」({ev.X},{ev.Y}) 引用不存在的敵人「{enemyId}」。", project.MapPath));
                            }
                        }
                    }
                    if (!string.IsNullOrWhiteSpace(ev.EnemyId) && !enemyIds.Contains(ev.EnemyId!))
                    {
                        results.Add(Error(project, $"地圖「{map.Name}」({ev.X},{ev.Y}) 引用不存在的敵人「{ev.EnemyId}」。", project.MapPath));
                    }

                    // 與 MapEditorView.IsEmptyEvent 同步： battles 遭遇、音效也算「有做事」。
                    // 故意不檢查 RemoveAfterWin：它預設是 true，加進來會讓所有事件都被當成非空。
                    if (string.IsNullOrWhiteSpace(ev.Chapter)
                        && string.IsNullOrWhiteSpace(ev.Message)
                        && ev.Teleport == null
                        && ev.PlayedTeleport == null
                        && string.IsNullOrWhiteSpace(ev.GiveItem)
                        && !ev.UnlockBag
                        && !ev.UnlockEquipment
                        && string.IsNullOrWhiteSpace(ev.UnlockSkill)
                        && string.IsNullOrWhiteSpace(ev.Sfx)
                        && ev.SfxVolume == null
                        && string.IsNullOrWhiteSpace(ev.EnemyId)
                        && (ev.EnemyIds == null || ev.EnemyIds.Count == 0)
                        && string.IsNullOrWhiteSpace(ev.EncounterMode)
                        && string.IsNullOrWhiteSpace(ev.EncounterType)
                        && string.IsNullOrWhiteSpace(ev.EncounterIntro)
                        && string.IsNullOrWhiteSpace(ev.WinMessage)
                        && string.IsNullOrWhiteSpace(ev.LoseMessage)
                        && string.IsNullOrWhiteSpace(ev.WinChapter)
                        && string.IsNullOrWhiteSpace(ev.WinGiveItem)
                        && ev.WinTeleport == null
                        && ev.LoseTeleport == null
                        && !ev.WinUnlockBag
                        && !ev.WinUnlockEquipment
                        && string.IsNullOrWhiteSpace(ev.WinUnlockSkill))
                    {
                        results.Add(Warning(project, $"地圖「{map.Name}」({ev.X},{ev.Y}) 的事件沒有做任何事。", project.MapPath));
                    }

                    ValidateTeleport(project, maps, map, ev.Teleport, $"({ev.X},{ev.Y}) 的 teleport", results);
                    ValidateTeleport(project, maps, map, ev.PlayedTeleport, $"({ev.X},{ev.Y}) 的 playedTeleport", results);
                    ValidateTeleport(project, maps, map, ev.WinTeleport, $"({ev.X},{ev.Y}) 的 winTeleport", results);
                    ValidateTeleport(project, maps, map, ev.LoseTeleport, $"({ev.X},{ev.Y}) 的 loseTeleport", results);
                }

                // 隨機遇敵檢查：機率/清單/怪物 ID/權重
                int randomRate = Math.Clamp(map.RandomEncounterRate, 0, 100);
                var missingRandom = new List<string>();
                int badRandom = 0;
                if (map.RandomEncounters != null)
                {
                    foreach (RandomEncounterDef re in map.RandomEncounters)
                    {
                        if (re == null) { badRandom++; continue; }
                        List<string> ids = re.GetEnemyIds();
                        if (ids.Count == 0) { badRandom++; continue; }
                        foreach (string id in ids)
                        {
                            if (!enemyIds.Contains(id)) missingRandom.Add(id);
                        }
                        if (re.Weight < 0) badRandom++;
                    }
                }

                if (randomRate > 0 && (map.RandomEncounters == null || !map.RandomEncounters.Any(r => r != null && r.GetEnemyIds().Count > 0)))
                {
                    results.Add(Warning(project, $"地圖「{map.Name}」隨機遇敵機率為 {randomRate}% 但沒有有效的隨機遇敵清單。", project.MapPath));
                }

                if (missingRandom.Count > 0)
                {
                    results.Add(Error(project, $"地圖「{map.Name}」的隨機遇敵引用不存在的怪物：{string.Join(", ", missingRandom.Distinct())}。", project.MapPath));
                }

                if (badRandom > 0)
                {
                    results.Add(Warning(project, $"地圖「{map.Name}」有 {badRandom} 筆隨機遇敵資料無效（缺怪物 ID 或權重不合法）。", project.MapPath));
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

                foreach (EventDef ev in map.Events)
                {
                    if (string.IsNullOrWhiteSpace(ev.Sfx))
                    {
                        continue;
                    }

                    CheckFile(project, ev.Sfx, $"地圖「{map.Name}」事件 ({ev.X},{ev.Y}) 的音效", results);
                    if (ev.SfxVolume.HasValue && (ev.SfxVolume.Value < 0f || ev.SfxVolume.Value > 5f))
                    {
                        results.Add(Warning(
                            project,
                            $"地圖「{map.Name}」事件 ({ev.X},{ev.Y}) 的音效音量 {ev.SfxVolume.Value} 倍超出 0～5，遊戲會自動限縮。",
                            project.MapPath));
                    }
                }
            }
        }

        private static readonly string[] SupportedAudioExtensions = { ".mp3", ".wav", ".ogg" };

        /// <summary>
        /// 角色數值檢查：檔案不存在、姓名／境界空白、負數或 HP 為 0 都會提醒。
        /// 遊戲讀不到 character.json 時會顯示「未知」，所以在這裡先攔下來。
        /// </summary>
        private static void CheckCharacter(ForgeProject project, List<CheckResult> results)
        {
            if (!File.Exists(project.CharacterPath))
            {
                results.Add(Warning(project, "找不到 character.json，遊戲的角色資訊會顯示「未知」。", project.CharacterPath));
                return;
            }

            CharacterData? data = project.LoadCharacter(out string? error);
            if (data == null)
            {
                results.Add(Error(project, error ?? "character.json 無法讀取。", project.CharacterPath));
                return;
            }

            if (string.IsNullOrWhiteSpace(data.Name))
            {
                results.Add(Error(project, "character.json 的姓名是空的，角色資訊會一片空白。", project.CharacterPath));
            }

            if (string.IsNullOrWhiteSpace(data.Realm))
            {
                results.Add(Warning(project, "character.json 的境界是空的，建議填開脈、築基或金丹之類。", project.CharacterPath));
            }

            if (data.Level < 1)
            {
                results.Add(Warning(project, $"character.json 的等級是 {data.Level}，看起來像還沒開始修練。", project.CharacterPath));
            }

            if (data.Hp <= 0)
            {
                results.Add(Warning(project, "character.json 的 HP 是 0 或負數，角色一開場就倒給你看。", project.CharacterPath));
            }

            if (data.Mana < 0 || data.Attack < 0 || data.Defense < 0)
            {
                results.Add(Warning(project, "character.json 有負數的靈力、攻擊或防禦，建議改成 0 以上。", project.CharacterPath));
            }

            results.Add(Info(project, "character.json 正常：" + data.Summary(), project.CharacterPath));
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

            string fullPath = project.ResolvePath(relativePath);
            if (!File.Exists(fullPath))
            {
                results.Add(Warning(project, $"{label} 檔案不存在：{relativePath}", fullPath));
                return;
            }

            string extension = Path.GetExtension(relativePath).ToLowerInvariant();
            if (!SupportedAudioExtensions.Contains(extension))
            {
                results.Add(Warning(project, $"{label} 的副檔名「{extension}」可能不支援（遊戲目前吃 mp3、wav、ogg）。", fullPath));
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

        private static void CheckQuests(ForgeProject project, JsonObject story, List<CheckResult> results)
        {
            if (!File.Exists(project.QuestPath))
            {
                results.Add(Warning(project, "找不到 quests.json，F1 任務清單會是空的。", project.QuestPath));
                return;
            }

            try
            {
                JsonNode? node = JsonNode.Parse(File.ReadAllText(project.QuestPath));
                if (node is not JsonObject root)
                {
                    results.Add(Error(project, "quests.json 最外層必須是物件。", project.QuestPath));
                    return;
                }

                var chapters = new HashSet<string>(
                    story.Select(pair => pair.Key),
                    StringComparer.Ordinal);
                var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int count = 0;

                foreach (string kind in new[] { "main", "side" })
                {
                    if (root[kind] is not JsonArray array)
                    {
                        results.Add(Warning(project, $"quests.json 缺少 {kind} 陣列，該類任務不會顯示。", project.QuestPath));
                        continue;
                    }

                    foreach (JsonNode? item in array)
                    {
                        if (item is not JsonObject quest)
                        {
                            results.Add(Error(project, $"quests.json 的 {kind} 裡有不是物件的項目。", project.QuestPath));
                            continue;
                        }

                        string id = JsonText(quest, "id");
                        string title = JsonText(quest, "title");
                        if (id.Length == 0 || title.Length == 0)
                        {
                            results.Add(Error(project, $"quests.json 的 {kind} 有任務缺少 id 或 title。", project.QuestPath));
                            continue;
                        }

                        if (!ids.Add(id))
                        {
                            results.Add(Error(project, $"quests.json 出現重複任務 ID：{id}。", project.QuestPath));
                        }

                        foreach (string field in new[] { "startAfterChapter", "completeAfterChapter" })
                        {
                            string chapter = JsonText(quest, field);
                            if (chapter.Length > 0 && !chapters.Contains(chapter))
                            {
                                results.Add(Error(project, $"任務「{title}」的 {field} 指向不存在的章節「{chapter}」。", project.QuestPath));
                            }
                        }

                        count++;
                    }
                }

                results.Add(Info(project, $"quests.json 正常：{count} 個任務。", project.QuestPath));
            }
            catch (Exception ex)
            {
                results.Add(Error(project, "讀取 quests.json 失敗：" + ex.Message, project.QuestPath));
            }
        }

        private static string JsonText(JsonObject obj, string key)
        {
            if (obj[key] is JsonValue value && value.TryGetValue<string>(out string? text) && text != null)
            {
                return text.Trim();
            }

            return "";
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

        private static void CheckBattleCatalogs(ForgeProject project, List<CheckResult> results)
        {
            if (!File.Exists(project.SkillsPath))
            {
                results.Add(Error(project, "找不到 skills.json，玩家戰鬥技能將無法載入。", project.SkillsPath));
            }
            else
            {
                try
                {
                    JsonNode? rootNode = JsonNode.Parse(File.ReadAllText(project.SkillsPath));
                    if (rootNode is not JsonObject root)
                    {
                        results.Add(Error(project, "skills.json 最外層必須是 JSON 物件。", project.SkillsPath));
                    }
                    else
                    {
                        var skillIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        int skillCount = 0;
                        if (root["skills"] is JsonArray skills)
                        {
                            foreach (JsonNode? node in skills)
                            {
                                if (node is not JsonObject skill)
                                {
                                    continue;
                                }

                                string id = skill["id"]?.GetValue<string>()?.Trim() ?? "";
                                string name = skill["name"]?.GetValue<string>()?.Trim() ?? "";
                                if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name))
                                {
                                    results.Add(Error(project, "skills.json 有技能缺少 id 或 name。", project.SkillsPath));
                                    continue;
                                }

                                if (!skillIds.Add(id))
                                {
                                    results.Add(Error(project, $"skills.json 出現重複技能 ID：{id}。", project.SkillsPath));
                                }
                                skillCount++;
                            }
                        }
                        else
                        {
                            results.Add(Error(project, "skills.json 缺少 skills 陣列。", project.SkillsPath));
                        }

                        if (root["skillSlots"] is JsonArray slots)
                        {
                            foreach (JsonNode? node in slots)
                            {
                                if (node is not JsonObject slot)
                                {
                                    continue;
                                }

                                string key = slot["key"]?.GetValue<string>()?.Trim() ?? "";
                                string skillId = slot["skillId"]?.GetValue<string>()?.Trim() ?? "";
                                if (!string.IsNullOrWhiteSpace(skillId) && !skillIds.Contains(skillId))
                                {
                                    results.Add(Error(project, $"技能槽位 {key} 指向不存在的技能 ID：{skillId}。", project.SkillsPath));
                                }
                            }
                        }

                        results.Add(Info(project, $"skills.json 正常：{skillCount} 個玩家技能。", project.SkillsPath));
                    }
                }
                catch (Exception ex)
                {
                    results.Add(Error(project, "讀取 skills.json 失敗：" + ex.Message, project.SkillsPath));
                }
            }

            if (!File.Exists(project.EnemiesPath))
            {
                results.Add(Error(project, "找不到 enemies.json，敵人戰鬥資料將無法載入。", project.EnemiesPath));
                return;
            }

            try
            {
                JsonNode? rootNode = JsonNode.Parse(File.ReadAllText(project.EnemiesPath));
                if (rootNode is not JsonObject root || root["enemies"] is not JsonArray enemies)
                {
                    results.Add(Error(project, "enemies.json 格式錯誤，必須有最外層物件與 enemies 陣列。", project.EnemiesPath));
                    return;
                }

                results.Add(Info(project, $"enemies.json 正常：{enemies.Count} 個敵人。", project.EnemiesPath));
            }
            catch (Exception ex)
            {
                results.Add(Error(project, "讀取 enemies.json 失敗：" + ex.Message, project.EnemiesPath));
            }
        }
    }
}
