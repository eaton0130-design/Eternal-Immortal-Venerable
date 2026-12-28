using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace AccessibleGridGame
{
    /// <summary>
    /// 單一夥伴定義。所有文字與數值都來自 companions.json，程式碼不硬寫角色內容。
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

        /// <summary>移動速度係數，越大越敏捷（與敵人 AI 同一套換算）。</summary>
        public int Speed { get; set; } = 1;

        /// <summary>自動普攻距離（曼哈頓距離）。</summary>
        public int Range { get; set; } = 1;

        /// <summary>兩次自動出手的間隔毫秒數（未設定 skills 時的舊版fallback）。</summary>
        public int AttackIntervalMs { get; set; } = 1600;

        public string Sfx { get; set; } = "";
        public float? SfxVolume { get; set; }

        /// <summary>
        /// 夥伴招式表；與 enemies.json 的 skills 同構，可有多招各自冷卻、距離、傷害與音效。
        /// 留空時會由 attackName / attack / range / attackIntervalMs / sfx 自動補一招，維持舊檔相容。
        /// </summary>
        public List<CompanionSkillDef> Skills { get; set; } = new List<CompanionSkillDef>();

        /// <summary>建議綁定的招募支線任務 ID（給 F1 夥伴畫面顯示提示用）。</summary>
        public string RecruitQuestId { get; set; } = "";
    }

    /// <summary>單一夥伴招式；欄位比照 EnemySkillDef，移除不適用的魔力與前搖。</summary>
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
    }

    public sealed class CompanionCatalogFile
    {
        public List<CompanionDef> Companions { get; set; } = new List<CompanionDef>();
    }

    /// <summary>companions.json 唯讀載入器；找不到或毀損時回空表，不讓遊戲崩潰。</summary>
    public static class CompanionCatalog
    {
        private static readonly object Sync = new object();
        private static List<CompanionDef>? cached;

        public static IReadOnlyList<CompanionDef> Companions
        {
            get
            {
                lock (Sync)
                {
                    cached ??= Load();
                    return cached;
                }
            }
        }

        public static void Reload()
        {
            lock (Sync)
            {
                cached = null;
            }
        }

        public static CompanionDef? Find(string? id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            foreach (CompanionDef def in Companions)
            {
                if (string.Equals(def.Id, id.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return Clone(def);
                }
            }

            return null;
        }

        public static List<CompanionDef> Load()
        {
            string path = BattleCatalog.ResolvePath("companions.json");
            if (path.Length == 0)
            {
                return new List<CompanionDef>();
            }

            try
            {
                string json = File.ReadAllText(path);
                CompanionCatalogFile? file = JsonSerializer.Deserialize<CompanionCatalogFile>(json, BattleCatalog.JsonOptions());
                var result = new List<CompanionDef>();
                if (file?.Companions == null)
                {
                    return result;
                }

                foreach (CompanionDef def in file.Companions)
                {
                    if (def != null && !string.IsNullOrWhiteSpace(def.Id) && !string.IsNullOrWhiteSpace(def.Name))
                    {
                        result.Add(Clone(def));
                    }
                }

                return result;
            }
            catch
            {
                return new List<CompanionDef>();
            }
        }

        public static CompanionDef Clone(CompanionDef def)
        {
            int baseInterval = Math.Max(400, def.AttackIntervalMs <= 0 ? 1600 : def.AttackIntervalMs);
            return new CompanionDef
            {
                Id = def.Id,
                Name = def.Name,
                Title = def.Title,
                Description = def.Description,
                AttackName = string.IsNullOrWhiteSpace(def.AttackName) ? "出擊" : def.AttackName,
                MaxHp = Math.Max(1, def.MaxHp),
                Attack = Math.Max(1, def.Attack),
                Defense = Math.Max(0, def.Defense),
                Speed = def.Speed <= 0 ? 1 : def.Speed,
                Range = Math.Max(1, def.Range),
                AttackIntervalMs = baseInterval,
                Sfx = def.Sfx ?? "",
                SfxVolume = def.SfxVolume,
                Skills = NormalizeSkills(def, baseInterval),
                RecruitQuestId = def.RecruitQuestId ?? ""
            };
        }

        /// <summary>
        /// 把招式表正規化：補預設值、沿用舊版頂層音效，沒有招式時依舊欄位生出一招。
        /// 這樣不管是新格式的 skills 或舊格式的 attackName/sfx 都能直接交給 AI 使用。
        /// </summary>
        private static List<CompanionSkillDef> NormalizeSkills(CompanionDef def, int baseInterval)
        {
            string fallbackName = string.IsNullOrWhiteSpace(def.AttackName) ? "出擊" : def.AttackName.Trim();
            string fallbackSfx = def.Sfx ?? "";
            var result = new List<CompanionSkillDef>();
            int index = 0;

            foreach (CompanionSkillDef? raw in def.Skills ?? new List<CompanionSkillDef>())
            {
                if (raw == null)
                {
                    continue;
                }

                index++;
                result.Add(new CompanionSkillDef
                {
                    Id = string.IsNullOrWhiteSpace(raw.Id) ? $"skill_{index}" : raw.Id.Trim(),
                    Name = string.IsNullOrWhiteSpace(raw.Name) ? fallbackName : raw.Name.Trim(),
                    Type = string.IsNullOrWhiteSpace(raw.Type) ? "melee" : raw.Type.Trim(),
                    Damage = raw.Damage > 0 ? raw.Damage : Math.Max(1, def.Attack),
                    Range = Math.Max(1, raw.Range > 0 ? raw.Range : Math.Max(1, def.Range)),
                    CooldownMs = Math.Max(300, raw.CooldownMs > 0 ? raw.CooldownMs : baseInterval),
                    Message = raw.Message ?? "",
                    Sfx = string.IsNullOrWhiteSpace(raw.Sfx) ? fallbackSfx : raw.Sfx.Trim(),
                    SfxVolume = raw.SfxVolume ?? def.SfxVolume
                });
            }

            if (result.Count == 0)
            {
                result.Add(new CompanionSkillDef
                {
                    Id = "basic_attack",
                    Name = fallbackName,
                    Type = "melee",
                    Damage = Math.Max(1, def.Attack),
                    Range = Math.Max(1, def.Range),
                    CooldownMs = baseInterval,
                    Message = "",
                    Sfx = fallbackSfx,
                    SfxVolume = def.SfxVolume
                });
            }

            return result;
        }
    }

    /// <summary>
    /// 夥伴招募與出戰／休息狀態，隨 SaveData 一起存檔。
    /// 多名夥伴可同時出戰；只有已招募的夥伴能切換出戰。
    /// </summary>
    public static class CompanionProgress
    {
        private static readonly HashSet<string> recruited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> deployed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static IReadOnlyCollection<string> RecruitedIds => recruited;
        public static IReadOnlyCollection<string> DeployedIds => deployed;

        public static bool IsRecruited(string? id) => !string.IsNullOrWhiteSpace(id) && recruited.Contains(id.Trim());
        public static bool IsDeployed(string? id) => IsRecruited(id) && deployed.Contains(id!.Trim());

        /// <summary>招募成功回傳夥伴定義；已招募或 ID 無效回傳 null。</summary>
        public static CompanionDef? Recruit(string? id)
        {
            if (string.IsNullOrWhiteSpace(id) || recruited.Contains(id.Trim()))
            {
                return null;
            }

            CompanionDef? def = CompanionCatalog.Find(id);
            if (def == null)
            {
                return null;
            }

            recruited.Add(def.Id);
            return def;
        }

        /// <summary>切換單一夥伴出戰／休息；回傳 false 代表尚未招募或 ID 無效。</summary>
        public static bool ToggleDeployed(string? id, out bool nowDeployed)
        {
            nowDeployed = false;
            if (!IsRecruited(id))
            {
                return false;
            }

            string key = id!.Trim();
            if (deployed.Contains(key))
            {
                deployed.Remove(key);
            }
            else
            {
                deployed.Add(key);
                nowDeployed = true;
            }

            return true;
        }

        public static List<string> ExportRecruited() => new List<string>(recruited);
        public static List<string> ExportDeployed() => new List<string>(deployed);

        public static void Restore(IEnumerable<string>? recruitedIds, IEnumerable<string>? deployedIds)
        {
            recruited.Clear();
            deployed.Clear();
            AddAll(recruited, recruitedIds);

            var clean = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string id in deployedIds ?? Array.Empty<string>())
            {
                if (!string.IsNullOrWhiteSpace(id) && recruited.Contains(id.Trim()))
                {
                    clean.Add(id.Trim());
                }
            }

            foreach (string id in clean)
            {
                deployed.Add(id);
            }
        }

        public static void Reset()
        {
            recruited.Clear();
            deployed.Clear();
        }

        private static void AddAll(HashSet<string> target, IEnumerable<string>? values)
        {
            if (values == null)
            {
                return;
            }

            foreach (string value in values)
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    target.Add(value.Trim());
                }
            }
        }
    }
}
