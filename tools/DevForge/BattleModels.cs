using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DevForge
{
    /// <summary>
    /// enemies.json 與 skills.json 的資料模型。欄位刻意跟遊戲的 BattleModels.cs 對齊，
    /// 並保留 JsonExtensionData，避免工坊存檔把遊戲日後新增的欄位吃掉。
    /// </summary>
    public sealed class EnemySkillDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Type { get; set; } = "melee"; // melee / ranged / dash
        public int Damage { get; set; } = 10;
        public int ManaCost { get; set; }
        public int CooldownMs { get; set; } = 1500;
        public int Range { get; set; } = 1;
        public int TelegraphMs { get; set; }
        public string Message { get; set; } = "";
        public string Sfx { get; set; } = "";
        public float? SfxVolume { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }

        public EnemySkillDef Clone()
        {
            return new EnemySkillDef
            {
                Id = Id,
                Name = Name,
                Type = Type,
                Damage = Damage,
                ManaCost = ManaCost,
                CooldownMs = CooldownMs,
                Range = Range,
                TelegraphMs = TelegraphMs,
                Message = Message,
                Sfx = Sfx,
                SfxVolume = SfxVolume,
                Extra = Extra
            };
        }

        public override string ToString() => string.IsNullOrWhiteSpace(Name) ? Id : $"{Name}（{Id}）";
    }

    public sealed class EnemyDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Source { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public int Hp { get; set; } = 100;
        public int MaxHp { get; set; } = 100;
        public int Mana { get; set; }
        public int Attack { get; set; } = 10;
        public int Defense { get; set; }
        public int Speed { get; set; } = 1;
        /// <summary>擊敗這隻敵人可獲得的經驗值（地圖遭遇生效，純戰鬥模式不給）。</summary>
        public int Exp { get; set; } = 10;
        public List<EnemySkillDef> Skills { get; set; } = new List<EnemySkillDef>();

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }

        public EnemyDef Clone()
        {
            return new EnemyDef
            {
                Id = Id,
                Name = Name,
                Source = Source,
                Title = Title,
                Description = Description,
                Hp = Hp,
                MaxHp = MaxHp,
                Mana = Mana,
                Attack = Attack,
                Defense = Defense,
                Speed = Speed,
                Exp = Exp,
                Skills = new List<EnemySkillDef>(Skills.ConvertAll(s => s.Clone())),
                Extra = Extra
            };
        }

        public override string ToString() => string.IsNullOrWhiteSpace(Name) ? Id : $"{Name}（{Id}）";
    }

    public sealed class EnemyCatalogFile
    {
        public List<EnemyDef> Enemies { get; set; } = new List<EnemyDef>();

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }
    }

    public sealed class SkillDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Type { get; set; } = "melee"; // melee / line / ranged / dash / self
        public string Description { get; set; } = "";
        public int ManaCost { get; set; }
        public int CooldownMs { get; set; } = 1000;
        public int Range { get; set; } = 1;
        public double DamageMultiplier { get; set; } = 1.0;
        public int FlatDamage { get; set; }
        public string Effect { get; set; } = "damage"; // damage / dash / bind / guard
        public int BindMs { get; set; }
        public int GuardMs { get; set; }
        public int DefenseBonus { get; set; }
        public string RequiresItem { get; set; } = "";
        public string UnlockNote { get; set; } = "";
        public string Sfx { get; set; } = "";
        public float? SfxVolume { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }

        public SkillDef Clone()
        {
            return new SkillDef
            {
                Id = Id,
                Name = Name,
                Type = Type,
                Description = Description,
                ManaCost = ManaCost,
                CooldownMs = CooldownMs,
                Range = Range,
                DamageMultiplier = DamageMultiplier,
                FlatDamage = FlatDamage,
                Effect = Effect,
                BindMs = BindMs,
                GuardMs = GuardMs,
                DefenseBonus = DefenseBonus,
                RequiresItem = RequiresItem,
                UnlockNote = UnlockNote,
                Sfx = Sfx,
                SfxVolume = SfxVolume,
                Extra = Extra
            };
        }

        public override string ToString() => string.IsNullOrWhiteSpace(Name) ? Id : $"{Name}（{Id}）";
    }

    public sealed class SkillSlotDef
    {
        public string Key { get; set; } = "";
        public string SkillId { get; set; } = "";

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }

        public SkillSlotDef Clone()
        {
            return new SkillSlotDef { Key = Key, SkillId = SkillId, Extra = Extra };
        }
    }

    public sealed class SkillCatalogFile
    {
        public string NormalAttackKey { get; set; } = "Space";
        public List<SkillSlotDef> SkillSlots { get; set; } = new List<SkillSlotDef>();
        public List<SkillDef> Skills { get; set; } = new List<SkillDef>();

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }
    }
}
