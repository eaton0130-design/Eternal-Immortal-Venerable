using System;
using System.IO;
using System.Text.Json;

namespace AccessibleGridGame
{
    /// <summary>
    /// 主角等級、經驗值與成長數值（只服務地圖戰鬥：固定遭遇與隨機遭遇）。
    /// 規則：目前等級 L 升到 L+1 需要 50 + 25 × (L - 1) 點經驗；
    /// 每升一級 HP +20、靈力 +10、攻擊 +3、防禦 +2。
    /// 純戰鬥模式不讀也不寫這裡，進度隨 SaveData 一起存檔。
    /// </summary>
    public static class PlayerProgress
    {
        public const int GainHp = 20;
        public const int GainMana = 10;
        public const int GainAttack = 3;
        public const int GainDefense = 2;

        private static PlayerState baseState = LoadBaseState();
        private static int level = 1;
        private static int experience;
        private static int hp = 100;
        private static int mana = 50;
        private static int attack = 20;
        private static int defense = 15;

        static PlayerProgress()
        {
            Reset();
        }

        public static int Level => level;
        public static int Experience => experience;
        public static int Hp => hp;
        public static int Mana => mana;
        public static int Attack => attack;
        public static int Defense => defense;

        /// <summary>目前等級升到下一級所需的經驗值。</summary>
        public static int ExpNeeded => ExpToNextLevel(level);

        public static int ExpToNextLevel(int currentLevel)
        {
            return 50 + 25 * Math.Max(0, currentLevel - 1);
        }

        /// <summary>新遊戲或首次啟動：以 character.json 的數值為底，等級回 1、經驗歸零。</summary>
        public static void Reset()
        {
            baseState = LoadBaseState();
            level = Math.Max(1, baseState.Level > 0 ? baseState.Level : 1);
            experience = 0;
            hp = Math.Max(1, baseState.Hp);
            mana = Math.Max(0, baseState.Mana);
            attack = Math.Max(1, baseState.Attack);
            defense = Math.Max(0, baseState.Defense);
        }

        /// <summary>讀檔還原；舊存檔沒有等級欄位時保持初始數值，不會把老玩家打回原形。</summary>
        public static void Restore(SaveData? data)
        {
            Reset();
            if (data == null || data.Level <= 0)
            {
                return;
            }

            level = Math.Max(1, data.Level);
            experience = Math.Max(0, data.Experience);
            hp = Math.Max(1, data.Hp);
            mana = Math.Max(0, data.Mana);
            attack = Math.Max(1, data.Attack);
            defense = Math.Max(0, data.Defense);
        }

        /// <summary>結算獲得的經驗值，支援一次連升多級；回傳升了幾級。</summary>
        public static int AddExperience(int amount, out int levelsGained)
        {
            levelsGained = 0;
            if (amount <= 0)
            {
                return experience;
            }

            experience = (int)Math.Min((long)int.MaxValue, (long)experience + amount);
            while (experience >= ExpToNextLevel(level) && level < int.MaxValue)
            {
                experience -= ExpToNextLevel(level);
                level++;
                hp += GainHp;
                mana += GainMana;
                attack += GainAttack;
                defense += GainDefense;
                levelsGained++;
            }

            return experience;
        }

        /// <summary>給角色資訊畫面與地圖戰鬥用的目前數值快照。</summary>
        public static PlayerState CurrentState()
        {
            return new PlayerState
            {
                Name = baseState.Name,
                Realm = baseState.Realm,
                Level = level,
                Hp = hp,
                Mana = mana,
                Attack = attack,
                Defense = defense
            };
        }

        private static PlayerState LoadBaseState()
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "character.json");
            if (!File.Exists(path))
            {
                path = "character.json";
            }

            if (File.Exists(path))
            {
                try
                {
                    string json = File.ReadAllText(path);
                    PlayerState? p = JsonSerializer.Deserialize<PlayerState>(
                        json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (p != null)
                    {
                        return p;
                    }
                }
                catch
                {
                    // 資料壞掉就用預設起始值，別把新遊戲卡死。
                }
            }

            return new PlayerState { Name = "葉凌天", Realm = "開脈", Level = 1, Hp = 100, Mana = 50, Attack = 20, Defense = 15 };
        }
    }
}
