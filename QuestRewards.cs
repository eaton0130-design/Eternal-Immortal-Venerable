using System;
using System.Collections.Generic;
using System.Linq;

namespace AccessibleGridGame
{
    /// <summary>
    /// 任務完成經驗結算。以「已領獎任務 ID」為準，冪等不重複發；
    /// 進度寫在 SaveData.ClaimedQuestIds，舊存檔會自動補領已播完的任務。
    /// </summary>
    public static class QuestRewards
    {
        private static readonly HashSet<string> Claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static IReadOnlyCollection<string> ClaimedIds => Claimed;

        public static void Reset()
        {
            Claimed.Clear();
        }

        public static void Restore(IEnumerable<string>? ids)
        {
            Claimed.Clear();
            if (ids == null)
            {
                return;
            }

            foreach (string id in ids)
            {
                if (!string.IsNullOrWhiteSpace(id))
                {
                    Claimed.Add(id.Trim());
                }
            }
        }

        /// <summary>
        /// 結算所有「已完成但還沒領過獎」的任務經驗；
        /// 回傳 NVDA 可直接朗讀的訊息，沒有可領則回空字串。
        /// </summary>
        public static string ClaimCompleted(bool retroactive = false)
        {
            QuestCatalogFile catalog = QuestCatalog.Load();
            var completed = new List<QuestDef>();
            int totalExp = 0;

            foreach (QuestDef quest in catalog.Main.Concat(catalog.Side))
            {
                if (Claimed.Contains(quest.Id) || !QuestProgress.IsCompleted(quest))
                {
                    continue;
                }

                completed.Add(quest);
                totalExp += Math.Max(0, quest.Exp);
                Claimed.Add(quest.Id);
            }

            if (completed.Count == 0)
            {
                return "";
            }

            PlayerProgress.AddExperience(totalExp, out int levelsGained);
            string names = string.Join("、", completed.Select(q => q.Title));
            string label = retroactive ? "補領已完成任務" : "完成任務";
            string message = $"{label}：{names}。獲得 {totalExp} 點任務經驗。";
            if (levelsGained > 0)
            {
                PlayerState p = PlayerProgress.CurrentState();
                message += $" 升級了！現在 {p.Level} 等，HP {p.Hp}，靈力 {p.Mana}，攻擊 {p.Attack}，防禦 {p.Defense}。";
            }

            return message;
        }
    }
}
