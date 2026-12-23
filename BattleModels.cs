using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace AccessibleGridGame
{
    public sealed class EnemyDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Source { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public int Hp { get; set; } = 100;
        public int MaxHp { get; set; } = 100;
        public int Mana { get; set; } = 0;
        public int Attack { get; set; } = 10;
        public int Defense { get; set; } = 0;
        public int Speed { get; set; } = 1;

        /// <summary>擊敗這隻敵人可獲得的經驗值（地圖固定／隨機遭遇生效，純戰鬥模式不給）。</summary>
        public int Exp { get; set; } = 10;

        public List<EnemySkillDef> Skills { get; set; } = new List<EnemySkillDef>();
    }

    public sealed class EnemySkillDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Type { get; set; } = "melee"; // melee, ranged, dash
        public int Damage { get; set; } = 10;
        public int ManaCost { get; set; } = 0;
        public int CooldownMs { get; set; } = 1500;
        public int Range { get; set; } = 1;
        public int TelegraphMs { get; set; } = 0;
        public string Message { get; set; } = "";
        public string Sfx { get; set; } = "";
        public float? SfxVolume { get; set; }
    }

    public sealed class EnemyCatalogFile
    {
        public List<EnemyDef> Enemies { get; set; } = new List<EnemyDef>();
    }

    public sealed class SkillDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Type { get; set; } = "melee"; // melee, line, ranged, dash, self
        public string Description { get; set; } = "";
        public int ManaCost { get; set; } = 0;
        public int CooldownMs { get; set; } = 1000;
        public int Range { get; set; } = 1;
        public double DamageMultiplier { get; set; } = 1.0;
        public int FlatDamage { get; set; } = 0;
        public string Effect { get; set; } = "damage"; // damage, dash, bind, guard
        public int BindMs { get; set; } = 0;
        public int GuardMs { get; set; } = 0;
        public int DefenseBonus { get; set; } = 0;
        public string RequiresItem { get; set; } = "";
        public string UnlockNote { get; set; } = "";
        public string Sfx { get; set; } = "";
        public float? SfxVolume { get; set; }
    }

    public sealed class SkillSlotDef
    {
        public string Key { get; set; } = "";
        public string SkillId { get; set; } = "";
    }

    public sealed class SkillCatalogFile
    {
        public string NormalAttackKey { get; set; } = "Space";
        public List<SkillSlotDef> SkillSlots { get; set; } = new List<SkillSlotDef>();
        public List<SkillDef> Skills { get; set; } = new List<SkillDef>();
    }

    public static class BattleCatalog
    {
        private static readonly object Sync = new object();
        private static List<EnemyDef>? enemies;
        private static SkillCatalogFile? skills;

        public static IReadOnlyList<EnemyDef> Enemies
        {
            get
            {
                lock (Sync)
                {
                    enemies ??= LoadEnemies();
                    return enemies;
                }
            }
        }

        public static SkillCatalogFile Skills
        {
            get
            {
                lock (Sync)
                {
                    skills ??= LoadSkills();
                    return skills;
                }
            }
        }

        public static void Reload()
        {
            lock (Sync)
            {
                enemies = null;
                skills = null;
            }
        }

        public static EnemyDef? FindEnemy(string id)
        {
            foreach (EnemyDef enemy in Enemies)
            {
                if (string.Equals(enemy.Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return CloneEnemy(enemy);
                }
            }

            return null;
        }

        public static SkillDef? FindSkill(string id)
        {
            foreach (SkillDef skill in Skills.Skills)
            {
                if (string.Equals(skill.Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return CloneSkill(skill);
                }
            }

            return null;
        }

        public static string GetKeyForSkill(string skillId)
        {
            foreach (SkillSlotDef slot in Skills.SkillSlots)
            {
                if (string.Equals(slot.SkillId, skillId, StringComparison.OrdinalIgnoreCase))
                {
                    return NormalizeKey(slot.Key);
                }
            }

            return "";
        }

        public static string NormalizeKey(string? key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return "";
            }

            string k = key.Trim().ToUpperInvariant();
            if (k == "SPACE" || k == " ")
            {
                return "Space";
            }

            return k.Length == 1 ? k : k;
        }

        public static List<EnemyDef> LoadEnemies()
        {
            string path = ResolvePath("enemies.json");
            if (path.Length == 0)
            {
                return new List<EnemyDef>();
            }

            try
            {
                string json = File.ReadAllText(path);
                EnemyCatalogFile? file = JsonSerializer.Deserialize<EnemyCatalogFile>(json, JsonOptions());
                if (file?.Enemies == null)
                {
                    return new List<EnemyDef>();
                }

                List<EnemyDef> list = new List<EnemyDef>();
                foreach (EnemyDef e in file.Enemies)
                {
                    if (e != null && !string.IsNullOrWhiteSpace(e.Id) && !string.IsNullOrWhiteSpace(e.Name))
                    {
                        list.Add(CloneEnemy(e));
                    }
                }

                return list;
            }
            catch
            {
                return new List<EnemyDef>();
            }
        }

        public static SkillCatalogFile LoadSkills()
        {
            string path = ResolvePath("skills.json");
            if (path.Length == 0)
            {
                return DefaultSkills();
            }

            try
            {
                string json = File.ReadAllText(path);
                SkillCatalogFile? file = JsonSerializer.Deserialize<SkillCatalogFile>(json, JsonOptions());
                if (file == null || file.Skills.Count == 0)
                {
                    return DefaultSkills();
                }

                file.NormalAttackKey = NormalizeKey(string.IsNullOrWhiteSpace(file.NormalAttackKey) ? "Space" : file.NormalAttackKey);
                return file;
            }
            catch
            {
                return DefaultSkills();
            }
        }

        private static SkillCatalogFile DefaultSkills()
        {
            return new SkillCatalogFile
            {
                NormalAttackKey = "Space",
                SkillSlots = new List<SkillSlotDef>(),
                Skills = new List<SkillDef>()
            };
        }

        public static string ResolvePath(string fileName)
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName);
            if (File.Exists(path))
            {
                return path;
            }

            if (File.Exists(fileName))
            {
                return fileName;
            }

            return "";
        }

        public static JsonSerializerOptions JsonOptions()
        {
            return new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            };
        }

        public static EnemyDef CloneEnemy(EnemyDef e)
        {
            return new EnemyDef
            {
                Id = e.Id,
                Name = e.Name,
                Source = e.Source,
                Title = e.Title,
                Description = e.Description,
                Hp = e.Hp,
                MaxHp = e.MaxHp > 0 ? e.MaxHp : e.Hp,
                Mana = e.Mana,
                Attack = e.Attack,
                Defense = e.Defense,
                Speed = e.Speed <= 0 ? 1 : e.Speed,
                Exp = Math.Max(0, e.Exp),
                Skills = e.Skills?.ConvertAll(CloneEnemySkill) ?? new List<EnemySkillDef>()
            };
        }

        public static EnemySkillDef CloneEnemySkill(EnemySkillDef s)
        {
            return new EnemySkillDef
            {
                Id = s.Id,
                Name = s.Name,
                Type = s.Type,
                Damage = s.Damage,
                ManaCost = s.ManaCost,
                CooldownMs = s.CooldownMs,
                Range = s.Range,
                TelegraphMs = s.TelegraphMs,
                Message = s.Message,
                Sfx = s.Sfx ?? string.Empty,
                SfxVolume = s.SfxVolume
            };
        }

        public static SkillDef CloneSkill(SkillDef s)
        {
            return new SkillDef
            {
                Id = s.Id,
                Name = s.Name,
                Type = s.Type,
                Description = s.Description,
                ManaCost = s.ManaCost,
                CooldownMs = s.CooldownMs,
                Range = s.Range,
                DamageMultiplier = s.DamageMultiplier,
                FlatDamage = s.FlatDamage,
                Effect = s.Effect,
                BindMs = s.BindMs,
                GuardMs = s.GuardMs,
                DefenseBonus = s.DefenseBonus,
                RequiresItem = s.RequiresItem,
                UnlockNote = s.UnlockNote,
                Sfx = s.Sfx ?? string.Empty,
                SfxVolume = s.SfxVolume
            };
        }
    }
}
