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
                RecruitQuestId = RecruitQuestId
            };
        }

        public override string ToString() => $"{Name}（{Id}）";
    }

    public sealed class CompanionCatalogFile
    {
        public List<CompanionDef> Companions { get; set; } = new List<CompanionDef>();
    }
}
