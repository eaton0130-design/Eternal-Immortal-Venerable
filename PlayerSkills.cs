using System;
using System.Collections.Generic;
using System.Linq;

namespace AccessibleGridGame
{
    /// <summary>
    /// 玩家技能解鎖狀態。規則：開局只會 StarterSkillIds 裡的招式；
    /// 其他技能要靠事件的 UnlockSkill / WinUnlockSkill 一招一招領悟。
    /// RequiresItem 是附加條件：領悟了飛劍術，沒飛劍照樣用不出來。
    /// 狀態放存檔，純戰鬥模式仍舊全技能解鎖，不受這裡影響。
    /// </summary>
    public static class PlayerSkills
    {
        /// <summary>新遊戲與舊存檔都保證會的起手招。</summary>
        public static readonly IReadOnlyList<string> StarterSkillIds = new List<string> { "basic_slash" };

        private static readonly HashSet<string> Unlocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static IReadOnlyCollection<string> UnlockedIds => Unlocked;

        public static void Reset()
        {
            Unlocked.Clear();
            AddStarters();
        }

        public static void Restore(IEnumerable<string>? ids)
        {
            Unlocked.Clear();
            // 舊存檔沒有 UnlockedSkills，也不能把玩家本來就會的起手招沒收。
            AddStarters();
            if (ids == null)
            {
                return;
            }

            foreach (string id in ids)
            {
                if (!string.IsNullOrWhiteSpace(id))
                {
                    Unlocked.Add(id.Trim());
                }
            }
        }

        public static List<string> Export()
        {
            return Unlocked.OrderBy(id => id, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static bool IsExplicitlyUnlocked(string? skillId)
        {
            return !string.IsNullOrWhiteSpace(skillId) && Unlocked.Contains(skillId.Trim());
        }

        /// <summary>事件獎勵解鎖技能；回傳 true 代表這次是真的新解鎖。</summary>
        public static bool Unlock(string? skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId))
            {
                return false;
            }
            return Unlocked.Add(skillId.Trim());
        }

        public static bool IsUsable(SkillDef skill)
        {
            if (!IsExplicitlyUnlocked(skill.Id))
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(skill.RequiresItem))
            {
                return true;
            }

            return PlayerInventory.HasItem(skill.RequiresItem);
        }

        /// <summary>給 NVDA 用的失敗原因：區分「還沒領悟」和「少了道具」。</summary>
        public static string LockedReason(SkillDef skill)
        {
            if (!IsExplicitlyUnlocked(skill.Id))
            {
                return $"你還沒領悟{skill.Name}。{skill.UnlockNote}".Trim();
            }

            if (!string.IsNullOrWhiteSpace(skill.RequiresItem)
                && !PlayerInventory.HasItem(skill.RequiresItem))
            {
                ItemDef? item = PlayerInventory.GetDefinition(skill.RequiresItem);
                return $"你還沒有{item?.Name ?? skill.RequiresItem}，無法使用{skill.Name}。";
            }

            return $"你還不能用{skill.Name}。";
        }

        private static void AddStarters()
        {
            foreach (string id in StarterSkillIds)
            {
                if (!string.IsNullOrWhiteSpace(id))
                {
                    Unlocked.Add(id.Trim());
                }
            }
        }
    }
}
