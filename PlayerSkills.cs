using System;
using System.Collections.Generic;
using System.Linq;

namespace AccessibleGridGame
{
    /// <summary>
    /// 玩家技能解鎖狀態。規則：沒有 RequiresItem 的技能一開始就會；
    /// 有 RequiresItem 的技能要持有該道具，或由事件「解鎖技能」解鎖。
    /// 狀態放存檔，純戰鬥模式仍舊全技能解鎖，不受這裡影響。
    /// </summary>
    public static class PlayerSkills
    {
        private static readonly HashSet<string> Unlocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static IReadOnlyCollection<string> UnlockedIds => Unlocked;

        public static void Reset()
        {
            Unlocked.Clear();
        }

        public static void Restore(IEnumerable<string>? ids)
        {
            Unlocked.Clear();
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
            if (string.IsNullOrWhiteSpace(skill.RequiresItem))
            {
                return true;
            }

            return IsExplicitlyUnlocked(skill.Id)
                   || PlayerInventory.HasItem(skill.RequiresItem);
        }

        /// <summary>給 NVDA 用的失敗原因：區分「還沒學」和「少了道具」。</summary>
        public static string LockedReason(SkillDef skill)
        {
            if (!string.IsNullOrWhiteSpace(skill.RequiresItem)
                && !IsExplicitlyUnlocked(skill.Id)
                && !PlayerInventory.HasItem(skill.RequiresItem))
            {
                ItemDef? item = PlayerInventory.GetDefinition(skill.RequiresItem);
                return $"你還沒有{item?.Name ?? skill.RequiresItem}，無法使用{skill.Name}。";
            }

            return $"你還沒領悟{skill.Name}。{skill.UnlockNote}".Trim();
        }
    }
}
