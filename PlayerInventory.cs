using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AccessibleGridGame
{
    public sealed class ItemDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public bool CanEquip { get; set; }
    }

    internal sealed class ItemCatalogFile
    {
        public List<ItemDef> Items { get; set; } = new List<ItemDef>();
    }

    /// <summary>
    /// 玩家背包與裝備狀態（含存檔還原）。道具定義由 items.json 載入，缺檔時使用內建預設值。
    /// </summary>
    public static class PlayerInventory
    {
        private static readonly object CatalogLock = new object();
        private static Dictionary<string, ItemDef>? catalog;

        private static readonly ItemDef[] DefaultItems = new[]
        {
            new ItemDef
            {
                Id = "flying_sword",
                Name = "飛劍",
                Description = "一把可御使的飛劍，劍身輕靈。",
                CanEquip = true
            },
            new ItemDef
            {
                Id = "kunyao_lock",
                Name = "捆妖鎖",
                Description = "此繩索可以捆住低階妖魔，中階妖魔也可勉強捆住一時。",
                CanEquip = false
            }
        };

        private static readonly List<ItemDef> items = new List<ItemDef>();

        public static bool BagUnlocked { get; private set; }
        public static bool EquipmentUnlocked { get; private set; }
        public static string? EquippedItemId { get; private set; }

        public static IReadOnlyList<ItemDef> Items => items;

        public static ItemDef FlyingSword => GetDefinition("flying_sword") ?? Clone(DefaultItems[0]);

        public static ItemDef? GetDefinition(string? id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            Dictionary<string, ItemDef> map = EnsureCatalog();
            return map.TryGetValue(id, out ItemDef? def) ? Clone(def) : null;
        }

        public static void Reset()
        {
            BagUnlocked = false;
            EquipmentUnlocked = false;
            EquippedItemId = null;
            items.Clear();
        }

        public static void UnlockBag()
        {
            BagUnlocked = true;
        }

        public static void UnlockEquipment()
        {
            EquipmentUnlocked = true;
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
                    ItemDef? def = GetDefinition(id);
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

        private static Dictionary<string, ItemDef> EnsureCatalog()
        {
            lock (CatalogLock)
            {
                if (catalog != null)
                {
                    return catalog;
                }

                catalog = LoadCatalog();
                return catalog;
            }
        }

        private static Dictionary<string, ItemDef> LoadCatalog()
        {
            var map = new Dictionary<string, ItemDef>(StringComparer.Ordinal);
            foreach (ItemDef item in DefaultItems)
            {
                AddToCatalog(map, item);
            }

            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "items.json");
            if (!File.Exists(path))
            {
                path = "items.json";
            }

            if (!File.Exists(path))
            {
                return map;
            }

            try
            {
                string json = File.ReadAllText(path);
                ItemCatalogFile? file = JsonSerializer.Deserialize<ItemCatalogFile>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (file?.Items == null)
                {
                    return map;
                }

                foreach (ItemDef item in file.Items)
                {
                    AddToCatalog(map, item);
                }
            }
            catch
            {
                // items.json 壞掉時退回內建預設值，避免遊戲崩潰。
            }

            return map;
        }

        private static void AddToCatalog(Dictionary<string, ItemDef> map, ItemDef? item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Id) || string.IsNullOrWhiteSpace(item.Name))
            {
                return;
            }

            map[item.Id] = Clone(item);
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
