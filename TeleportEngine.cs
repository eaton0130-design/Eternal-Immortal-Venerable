using System;
using System.Collections.Generic;
using System.Text.Json;

namespace AccessibleGridGame
{
    // 劇情章節內容：文字、配音、傳送、選項或依選擇旗標顯示的分支。
    public class StoryEntry
    {
        public string? Text { get; set; }
        public string? Voice { get; set; }
        public TeleportRequest? Teleport { get; set; }
        public StoryChoice? Choice { get; set; }
        public StoryFlagCondition? FlagCondition { get; set; }
        public bool IsTeleport => Teleport != null;
        public bool IsChoice => Choice != null;
        public bool IsConditional => FlagCondition != null;
        public bool HasVoice => !string.IsNullOrWhiteSpace(Voice);
    }

    public sealed class StoryChoice
    {
        public string Id { get; set; } = "";
        public string Prompt { get; set; } = "";
        public List<StoryChoiceOption> Options { get; set; } = new List<StoryChoiceOption>();
    }

    public sealed class StoryChoiceOption
    {
        public string Id { get; set; } = "";
        public string Text { get; set; } = "";
        public List<StoryEntry> Result { get; set; } = new List<StoryEntry>();
        public List<string> SetFlags { get; set; } = new List<string>();
    }

    public sealed class StoryFlagCondition
    {
        public string Flag { get; set; } = "";
        public List<StoryEntry> Then { get; set; } = new List<StoryEntry>();
        public List<StoryEntry> Else { get; set; } = new List<StoryEntry>();
    }

    /// <summary>玩家選過的劇情選項與旗標；跨章節、跨存檔保留。</summary>
    public static class StoryDecisionState
    {
        private static readonly Dictionary<string, string> choices = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static IReadOnlyDictionary<string, string> Choices => choices;
        public static IReadOnlyCollection<string> Flags => flags;

        public static bool HasFlag(string? flag)
        {
            return !string.IsNullOrWhiteSpace(flag) && flags.Contains(flag.Trim());
        }

        public static void RecordChoice(string choiceKey, string optionId, IEnumerable<string>? setFlags)
        {
            if (!string.IsNullOrWhiteSpace(choiceKey) && !string.IsNullOrWhiteSpace(optionId))
            {
                choices[choiceKey.Trim()] = optionId.Trim();
            }

            if (setFlags == null)
            {
                return;
            }

            foreach (string flag in setFlags)
            {
                if (!string.IsNullOrWhiteSpace(flag))
                {
                    flags.Add(flag.Trim());
                }
            }
        }

        public static void Restore(IDictionary<string, string>? savedChoices, IEnumerable<string>? savedFlags)
        {
            choices.Clear();
            flags.Clear();
            if (savedChoices != null)
            {
                foreach (KeyValuePair<string, string> pair in savedChoices)
                {
                    if (!string.IsNullOrWhiteSpace(pair.Key) && !string.IsNullOrWhiteSpace(pair.Value))
                    {
                        choices[pair.Key.Trim()] = pair.Value.Trim();
                    }
                }
            }

            if (savedFlags != null)
            {
                foreach (string flag in savedFlags)
                {
                    if (!string.IsNullOrWhiteSpace(flag))
                    {
                        flags.Add(flag.Trim());
                    }
                }
            }
        }

        public static void Reset()
        {
            choices.Clear();
            flags.Clear();
        }
    }

    // 來自 story.json 的傳送指令：{ "teleport": { "map": "神秘空間", "x": 2, "y": 2, "announcement": "..." } }
    public class TeleportRequest
    {
        public string Map { get; set; } = "";
        public int X { get; set; }
        public int Y { get; set; }
        public string Announcement { get; set; } = "";
    }

    // 地圖集合的容器的（對應 map.json 的 { "maps": [...] } 結構）
    public class MapCollection
    {
        public List<GameMap> Maps { get; set; } = new List<GameMap>();
    }

    // 傳送引擎：負責把 story.json 的傳送物件翻成 MapView 看得懂的目標
    // 以后只要在某章節最後加一筆 { "teleport": { "map": "...", "x": 0, "y": 0 } }，不用改任何 C# 程式碼
    public static class TeleportEngine
    {
        // JSON 使用 camelCase（maps / name / map / x...），C# 属性使用 PascalCase。
        // System.Text.Json 預設大小寫敏感，若不開這顆會全部對應不到而導致「傳送失敗」。
        public static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        // 從混合陣列（字串、配音、傳送、選項、旗標條件）解析劇情步驟。
        public static List<StoryEntry> ParseEntries(JsonElement arrayElement)
        {
            var entries = new List<StoryEntry>();
            if (arrayElement.ValueKind != JsonValueKind.Array)
            {
                return entries;
            }

            foreach (JsonElement item in arrayElement.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    entries.Add(new StoryEntry { Text = item.GetString() ?? "" });
                    continue;
                }

                if (item.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                if (item.TryGetProperty("choice", out JsonElement choiceElement)
                    && choiceElement.ValueKind == JsonValueKind.Object)
                {
                    StoryChoice? choice = ParseChoice(choiceElement);
                    if (choice != null)
                    {
                        entries.Add(new StoryEntry { Choice = choice });
                    }
                    continue;
                }

                if (item.TryGetProperty("ifFlag", out JsonElement flagElement)
                    && flagElement.ValueKind == JsonValueKind.String)
                {
                    var condition = new StoryFlagCondition
                    {
                        Flag = flagElement.GetString() ?? "",
                        Then = item.TryGetProperty("then", out JsonElement thenElement)
                            ? ParseEntries(thenElement)
                            : new List<StoryEntry>(),
                        Else = item.TryGetProperty("else", out JsonElement elseElement)
                            ? ParseEntries(elseElement)
                            : new List<StoryEntry>()
                    };
                    entries.Add(new StoryEntry { FlagCondition = condition });
                    continue;
                }

                if (item.TryGetProperty("teleport", out JsonElement teleportElement))
                {
                    TeleportRequest? teleport = teleportElement.Deserialize<TeleportRequest>(JsonOptions);
                    if (teleport != null)
                    {
                        entries.Add(new StoryEntry { Teleport = teleport });
                    }
                    continue;
                }

                if (item.TryGetProperty("text", out JsonElement textElement)
                    && textElement.ValueKind == JsonValueKind.String)
                {
                    string? voice = item.TryGetProperty("voice", out JsonElement voiceElement)
                        && voiceElement.ValueKind == JsonValueKind.String
                            ? voiceElement.GetString()
                            : null;
                    entries.Add(new StoryEntry
                    {
                        Text = textElement.GetString() ?? "",
                        Voice = voice
                    });
                }
            }

            return entries;
        }

        private static StoryChoice? ParseChoice(JsonElement element)
        {
            if (!element.TryGetProperty("options", out JsonElement optionsElement)
                || optionsElement.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var choice = new StoryChoice
            {
                Id = ReadString(element, "id"),
                Prompt = ReadString(element, "prompt")
            };

            foreach (JsonElement optionElement in optionsElement.EnumerateArray())
            {
                if (choice.Options.Count >= 4)
                {
                    break;
                }
                if (optionElement.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var option = new StoryChoiceOption
                {
                    Id = ReadString(optionElement, "id"),
                    Text = ReadString(optionElement, "text"),
                    Result = optionElement.TryGetProperty("result", out JsonElement resultElement)
                        ? ParseEntries(resultElement)
                        : new List<StoryEntry>(),
                    SetFlags = ReadStringArray(optionElement, "setFlags")
                };
                choice.Options.Add(option);
            }

            return choice;
        }

        private static string ReadString(JsonElement element, string propertyName)
        {
            return element.TryGetProperty(propertyName, out JsonElement value)
                && value.ValueKind == JsonValueKind.String
                    ? value.GetString() ?? ""
                    : "";
        }

        private static List<string> ReadStringArray(JsonElement element, string propertyName)
        {
            var values = new List<string>();
            if (!element.TryGetProperty(propertyName, out JsonElement array)
                || array.ValueKind != JsonValueKind.Array)
            {
                return values;
            }

            foreach (JsonElement item in array.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                {
                    values.Add(item.GetString()!.Trim());
                }
            }

            return values;
        }

        // 讀取 map.json，找出指定名稱的地圖
        public static GameMap? FindMap(string mapName)
        {
            string jsonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "map.json");
            if (!File.Exists(jsonPath))
            {
                jsonPath = "map.json";
            }

            if (!File.Exists(jsonPath))
            {
                return null;
            }

            try
            {
                string jsonContent = File.ReadAllText(jsonPath);
                var collection = JsonSerializer.Deserialize<MapCollection>(jsonContent, JsonOptions);
                if (collection == null) return null;

                return collection.Maps.Find(m =>
                    string.Equals(m.Name, mapName, StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return null;
            }
        }

        // 檢查傳送座標是否落在地圖範圍內且不是牆
        public static bool IsValidDestination(GameMap map, int x, int y)
        {
            if (x < 0 || x >= map.Width || y < 0 || y >= map.Height) return false;
            return !map.Walls.Exists(w => w.X == x && w.Y == y);
        }
    }
}
