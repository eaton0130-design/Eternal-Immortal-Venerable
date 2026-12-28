using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;

namespace AccessibleGridGame
{
    /// <summary>
    /// 純戰鬥模式：用葉凌天選擇對手進行即時格子戰鬥。
    /// 所有技能全解鎖，做為主線戰鬥與平衡測試場。
    /// </summary>
    public sealed class BattleView : UserControl
    {
        private readonly Label lblStatus;
        private readonly Label lblHint;
        private readonly System.Windows.Forms.Timer battleTimer;
        private readonly SoundEffectPlayer battleSfx = new SoundEffectPlayer();
        // 夥伴招式音效走獨立通道，避免與玩家／敵人出招共用單一緩衝被互相洗掉。
        private readonly SoundEffectPlayer allySfx = new SoundEffectPlayer();
        private readonly Random rng = new Random();

        private readonly int arenaWidth = 15;
        private readonly int arenaHeight = 9;

        private PlayerState playerBase = new PlayerState();
        private List<EnemyDef> enemies = new List<EnemyDef>();
        private EnemyDef? enemyBase;
        private EnemyDef? enemy;
        private readonly List<CompanionBattleUnit> arenaCompanions = new List<CompanionBattleUnit>();

        private int playerX;
        private int playerY;
        private int enemyX;
        private int enemyY;
        private int playerHp;
        private int playerMaxHp;
        private int playerMana;
        private int playerMaxMana;
        private int playerAttack;
        private int playerDefense;
        private bool facingRight = true;
        private int guardMsRemaining;
        private int bindMsRemainingOnEnemy;

        private bool inSelect = true;
        private bool inBattle;
        private bool battleOver;
        private int selectedEnemyIndex;

        private readonly Dictionary<string, DateTime> playerCooldowns = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, DateTime> enemyCooldowns = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private DateTime lastMoveAt = DateTime.MinValue;
        private DateTime lastEnemyMoveAt = DateTime.MinValue;
        private DateTime lastStatusSpeakAt = DateTime.MinValue;
        private string lastStatusText = "";

        public event Action? BackRequested;

        public BattleView()
        {
            BackColor = SystemColors.Control;

            lblStatus = new Label();
            lblStatus.Location = new Point(20, 20);
            lblStatus.Size = new Size(560, 220);
            lblStatus.Font = new Font("微軟正黑體", 12, FontStyle.Bold);
            lblStatus.TabIndex = 0;
            lblStatus.TabStop = true;
            lblStatus.AccessibleName = "純戰鬥模式";
            lblStatus.AccessibleDescription = "選擇敵人並進行即時戰鬥";
            lblStatus.GotFocus += (_, _) =>
            {
                if (!string.IsNullOrWhiteSpace(lblStatus.Text))
                {
                    ScreenReader.Speak(lblStatus.Text);
                }
            };

            lblHint = new Label();
            lblHint.Location = new Point(20, 250);
            lblHint.Size = new Size(560, 90);
            lblHint.Font = new Font("微軟正黑體", 10);
            lblHint.ForeColor = Color.DimGray;
            lblHint.TabStop = false;
            lblHint.AccessibleName = "戰鬥操作說明";

            Controls.Add(lblStatus);
            Controls.Add(lblHint);

            battleTimer = new System.Windows.Forms.Timer();
            battleTimer.Interval = 120;
            battleTimer.Tick += (_, _) => TickBattle();
        }

        public void Activate()
        {
            battleTimer.Stop();
            LoadData();
            inBattle = false;
            inSelect = true;
            battleOver = false;
            selectedEnemyIndex = 0;
            ShowSelection();
            lblStatus.Focus();
        }

        public void HandleKey(KeyEventArgs e)
        {
            if (inSelect)
            {
                HandleSelectKey(e);
                return;
            }

            if (inBattle)
            {
                HandleBattleKey(e);
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible)
            {
                battleTimer.Stop();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                battleTimer.Stop();
                battleTimer.Dispose();
                battleSfx.Dispose();
                allySfx.Dispose();
                arenaCompanions.Clear();
            }

            base.Dispose(disposing);
        }

        private void LoadData()
        {
            playerBase = LoadPlayer();
            BattleCatalog.Reload();
            enemies = BattleCatalog.Enemies.ToList();
        }

        private void HandleSelectKey(KeyEventArgs e)
        {
            if (enemies.Count == 0)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    UiSounds.Close();
                    Say("沒有可用敵人資料，返回主選單。");
                    BackRequested?.Invoke();
                }

                return;
            }

            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                int delta = e.KeyCode == Keys.Up ? -1 : 1;
                selectedEnemyIndex = (selectedEnemyIndex + delta + enemies.Count) % enemies.Count;
                UiSounds.Choice();
                ShowSelection();
                return;
            }

            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                UiSounds.Configure();
                StartBattle(enemies[selectedEnemyIndex]);
                return;
            }

            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                UiSounds.Close();
                Say("返回主選單。");
                BackRequested?.Invoke();
            }
        }

        private void ShowSelection()
        {
            if (enemies.Count == 0)
            {
                lblHint.Text = "Esc 返回主選單";
                Say("純戰鬥模式。找不到 enemies.json 或敵人資料。請確認 enemies.json 已放在遊戲資料夾。按 Esc 返回主選單。", true);
                return;
            }

            EnemyDef selected = enemies[selectedEnemyIndex];
            string text = $"純戰鬥模式。選擇對手，上下鍵切換，Enter 開始，Esc 返回主選單。第 {selectedEnemyIndex + 1} 個，共 {enemies.Count} 個。{selected.Name}，{selected.Title}。HP {selected.MaxHp}，攻擊 {selected.Attack}，防禦 {selected.Defense}。來源 {selected.Source}。{selected.Description}";
            lblHint.Text = "上下鍵選敵人，Enter 開始戰鬥，Esc 返回主選單";
            Say(text, true);
        }

        private void StartBattle(EnemyDef selected)
        {
            enemyBase = BattleCatalog.CloneEnemy(selected);
            enemy = BattleCatalog.CloneEnemy(selected);

            playerMaxHp = Math.Max(1, playerBase.Hp);
            playerHp = playerMaxHp;
            playerMaxMana = Math.Max(0, playerBase.Mana);
            playerMana = playerMaxMana;
            playerAttack = Math.Max(1, playerBase.Attack);
            playerDefense = Math.Max(0, playerBase.Defense);

            // 純戰鬥模式：全技能解鎖，飛劍視為可用並給予加成（C：裝備/持有加成 + 主動技能）。
            bool hasFlyingSword = true;
            if (hasFlyingSword)
            {
                playerAttack += 8;
                playerDefense += 2;
            }

            playerX = 2;
            playerY = arenaHeight / 2;
            enemyX = arenaWidth - 3;
            enemyY = arenaHeight / 2;
            facingRight = true;
            guardMsRemaining = 0;
            bindMsRemainingOnEnemy = 0;
            playerCooldowns.Clear();
            enemyCooldowns.Clear();
            lastMoveAt = DateTime.MinValue;
            lastEnemyMoveAt = DateTime.MinValue;
            lastStatusSpeakAt = DateTime.MinValue;
            arenaCompanions.Clear();
            arenaCompanions.AddRange(CompanionBattleAI.SpawnUnits(BuildCompanionBattleContext()));
            inSelect = false;
            inBattle = true;
            battleOver = false;

            battleTimer.Start();
            lblHint.Text = "WASD移動，Space普攻，J劍氣 K滑翔 L焚天一劍 U捆妖鎖 I飛劍 O護體，C狀態，H說明，Esc離開";
            string allyPart = arenaCompanions.Count > 0
                ? " " + string.Join("、", arenaCompanions.Select(c => c.Def.Name)) + " 一同出戰。"
                : "";
            Say($"戰鬥開始。你是{playerBase.Name}，對手是{enemy.Name}。{allyPart}{BuildArenaStatus()} {BuildHelpText()}", true);
        }

        private void HandleBattleKey(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                EndToSelection("已離開戰鬥，回到敵人選擇。");
                return;
            }

            if (battleOver)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    UiSounds.Configure();
                    inSelect = true;
                    inBattle = false;
                    battleTimer.Stop();
                    ShowSelection();
                    return;
                }

                if (e.KeyCode == Keys.R && enemyBase != null)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    UiSounds.Configure();
                    StartBattle(enemyBase);
                }

                return;
            }

            if (e.KeyCode == Keys.C)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                Say(BuildArenaStatus(), true);
                return;
            }

            if (e.KeyCode == Keys.H)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                Say(BuildHelpText(), true);
                return;
            }

            if (IsMoveKey(e.KeyCode))
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                TryMovePlayer(e.KeyCode);
                return;
            }

            if (e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                UsePlayerSkill("basic_slash");
                return;
            }

            string token = KeyToToken(e.KeyCode);
            if (token.Length == 1)
            {
                string? skillId = ResolveSkillIdByKey(token);
                if (!string.IsNullOrWhiteSpace(skillId))
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    UsePlayerSkill(skillId);
                }
            }
        }

        private void EndToSelection(string prefix)
        {
            battleTimer.Stop();
            inBattle = false;
            inSelect = true;
            battleOver = false;
            arenaCompanions.Clear();
            UiSounds.Close();
            if (enemies.Count == 0)
            {
                Say(prefix + " 沒有可用敵人資料。", true);
                return;
            }

            EnemyDef e2 = enemies[Math.Clamp(selectedEnemyIndex, 0, enemies.Count - 1)];
            lblHint.Text = "上下鍵選敵人，Enter 開始戰鬥，Esc 返回主選單";
            Say(prefix + $" 目前選擇：{e2.Name}。按 Enter 再戰，Esc 返回主選單。", true);
        }

        private CompanionBattleContext BuildCompanionBattleContext()
        {
            return new CompanionBattleContext
            {
                Width = arenaWidth,
                Height = arenaHeight,
                PlayerX = playerX,
                PlayerY = playerY,
                IsWall = (_, _) => false,
                IsOccupied = (x, y, ignore) =>
                    (x == playerX && y == playerY)
                    || (enemy != null && x == enemyX && y == enemyY)
                    || arenaCompanions.Any(c => !ReferenceEquals(c, ignore) && c.X == x && c.Y == y),
                PlaySfx = (sfx, volume) => allySfx.Play(sfx, volume ?? 1f),
                Announce = message => { if (inBattle && !battleOver) Say(message, true); }
            };
        }

        private void TickBattle()
        {
            if (!inBattle || battleOver || enemy == null)
            {
                return;
            }

            if (guardMsRemaining > 0)
            {
                guardMsRemaining = Math.Max(0, guardMsRemaining - battleTimer.Interval);
            }

            if (bindMsRemainingOnEnemy > 0)
            {
                bindMsRemainingOnEnemy = Math.Max(0, bindMsRemainingOnEnemy - battleTimer.Interval);
            }

            if (playerMana < playerMaxMana && rng.NextDouble() < 0.08)
            {
                playerMana = Math.Min(playerMaxMana, playerMana + 1);
            }

            TickEnemyAI();
            TickArenaCompanionAI();
        }

        /// <summary>純戰鬥模式的多夥伴 AI：各自靠近敵人、各自冷卻出手，擊敗走原本勝利流程。</summary>
        private void TickArenaCompanionAI()
        {
            if (enemy == null || battleOver || arenaCompanions.Count == 0)
            {
                return;
            }

            EnemyDef captured = enemy;
            var view = new CompanionEnemyView(
                captured.Name,
                enemyX,
                enemyY,
                captured.Defense,
                captured.Hp,
                damage =>
                {
                    if (battleOver || !ReferenceEquals(enemy, captured)) return;
                    captured.Hp = Math.Max(0, captured.Hp - damage);
                    CheckEnemyDefeat();
                });

            CompanionBattleAI.Tick(arenaCompanions, new List<CompanionEnemyView> { view }, BuildCompanionBattleContext());

            if (!battleOver && ReferenceEquals(enemy, captured))
            {
                enemyX = view.X;
                enemyY = view.Y;
            }
        }

        private void TickEnemyAI()
        {
            if (enemy == null || battleOver || bindMsRemainingOnEnemy > 0)
            {
                return;
            }

            DateTime now = DateTime.Now;
            int dist = DistanceToEnemy();

            EnemySkillDef? skill = PickEnemySkill(dist);
            if (skill != null)
            {
                UseEnemySkill(skill);
                return;
            }

            int moveDelay = Math.Max(220, 520 - (enemy.Speed * 40));
            if ((now - lastEnemyMoveAt).TotalMilliseconds < moveDelay)
            {
                return;
            }

            int dx = enemyX - playerX;
            int dy = enemyY - playerY;
            int stepX = 0;
            int stepY = 0;
            if (dist > 1)
            {
                if (Math.Abs(dx) >= Math.Abs(dy) && dx != 0)
                {
                    stepX = -Math.Sign(dx);
                }
                else if (dy != 0)
                {
                    stepY = -Math.Sign(dy);
                }
            }

            if (stepX == 0 && stepY == 0)
            {
                return;
            }

            int nx = enemyX + stepX;
            int ny = enemyY + stepY;
            if (nx < 0 || nx >= arenaWidth || ny < 0 || ny >= arenaHeight)
            {
                return;
            }

            if (nx == playerX && ny == playerY)
            {
                return;
            }

            if (arenaCompanions.Any(c => c.X == nx && c.Y == ny))
            {
                return;
            }

            enemyX = nx;
            enemyY = ny;
            lastEnemyMoveAt = now;

            if (dist <= 2 && (now - lastStatusSpeakAt).TotalMilliseconds > 1800)
            {
                lastStatusSpeakAt = now;
                Say($"{enemy.Name}逼近，{DirectionToPlayer()}，距離 {DistanceToEnemy()}。", true);
            }
        }

        private EnemySkillDef? PickEnemySkill(int dist)
        {
            if (enemy == null)
            {
                return null;
            }

            EnemySkillDef? best = null;
            foreach (EnemySkillDef skill in enemy.Skills)
            {
                if (dist <= Math.Max(1, skill.Range) && IsEnemySkillReady(skill))
                {
                    if (best == null || skill.Damage > best.Damage)
                    {
                        best = skill;
                    }
                }
            }

            return best;
        }

        private bool IsEnemySkillReady(EnemySkillDef skill)
        {
            if (enemy == null)
            {
                return false;
            }

            string key = enemy.Id + ":" + skill.Id;
            if (!enemyCooldowns.TryGetValue(key, out DateTime next))
            {
                return true;
            }

            return DateTime.Now >= next;
        }

        private void UseEnemySkill(EnemySkillDef skill)
        {
            if (enemy == null || battleOver)
            {
                return;
            }

            string key = enemy.Id + ":" + skill.Id;
            enemyCooldowns[key] = DateTime.Now.AddMilliseconds(Math.Max(300, skill.CooldownMs));
            battleSfx.Play(skill.Sfx, skill.SfxVolume ?? 1f);

            int dist = DistanceToEnemy();
            if (dist > Math.Max(1, skill.Range))
            {
                Say($"{enemy.Name}使出{skill.Name}，但沒有打中。", true);
                return;
            }

            int defense = playerDefense + (guardMsRemaining > 0 ? 8 : 0);
            int damage = CalcDamage(skill.Damage, defense);
            playerHp = Math.Max(0, playerHp - damage);
            string prefix = string.IsNullOrWhiteSpace(skill.Message) ? $"{enemy.Name}使出{skill.Name}！" : skill.Message;
            Say($"{prefix} 你受到 {damage} 點傷害，剩餘 HP {playerHp}。", true);

            if (playerHp <= 0)
            {
                WinLose(false);
            }
        }

        private void TryMovePlayer(Keys key)
        {
            if (battleOver)
            {
                return;
            }

            DateTime now = DateTime.Now;
            if ((now - lastMoveAt).TotalMilliseconds < 120)
            {
                return;
            }

            int dx = 0;
            int dy = 0;
            switch (key)
            {
                case Keys.W:
                case Keys.Up:
                    dy = -1;
                    break;
                case Keys.S:
                case Keys.Down:
                    dy = 1;
                    break;
                case Keys.A:
                case Keys.Left:
                    dx = -1;
                    facingRight = false;
                    break;
                case Keys.D:
                case Keys.Right:
                    dx = 1;
                    facingRight = true;
                    break;
                default:
                    return;
            }

            int nx = Math.Clamp(playerX + dx, 0, arenaWidth - 1);
            int ny = Math.Clamp(playerY + dy, 0, arenaHeight - 1);
            if (enemy != null && nx == enemyX && ny == enemyY)
            {
                Say($"前方是{enemy.Name}，不能穿過去。", true);
                return;
            }

            CompanionBattleUnit? ally = arenaCompanions.Find(c => c.X == nx && c.Y == ny);
            if (ally != null)
            {
                Say($"{ally.Def.Name}擋住去路。", true);
                return;
            }

            if (nx == playerX && ny == playerY)
            {
                Say("已到戰場邊界。", true);
                return;
            }

            playerX = nx;
            playerY = ny;
            lastMoveAt = now;

            if ((now - lastStatusSpeakAt).TotalMilliseconds > 900)
            {
                lastStatusSpeakAt = now;
                Say($"位置 {playerX}，{playerY}。{DirectionToPlayer()}距離 {DistanceToEnemy()}。", false);
            }
            else
            {
                lblStatus.Text = BuildArenaStatus();
                lblStatus.AccessibleName = lblStatus.Text;
            }
        }

        private void UsePlayerSkill(string skillId)
        {
            if (enemy == null || battleOver)
            {
                return;
            }

            SkillDef? skill = BattleCatalog.FindSkill(skillId);
            if (skill == null)
            {
                Say($"找不到技能資料：{skillId}。", true);
                return;
            }

            // 純戰鬥模式：全技能解鎖，包含飛劍。

            DateTime now = DateTime.Now;
            string cdKey = "player:" + skill.Id;
            if (playerCooldowns.TryGetValue(cdKey, out DateTime next) && now < next)
            {
                Say($"{skill.Name}冷卻中，還有 {(next - now).TotalSeconds:0.0} 秒。", true);
                return;
            }

            if (playerMana < skill.ManaCost)
            {
                Say($"靈力不足，{skill.Name}需要 {skill.ManaCost}，目前 {playerMana}。", true);
                return;
            }

            playerMana -= Math.Max(0, skill.ManaCost);
            playerCooldowns[cdKey] = now.AddMilliseconds(Math.Max(200, skill.CooldownMs));
            battleSfx.Play(skill.Sfx, skill.SfxVolume ?? 1f);

            switch (skill.Effect)
            {
                case "dash":
                    DoDashSkill(skill);
                    return;
                case "guard":
                    DoGuardSkill(skill);
                    return;
                case "bind":
                    DoBindSkill(skill);
                    return;
                default:
                    DoDamageSkill(skill);
                    return;
            }
        }

        private void DoDashSkill(SkillDef skill)
        {
            int range = Math.Max(1, skill.Range);
            int dx = facingRight ? 1 : -1;
            int moved = 0;
            for (int i = 0; i < range; i++)
            {
                int nx = playerX + dx;
                int ny = playerY;
                if (nx < 0 || nx >= arenaWidth || ny < 0 || ny >= arenaHeight)
                {
                    break;
                }

                if (enemy != null && nx == enemyX && ny == enemyY)
                {
                    break;
                }

                if (arenaCompanions.Any(c => c.X == nx && c.Y == ny))
                {
                    break;
                }

                playerX = nx;
                playerY = ny;
                moved++;
            }

            Say($"{skill.Name}。滑翔位移 {moved} 格。{BuildArenaStatus()}", true);
        }

        private void DoGuardSkill(SkillDef skill)
        {
            guardMsRemaining = Math.Max(1000, skill.GuardMs);
            Say($"{skill.Name}展開。防禦提升，持續 {guardMsRemaining / 1000.0:0.0} 秒。{BuildArenaStatus()}", true);
        }

        private void DoBindSkill(SkillDef skill)
        {
            if (enemy == null)
            {
                return;
            }

            int dist = DistanceToEnemy();
            int range = Math.Max(1, skill.Range);
            if (dist > range)
            {
                Say($"{skill.Name}失手，距離太遠。你在 {playerX}，{playerY}，{enemy.Name}在 {enemyX}，{enemyY}，距離 {dist}。", true);
                return;
            }

            int damage = Math.Max(1, (int)Math.Round(playerAttack * skill.DamageMultiplier) + skill.FlatDamage - Math.Max(0, enemy.Defense / 3));
            enemy.Hp = Math.Max(0, enemy.Hp - damage);
            bindMsRemainingOnEnemy = Math.Max(800, skill.BindMs);
            Say($"{skill.Name}命中！{enemy.Name}受到 {damage} 點傷害並被束縛 {bindMsRemainingOnEnemy / 1000.0:0.0} 秒。{enemy.Name}剩餘 HP {enemy.Hp}。", true);
            CheckEnemyDefeat();
        }

        private void DoDamageSkill(SkillDef skill)
        {
            if (enemy == null)
            {
                return;
            }

            int dist = DistanceToEnemy();
            int range = Math.Max(1, skill.Range);
            if (string.Equals(skill.Id, "flying_sword", StringComparison.OrdinalIgnoreCase))
            {
                range += 2; // 純戰鬥模式飛劍加工
            }

            bool canHit = skill.Type switch
            {
                "line" => IsInLine(enemyX, enemyY, range),
                "ranged" => dist <= range,
                "melee" => dist <= 1,
                _ => dist <= range
            };

            if (!canHit)
            {
                string why = skill.Type == "line" ? "需要與敵人同一直線" : "距離不足";
                Say($"{skill.Name}落空，{why}。你在 {playerX}，{playerY}，{enemy.Name}在 {enemyX}，{enemyY}，距離 {dist}。", true);
                return;
            }

            int baseDamage = (int)Math.Round(playerAttack * skill.DamageMultiplier) + skill.FlatDamage;
            if (string.Equals(skill.Id, "basic_slash", StringComparison.OrdinalIgnoreCase))
            {
                baseDamage += 4; // 飛劍加持普攻
            }

            if (string.Equals(skill.Id, "flying_sword", StringComparison.OrdinalIgnoreCase))
            {
                baseDamage += 10;
            }

            int damage = CalcDamage(baseDamage, enemy.Defense);
            enemy.Hp = Math.Max(0, enemy.Hp - damage);

            string extra = "";
            if (string.Equals(skill.Id, "flying_sword", StringComparison.OrdinalIgnoreCase))
            {
                extra = " 飛劍出鞘，寒光直刺！";
            }
            else if (string.Equals(skill.Id, "fentan_yijian", StringComparison.OrdinalIgnoreCase))
            {
                extra = " 火光炸開！";
            }

            Say($"{skill.Name}命中。{enemy.Name}受到 {damage} 點傷害。{extra}{enemy.Name}剩餘 HP {enemy.Hp}。", true);
            CheckEnemyDefeat();
        }

        private void CheckEnemyDefeat()
        {
            if (enemy != null && enemy.Hp <= 0)
            {
                WinLose(true);
            }
        }

        private void WinLose(bool win)
        {
            battleTimer.Stop();
            battleOver = true;
            inBattle = true;
            inSelect = false;
            arenaCompanions.Clear();

            if (enemy == null)
            {
                Say("戰鬥結束。按 Enter 回到敵人選擇，Esc 返回主選單。", true);
                return;
            }

            if (win)
            {
                Say($"勝利！你擊敗了{enemy.Name}。按 Enter 回到敵人選擇，按 R 再打一場，按 Esc 返回主選單。", true);
            }
            else
            {
                Say($"你被{enemy.Name}擊敗了。按 Enter 回到敵人選擇，按 R 再打一場，按 Esc 返回主選單。", true);
            }

            lblHint.Text = "戰鬥結束：Enter 回選單，R 重打，Esc 回主選單";
        }

        private string BuildHelpText()
        {
            List<string> parts = new List<string>();
            parts.Add("WASD移動");
            parts.Add("Space普通攻擊");
            SkillCatalogFile skills = BattleCatalog.Skills;
            foreach (SkillSlotDef slot in skills.SkillSlots)
            {
                SkillDef? s = BattleCatalog.FindSkill(slot.SkillId);
                if (s != null)
                {
                    parts.Add($"{BattleCatalog.NormalizeKey(slot.Key)} {s.Name}");
                }
            }

            parts.Add("C報狀態 H說明 Esc離開");
            return string.Join("，", parts) + "。純戰鬥模式技能全解鎖。";
        }

        private string BuildArenaStatus()
        {
            if (enemy == null)
            {
                return "尚未開始戰鬥。";
            }

            string guard = guardMsRemaining > 0 ? $"護體中 {guardMsRemaining / 1000.0:0.0} 秒。" : "";
            string bind = bindMsRemainingOnEnemy > 0 ? $"敵人被束縛 {bindMsRemainingOnEnemy / 1000.0:0.0} 秒。" : "";
            string allyInfo = arenaCompanions.Count > 0 ? $"出戰夥伴 {arenaCompanions.Count} 名。" : "";
            return $"{playerBase.Name} HP {playerHp}/{playerMaxHp}，靈力 {playerMana}/{playerMaxMana}，位置 {playerX}，{playerY}。{allyInfo}{enemy.Name} HP {enemy.Hp}/{Math.Max(1, enemy.MaxHp)}，位置 {enemyX}，{enemyY}，距離 {DistanceToEnemy()}，{DirectionToPlayer()}。{guard}{bind}";
        }

        private string DirectionToPlayer()
        {
            if (enemy == null)
            {
                return "";
            }

            int dx = enemyX - playerX;
            int dy = enemyY - playerY;
            string h = dx > 0 ? "東" : dx < 0 ? "西" : "";
            string v = dy > 0 ? "南" : dy < 0 ? "北" : "";
            string dir = h + v;
            if (string.IsNullOrEmpty(dir))
            {
                return "同格";
            }

            return "敵人在" + dir + "方";
        }

        private int DistanceToEnemy()
        {
            if (enemy == null)
            {
                return 999;
            }

            return Math.Abs(playerX - enemyX) + Math.Abs(playerY - enemyY);
        }

        private bool IsInLine(int tx, int ty, int range)
        {
            if (tx == playerX && ty != playerY)
            {
                return Math.Abs(ty - playerY) <= range;
            }

            if (ty == playerY && tx != playerX)
            {
                return Math.Abs(tx - playerX) <= range;
            }

            return false;
        }

        private static int CalcDamage(int attack, int defense)
        {
            int dmg = attack - (defense / 2);
            return Math.Max(1, dmg);
        }

        private static bool IsMoveKey(Keys key)
        {
            return key == Keys.W || key == Keys.A || key == Keys.S || key == Keys.D
                || key == Keys.Up || key == Keys.Down || key == Keys.Left || key == Keys.Right;
        }

        private static string KeyToToken(Keys key)
        {
            if (key >= Keys.A && key <= Keys.Z)
            {
                return ((char)('A' + (key - Keys.A))).ToString();
            }

            return "";
        }

        private static string? ResolveSkillIdByKey(string key)
        {
            SkillCatalogFile cfg = BattleCatalog.Skills;
            foreach (SkillSlotDef slot in cfg.SkillSlots)
            {
                if (string.Equals(BattleCatalog.NormalizeKey(slot.Key), BattleCatalog.NormalizeKey(key), StringComparison.OrdinalIgnoreCase))
                {
                    return slot.SkillId;
                }
            }

            return null;
        }

        private void Say(string text, bool interrupt = true)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            if (!interrupt && text == lastStatusText && (DateTime.Now - lastStatusSpeakAt).TotalMilliseconds < 500)
            {
                return;
            }

            lastStatusText = text;
            lblStatus.Text = text;
            lblStatus.AccessibleName = text;
            ScreenReader.Speak(text, interrupt);
        }

        private static PlayerState LoadPlayer()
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
                    PlayerState? p = JsonSerializer.Deserialize<PlayerState>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (p != null)
                    {
                        return p;
                    }
                }
                catch
                {
                }
            }

            return new PlayerState
            {
                Name = "葉凌天",
                Realm = "開脈",
                Level = 1,
                Hp = 100,
                Mana = 50,
                Attack = 20,
                Defense = 15
            };
        }
    }
}
