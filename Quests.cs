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

        /// <summary>支線流程類型：event_return、battle_return、item_return 或 talk。</summary>
        public string SideQuestType { get; set; } = "talk";

        /// <summary>
        /// 支線類別：normal（普通支線）或 recruit（夥伴招募）。
        /// 與 SideQuestType 正交：招募任務照樣能套用原本四種流程，不必改流程引擎。
        /// </summary>
        public string SideQuestCategory { get; set; } = "normal";

        /// <summary>夥伴招募任務結案時要招募的夥伴 ID（對應 companions.json）。</summary>
        public string RecruitCompanionId { get; set; } = "";

        [JsonIgnore]
        public bool IsRecruitQuest => string.Equals(SideQuestCategory, "recruit", StringComparison.OrdinalIgnoreCase);

        /// <summary>接任務時播放 side_story.json 的章節。</summary>
        public string StartSideStory { get; set; } = "";

        /// <summary>完成目標後回 NPC 交付時播放的 side_story.json 章節。</summary>
        public string TurnInSideStory { get; set; } = "";

        /// <summary>battle_return 任務的對戰敵人 ID（對應 enemies.json）。</summary>
        public string ChallengeEnemyId { get; set; } = "";

        /// <summary>item_return 任務交付時必須仍在玩家背包中的物品 ID（對應 items.json）。</summary>
        public string RequiredItemId { get; set; } = "";

        /// <summary>舊版相容：講完指定 NPC 對話後完成。</summary>
        public string CompleteAfterDialogue { get; set; } = "";

        public string Hint { get; set; } = "";

        /// <summary>完成這張任務可獲得的經驗值（劇情播完結算，純戰鬥模式無關）。</summary>
        public int Exp { get; set; }

        [JsonIgnore]
        public string Type { get; set; } = "main";
    }

    public sealed class QuestCatalogFile
    {
        public List<QuestDef> Main { get; set; } = new List<QuestDef>();
        public List<QuestDef> Side { get; set; } = new List<QuestDef>();
    }

    /// <summary>可保存的支線任務階段：已接取、目標完成、已結案。</summary>
    public static class SideQuestProgress
    {
        private static readonly HashSet<string> started = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> objectives = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> completed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static IReadOnlyCollection<string> StartedIds => started;
        public static IReadOnlyCollection<string> ObjectiveIds => objectives;
        public static IReadOnlyCollection<string> CompletedIds => completed;

        public static bool IsStarted(string? id) => !string.IsNullOrWhiteSpace(id) && started.Contains(id.Trim());
        public static bool IsObjectiveComplete(string? id) => !string.IsNullOrWhiteSpace(id) && objectives.Contains(id.Trim());
        public static bool IsCompleted(string? id) => !string.IsNullOrWhiteSpace(id) && completed.Contains(id.Trim());

        public static void Start(string id)
        {
            if (!string.IsNullOrWhiteSpace(id)) started.Add(id.Trim());
        }

        public static void CompleteObjective(string id)
        {
            if (!string.IsNullOrWhiteSpace(id)) objectives.Add(id.Trim());
        }

        public static void Complete(string id)
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                started.Add(id.Trim());
                objectives.Add(id.Trim());
                completed.Add(id.Trim());
            }
        }

        public static void Restore(IEnumerable<string>? startedIds, IEnumerable<string>? objectiveIds, IEnumerable<string>? completedIds)
        {
            started.Clear();
            objectives.Clear();
            completed.Clear();
            AddAll(started, startedIds);
            AddAll(objectives, objectiveIds);
            AddAll(completed, completedIds);
        }

        public static void Reset()
        {
            started.Clear();
            objectives.Clear();
            completed.Clear();
        }

        private static void AddAll(HashSet<string> target, IEnumerable<string>? values)
        {
            if (values == null) return;
            foreach (string value in values)
            {
                if (!string.IsNullOrWhiteSpace(value)) target.Add(value.Trim());
            }
        }
    }

    /// <summary>任務完成條件的單一判斷入口：主線看已播章節，支線使用任務流程階段。</summary>
    public static class QuestProgress
    {
        public static bool IsCompleted(QuestDef quest)
        {
            if (quest == null) return false;

            if (string.Equals(quest.Type, "side", StringComparison.OrdinalIgnoreCase))
            {
                if (SideQuestProgress.IsCompleted(quest.Id))
                {
                    return true;
                }

                // 新版支線使用 side_story.json 的明確流程階段；不讓舊 dialogue hook 繞過目標。
                if (!string.IsNullOrWhiteSpace(quest.StartSideStory))
                {
                    return false;
                }
            }

            if (!string.IsNullOrWhiteSpace(quest.CompleteAfterChapter)
                && StoryView.HasPlayedChapter(quest.CompleteAfterChapter))
            {
                return true;
            }

            return !string.IsNullOrWhiteSpace(quest.CompleteAfterDialogue)
                && DialogueProgress.HasPlayed(quest.CompleteAfterDialogue);
        }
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
