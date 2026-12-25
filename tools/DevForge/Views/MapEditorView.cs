using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>
    /// 地圖編輯器：方向鍵走格子，NVDA 會念出座標、牆壁、地點與事件。
    /// W 切換牆壁、E 編輯事件、L 編輯地點、T 設為起點、G 跳座標、D 事件雷達、Delete 清除格子。
    /// </summary>
    public sealed class MapEditorView : ForgeView
    {
        private readonly Label title;
        private readonly ComboBox mapCombo;
        private readonly GridPad pad;
        private readonly TextBox infoBox;

        private MapFile? maps;
        private bool dirty;
        private bool loading;

        /// <summary>事件剪貼簿：只在本次工坊執行期間有效，跨地圖也能貼。</summary>
        private EventDef? eventClipboard;

        private readonly ComboBox pasteModeCombo;

        private enum PasteMode
        {
            Single = 0,
            AutoAdvance = 1,
            Range = 2
        }

        private PasteMode CurrentPasteMode => (PasteMode)Math.Clamp(pasteModeCombo.SelectedIndex, 0, 2);

        public MapEditorView(ForgeForm host) : base(host, "地圖編輯")
        {
            title = Ui.Label("地圖編輯", 30, true);

            mapCombo = new ComboBox
            {
                Width = 210,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = Ui.BaseFont,
                Margin = new Padding(4, 6, 6, 4),
                AccessibleName = "地圖清單",
                AccessibleDescription = "上下鍵選擇要編輯的地圖"
            };
            mapCombo.SelectedIndexChanged += (_, _) =>
            {
                if (loading)
                {
                    return;
                }

                ApplyCurrentMap();
            };

            pasteModeCombo = new ComboBox
            {
                Width = 190,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = Ui.BaseFont,
                Margin = new Padding(4, 6, 6, 4),
                AccessibleName = "貼上模式",
                AccessibleDescription =
                    "Ctrl V 貼上事件時要一次貼一格、貼完自動右移一格，或輸入範圍一次填滿。Shift V 也可以在三種模式間切換。"
            };
            pasteModeCombo.Items.Add("一次貼一格");
            pasteModeCombo.Items.Add("貼完自動右移一格");
            pasteModeCombo.Items.Add("範圍填滿");
            pasteModeCombo.SelectedIndex = (int)PasteMode.Single;

            var comboLabel = new Label
            {
                Text = "地圖：",
                AutoSize = true,
                Font = Ui.BaseFont,
                Margin = new Padding(8, 10, 0, 0)
            };

            FlowLayoutPanel row = Ui.Row(
                DockStyle.Top,
                comboLabel,
                mapCombo,
                Ui.Button("新增地圖", "新增地圖", "建立新地圖並自動補外框牆壁", (_, _) => AddMap()),
                Ui.Button("刪除地圖", "刪除地圖", "刪除目前地圖（會先確認）", (_, _) => DeleteMap()),
                Ui.Button("地圖屬性…", "地圖屬性", "修改名稱、尺寸、起點、背景音樂與腳步聲", (_, _) => EditMapProperties()),
                Ui.Button("背景音樂…", "背景音樂", "快速修改這張地圖的背景音樂", (_, _) => EditMedia(true)),
                Ui.Button("腳步聲…", "腳步聲", "快速修改這張地圖的腳步聲", (_, _) => EditMedia(false)),
                Ui.Button("儲存 (Ctrl+S)", "儲存地圖", "把變更寫回 map.json（會自動備份）", (_, _) => OnSave()),
                Ui.Button("事件雷達", "事件雷達", "播報每個事件的方向與步數", (_, _) => Radar()),
                Ui.Button("跳到座標", "跳到座標", "輸入 X,Y 直接把游標移過去", (_, _) => JumpTo()),
                Ui.Button("複製事件 (Ctrl+C)", "複製事件", "把游標所在的事件複製到剪貼簿，會自動清掉一次性劇情鉤子，方便大量刷怪", (_, _) => CopyEvent()),
                Ui.Button("貼上事件 (Ctrl+V)", "貼上事件", "依目前的貼上模式把剪貼簿事件貼到地圖上，覆蓋既有事件前會先問", (_, _) => PasteEvent()),
                new Label { Text = "貼上模式：", AutoSize = true, Font = Ui.BaseFont, Margin = new Padding(8, 10, 0, 0) },
                pasteModeCombo,
                Ui.Button("切換模式 (Shift+V)", "切換貼上模式", "在一次貼一格、貼完自動右移、範圍填滿之間循環切換", (_, _) => CyclePasteMode()));
            row.Height = 128;
            row.WrapContents = true;

            pad = new GridPad { Dock = DockStyle.Fill };
            pad.Command += OnPadCommand;
            pad.CellMoved += UpdateCellInfo;

            infoBox = new TextBox
            {
                Dock = DockStyle.Right,
                Width = 340,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = Ui.BaseFont,
                AccessibleName = "格子詳細資訊",
                AccessibleDescription = "顯示目前地圖、游標座標、地點、NPC 與事件內容"
            };

            var hint = Ui.Label(
                "方向鍵移動。W 牆壁、E 事件、N NPC、Ctrl+C 複製事件、Ctrl+V 貼上事件、Shift+V 切換貼上模式、L 地點、T 設起點、G 跳座標、D 事件雷達、M 音樂、F 腳步聲、P 地圖屬性、I 播報地圖資訊、Delete 清除、Ctrl+S 儲存。",
                40);

            Controls.Add(pad);
            Controls.Add(hint);
            Controls.Add(infoBox);
            Ui.AddTop(this, title, row);
        }

        public override bool HasUnsavedChanges => dirty;

        public override void FocusFirst()
        {
            pad.Focus();
        }

        public override void OnActivate()
        {
            if (maps == null)
            {
                LoadMaps();
            }
            else
            {
                string clip = eventClipboard == null ? "剪貼簿空白。" : "剪貼簿有事件。";
                Host.SetStatus($"地圖編輯：{maps.Maps.Count} 張地圖。{clip}目前貼上模式：{PasteModeText(CurrentPasteMode)}。Ctrl+C 複製事件，Ctrl+V 貼上，Shift+V 切模式。" + (dirty ? "有未儲存的變更。" : ""));
            }
        }

        public override void OnRefresh()
        {
            if (dirty && !Ui.Confirm(this, "重新載入", "目前有未儲存的地圖變更，重新載入會放棄它們。要繼續嗎？"))
            {
                return;
            }

            maps = null;
            LoadMaps();
        }

        public override void OnSave()
        {
            if (maps == null)
            {
                Host.Announce("沒有已載入的地圖。");
                return;
            }

            if (!dirty)
            {
                Host.Announce("沒有需要儲存的變更。");
                return;
            }

            string? backup = Host.Project.Backup(Host.Project.MapPath);
            if (!Host.Project.SaveMaps(maps, out string? error))
            {
                Host.Announce("儲存 map.json 失敗：" + error);
                return;
            }

            dirty = false;
            UpdateTitle();
            Host.Announce($"地圖已儲存，共 {maps.Maps.Count} 張。" + (backup != null ? "舊檔已備份。" : ""));
        }

        private void LoadMaps()
        {
            maps = Host.Project.LoadMaps(out string? error);
            if (maps == null)
            {
                Host.Announce(error ?? "讀取 map.json 失敗。");
                return;
            }

            dirty = false;
            RefreshCombo(0);
            Host.SetStatus($"地圖已載入：{maps.Maps.Count} 張。方向鍵開始走格子。");
        }

        private void RefreshCombo(int select)
        {
            if (maps == null)
            {
                return;
            }

            loading = true;
            mapCombo.BeginUpdate();
            mapCombo.Items.Clear();
            foreach (MapDef map in maps.Maps)
            {
                mapCombo.Items.Add(map.Name);
            }
            mapCombo.EndUpdate();

            if (mapCombo.Items.Count > 0)
            {
                mapCombo.SelectedIndex = Math.Clamp(select, 0, mapCombo.Items.Count - 1);
            }

            loading = false;
            ApplyCurrentMap();
        }

        private MapDef? CurrentMap
        {
            get
            {
                if (maps == null || mapCombo.SelectedIndex < 0 || mapCombo.SelectedIndex >= maps.Maps.Count)
                {
                    return null;
                }

                return maps.Maps[mapCombo.SelectedIndex];
            }
        }

        private void ApplyCurrentMap()
        {
            MapDef? map = CurrentMap;
            if (map == null)
            {
                return;
            }

            pad.Map = map;
            pad.SetMap(map.Width, map.Height, map.Start.X, map.Start.Y);
            pad.Invalidate();
            UpdateTitle();
            UpdateCellInfo();
        }

        private void UpdateTitle()
        {
            MapDef? map = CurrentMap;
            title.Text = map == null
                ? "地圖編輯"
                : $"地圖：{map.Name}（{map.Width} × {map.Height}）" + (dirty ? "　＊尚未儲存" : "");
        }

        private void UpdateCellInfo()
        {
            Host.Announce(DescribeCell());
            UpdateInfoBox();
        }

        private string DescribeCell()
        {
            MapDef? map = CurrentMap;
            if (map == null)
            {
                return "沒有地圖。";
            }

            int x = pad.CellX;
            int y = pad.CellY;
            var parts = new List<string> { $"X {x}，Y {y}" };

            if (map.Start.X == x && map.Start.Y == y)
            {
                parts.Add("起點");
            }

            if (map.IsWall(x, y))
            {
                parts.Add("牆壁");
                return string.Join("，", parts) + "。";
            }

            LocationDef? location = map.LocationAt(x, y);
            if (location != null)
            {
                parts.Add($"地點：{location.Name}");
            }

            NpcDef? npc = map.NpcAt(x, y);
            if (npc != null)
            {
                parts.Add($"NPC：{npc.Name}（{NpcActionText(npc.ActionType)}）");
            }

            EventDef? ev = map.EventAt(x, y);
            if (ev != null)
            {
                parts.Add(DescribeEvent(ev));
            }

            return string.Join("，", parts) + "。";
        }

        /// <summary>跟 NPC 編輯對話框的下拉選單用同一套字眼。</summary>
        private static string NpcActionText(string? actionType)
        {
            return actionType switch
            {
                "chapter" => "觸發主線劇情",
                "dialogue" => "一般對話",
                "side_quest" => "支線任務互動",
                "challenge_unlimited" => "無限挑戰（不給經驗）",
                "challenge_once" => "挑戰一次（勝利給經驗）",
                _ => "未設定互動類型"
            };
        }

        /// <summary>跟事件對話框的下拉選單用同一套字眼，NVDA 聽起來才一致。</summary>
        private static string TriggerText(bool autoTrigger)
        {
            return autoTrigger ? "踩到自動觸發" : "按 Enter 觸發";
        }

        private static string DescribeEvent(EventDef ev)
        {
            var pieces = new List<string>();
            if (!string.IsNullOrWhiteSpace(ev.Chapter))
            {
                pieces.Add($"章節「{ev.Chapter}」（{TriggerText(ev.AutoTrigger)}）");
            }

            if (!string.IsNullOrWhiteSpace(ev.Message))
            {
                pieces.Add("對話：" + ev.Message);
            }

            if (!string.IsNullOrWhiteSpace(ev.QuestObjectiveQuestId))
            {
                pieces.Add("支線任務事件目標：" + ev.QuestObjectiveQuestId);
            }

            // 戰鬥遭遇也要念得出來，否則複製怪物事件時 NVDA 只會說「有事件」。
            if (!string.IsNullOrWhiteSpace(ev.EnemyId))
            {
                string type = EncounterTypeText(ev.EncounterType);
                string mode = EncounterModeText(ev.EncounterMode);
                pieces.Add($"敵人：{ev.EnemyId}"
                    + (string.IsNullOrEmpty(type) ? "" : $"，{type}")
                    + (string.IsNullOrEmpty(mode) ? "" : $"，{mode}"));
            }

            if (!string.IsNullOrWhiteSpace(ev.EncounterIntro))
            {
                pieces.Add("開戰提示：" + ev.EncounterIntro);
            }

            if (!string.IsNullOrWhiteSpace(ev.WinMessage))
            {
                pieces.Add("勝利訊息：" + ev.WinMessage);
            }

            if (!string.IsNullOrWhiteSpace(ev.WinChapter))
            {
                pieces.Add("勝利後章節：" + ev.WinChapter);
            }

            if (!string.IsNullOrWhiteSpace(ev.LoseMessage))
            {
                pieces.Add("失敗訊息：" + ev.LoseMessage);
            }

            if (!string.IsNullOrWhiteSpace(ev.GiveItem))
            {
                pieces.Add("獲得道具：" + ev.GiveItem);
            }

            if (!string.IsNullOrWhiteSpace(ev.Sfx))
            {
                string volume = ev.SfxVolume.HasValue ? $"，{ev.SfxVolume.Value:0.##} 倍" : "";
                pieces.Add("音效：" + Path.GetFileName(ev.Sfx) + volume);
            }

            if (ev.UnlockBag)
            {
                pieces.Add("解鎖背包");
            }

            if (ev.UnlockEquipment)
            {
                pieces.Add("解鎖裝備");
            }

            if (!string.IsNullOrWhiteSpace(ev.UnlockSkill))
            {
                pieces.Add("解鎖技能：" + ev.UnlockSkill);
            }

            if (!string.IsNullOrWhiteSpace(ev.WinUnlockSkill))
            {
                pieces.Add("勝利解鎖技能：" + ev.WinUnlockSkill);
            }

            if (ev.Teleport != null)
            {
                pieces.Add("傳送到 " + ev.Teleport);
            }

            if (ev.PlayedTeleport != null)
            {
                pieces.Add("播畢後傳送到 " + ev.PlayedTeleport);
            }

            if (!string.IsNullOrWhiteSpace(ev.PlayedMessage))
            {
                pieces.Add("播畢訊息：" + ev.PlayedMessage);
            }

            return pieces.Count == 0 ? "有事件（尚未設定內容）" : "事件：" + string.Join("；", pieces);
        }

        private void UpdateInfoBox()
        {
            MapDef? map = CurrentMap;
            if (map == null)
            {
                infoBox.Text = "";
                return;
            }

            var builder = new StringBuilder();
            builder.AppendLine($"地圖：{map.Name}");
            builder.AppendLine($"尺寸：{map.Width} × {map.Height}");
            builder.AppendLine($"起點：({map.Start.X},{map.Start.Y})");
            builder.AppendLine($"背景音樂：{AudioText(map.Music)}");
            builder.AppendLine($"腳步聲：{AudioText(map.Footstep)}");
            builder.AppendLine(map.RandomEncounterRate > 0
                ? $"隨機遇敵：每步 {map.RandomEncounterRate}% ，{map.RandomEncounters.Count} 組"
                : "隨機遇敵：關閉");
            builder.AppendLine($"牆壁 {map.Walls.Count} 格、地點 {map.Locations.Count} 個、NPC {map.Npcs?.Count ?? 0} 個、事件 {map.Events.Count} 個");
            builder.AppendLine();
            builder.AppendLine($"游標：({pad.CellX},{pad.CellY})");

            LocationDef? location = map.LocationAt(pad.CellX, pad.CellY);
            if (location != null)
            {
                builder.AppendLine();
                builder.AppendLine("地點：" + location.Name);
                if (!string.IsNullOrWhiteSpace(location.Description))
                {
                    builder.AppendLine(location.Description);
                }
            }

            NpcDef? npc = map.NpcAt(pad.CellX, pad.CellY);
            if (npc != null)
            {
                builder.AppendLine();
                builder.AppendLine("NPC：" + npc.Name + "（" + NpcActionText(npc.ActionType) + "）");
                if (!string.IsNullOrWhiteSpace(npc.Description))
                {
                    builder.AppendLine(npc.Description);
                }
                if (!string.IsNullOrWhiteSpace(npc.Chapter))
                {
                    builder.AppendLine("劇情章節：" + npc.Chapter);
                }
                if (!string.IsNullOrWhiteSpace(npc.DialogueId))
                {
                    builder.AppendLine("一般對話：" + npc.DialogueId);
                }
                if (!string.IsNullOrWhiteSpace(npc.QuestId))
                {
                    builder.AppendLine("支線任務：" + npc.QuestId);
                }
                if (!string.IsNullOrWhiteSpace(npc.MissingItemDialogueId))
                {
                    builder.AppendLine("物品不足回應：" + npc.MissingItemDialogueId);
                }
                if (!string.IsNullOrWhiteSpace(npc.EnemyId))
                {
                    builder.AppendLine("挑戰敵人：" + npc.EnemyId);
                }
                if (!string.IsNullOrWhiteSpace(npc.Intro))
                {
                    builder.AppendLine("開場提示：" + npc.Intro);
                }
                if (!string.IsNullOrWhiteSpace(npc.WinMessage))
                {
                    builder.AppendLine("勝利訊息：" + npc.WinMessage);
                }
            }

            EventDef? ev = map.EventAt(pad.CellX, pad.CellY);
            if (ev != null)
            {
                builder.AppendLine();
                builder.AppendLine("事件內容：");
                if (!string.IsNullOrWhiteSpace(ev.Chapter))
                {
                    builder.AppendLine("章節：" + ev.Chapter + "（" + TriggerText(ev.AutoTrigger) + "）");
                }
                if (!string.IsNullOrWhiteSpace(ev.Message))
                {
                    builder.AppendLine("對話：" + ev.Message);
                }
                if (!string.IsNullOrWhiteSpace(ev.EnemyId))
                {
                    builder.AppendLine("敵人：" + ev.EnemyId);
                    string type = EncounterTypeText(ev.EncounterType);
                    if (!string.IsNullOrEmpty(type))
                    {
                        builder.AppendLine("遭遇類型：" + type);
                    }
                    string mode = EncounterModeText(ev.EncounterMode);
                    if (!string.IsNullOrEmpty(mode))
                    {
                        builder.AppendLine("觸發模式：" + mode);
                    }
                    if (!string.IsNullOrWhiteSpace(ev.EncounterIntro))
                    {
                        builder.AppendLine("開戰提示：" + ev.EncounterIntro);
                    }
                    if (!string.IsNullOrWhiteSpace(ev.WinMessage))
                    {
                        builder.AppendLine("勝利訊息：" + ev.WinMessage);
                    }
                    if (!string.IsNullOrWhiteSpace(ev.WinChapter))
                    {
                        builder.AppendLine("勝利後章節：" + ev.WinChapter);
                    }
                    if (!string.IsNullOrWhiteSpace(ev.LoseMessage))
                    {
                        builder.AppendLine("失敗訊息：" + ev.LoseMessage);
                    }
                    builder.AppendLine("勝利後移除遭遇：" + (ev.RemoveAfterWin ? "是" : "否"));
                }
                if (!string.IsNullOrWhiteSpace(ev.PlayedMessage))
                {
                    builder.AppendLine("播畢訊息：" + ev.PlayedMessage);
                }
                if (!string.IsNullOrWhiteSpace(ev.GiveItem))
                {
                    builder.AppendLine("獲得道具：" + ev.GiveItem);
                }
                if (!string.IsNullOrWhiteSpace(ev.Sfx))
                {
                    string volume = ev.SfxVolume.HasValue ? $"，{ev.SfxVolume.Value:0.##} 倍" : "";
                    builder.AppendLine("音效：" + Path.GetFileName(ev.Sfx) + volume);
                }
                if (ev.UnlockBag)
                {
                    builder.AppendLine("解鎖背包：是");
                }
                if (ev.UnlockEquipment)
                {
                    builder.AppendLine("解鎖裝備：是");
                }
                if (!string.IsNullOrWhiteSpace(ev.UnlockSkill))
                {
                    builder.AppendLine("解鎖技能：" + ev.UnlockSkill);
                }
                if (!string.IsNullOrWhiteSpace(ev.WinUnlockSkill))
                {
                    builder.AppendLine("勝利解鎖技能：" + ev.WinUnlockSkill);
                }
                if (ev.Teleport != null)
                {
                    builder.AppendLine("傳送：" + ev.Teleport + "　" + ev.Teleport.Announcement);
                }
                if (ev.PlayedTeleport != null)
                {
                    builder.AppendLine("播畢後傳送：" + ev.PlayedTeleport + "　" + ev.PlayedTeleport.Announcement);
                }
            }

            infoBox.Text = builder.ToString();
        }

        private void OnPadCommand(KeyEventArgs e)
        {
            // Ctrl+C / Ctrl+V 要先攔下來，否則會掉進下面的單鍵分派，被當成單純的 C / V 鍵。
            if ((e.Modifiers & Keys.Control) != 0)
            {
                switch (e.KeyCode)
                {
                    case Keys.C:
                        CopyEvent();
                        return;
                    case Keys.V:
                        PasteEvent();
                        return;
                }
            }

            if ((e.Modifiers & Keys.Shift) != 0 && e.KeyCode == Keys.V)
            {
                CyclePasteMode();
                return;
            }

            switch (e.KeyCode)
            {
                case Keys.W:
                    ToggleWall();
                    break;
                case Keys.E:
                    EditEvent();
                    break;
                case Keys.N:
                    EditNpc();
                    break;
                case Keys.L:
                    EditLocation();
                    break;
                case Keys.T:
                    SetStart();
                    break;
                case Keys.G:
                    JumpTo();
                    break;
                case Keys.D:
                    Radar();
                    break;
                case Keys.M:
                    EditMedia(true);
                    break;
                case Keys.F:
                    EditMedia(false);
                    break;
                case Keys.P:
                    EditMapProperties();
                    break;
                case Keys.I:
                    AnnounceMapInfo();
                    break;
                case Keys.Delete:
                    ClearCell();
                    break;
                case Keys.Enter:
                    EditAtCell();
                    break;
            }
        }

        private static string PasteModeText(PasteMode mode)
        {
            return mode switch
            {
                PasteMode.AutoAdvance => "貼完自動右移一格",
                PasteMode.Range => "範圍填滿",
                _ => "一次貼一格"
            };
        }

        /// <summary>NVDA 直接念 story / auto 太硬了，翻成中文才像人話。</summary>
        private static string EncounterTypeText(string? type)
        {
            return (type ?? "").Trim().ToLowerInvariant() switch
            {
                "normal" => "普通怪",
                "boss" => "首領",
                "story" => "劇情遭遇",
                _ => string.IsNullOrWhiteSpace(type) ? "" : type!
            };
        }

        private static string EncounterModeText(string? mode)
        {
            return (mode ?? "").Trim().ToLowerInvariant() switch
            {
                "auto" => "踩到自動開戰",
                "optional" => "按 Enter 開戰",
                "manual" => "手動開戰",
                _ => string.IsNullOrWhiteSpace(mode) ? "" : mode!
            };
        }

        private void CyclePasteMode()
        {
            int next = ((int)CurrentPasteMode + 1) % 3;
            pasteModeCombo.SelectedIndex = next;
            Host.Announce("貼上模式：" + PasteModeText(CurrentPasteMode) + "。");
            pad.Focus();
        }

        /// <summary>
        /// 複製目前事件。一次性劇情鉤子（章節、各種傳送）會清掉，
        /// 這樣刷一整排怪的時候不會每打一場就被傳走或重播同一段劇情。
        /// </summary>
        private void CopyEvent()
        {
            MapDef? map = CurrentMap;
            if (map == null)
            {
                Host.Announce("沒有地圖可以複製事件。");
                return;
            }

            EventDef? source = map.EventAt(pad.CellX, pad.CellY);
            if (source == null)
            {
                Host.Announce($"({pad.CellX},{pad.CellY}) 沒有事件可以複製。");
                return;
            }

            EventDef copy = source.Clone();
            bool cleared = ClearOneTimeHooks(copy);
            eventClipboard = copy;

            string text = $"已複製事件，來源 ({copy.X},{copy.Y})：{DescribeEvent(copy)}"
                + (cleared ? "已清除一次性劇情鉤子（勝利後章節與三種傳送）。" : "")
                + $"目前貼上模式：{PasteModeText(CurrentPasteMode)}。";
            Host.Announce(text);
            pad.Focus();
        }

        private static bool ClearOneTimeHooks(EventDef ev)
        {
            bool cleared = false;
            if (!string.IsNullOrWhiteSpace(ev.WinChapter))
            {
                ev.WinChapter = null;
                cleared = true;
            }
            if (ev.WinTeleport != null)
            {
                ev.WinTeleport = null;
                cleared = true;
            }
            if (ev.PlayedTeleport != null)
            {
                ev.PlayedTeleport = null;
                cleared = true;
            }
            if (ev.Teleport != null)
            {
                ev.Teleport = null;
                cleared = true;
            }
            return cleared;
        }

        private void PasteEvent()
        {
            if (eventClipboard == null)
            {
                Host.Announce("剪貼簿沒有事件。先按 Ctrl+C 複製一個。");
                return;
            }

            MapDef? map = CurrentMap;
            if (map == null)
            {
                Host.Announce("沒有地圖可以貼上事件。");
                return;
            }

            switch (CurrentPasteMode)
            {
                case PasteMode.AutoAdvance:
                    PasteAutoAdvance(map);
                    break;
                case PasteMode.Range:
                    PasteRange(map);
                    break;
                default:
                    PasteSingle(map);
                    break;
            }
        }

        /// <summary>把剪貼簿事件貼到單一格；overwritten 代表原本那格有事件被蓋掉。</summary>
        private bool TryPlaceEvent(MapDef map, int x, int y, out bool overwritten)
        {
            overwritten = false;
            EventDef? clipboard = eventClipboard;
            if (clipboard == null)
            {
                Host.Announce("剪貼簿沒有事件。先按 Ctrl+C 複製一個。");
                return false;
            }

            if (map.IsWall(x, y))
            {
                Host.Announce($"({x},{y}) 是牆壁，不能貼事件。");
                return false;
            }

            EventDef? existing = map.EventAt(x, y);
            if (existing != null
                && !Ui.Confirm(this, "覆蓋事件", $"({x},{y}) 已經有事件：\n\n{DescribeEvent(existing)}\n\n要覆蓋嗎？"))
            {
                return false;
            }

            overwritten = existing != null;
            EventDef copy = clipboard.Clone();
            copy.X = x;
            copy.Y = y;
            map.Events.RemoveAll(ev => ev.X == x && ev.Y == y);
            map.Events.Add(copy);
            return true;
        }

        private void PasteSingle(MapDef map)
        {
            int x = pad.CellX;
            int y = pad.CellY;
            if (!TryPlaceEvent(map, x, y, out bool overwritten))
            {
                return;
            }

            MarkDirty();
            pad.Invalidate();
            UpdateCellInfo();
            Host.Announce($"已貼上到 ({x},{y})" + (overwritten ? "，覆蓋原有事件" : "") + "。記得按 Ctrl+S 儲存。");
            pad.Focus();
        }

        private void PasteAutoAdvance(MapDef map)
        {
            int x = pad.CellX;
            int y = pad.CellY;
            if (!TryPlaceEvent(map, x, y, out bool overwritten))
            {
                return;
            }

            MarkDirty();
            pad.Invalidate();

            int nextX = x + 1;
            if (nextX >= map.Width)
            {
                UpdateCellInfo();
                Host.Announce($"已貼上到 ({x},{y})，已經是最右一格，沒有地方可以自動右移。記得按 Ctrl+S 儲存。");
                pad.Focus();
                return;
            }

            pad.MoveTo(nextX, y);
            Host.Announce($"已貼上到 ({x},{y})" + (overwritten ? "，覆蓋原有事件" : "")
                + $"，游標自動移到 ({nextX},{y})。再按 Ctrl+V 可繼續貼下一格。記得按 Ctrl+S 儲存。");
            pad.Focus();
        }

        private void PasteRange(MapDef map)
        {
            EventDef? clipboard = eventClipboard;
            if (clipboard == null)
            {
                Host.Announce("剪貼簿沒有事件。先按 Ctrl+C 複製一個。");
                return;
            }

            string? input = TextPromptDialog.Ask(
                this,
                "範圍貼上",
                "輸入矩形範圍，例如 3,5 - 8,5",
                $"{pad.CellX},{pad.CellY} - {pad.CellX},{pad.CellY}");

            if (string.IsNullOrWhiteSpace(input))
            {
                return;
            }

            string[] ends = input.Split('-', StringSplitOptions.RemoveEmptyEntries);
            if (ends.Length != 2
                || !TryParseCell(ends[0], out int ax, out int ay)
                || !TryParseCell(ends[1], out int bx, out int by))
            {
                Host.Announce("格式不對，請輸入兩個座標，例如 3,5 - 8,5。");
                return;
            }

            int x1 = Math.Clamp(Math.Min(ax, bx), 0, map.Width - 1);
            int x2 = Math.Clamp(Math.Max(ax, bx), 0, map.Width - 1);
            int y1 = Math.Clamp(Math.Min(ay, by), 0, map.Height - 1);
            int y2 = Math.Clamp(Math.Max(ay, by), 0, map.Height - 1);

            int targetCount = 0;
            int wallCount = 0;
            int overwriteCount = 0;
            for (int y = y1; y <= y2; y++)
            {
                for (int x = x1; x <= x2; x++)
                {
                    if (map.IsWall(x, y))
                    {
                        wallCount++;
                        continue;
                    }

                    targetCount++;
                    if (map.EventAt(x, y) != null)
                    {
                        overwriteCount++;
                    }
                }
            }

            if (targetCount == 0)
            {
                Host.Announce("範圍內全是牆壁，沒有地方可以貼。");
                return;
            }

            string warning = overwriteCount > 0 ? $"其中 {overwriteCount} 格已有事件會被覆蓋。" : "";
            if (!Ui.Confirm(
                    this,
                    "範圍貼上",
                    $"將在 ({x1},{y1}) 到 ({x2},{y2}) 的 {targetCount} 格貼上事件，跳過 {wallCount} 格牆壁。{warning}\n\n要繼續嗎？"))
            {
                return;
            }

            int placed = 0;
            for (int y = y1; y <= y2; y++)
            {
                for (int x = x1; x <= x2; x++)
                {
                    if (map.IsWall(x, y))
                    {
                        continue;
                    }

                    EventDef copy = clipboard.Clone();
                    copy.X = x;
                    copy.Y = y;
                    map.Events.RemoveAll(ev => ev.X == x && ev.Y == y);
                    map.Events.Add(copy);
                    placed++;
                }
            }

            MarkDirty();
            pad.Invalidate();
            pad.MoveTo(x1, y1);
            Host.Announce($"已在 ({x1},{y1}) 到 ({x2},{y2}) 貼上 {placed} 格事件，跳過 {wallCount} 格牆壁。記得按 Ctrl+S 儲存。");
            pad.Focus();
        }

        private static bool TryParseCell(string text, out int x, out int y)
        {
            string[] parts = text.Split(new[] { ',', ' ', '，', '　' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && int.TryParse(parts[0], out x) && int.TryParse(parts[1], out y))
            {
                return true;
            }
            x = 0;
            y = 0;
            return false;
        }

        private void ToggleWall()
        {
            MapDef? map = CurrentMap;
            if (map == null)
            {
                return;
            }

            int x = pad.CellX;
            int y = pad.CellY;
            bool wasWall = map.IsWall(x, y);

            if (wasWall)
            {
                map.Walls.RemoveAll(w => w.X == x && w.Y == y);
            }
            else
            {
                map.Walls.Add(new CellCoord(x, y));
            }

            MarkDirty();
            pad.Invalidate();
            UpdateCellInfo();

            if (!wasWall && (map.EventAt(x, y) != null || map.LocationAt(x, y) != null))
            {
                Host.Announce("注意：這裡有事件或地點，現在變成牆壁，玩家會踩不到。");
            }
        }

        private void EditEvent()
        {
            MapDef? map = CurrentMap;
            if (map == null)
            {
                return;
            }

            int x = pad.CellX;
            int y = pad.CellY;
            EventDef source = map.EventAt(x, y)?.Clone() ?? new EventDef { X = x, Y = y };

            EventDef? edited = EventEditDialog.Edit(this, Host.Project, source, ChapterNames(), MapNames());
            if (edited == null)
            {
                return;
            }

            edited.X = x;
            edited.Y = y;
            map.Events.RemoveAll(e => e.X == x && e.Y == y);

            if (!IsEmptyEvent(edited))
            {
                map.Events.Add(edited);
            }

            MarkDirty();
            pad.Invalidate();
            UpdateCellInfo();
            Host.SetStatus(IsEmptyEvent(edited) ? "事件已清空。" : "事件已更新，記得按 Ctrl+S 儲存。");
        }

        private static bool IsEmptyEvent(EventDef ev)
        {
            // 故意不檢查 RemoveAfterWin：它預設就是 true，加進來會讓所有事件都被當成「非空」。
            return string.IsNullOrWhiteSpace(ev.Chapter)
                   && string.IsNullOrWhiteSpace(ev.QuestObjectiveQuestId)
                   && string.IsNullOrWhiteSpace(ev.Message)
                   && string.IsNullOrWhiteSpace(ev.GiveItem)
                   && string.IsNullOrWhiteSpace(ev.Sfx)
                   && ev.SfxVolume == null
                   && ev.Teleport == null
                   && ev.PlayedTeleport == null
                   && !ev.UnlockBag
                   && !ev.UnlockEquipment
                   && string.IsNullOrWhiteSpace(ev.UnlockSkill)
                   // A1 戰鬥遭遇也要算內容，否則「只有敵人ID」的刷怪事件會被當成空事件丟掉。
                   && string.IsNullOrWhiteSpace(ev.EnemyId)
                   && (ev.EnemyIds == null || ev.EnemyIds.Count == 0)
                   && string.IsNullOrWhiteSpace(ev.EncounterMode)
                   && string.IsNullOrWhiteSpace(ev.EncounterType)
                   && string.IsNullOrWhiteSpace(ev.EncounterIntro)
                   && string.IsNullOrWhiteSpace(ev.WinMessage)
                   && string.IsNullOrWhiteSpace(ev.LoseMessage)
                   && string.IsNullOrWhiteSpace(ev.WinChapter)
                   && string.IsNullOrWhiteSpace(ev.WinGiveItem)
                   && ev.WinTeleport == null
                   && ev.LoseTeleport == null
                   && !ev.WinUnlockBag
                   && !ev.WinUnlockEquipment
                   && string.IsNullOrWhiteSpace(ev.WinUnlockSkill);
        }

        private void EditLocation()
        {
            MapDef? map = CurrentMap;
            if (map == null)
            {
                return;
            }

            int x = pad.CellX;
            int y = pad.CellY;
            LocationDef source = map.LocationAt(x, y)?.Clone() ?? new LocationDef { X = x, Y = y, Name = "" };

            LocationDef? edited = LocationEditDialog.Edit(this, source, $"編輯地點（X {x}，Y {y}）");
            if (edited == null)
            {
                return;
            }

            edited.X = x;
            edited.Y = y;
            map.Locations.RemoveAll(l => l.X == x && l.Y == y);
            map.Locations.Add(edited);

            MarkDirty();
            pad.Invalidate();
            UpdateCellInfo();
            Host.SetStatus("地點已更新，記得按 Ctrl+S 儲存。");
        }

        private void EditNpc()
        {
            MapDef? map = CurrentMap;
            if (map == null)
            {
                return;
            }

            int x = pad.CellX;
            int y = pad.CellY;
            NpcDef source = map.NpcAt(x, y)?.Clone() ?? new NpcDef { X = x, Y = y, Name = "" };

            NpcDef? edited = NpcEditDialog.Edit(this, source, Host.Project, $"編輯 NPC（X {x}，Y {y}）");
            if (edited == null)
            {
                return;
            }

            edited.X = x;
            edited.Y = y;
            map.Npcs ??= new List<NpcDef>();
            map.Npcs.RemoveAll(n => n.X == x && n.Y == y);
            map.Npcs.Add(edited);

            MarkDirty();
            pad.Invalidate();
            UpdateCellInfo();
            Host.SetStatus($"NPC「{edited.Name}」已更新，記得按 Ctrl+S 儲存。");
        }

        private void EditAtCell()
        {
            MapDef? map = CurrentMap;
            if (map == null)
            {
                return;
            }

            if (map.EventAt(pad.CellX, pad.CellY) != null)
            {
                EditEvent();
            }
            else if (map.NpcAt(pad.CellX, pad.CellY) != null)
            {
                EditNpc();
            }
            else if (map.LocationAt(pad.CellX, pad.CellY) != null)
            {
                EditLocation();
            }
            else
            {
                Host.Announce("這格沒有事件、NPC 或地點。按 E 新增事件，按 N 新增 NPC，按 L 新增地點。");
            }
        }

        private void SetStart()
        {
            MapDef? map = CurrentMap;
            if (map == null)
            {
                return;
            }

            if (map.IsWall(pad.CellX, pad.CellY))
            {
                Host.Announce("這裡是牆壁，不能設為起點。");
                return;
            }

            map.Start = new CellCoord(pad.CellX, pad.CellY);
            MarkDirty();
            pad.Invalidate();
            UpdateCellInfo();
            Host.SetStatus("起點已更新，記得按 Ctrl+S 儲存。");
        }

        private void JumpTo()
        {
            string? input = TextPromptDialog.Ask(
                this,
                "跳到座標",
                "輸入座標，例如 3,5 或 3 5",
                $"{pad.CellX},{pad.CellY}");

            if (string.IsNullOrWhiteSpace(input))
            {
                return;
            }

            string[] parts = input.Split(new[] { ',', ' ', '，', '　' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2
                || !int.TryParse(parts[0], out int x)
                || !int.TryParse(parts[1], out int y))
            {
                Host.Announce("格式不對，請輸入兩個數字，例如 3,5。");
                return;
            }

            pad.MoveTo(x, y);
            pad.Focus();
        }

        private void Radar()
        {
            MapDef? map = CurrentMap;
            if (map == null)
            {
                return;
            }

            if (map.Events.Count == 0)
            {
                Host.Announce("這張地圖沒有事件。");
                return;
            }

            var pieces = new List<string>();
            foreach (EventDef ev in map.Events)
            {
                int dx = ev.X - pad.CellX;
                int dy = ev.Y - pad.CellY;
                int distance = Math.Abs(dx) + Math.Abs(dy);
                string label = !string.IsNullOrWhiteSpace(ev.Hint)
                    ? ev.Hint!
                    : !string.IsNullOrWhiteSpace(ev.Chapter)
                        ? ev.Chapter!
                        : $"({ev.X},{ev.Y})";
                pieces.Add($"{label} 往{Direction(dx, dy)} {distance} 步");
            }

            string text = "事件雷達：" + string.Join("；", pieces) + "。";
            Host.Announce(text);
            infoBox.Text = "事件雷達（以游標為中心）" + Environment.NewLine + string.Join(Environment.NewLine, pieces);
        }

        private static string Direction(int dx, int dy)
        {
            string vertical = dy < 0 ? "北" : dy > 0 ? "南" : "";
            string horizontal = dx < 0 ? "西" : dx > 0 ? "東" : "";
            string combined = horizontal + vertical;
            return string.IsNullOrEmpty(combined) ? "原地" : combined;
        }

        private void ClearCell()
        {
            MapDef? map = CurrentMap;
            if (map == null)
            {
                return;
            }

            int x = pad.CellX;
            int y = pad.CellY;
            EventDef? ev = map.EventAt(x, y);
            if (ev != null)
            {
                if (!Ui.Confirm(this, "清除事件", $"確定清除 ({x},{y}) 的事件？\n\n{DescribeEvent(ev)}"))
                {
                    return;
                }

                map.Events.Remove(ev);
                MarkDirty();
                pad.Invalidate();
                UpdateCellInfo();
                Host.SetStatus("事件已清除。");
                return;
            }

            LocationDef? location = map.LocationAt(x, y);
            if (location != null)
            {
                if (!Ui.Confirm(this, "清除地點", $"確定清除 ({x},{y}) 的地點「{location.Name}」？"))
                {
                    return;
                }

                map.Locations.Remove(location);
                MarkDirty();
                pad.Invalidate();
                UpdateCellInfo();
                Host.SetStatus("地點已清除。");
                return;
            }

            NpcDef? npc = map.NpcAt(x, y);
            if (npc != null)
            {
                if (!Ui.Confirm(this, "清除 NPC", $"確定清除 ({x},{y}) 的 NPC「{npc.Name}」？"))
                {
                    return;
                }

                map.Npcs?.Remove(npc);
                MarkDirty();
                pad.Invalidate();
                UpdateCellInfo();
                Host.SetStatus("NPC 已清除。");
                return;
            }

            if (map.IsWall(x, y))
            {
                map.Walls.RemoveAll(w => w.X == x && w.Y == y);
                MarkDirty();
                pad.Invalidate();
                UpdateCellInfo();
                Host.SetStatus("牆壁已移除。");
                return;
            }

            Host.Announce("這格沒有東西可以清除。");
        }

        private void AddMap()
        {
            if (maps == null)
            {
                return;
            }

            string? name = TextPromptDialog.Ask(this, "新增地圖", "地圖名稱（例如：第五段的小屋）");
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            name = name.Trim();
            if (maps.Maps.Any(m => string.Equals(m.Name, name, StringComparison.Ordinal)))
            {
                Host.Announce("地圖名稱重複了。");
                return;
            }

            (int Width, int Height)? size = SizePromptDialog.Ask(this, name);
            if (size == null)
            {
                return;
            }

            var map = new MapDef
            {
                Name = name,
                Width = size.Value.Width,
                Height = size.Value.Height,
                Start = new CellCoord(1, 1),
                Footstep = "sounds/footstep01.ogg",
                Music = "music/music_1.mp3"
            };

            for (int x = 0; x < map.Width; x++)
            {
                map.Walls.Add(new CellCoord(x, 0));
                map.Walls.Add(new CellCoord(x, map.Height - 1));
            }

            for (int y = 1; y < map.Height - 1; y++)
            {
                map.Walls.Add(new CellCoord(0, y));
                map.Walls.Add(new CellCoord(map.Width - 1, y));
            }

            maps.Maps.Add(map);
            MarkDirty();
            RefreshCombo(maps.Maps.Count - 1);
            Host.Announce($"已新增地圖「{name}」，外框牆壁與起點都補好了。按 Ctrl+S 儲存。");
        }

        private void DeleteMap()
        {
            MapDef? map = CurrentMap;
            if (maps == null || map == null)
            {
                return;
            }

            if (maps.Maps.Count <= 1)
            {
                Host.Announce("至少要保留一張地圖。");
                return;
            }

            if (!Ui.Confirm(
                    this,
                    "刪除地圖",
                    $"確定刪除地圖「{map.Name}」？\n\n其他地圖的傳送指令如果指向它，健檢會回報錯誤。"))
            {
                return;
            }

            int index = mapCombo.SelectedIndex;
            maps.Maps.Remove(map);
            MarkDirty();
            RefreshCombo(Math.Min(index, maps.Maps.Count - 1));
            Host.Announce($"已刪除地圖「{map.Name}」，記得按 Ctrl+S 儲存。");
        }

        private void EditMapProperties()
        {
            MapDef? map = CurrentMap;
            if (map == null || maps == null)
            {
                return;
            }

            List<string> otherNames = maps.Maps
                .Where(other => !ReferenceEquals(other, map))
                .Select(other => other.Name)
                .ToList();

            MapPropertiesResult? result = MapPropertiesDialog.Edit(this, map, otherNames, Host.Project);
            if (result == null)
            {
                return;
            }

            map.Name = result.Name;
            map.Width = result.Width;
            map.Height = result.Height;
            map.Start = new CellCoord(result.StartX, result.StartY);
            map.Music = result.Music;
            map.Footstep = result.Footstep;

            map.RandomEncounterRate = Math.Clamp(result.RandomEncounterRate, 0, 100);
            map.RandomEncounters = result.RandomEncounters ?? new List<RandomEncounterDef>();

            if (result.TrimOutOfBounds)
            {
                map.Walls.RemoveAll(w => w.X < 0 || w.Y < 0 || w.X >= map.Width || w.Y >= map.Height);
                map.Locations.RemoveAll(l => l.X < 0 || l.Y < 0 || l.X >= map.Width || l.Y >= map.Height);
                map.Events.RemoveAll(e => e.X < 0 || e.Y < 0 || e.X >= map.Width || e.Y >= map.Height);
                map.Npcs?.RemoveAll(n => n.X < 0 || n.Y < 0 || n.X >= map.Width || n.Y >= map.Height);
            }

            loading = true;
            if (mapCombo.SelectedIndex >= 0 && mapCombo.SelectedIndex < mapCombo.Items.Count)
            {
                mapCombo.Items[mapCombo.SelectedIndex] = map.Name;
            }
            loading = false;

            pad.SetMap(map.Width, map.Height, pad.CellX, pad.CellY);
            pad.Invalidate();
            MarkDirty();
            UpdateCellInfo();

            var notes = new List<string>();
            if (result.TrimOutOfBounds)
            {
                notes.Add($"移除了超出範圍的牆壁 {result.TrimmedWalls} 格、地點 {result.TrimmedLocations} 個、NPC {result.TrimmedNpcs} 個、事件 {result.TrimmedEvents} 個");
            }

            if (result.StartAdjusted)
            {
                notes.Add($"起點自動改到 X {map.Start.X}，Y {map.Start.Y}");
            }

            string tail = notes.Count > 0 ? string.Join("。", notes) + "。" : "";
            string randomText = map.RandomEncounterRate > 0
                ? $"隨機遇敵 {map.RandomEncounterRate}% 共 {map.RandomEncounters.Count} 組。"
                : "隨機遇敵已關閉。";
            Host.Announce(
                $"地圖屬性已更新：{map.Name}，{map.Width} 乘 {map.Height}。"
                + $"音樂：{AudioText(map.Music)}，腳步聲：{AudioText(map.Footstep)}。"
                + randomText
                + tail + "記得按 Ctrl+S 儲存。");
        }

        /// <summary>M / F 的快速修改：只問一行路徑，留空就等於關掉這個音效。</summary>
        private void EditMedia(bool music)
        {
            MapDef? map = CurrentMap;
            if (map == null)
            {
                return;
            }

            string label = music ? "背景音樂" : "腳步聲";
            string current = (music ? map.Music : map.Footstep) ?? "";
            string? input = TextPromptDialog.Ask(
                this,
                label,
                "輸入路徑（相對於專案根目錄）。留空 = 這張地圖不播放。",
                current);

            if (input == null)
            {
                return;
            }

            string trimmed = input.Trim().Replace('\\', '/');
            string? value = string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;

            if (value != null && !File.Exists(Host.Project.ResolvePath(value)))
            {
                if (!Ui.Confirm(this, $"{label}找不到", $"找不到檔案：\n{value}\n\n仍然要儲存這個路徑嗎？（之後補檔案也可以）"))
                {
                    return;
                }
            }

            if (music)
            {
                map.Music = value;
            }
            else
            {
                map.Footstep = value;
            }

            MarkDirty();
            UpdateInfoBox();
            Host.Announce(value == null
                ? $"{label}已清空，這張地圖不會播放{label}。記得按 Ctrl+S 儲存。"
                : $"{label}已設為 {value}。記得按 Ctrl+S 儲存。");
        }

        private void AnnounceMapInfo()
        {
            MapDef? map = CurrentMap;
            if (map == null)
            {
                Host.Announce("沒有地圖。");
                return;
            }

            string randomText = map.RandomEncounterRate > 0
                ? $"隨機遇敵每步 {map.RandomEncounterRate}% 共 {map.RandomEncounters.Count} 組。"
                : "隨機遇敵已關閉。";
            Host.Announce(
                $"地圖「{map.Name}」，{map.Width} 乘 {map.Height}，起點 X {map.Start.X}，Y {map.Start.Y}。"
                + $"音樂：{AudioText(map.Music)}。腳步聲：{AudioText(map.Footstep)}。"
                + randomText
                + $"牆壁 {map.Walls.Count} 格，地點 {map.Locations.Count} 個，NPC {map.Npcs?.Count ?? 0} 個，事件 {map.Events.Count} 個。");
        }

        private static string AudioText(string? path)
        {
            return string.IsNullOrWhiteSpace(path) ? "無（安靜）" : Path.GetFileName(path);
        }

        private void MarkDirty()
        {
            dirty = true;
            UpdateTitle();
        }

        private List<string> ChapterNames()
        {
            var story = Host.Project.LoadStory(out _);
            return story == null ? new List<string>() : ForgeProject.ChapterNames(story);
        }

        private List<string> MapNames()
        {
            return maps?.Maps.Select(map => map.Name).ToList() ?? new List<string>();
        }
    }
}
