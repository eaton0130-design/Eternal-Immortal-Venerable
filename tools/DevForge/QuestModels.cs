using System;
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
        public string SideQuestType { get; set; } = "talk";

        /// <summary>支線類別：normal（普通支線）或 recruit（夥伴招募）；與 SideQuestType 正交。</summary>
        public string SideQuestCategory { get; set; } = "normal";

        /// <summary>夥伴招募任務結案時要招募的夥伴 ID。</summary>
        public string RecruitCompanionId { get; set; } = "";

        [JsonIgnore]
        public bool IsRecruitQuest => string.Equals(SideQuestCategory, "recruit", StringComparison.OrdinalIgnoreCase);

        public string StartSideStory { get; set; } = "";
        public string TurnInSideStory { get; set; } = "";
        public string ChallengeEnemyId { get; set; } = "";
        public string RequiredItemId { get; set; } = "";

        /// <summary>講完哪一組 NPC 支線對話之後，這張任務算完成；由對話編輯器自動同步。</summary>
        public string CompleteAfterDialogue { get; set; } = "";

        public string Hint { get; set; } = "";

        /// <summary>完成這張任務可獲得的經驗值；與遊戲的 Quests.cs 對齊。</summary>
        public int Exp { get; set; }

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
                SideQuestType = SideQuestType,
                SideQuestCategory = SideQuestCategory,
                RecruitCompanionId = RecruitCompanionId,
                StartSideStory = StartSideStory,
                TurnInSideStory = TurnInSideStory,
                ChallengeEnemyId = ChallengeEnemyId,
                RequiredItemId = RequiredItemId,
                CompleteAfterDialogue = CompleteAfterDialogue,
                Hint = Hint,
                Exp = Exp,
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
