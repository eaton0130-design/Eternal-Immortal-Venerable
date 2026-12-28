using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace DevForge
{
    /// <summary>
    /// 專案位置的單一真相來源：從工坊執行檔往上找 map.json + story.json，
    /// 找到《八荒大陸》的專案根目錄，之後所有讀寫都走這裡。
    /// </summary>
    public sealed class ForgeProject
    {
        public static readonly JsonSerializerOptions MapOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static readonly JsonSerializerOptions StoryOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        private ForgeProject(string rootDirectory, bool found)
        {
            RootDirectory = rootDirectory;
            Found = found;
        }

        public string RootDirectory { get; }
        public bool Found { get; }

        public string StoryPath => Path.Combine(RootDirectory, "story.json");
        public string SideStoryPath => Path.Combine(RootDirectory, "side_story.json");
        public string StoryMusicPath => Path.Combine(RootDirectory, "story_music.json");
        public string StorySfxPath => Path.Combine(RootDirectory, "story_sfx.json");
        public string MapPath => Path.Combine(RootDirectory, "map.json");
        public string QuestPath => Path.Combine(RootDirectory, "quests.json");
        public string DialoguePath => Path.Combine(RootDirectory, "dialogues.json");
        public string EnemiesPath => Path.Combine(RootDirectory, "enemies.json");
        public string CompanionsPath => Path.Combine(RootDirectory, "companions.json");
        public string SkillsPath => Path.Combine(RootDirectory, "skills.json");
        public string ItemsPath => Path.Combine(RootDirectory, "items.json");
        public string GameProjectPath => Path.Combine(RootDirectory, "萬古仙尊.csproj");
        public string CharacterPath => Path.Combine(RootDirectory, "character.json");
        public string VoiceDirectory => Path.Combine(RootDirectory, "sounds", "voice");
        public string PublishDirectory => Path.Combine(RootDirectory, "publish", "app");
        public string DebugDirectory => Path.Combine(RootDirectory, "bin", "Debug", "net10.0-windows");
        public string TestsDirectory => Path.Combine(RootDirectory, "tools", "DevForge", "tests");

        public string SaveDirectory => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "My Games",
            "Eternal Immortal Venerable");

        public string SavePath => Path.Combine(SaveDirectory, "save.json");
        public string SaveBackupPath => Path.Combine(SaveDirectory, "save.bak.json");

        public string BackupsDirectory => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DevForge",
            "backups");

        /// <summary>往上最多找 10 層，找到同時有 map.json 與 story.json 的資料夾就當專案根目錄。</summary>
        public static ForgeProject Locate()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            for (int depth = 0; depth < 10 && dir != null; depth++, dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "map.json"))
                    && File.Exists(Path.Combine(dir.FullName, "story.json")))
                {
                    return new ForgeProject(dir.FullName, true);
                }
            }

            return new ForgeProject(Environment.CurrentDirectory, false);
        }

        public string ResolvePath(string? relativeOrAbsolute)
        {
            if (string.IsNullOrWhiteSpace(relativeOrAbsolute))
            {
                return "";
            }

            return Path.IsPathRooted(relativeOrAbsolute)
                ? relativeOrAbsolute
                : Path.Combine(RootDirectory, relativeOrAbsolute);
        }

        // ---------- 劇情 ----------

        public JsonObject? LoadStory(out string? error)
        {
            error = null;
            try
            {
                if (!File.Exists(StoryPath))
                {
                    error = "找不到 story.json。";
                    return null;
                }

                JsonNode? node = JsonNode.Parse(File.ReadAllText(StoryPath));
                if (node is not JsonObject obj)
                {
                    error = "story.json 的最外層必須是物件（章節名稱 → 句子陣列）。";
                    return null;
                }

                return obj;
            }
            catch (Exception ex)
            {
                error = "讀取 story.json 失敗：" + ex.Message;
                return null;
            }
        }

        public bool SaveStory(JsonObject story, out string? error)
        {
            return SaveStoryFile(StoryPath, story, "story.json", out error);
        }

        public JsonObject? LoadSideStory(out string? error)
        {
            return LoadStoryFile(SideStoryPath, "side_story.json", out error);
        }

        public bool SaveSideStory(JsonObject story, out string? error)
        {
            return SaveStoryFile(SideStoryPath, story, "side_story.json", out error);
        }

        private JsonObject? LoadStoryFile(string path, string fileName, out string? error)
        {
            error = null;
            try
            {
                if (!File.Exists(path))
                {
                    error = $"找不到 {fileName}。";
                    return null;
                }

                JsonNode? node = JsonNode.Parse(File.ReadAllText(path));
                if (node is not JsonObject obj)
                {
                    error = $"{fileName} 最外層必須是物件（章節名稱 → 句子陣列）。";
                    return null;
                }

                return obj;
            }
            catch (Exception ex)
            {
                error = $"讀取 {fileName} 失敗：" + ex.Message;
                return null;
            }
        }

        private bool SaveStoryFile(string path, JsonObject story, string fileName, out string? error)
        {
            error = null;
            try
            {
                Backup(path);
                string json = story.ToJsonString(StoryOptions).Replace("\n", "\r\n") + "\r\n";
                File.WriteAllText(path, json, new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex)
            {
                error = $"儲存 {fileName} 失敗：" + ex.Message;
                return false;
            }
        }

        // ---------- 劇情配樂 ----------

        /// <summary>
        /// 讀取 story_music.json。檔案不存在不算錯誤，回空表讓編輯器自己決定要不要建立。
        /// </summary>
        public Dictionary<string, StoryMusicCueData> LoadStoryMusic(out string? error)
        {
            error = null;
            var empty = new Dictionary<string, StoryMusicCueData>(StringComparer.Ordinal);

            try
            {
                if (!File.Exists(StoryMusicPath))
                {
                    return empty;
                }

                Dictionary<string, StoryMusicCueData>? data =
                    JsonSerializer.Deserialize<Dictionary<string, StoryMusicCueData>>(
                        File.ReadAllText(StoryMusicPath), MapOptions);

                return data == null
                    ? empty
                    : new Dictionary<string, StoryMusicCueData>(data, StringComparer.Ordinal);
            }
            catch (Exception ex)
            {
                error = "讀取 story_music.json 失敗：" + ex.Message;
                return empty;
            }
        }

        /// <summary>存檔前照樣先 Backup()，寫入 UTF-8 無 BOM + CRLF，跟其他 JSON 一致。</summary>
        public bool SaveStoryMusic(Dictionary<string, StoryMusicCueData> data, out string? error)
        {
            error = null;
            try
            {
                Backup(StoryMusicPath);
                string json = JsonSerializer.Serialize(data, MapOptions).Replace("\n", "\r\n") + "\r\n";
                File.WriteAllText(StoryMusicPath, json, new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        // ---------- 劇情音效 ----------

        /// <summary>
        /// 讀取 story_sfx.json。檔案不存在不算錯誤，回空表讓編輯器自己決定要不要建立。
        /// 每章是一筆清單，同一句可以疊多個音效（例如雷聲＋門聲）。
        /// </summary>
        public Dictionary<string, List<StorySfxCueData>> LoadStorySfx(out string? error)
        {
            error = null;
            var empty = new Dictionary<string, List<StorySfxCueData>>(StringComparer.Ordinal);

            try
            {
                if (!File.Exists(StorySfxPath))
                {
                    return empty;
                }

                Dictionary<string, List<StorySfxCueData>>? data =
                    JsonSerializer.Deserialize<Dictionary<string, List<StorySfxCueData>>>(
                        File.ReadAllText(StorySfxPath), MapOptions);

                return data == null
                    ? empty
                    : new Dictionary<string, List<StorySfxCueData>>(data, StringComparer.Ordinal);
            }
            catch (Exception ex)
            {
                error = "讀取 story_sfx.json 失敗：" + ex.Message;
                return empty;
            }
        }

        /// <summary>存檔前照樣先 Backup()，寫入 UTF-8 無 BOM + CRLF。</summary>
        public bool SaveStorySfx(Dictionary<string, List<StorySfxCueData>> data, out string? error)
        {
            error = null;
            try
            {
                Backup(StorySfxPath);
                string json = JsonSerializer.Serialize(data, MapOptions).Replace("\n", "\r\n") + "\r\n";
                File.WriteAllText(StorySfxPath, json, new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        // ---------- 地圖 ----------

        public MapFile? LoadMaps(out string? error)
        {
            error = null;
            try
            {
                if (!File.Exists(MapPath))
                {
                    error = "找不到 map.json。";
                    return null;
                }

                MapFile? file = JsonSerializer.Deserialize<MapFile>(File.ReadAllText(MapPath), MapOptions);
                if (file == null || file.Maps.Count == 0)
                {
                    error = "map.json 沒有 maps 資料。";
                    return null;
                }

                return file;
            }
            catch (Exception ex)
            {
                error = "讀取 map.json 失敗：" + ex.Message;
                return null;
            }
        }

        public bool SaveMaps(MapFile file, out string? error)
        {
            error = null;
            try
            {
                Backup(MapPath);
                string json = JsonSerializer.Serialize(file, MapOptions).Replace("\n", "\r\n") + "\r\n";
                File.WriteAllText(MapPath, json, new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        // ---------- NPC 支線對話 ----------

        public Dictionary<string, DialogueDef>? LoadDialogues(out string? error)
        {
            error = null;
            try
            {
                if (!File.Exists(DialoguePath))
                {
                    return new Dictionary<string, DialogueDef>(System.StringComparer.Ordinal);
                }

                Dictionary<string, DialogueDef>? loaded = JsonSerializer.Deserialize<Dictionary<string, DialogueDef>>(
                    File.ReadAllText(DialoguePath), MapOptions);
                return loaded ?? new Dictionary<string, DialogueDef>(System.StringComparer.Ordinal);
            }
            catch (Exception ex)
            {
                error = "讀取 dialogues.json 失敗：" + ex.Message;
                return null;
            }
        }

        public bool SaveDialogues(Dictionary<string, DialogueDef> dialogues, out string? error)
        {
            error = null;
            try
            {
                Backup(DialoguePath);
                string json = JsonSerializer.Serialize(dialogues, MapOptions).Replace("\n", "\r\n") + "\r\n";
                File.WriteAllText(DialoguePath, json, new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        // ---------- 角色 ----------

        /// <summary>讀取 character.json；檔案不存在時回傳一份預設角色，交給編輯器決定要不要建立。</summary>
        public CharacterData? LoadCharacter(out string? error)
        {
            error = null;
            try
            {
                if (!File.Exists(CharacterPath))
                {
                    error = "找不到 character.json。儲存後會自動建立。";
                    return null;
                }

                CharacterData? data = JsonSerializer.Deserialize<CharacterData>(
                    File.ReadAllText(CharacterPath),
                    MapOptions);

                if (data == null)
                {
                    error = "character.json 是空的。";
                    return null;
                }

                return data;
            }
            catch (Exception ex)
            {
                error = "讀取 character.json 失敗：" + ex.Message;
                return null;
            }
        }

        public bool SaveCharacter(CharacterData data, out string? error)
        {
            error = null;
            try
            {
                Backup(CharacterPath);
                string json = JsonSerializer.Serialize(data, MapOptions).Replace("\n", "\r\n") + "\r\n";
                File.WriteAllText(CharacterPath, json, new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        // ---------- 敵人與玩家技能 ----------

        public EnemyCatalogFile? LoadEnemies(out string? error)
        {
            error = null;
            try
            {
                if (!File.Exists(EnemiesPath))
                {
                    error = "找不到 enemies.json。";
                    return null;
                }

                EnemyCatalogFile? file = JsonSerializer.Deserialize<EnemyCatalogFile>(
                    File.ReadAllText(EnemiesPath), MapOptions);
                if (file == null)
                {
                    error = "enemies.json 內容是空的。";
                }
                return file;
            }
            catch (Exception ex)
            {
                error = "讀取 enemies.json 失敗：" + ex.Message;
                return null;
            }
        }

        public bool SaveEnemies(EnemyCatalogFile data, out string? error)
        {
            return SaveBattleCatalog(EnemiesPath, data, out error);
        }

        // ---------- 夥伴 ----------

        /// <summary>讀取 companions.json；檔案不存在不算錯誤，回空表讓編輯器自行建立。</summary>
        public CompanionCatalogFile LoadCompanions(out string? error)
        {
            error = null;
            var empty = new CompanionCatalogFile();
            try
            {
                if (!File.Exists(CompanionsPath))
                {
                    return empty;
                }

                CompanionCatalogFile? file = JsonSerializer.Deserialize<CompanionCatalogFile>(
                    File.ReadAllText(CompanionsPath), MapOptions);
                if (file == null)
                {
                    return empty;
                }

                file.Companions ??= new List<CompanionDef>();
                return file;
            }
            catch (Exception ex)
            {
                error = "讀取 companions.json 失敗：" + ex.Message;
                return empty;
            }
        }

        public bool SaveCompanions(CompanionCatalogFile data, out string? error)
        {
            return SaveBattleCatalog(CompanionsPath, data, out error);
        }

        public SkillCatalogFile? LoadSkills(out string? error)
        {
            error = null;
            try
            {
                if (!File.Exists(SkillsPath))
                {
                    error = "找不到 skills.json。";
                    return null;
                }

                SkillCatalogFile? file = JsonSerializer.Deserialize<SkillCatalogFile>(
                    File.ReadAllText(SkillsPath), MapOptions);
                if (file == null)
                {
                    error = "skills.json 內容是空的。";
                }
                return file;
            }
            catch (Exception ex)
            {
                error = "讀取 skills.json 失敗：" + ex.Message;
                return null;
            }
        }

        public bool SaveSkills(SkillCatalogFile data, out string? error)
        {
            return SaveBattleCatalog(SkillsPath, data, out error);
        }

        public Dictionary<string, string> LoadItemOptions(out string? error)
        {
            error = null;
            var options = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                if (!File.Exists(ItemsPath))
                {
                    error = "找不到 items.json。";
                    return options;
                }

                JsonNode? root = JsonNode.Parse(File.ReadAllText(ItemsPath));
                if (root is not JsonObject obj || obj["items"] is not JsonArray items)
                {
                    error = "items.json 缺少 items 陣列。";
                    return options;
                }

                foreach (JsonNode? itemNode in items)
                {
                    if (itemNode is not JsonObject item)
                    {
                        continue;
                    }

                    string id = item["id"]?.GetValue<string>()?.Trim() ?? "";
                    string name = item["name"]?.GetValue<string>()?.Trim() ?? id;
                    if (id.Length > 0)
                    {
                        options[$"{name}（{id}）"] = id;
                    }
                }
            }
            catch (Exception ex)
            {
                error = "讀取 items.json 失敗：" + ex.Message;
            }

            return options;
        }

        // ---------- 任務 ----------

        public QuestCatalogFile? LoadQuests(out string? error)
        {
            error = null;
            try
            {
                if (!File.Exists(QuestPath))
                {
                    error = "找不到 quests.json。";
                    return null;
                }

                QuestCatalogFile? file = JsonSerializer.Deserialize<QuestCatalogFile>(
                    File.ReadAllText(QuestPath), MapOptions);
                if (file == null)
                {
                    error = "quests.json 內容是空的。";
                }
                return file;
            }
            catch (Exception ex)
            {
                error = "讀取 quests.json 失敗：" + ex.Message;
                return null;
            }
        }

        public bool SaveQuests(QuestCatalogFile data, out string? error)
        {
            return SaveBattleCatalog(QuestPath, data, out error);
        }

        private bool SaveBattleCatalog<T>(string path, T data, out string? error)
        {
            error = null;
            string temp = path + ".tmp";
            try
            {
                Backup(path);
                string json = JsonSerializer.Serialize(data, MapOptions).Replace("\n", "\r\n") + "\r\n";
                File.WriteAllText(temp, json, new UTF8Encoding(false));
                File.Move(temp, path, true);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                TryDelete(temp);
                return false;
            }
        }

        // ---------- 戰鬥音效 ----------

        public bool LoadBattleAudioCatalogs(out JsonObject? enemies, out JsonObject? skills, out JsonObject? companions, out string? error)
        {
            enemies = null;
            skills = null;
            companions = null;
            error = null;

            try
            {
                if (!File.Exists(EnemiesPath) || !File.Exists(SkillsPath))
                {
                    error = "找不到 enemies.json 或 skills.json。";
                    return false;
                }

                enemies = JsonNode.Parse(File.ReadAllText(EnemiesPath)) as JsonObject;
                skills = JsonNode.Parse(File.ReadAllText(SkillsPath)) as JsonObject;
                companions = File.Exists(CompanionsPath)
                    ? JsonNode.Parse(File.ReadAllText(CompanionsPath)) as JsonObject
                    : new JsonObject();
                if (enemies == null || skills == null || companions == null)
                {
                    error = "敵人、技能與夥伴資料最外層都必須是 JSON 物件。";
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                error = "讀取戰鬥資料失敗：" + ex.Message;
                return false;
            }
        }

        public bool SaveBattleAudioCatalogs(JsonObject enemies, JsonObject skills, JsonObject? companions, out string? error)
        {
            error = null;
            string enemiesTemp = EnemiesPath + ".tmp";
            string skillsTemp = SkillsPath + ".tmp";
            string companionsTemp = CompanionsPath + ".tmp";

            try
            {
                Backup(EnemiesPath);
                Backup(SkillsPath);
                string enemiesJson = enemies.ToJsonString(MapOptions).Replace("\n", "\r\n") + "\r\n";
                string skillsJson = skills.ToJsonString(MapOptions).Replace("\n", "\r\n") + "\r\n";
                File.WriteAllText(enemiesTemp, enemiesJson, new UTF8Encoding(false));
                File.WriteAllText(skillsTemp, skillsJson, new UTF8Encoding(false));
                File.Move(enemiesTemp, EnemiesPath, true);
                File.Move(skillsTemp, SkillsPath, true);
                if (companions != null)
                {
                    Backup(CompanionsPath);
                    string companionsJson = companions.ToJsonString(MapOptions).Replace("\n", "\r\n") + "\r\n";
                    File.WriteAllText(companionsTemp, companionsJson, new UTF8Encoding(false));
                    File.Move(companionsTemp, CompanionsPath, true);
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                TryDelete(enemiesTemp);
                TryDelete(skillsTemp);
                TryDelete(companionsTemp);
                return false;
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // 暫存檔清理失敗不覆蓋原始錯誤。
            }
        }

        // ---------- 備份與統計 ----------

        /// <summary>存檔前把舊檔複製到 %LocalAppData%\DevForge\backups\時間戳\，回傳備份路徑。</summary>
        public string? Backup(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    return null;
                }

                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
                string directory = Path.Combine(BackupsDirectory, stamp);
                Directory.CreateDirectory(directory);
                string target = Path.Combine(directory, Path.GetFileName(filePath));
                File.Copy(filePath, target, true);
                return target;
            }
            catch
            {
                return null;
            }
        }

        public string QuickStats()
        {
            JsonObject? story = LoadStory(out _);
            MapFile? maps = LoadMaps(out _);

            int chapters = story?.Count ?? 0;
            int lines = 0;
            if (story != null)
            {
                foreach (KeyValuePair<string, JsonNode?> pair in story)
                {
                    if (pair.Value is JsonArray array)
                    {
                        lines += array.Count;
                    }
                }
            }

            int mapCount = maps?.Maps.Count ?? 0;
            int events = maps?.Maps.Sum(m => m.Events.Count) ?? 0;
            int walls = maps?.Maps.Sum(m => m.Walls.Count) ?? 0;

            return $"專案：{RootDirectory}　劇情 {chapters} 章 / {lines} 句　地圖 {mapCount} 張 / 事件 {events} 個 / 牆 {walls} 格";
        }

        public static List<string> ChapterNames(JsonObject story)
        {
            return story.Select(pair => pair.Key).ToList();
        }
    }

    /// <summary>story.json 項目（字串或物件）的讀寫小工具。</summary>
    public static class StoryNode
    {
        public static string GetText(JsonNode? node)
        {
            switch (node)
            {
                case JsonValue value when value.TryGetValue<string>(out string? text):
                    return text ?? "";
                case JsonObject obj when obj["text"] is JsonValue textValue && textValue.TryGetValue<string>(out string? text):
                    return text ?? "";
                case JsonObject obj when obj["choice"] is JsonObject choice:
                    return choice["prompt"]?.GetValue<string>() ?? "";
                case JsonObject obj when obj["ifFlag"] is JsonValue flag && flag.TryGetValue<string>(out string? flagName):
                    return $"若旗標「{flagName}」存在，播放 then 分支";
                default:
                    return "";
            }
        }

        public static string? GetVoice(JsonNode? node)
        {
            if (node is JsonObject obj && obj["voice"] is JsonValue value && value.TryGetValue<string>(out string? voice))
            {
                return voice;
            }

            return null;
        }

        public static bool TryGetChoice(JsonNode? node, out JsonObject? choice)
        {
            choice = node is JsonObject obj ? obj["choice"] as JsonObject : null;
            return choice != null;
        }

        public static bool TryGetFlagCondition(JsonNode? node, out JsonObject? condition)
        {
            condition = node is JsonObject obj
                && obj["ifFlag"] is JsonValue value
                && value.TryGetValue<string>(out _)
                    ? obj
                    : null;
            return condition != null;
        }

        public static bool TryGetTeleport(JsonNode? node, out TeleportDef? teleport)
        {
            teleport = null;
            if (node is not JsonObject obj || obj["teleport"] is not JsonObject tp)
            {
                return false;
            }

            teleport = ParseTeleport(tp);
            return true;
        }

        public static TeleportDef ParseTeleport(JsonObject obj)
        {
            return new TeleportDef
            {
                Map = obj["map"]?.GetValue<string>() ?? "",
                X = ReadInt(obj, "x"),
                Y = ReadInt(obj, "y"),
                Announcement = obj["announcement"]?.GetValue<string>()
            };
        }

        private static int ReadInt(JsonObject obj, string name)
        {
            try
            {
                return obj[name]?.GetValue<int>() ?? 0;
            }
            catch
            {
                return 0;
            }
        }

        public static JsonObject ToJson(TeleportDef teleport)
        {
            return new JsonObject
            {
                ["map"] = teleport.Map,
                ["x"] = teleport.X,
                ["y"] = teleport.Y,
                ["announcement"] = teleport.Announcement ?? ""
            };
        }

        /// <summary>把項目換成「新文字」，若原本是附配音的物件就保留配音欄位。</summary>
        public static JsonNode MakeTextNode(JsonNode? existing, string text)
        {
            if (existing is JsonObject obj)
            {
                var clone = (JsonObject)obj.DeepClone();
                clone["text"] = text;
                return clone;
            }

            return JsonValue.Create(text) ?? JsonValue.Create("")!;
        }

        public static string Describe(JsonNode? node, int maxLength = 72)
        {
            if (TryGetTeleport(node, out TeleportDef? teleport) && teleport != null)
            {
                return $"[傳送] → {teleport.Map}（X {teleport.X}，Y {teleport.Y}）";
            }

            if (TryGetChoice(node, out JsonObject? choice) && choice != null)
            {
                int count = choice["options"] is JsonArray options ? options.Count : 0;
                string prompt = choice["prompt"]?.GetValue<string>() ?? "未填問題";
                return $"[選項，{count} 個] {prompt}";
            }

            if (TryGetFlagCondition(node, out JsonObject? condition) && condition != null)
            {
                string flag = condition["ifFlag"]?.GetValue<string>() ?? "未填旗標";
                return $"[旗標條件] {flag}";
            }

            string text = GetText(node);
            string? voice = GetVoice(node);
            string prefix = voice != null ? $"[配音 {Path.GetFileName(voice)}] " : "";
            string display = text.Length > maxLength ? text.Substring(0, maxLength) + "…" : text;
            return prefix + display;
        }
    }
}
