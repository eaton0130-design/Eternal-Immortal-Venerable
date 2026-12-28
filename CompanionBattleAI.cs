using System;
using System.Collections.Generic;

namespace AccessibleGridGame
{
    /// <summary>戰鬥中實際出戰的夥伴單位（每場戰鬥重新建立，不跨場保留 HP）。</summary>
    public sealed class CompanionBattleUnit
    {
        public CompanionBattleUnit(CompanionDef def, int x, int y)
        {
            Def = def;
            X = x;
            Y = y;
            MaxHp = Math.Max(1, def.MaxHp);
            Hp = MaxHp;
        }

        public CompanionDef Def { get; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Hp { get; set; }
        public int MaxHp { get; }
        public DateTime LastMoveAt { get; set; } = DateTime.MinValue;
        public DateTime LastAttackAt { get; set; } = DateTime.MinValue;

        /// <summary>每一招個別冷卻，key 為 skill.Id（大小寫不敏感）。</summary>
        public Dictionary<string, DateTime> SkillCooldowns { get; } =
            new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        /// <summary>上一招 ID；用來在可用招式間輪替，避免高傷害招把其他招永遠壓在冷氣房。</summary>
        public string LastSkillId { get; set; } = "";

        public bool IsAlive => Hp > 0;
    }

    /// <summary>給夥伴 AI 看的敵人投影；地圖戰鬥與純戰鬥模式各自封裝自己的敵人物件。</summary>
    public sealed class CompanionEnemyView
    {
        public CompanionEnemyView(string name, int x, int y, int defense, int hp, Action<int> onDamage)
        {
            Name = name;
            X = x;
            Y = y;
            Defense = Math.Max(0, defense);
            Hp = Math.Max(0, hp);
            OnDamage = onDamage;
        }

        public string Name { get; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Defense { get; }
        public int Hp { get; set; }
        public Action<int> OnDamage { get; }
    }

    /// <summary>把地圖／戰場規則注入共用 AI，避免與 MapView 或 BattleView 綁死。</summary>
    public sealed class CompanionBattleContext
    {
        public int Width;
        public int Height;
        public int PlayerX;
        public int PlayerY;

        /// <summary>該格是否為牆或不可通行。</summary>
        public Func<int, int, bool> IsWall = (_, _) => false;

        /// <summary>該格是否被玩家、敵人或其他夥伴佔用；ignore 是目前正在移動的夥伴。</summary>
        public Func<int, int, object?, bool> IsOccupied = (_, _, _) => false;

        public Action<string?, float?>? PlaySfx;
        public Action<string> Announce = _ => { };
    }

    /// <summary>
    /// 多名夥伴共用的輕量即時戰鬥 AI：各自靠近最近敵人、各自冷卻自動出手；
    /// 語音只播「命中」等關鍵事件並做 600ms 節流，不逐格播報，避免洗版 NVDA。
    /// </summary>
    public static class CompanionBattleAI
    {
        private const int AnnounceThrottleMs = 600;
        private static DateTime lastAnnounceAt = DateTime.MinValue;

        public static void ResetThrottle()
        {
            lastAnnounceAt = DateTime.MinValue;
        }

        /// <summary>依目前「已招募且出戰」的夥伴清單，在玩家附近找空格生成出戰單位。</summary>
        public static List<CompanionBattleUnit> SpawnUnits(CompanionBattleContext ctx)
        {
            var units = new List<CompanionBattleUnit>();
            ResetThrottle();

            int[] dxs = { 0, 1, -1, 0, 0, 1, 1, -1, -1, 2, -2, 0, 0 };
            int[] dys = { 0, 0, 0, 1, -1, 1, -1, 1, -1, 0, 0, 2, -2 };
            var used = new HashSet<string>(StringComparer.Ordinal) { $"{ctx.PlayerX},{ctx.PlayerY}" };

            foreach (CompanionDef def in CompanionCatalog.Companions)
            {
                if (!CompanionProgress.IsDeployed(def.Id))
                {
                    continue;
                }

                int x = ctx.PlayerX;
                int y = ctx.PlayerY;
                for (int i = 0; i < dxs.Length; i++)
                {
                    int nx = ctx.PlayerX + dxs[i];
                    int ny = ctx.PlayerY + dys[i];
                    if (nx < 0 || nx >= ctx.Width || ny < 0 || ny >= ctx.Height) continue;
                    if (ctx.IsWall(nx, ny)) continue;
                    if (used.Contains($"{nx},{ny}")) continue;
                    if (ctx.IsOccupied(nx, ny, null)) continue;
                    x = nx;
                    y = ny;
                    break;
                }

                used.Add($"{x},{y}");
                units.Add(new CompanionBattleUnit(def, x, y));
            }

            return units;
        }

        public static void Tick(List<CompanionBattleUnit> units, List<CompanionEnemyView> enemies, CompanionBattleContext ctx)
        {
            if (units.Count == 0 || enemies.Count == 0)
            {
                return;
            }

            DateTime now = DateTime.Now;
            var snapshot = units.ToList();
            foreach (CompanionBattleUnit unit in snapshot)
            {
                if (!unit.IsAlive)
                {
                    continue;
                }

                List<CompanionEnemyView> alive = enemies.FindAll(e => e.Hp > 0);
                if (alive.Count == 0)
                {
                    return;
                }

                CompanionEnemyView target = FindNearest(unit, alive);
                int dist = Math.Abs(unit.X - target.X) + Math.Abs(unit.Y - target.Y);

                CompanionSkillDef? skill = PickSkill(unit, dist, now);
                if (skill != null)
                {
                    string cooldownKey = unit.Def.Id + ":" + skill.Id;
                    unit.SkillCooldowns[cooldownKey] = now.AddMilliseconds(Math.Max(300, skill.CooldownMs));
                    unit.LastAttackAt = now;
                    unit.LastSkillId = skill.Id;

                    int damage = CalcDamage(skill.Damage, target.Defense);
                    target.Hp = Math.Max(0, target.Hp - damage);
                    target.OnDamage(damage);

                    // 音效與語音分開：即使 NVDA 播報被 600ms 節流，每一次出招都仍要播招式音效。
                    ctx.PlaySfx?.Invoke(skill.Sfx, skill.SfxVolume ?? 1f);

                    string prefix = string.IsNullOrWhiteSpace(skill.Message)
                        ? $"{unit.Def.Name}使出{skill.Name}"
                        : skill.Message;
                    SayThrottled(ctx, $"{prefix}，{target.Name}受到 {damage} 點傷害。");
                    continue;
                }

                int moveDelay = Math.Max(220, 520 - (unit.Def.Speed * 40));
                if ((now - unit.LastMoveAt).TotalMilliseconds < moveDelay)
                {
                    continue;
                }

                int dx = target.X - unit.X;
                int dy = target.Y - unit.Y;
                int stepX = 0;
                int stepY = 0;
                if (dist > 1)
                {
                    if (Math.Abs(dx) >= Math.Abs(dy) && dx != 0) stepX = Math.Sign(dx);
                    else if (dy != 0) stepY = Math.Sign(dy);
                }

                int nx = unit.X + stepX;
                int ny = unit.Y + stepY;
                if (nx == unit.X && ny == unit.Y) continue;
                if (nx < 0 || nx >= ctx.Width || ny < 0 || ny >= ctx.Height) continue;
                if (ctx.IsWall(nx, ny)) continue;
                if (ctx.IsOccupied(nx, ny, unit)) continue;

                unit.X = nx;
                unit.Y = ny;
                unit.LastMoveAt = now;
            }
        }

        public static int CalcDamage(int attack, int defense)
        {
            return Math.Max(1, attack - (Math.Max(0, defense) / 2));
        }

        /// <summary>
        /// 從射程內且冷卻結束的招式裡挑一招：優先輪替到不同招，其次挑傷害高的。
        /// 如此 multi-skill 夥伴真的會輪流放招，而不是被單一強招獨占。
        /// </summary>
        private static CompanionSkillDef? PickSkill(CompanionBattleUnit unit, int dist, DateTime now)
        {
            var ready = new List<CompanionSkillDef>();
            foreach (CompanionSkillDef skill in unit.Def.Skills)
            {
                if (dist <= Math.Max(1, skill.Range) && IsSkillReady(unit, skill, now))
                {
                    ready.Add(skill);
                }
            }

            if (ready.Count == 0)
            {
                return null;
            }

            var candidates = ready.FindAll(s => !string.Equals(s.Id, unit.LastSkillId, StringComparison.OrdinalIgnoreCase));
            if (candidates.Count == 0)
            {
                candidates = ready;
            }

            CompanionSkillDef? best = null;
            foreach (CompanionSkillDef skill in candidates)
            {
                if (best == null || skill.Damage > best.Damage)
                {
                    best = skill;
                }
            }

            return best;
        }

        private static bool IsSkillReady(CompanionBattleUnit unit, CompanionSkillDef skill, DateTime now)
        {
            string key = unit.Def.Id + ":" + skill.Id;
            return !unit.SkillCooldowns.TryGetValue(key, out DateTime next) || now >= next;
        }

        private static CompanionEnemyView FindNearest(CompanionBattleUnit unit, List<CompanionEnemyView> enemies)
        {
            CompanionEnemyView best = enemies[0];
            int bestDist = Math.Abs(unit.X - best.X) + Math.Abs(unit.Y - best.Y);
            for (int i = 1; i < enemies.Count; i++)
            {
                int d = Math.Abs(unit.X - enemies[i].X) + Math.Abs(unit.Y - enemies[i].Y);
                if (d < bestDist)
                {
                    best = enemies[i];
                    bestDist = d;
                }
            }
            return best;
        }

        private static void SayThrottled(CompanionBattleContext ctx, string message)
        {
            DateTime now = DateTime.Now;
            if ((now - lastAnnounceAt).TotalMilliseconds < AnnounceThrottleMs)
            {
                return;
            }

            lastAnnounceAt = now;
            ctx.Announce(message);
        }
    }
}
