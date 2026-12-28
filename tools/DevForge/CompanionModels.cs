using System;
using System.Collections.Generic;

namespace DevForge
{
    /// <summary>
    /// companions.json 的單一夥伴定義；欄位與遊戲的 Companions.cs 對齊，
    /// 讓工坊新增或修改夥伴後，遊戲不用重新編譯就能讀到。
    /// </summary>
    public sealed class CompanionDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string AttackName { get; set; } = "出擊";

        public int MaxHp { get; set; } = 100;
        public int Attack { get; set; } = 10;
        public int Defense { get; set; } = 0;
        public int Speed { get; set; } = 1;
        public int Range { get; set; } = 1;
        public int AttackIntervalMs { get; set; } = 1600;

        public string Sfx { get; set; } = "";
        public float? SfxVolume { get; set; }

        /// <summary>夥伴招式表；與 enemies.json 的 skills 同構，可有多招各自冷卻、傷害與音效。</summary>
        public List<CompanionSkillDef> Skills { get; set; } = new List<CompanionSkillDef>();

        /// <summary>建議綁定的招募支線任務 ID（給任务編輯器下拉與健檢用）。</summary>
        public string RecruitQuestId { get; set; } = "";

        public CompanionDef Clone()
        {
            return new CompanionDef
            {
                Id = Id,
                Name = Name,
                Title = Title,
                Description = Description,
                AttackName = AttackName,
                MaxHp = MaxHp,
                Attack = Attack,
                Defense = Defense,
                Speed = Speed,
                Range = Range,
                AttackIntervalMs = AttackIntervalMs,
                Sfx = Sfx,
                SfxVolume = SfxVolume,
                Skills = Skills.ConvertAll(s => s.Clone()),
                RecruitQuestId = RecruitQuestId
            };
        }

        public override string ToString() => $"{Name}（{Id}，{Skills.Count} 招）";
    }

    /// <summary>單一夥伴招式；欄位與遊戲的 CompanionSkillDef 對齊。</summary>
    public sealed class CompanionSkillDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "出擊";
        public string Type { get; set; } = "melee";
        public int Damage { get; set; }
        public int Range { get; set; }
        public int CooldownMs { get; set; }
        public string Message { get; set; } = "";
        public string Sfx { get; set; } = "";
        public float? SfxVolume { get; set; }

        public CompanionSkillDef Clone()
        {
            return new CompanionSkillDef
            {
                Id = Id,
                Name = Name,
                Type = Type,
                Damage = Damage,
                Range = Range,
                CooldownMs = CooldownMs,
                Message = Message,
                Sfx = Sfx,
                SfxVolume = SfxVolume
            };
        }

        public override string ToString() => $"{Name}（{Id}，傷害 {Damage}，距離 {Range}，冷卻 {CooldownMs}ms）";
    }

    public sealed class CompanionCatalogFile
    {
        public List<CompanionDef> Companions { get; set; } = new List<CompanionDef>();
    }
}
