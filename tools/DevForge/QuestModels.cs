using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DevForge
{
    /// <summary>
    /// quests.json 的資料模型。欄位跟遊戲的 Quests.cs 對齊，
    /// JsonExtensionData 保留日後新增的欄位，工坊存檔不會把遊戲資料吃掉。
    /// </summary>
    public sealed class QuestDef
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public List<string> Steps { get; set; } = new List<string>();
        public string StartAfterChapter { get; set; } = "";
        public string CompleteAfterChapter { get; set; } = "";
        public string Hint { get; set; } = "";

        /// <summary>只存在於工坊記憶體：這張任務隸屬 main 還是 side。</summary>
        [JsonIgnore]
        public string Type { get; set; } = "main";

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }

        public QuestDef Clone()
        {
            return new QuestDef
            {
                Id = Id,
                Title = Title,
                Description = Description,
                Steps = new List<string>(Steps ?? new List<string>()),
                StartAfterChapter = StartAfterChapter,
                CompleteAfterChapter = CompleteAfterChapter,
                Hint = Hint,
                Type = Type,
                Extra = Extra
            };
        }

        public override string ToString() => $"{Type}：{(string.IsNullOrWhiteSpace(Title) ? Id : Title)}（{Id}）";
    }

    public sealed class QuestCatalogFile
    {
        public List<QuestDef> Main { get; set; } = new List<QuestDef>();
        public List<QuestDef> Side { get; set; } = new List<QuestDef>();

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }
    }
}
