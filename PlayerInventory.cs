using System;
using System.Collections.Generic;
using System.Linq;

namespace AccessibleGridGame
{
    public sealed class ItemDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public bool CanEquip { get; set; }
    }

    /// <summary>
    /// 玩家背包與裝備狀態（靜態，跟存檔一起存取）。
    /// </summary>
    public static class PlayerInventory
    {
        public static readonly ItemDef FlyingSword = new ItemDef
        {
            Id = "flying_sword",
            Name = "飛劍",
            Description = "一把可御使的飛劍，輕盈鋒利。",
            CanEquip = true
        };

        private static readonly List<ItemDef> items = new List<ItemDef>();

        public static bool BagUnlocked { get; private set; }
        public static bool EquipmentUnlocked { get; private set; }
        public static string? EquippedItemId { get; private set; }

        public static IReadOnlyList<ItemDef> Items => items;

        public static void Reset()
        {
            BagUnlocked = false;
            EquipmentUnlocked = false;
            EquippedItemId = null;
            items.Clear();
        }

        public static void UnlockBagAndEquipment()
        {
            BagUnlocked = true;
            EquipmentUnlocked = true;
        }

        public static bool HasItem(string id)
        {
            return items.Any(i => string.Equals(i.Id, id, StringComparison.Ordinal));
        }

        public static ItemDef? FindById(string? id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            return items.Find(i => string.Equals(i.Id, id, StringComparison.Ordinal));
        }

        public static bool AddItem(ItemDef item)
        {
            if (HasItem(item.Id))
            {
                return false;
            }

            items.Add(Clone(item));
            return true;
        }

        public static bool Equip(string id)
        {
            ItemDef? item = FindById(id);
            if (item == null || !item.CanEquip)
            {
                return false;
            }

            EquippedItemId = item.Id;
            return true;
        }

        public static bool Unequip()
        {
            if (string.IsNullOrWhiteSpace(EquippedItemId))
            {
                return false;
            }

            EquippedItemId = null;
            return true;
        }

        public static ItemDef? GetEquipped()
        {
            return FindById(EquippedItemId);
        }

        public static bool IsEquipped(string id)
        {
            return !string.IsNullOrWhiteSpace(EquippedItemId)
                && string.Equals(EquippedItemId, id, StringComparison.Ordinal);
        }

        public static void Restore(bool bagUnlocked, bool equipmentUnlocked, IEnumerable<string>? itemIds, string? equippedItemId)
        {
            Reset();
            BagUnlocked = bagUnlocked;
            EquipmentUnlocked = equipmentUnlocked;

            if (itemIds != null)
            {
                foreach (string id in itemIds)
                {
                    ItemDef? def = BuiltInById(id);
                    if (def != null)
                    {
                        AddItem(def);
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(equippedItemId) && HasItem(equippedItemId))
            {
                EquippedItemId = equippedItemId;
            }
        }

        public static List<string> ExportItemIds()
        {
            return items.Select(i => i.Id).ToList();
        }

        private static ItemDef? BuiltInById(string id)
        {
            if (string.Equals(id, FlyingSword.Id, StringComparison.Ordinal))
            {
                return FlyingSword;
            }

            return null;
        }

        private static ItemDef Clone(ItemDef item)
        {
            return new ItemDef
            {
                Id = item.Id,
                Name = item.Name,
                Description = item.Description,
                CanEquip = item.CanEquip
            };
        }
    }
}
