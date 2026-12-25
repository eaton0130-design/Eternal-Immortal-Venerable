using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace AccessibleGridGame
{
    /// <summary>
    /// 一組 NPC 支線對話。questId 對應 quests.json 的 side 任務 ID（可留空）；
    /// 講完最後一句時，會把綁定的支線任務標記完成並結算 task exp。
    /// </summary>
    public sealed class DialogueDef
    {
        public string QuestId { get; set; } = "";
        public List<string> Lines { get; set; } = new List<string>();
    }

    /// <summary>dialogues.json：{ "對話ID": { "questId": "...", "lines": [...] } }</summary>
    public sealed class DialogueCatalogFile
    {
        public Dictionary<string, DialogueDef> Dialogues { get; set; } = new Dictionary<string, DialogueDef>(StringComparer.Ordinal);
    }

    /// <summary>dialogues.json 唯讀載入器；找不到或毀損時回空表，不讓遊戲崩潰。</summary>
    public static class DialogueCatalog
    {
        public static DialogueCatalogFile Load()
        {
            var result = new DialogueCatalogFile();
            string path = BattleCatalog.ResolvePath("dialogues.json");
            if (path.Length == 0)
            {
                return result;
            }

            try
            {
                string json = File.ReadAllText(path);
                Dictionary<string, DialogueDef>? loaded = JsonSerializer.Deserialize<Dictionary<string, DialogueDef>>(
                    json, BattleCatalog.JsonOptions());
                if (loaded == null)
                {
                    return result;
                }

                foreach (var pair in loaded)
                {
                    if (string.IsNullOrWhiteSpace(pair.Key) || pair.Value == null)
                    {
                        continue;
                    }

                    pair.Value.Lines ??= new List<string>();
                    result.Dialogues[pair.Key.Trim()] = pair.Value;
                }
            }
            catch
            {
                // 對話表坏掉不該把正在地圖上走的人踢回主選單。
                return new DialogueCatalogFile();
            }

            return result;
        }
    }

    /// <summary>已播完的支線對話 ID；跟PlayedChapters一樣隨存檔保存，用來判任務完成與防重複。</summary>
    public static class DialogueProgress
    {
        private static readonly HashSet<string> played = new HashSet<string>(StringComparer.Ordinal);

        public static IReadOnlyCollection<string> PlayedIds => played;

        public static bool HasPlayed(string? id)
        {
            return !string.IsNullOrWhiteSpace(id) && played.Contains(id.Trim());
        }

        public static void MarkPlayed(string? id)
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                played.Add(id.Trim());
            }
        }

        public static void Restore(IEnumerable<string>? ids)
        {
            played.Clear();
            if (ids == null)
            {
                return;
            }

            foreach (string id in ids)
            {
                if (!string.IsNullOrWhiteSpace(id))
                {
                    played.Add(id.Trim());
                }
            }
        }

        public static void Reset()
        {
            played.Clear();
        }
    }
}
