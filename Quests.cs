using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AccessibleGridGame
{
    /// <summary>單一任務。文字全部來自 quests.json，程式碼不硬寫劇情內容。</summary>
    public sealed class QuestDef
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public List<string> Steps { get; set; } = new List<string>();

        /// <summary>播完哪一章之後，這張任務才會出現在清單裡。</summary>
        public string StartAfterChapter { get; set; } = "";

        /// <summary>播完哪一章之後，這張任務算完成。</summary>
        public string CompleteAfterChapter { get; set; } = "";

        public string Hint { get; set; } = "";

        [JsonIgnore]
        public string Type { get; set; } = "main";
    }

    public sealed class QuestCatalogFile
    {
        public List<QuestDef> Main { get; set; } = new List<QuestDef>();
        public List<QuestDef> Side { get; set; } = new List<QuestDef>();
    }

    /// <summary>quests.json 的唯讀載入器；找不到檔案就回空表，別讓遊戲崩潰。</summary>
    public static class QuestCatalog
    {
        public static QuestCatalogFile Load()
        {
            var result = new QuestCatalogFile();
            string path = BattleCatalog.ResolvePath("quests.json");
            if (path.Length == 0)
            {
                return result;
            }

            try
            {
                string json = File.ReadAllText(path);
                QuestCatalogFile? file = JsonSerializer.Deserialize<QuestCatalogFile>(json, BattleCatalog.JsonOptions());
                if (file == null)
                {
                    return result;
                }

                Append(result.Main, file.Main, "main");
                Append(result.Side, file.Side, "side");
            }
            catch
            {
                // 任務表是導航辅助，壞了不該把正在玩的人踢回主選單。
                return new QuestCatalogFile();
            }

            return result;
        }

        private static void Append(List<QuestDef> target, List<QuestDef>? source, string type)
        {
            if (source == null)
            {
                return;
            }

            foreach (QuestDef quest in source)
            {
                if (quest == null || string.IsNullOrWhiteSpace(quest.Title))
                {
                    continue;
                }

                quest.Type = type;
                quest.Steps ??= new List<string>();
                target.Add(quest);
            }
        }
    }
}
