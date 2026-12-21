using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace AccessibleGridGame
{
    /// <summary>
    /// 技能畫面（F1 選單 -> 技能）。列出全部技能並標明是否已領悟，顯示說明與數值。
    /// 只讀，不另開視窗；Esc 返回遊戲選單。
    /// </summary>
    public class SkillsView : UserControl
    {
        private readonly ListBox lstSkills;
        private readonly Label lblDetail;
        private readonly Label lblHint;
        private readonly List<SkillDef> shownSkills = new List<SkillDef>();

        public event Action? BackRequested;

        public SkillsView()
        {
            this.BackColor = SystemColors.Control;

            Label lblTitle = new Label();
            lblTitle.Text = "技能";
            lblTitle.Font = new Font("微軟正黑體", 18, FontStyle.Bold);
            lblTitle.Location = new Point(30, 20);
            lblTitle.AutoSize = true;
            lblTitle.TabIndex = 0;
            this.Controls.Add(lblTitle);

            lstSkills = new ListBox();
            lstSkills.AccessibleName = "技能清單";
            lstSkills.AccessibleDescription = "上下鍵選擇技能，會朗讀是否已領悟、技能說明與數值。Esc 返回遊戲選單。";
            lstSkills.Font = new Font("微軟正黑體", 12, FontStyle.Regular);
            lstSkills.Location = new Point(30, 65);
            lstSkills.Size = new Size(320, 260);
            lstSkills.TabIndex = 1;
            lstSkills.SelectedIndexChanged += LstSkills_SelectedIndexChanged;
            lstSkills.KeyDown += LstSkills_KeyDown;
            this.Controls.Add(lstSkills);

            lblDetail = new Label();
            lblDetail.AccessibleName = "技能詳細資訊";
            lblDetail.Font = new Font("微軟正黑體", 11, FontStyle.Regular);
            lblDetail.Location = new Point(370, 65);
            lblDetail.Size = new Size(560, 260);
            lblDetail.AutoSize = false;
            lblDetail.TabIndex = 2;
            this.Controls.Add(lblDetail);

            lblHint = new Label();
            lblHint.Text = "上下鍵選擇技能，Esc 返回遊戲選單。";
            lblHint.Font = new Font("微軟正黑體", 10, FontStyle.Regular);
            lblHint.Location = new Point(30, 340);
            lblHint.Size = new Size(860, 40);
            lblHint.TabIndex = 3;
            this.Controls.Add(lblHint);

            Label lblBack = new Label();
            lblBack.Text = "按 Esc 返回遊戲選單";
            lblBack.Font = new Font("微軟正黑體", 10, FontStyle.Regular);
            lblBack.Location = new Point(30, 390);
            lblBack.AutoSize = true;
            lblBack.TabIndex = 4;
            this.Controls.Add(lblBack);
        }

        public void Activate()
        {
            RefreshList();
            if (this.Visible)
            {
                lstSkills.Focus();
            }
        }

        private void RefreshList()
        {
            lstSkills.BeginUpdate();
            lstSkills.Items.Clear();
            shownSkills.Clear();

            // 全部列出並標狀態：玩家才知道還有哪些招可以慢慢領悟。
            foreach (SkillDef skill in BattleCatalog.Skills.Skills)
            {
                shownSkills.Add(skill);
                lstSkills.Items.Add($"{skill.Name}（{(IsLearned(skill) ? "已領悟" : "未領悟")}）");
            }

            lstSkills.EndUpdate();

            if (shownSkills.Count == 0)
            {
                lblDetail.Text = "目前沒有技能資料。";
                ScreenReader.Speak("技能。目前沒有技能資料。按 Esc 返回遊戲選單。", true);
                return;
            }

            lstSkills.SelectedIndex = 0;
            // SelectedIndexChanged 會更新詳細並朗讀
        }

        /// <summary>是否已領悟。道具只是附加條件，拿了飛劍不等於領悟御劍飛擊。</summary>
        public static bool IsLearned(SkillDef skill)
        {
            return skill != null && PlayerSkills.IsExplicitlyUnlocked(skill.Id);
        }

        /// <summary>
        /// F1 選單「技能」開門條件：起手招永遠在，所以正常情況一律開放；
        /// 保留檢查只是避免技能表全空時還放玩家進去聽空氣。
        /// </summary>
        public static bool HasAnyLearnedSkill()
        {
            return PlayerSkills.UnlockedIds.Count > 0;
        }

        private void LstSkills_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (lstSkills.SelectedIndex < 0 || lstSkills.SelectedIndex >= shownSkills.Count)
            {
                return;
            }

            SkillDef skill = shownSkills[lstSkills.SelectedIndex];
            string detail = BuildDetail(skill);
            lblDetail.Text = detail;
            ScreenReader.Speak($"{skill.Name}。{detail}", true);
        }

        private void LstSkills_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                BackRequested?.Invoke();
                return;
            }
        }

        public bool HandleKey(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                BackRequested?.Invoke();
                return true;
            }
            return false;
        }

        private static string BuildDetail(SkillDef skill)
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(skill.Description))
            {
                parts.Add(skill.Description);
            }

            parts.Add($"類型：{TypeName(skill.Type)}");
            parts.Add($"效果：{EffectName(skill.Effect)}");
            parts.Add($"消耗靈力：{skill.ManaCost}");
            parts.Add($"冷卻：{skill.CooldownMs / 1000.0:0.##} 秒");
            parts.Add($"射程：{skill.Range}");
            parts.Add($"傷害倍率：{skill.DamageMultiplier:0.##}");
            parts.Add($"固定傷害：{skill.FlatDamage}");

            if (skill.BindMs > 0) parts.Add($"束縛：{skill.BindMs / 1000.0:0.##} 秒");
            if (skill.GuardMs > 0) parts.Add($"防禦姿態：{skill.GuardMs / 1000.0:0.##} 秒");
            if (skill.DefenseBonus > 0) parts.Add($"防禦加成：{skill.DefenseBonus}");

            if (!string.IsNullOrWhiteSpace(skill.RequiresItem))
            {
                ItemDef? item = PlayerInventory.GetDefinition(skill.RequiresItem);
                parts.Add($"需求道具：{item?.Name ?? skill.RequiresItem}");
            }

            if (!string.IsNullOrWhiteSpace(skill.UnlockNote))
            {
                parts.Add($"備註：{skill.UnlockNote}");
            }

            bool learned = IsLearned(skill);
            string state = learned ? "已領悟" : "未領悟";
            if (learned && !string.IsNullOrWhiteSpace(skill.RequiresItem) && !PlayerInventory.HasItem(skill.RequiresItem))
            {
                state += "，缺需求道具";
            }
            parts.Add($"狀態：{state}");
            return string.Join("，", parts);
        }

        private static string TypeName(string type)
        {
            return (type ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "melee" => "近戰",
                "line" => "直線",
                "ranged" => "遠程",
                "dash" => "突進",
                "self" => "自身",
                _ => string.IsNullOrWhiteSpace(type) ? "未知" : type
            };
        }

        private static string EffectName(string effect)
        {
            return (effect ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "damage" => "傷害",
                "dash" => "位移突進",
                "bind" => "束縛控制",
                "guard" => "防禦強化",
                _ => string.IsNullOrWhiteSpace(effect) ? "未知" : effect
            };
        }
    }
}
