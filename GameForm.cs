using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;

namespace AccessibleGridGame
{
    // 地圖資料模型（對應 map.json）
    public class GameMap
    {
        public string Name { get; set; } = "";
        public int Width { get; set; }
        public int Height { get; set; }
        public MapPoint Start { get; set; } = new MapPoint();
        public List<MapPoint> Walls { get; set; } = new List<MapPoint>();
        public List<MapLocation> Locations { get; set; } = new List<MapLocation>();
        public List<MapEvent> Events { get; set; } = new List<MapEvent>();

        /// <summary>地圖上的 NPC；可觸發劇情章節、支線對話，或無限／一次性挑戰。</summary>
        public List<MapNpc> Npcs { get; set; } = new List<MapNpc>();

        // 每張地圖可指定自己的腳步聲（例如 "sounds/footstep02.ogg"）；
        // 留空表示這張地圖沒有腳步聲，之後想加再補即可。
        public string? Footstep { get; set; }

        // 每張地圖可指定自己的背景音樂；留空表示這張地圖安靜無聲。
        public string? Music { get; set; }

        public int RandomEncounterRate { get; set; } = 0;
        public List<RandomEncounterEntry> RandomEncounters { get; set; } = new List<RandomEncounterEntry>();
    }

    public class MapPoint
    {
        public int X { get; set; }
        public int Y { get; set; }
    }

    public class MapLocation
    {
        public int X { get; set; }
        public int Y { get; set; }
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
    }

    /// <summary>
    /// 地圖 NPC。ActionType 由工坊下拉選擇：
    /// chapter（觸發主線劇情）／dialogue（一般對話）／side_quest（支線任務流程）／
    /// challenge_unlimited（無限挑戰、不給經驗）／challenge_once（挑戰一次、勝利給經驗）。
    /// </summary>
    public class MapNpc
    {
        public int X { get; set; }
        public int Y { get; set; }
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string ActionType { get; set; } = "chapter";
        public string Chapter { get; set; } = "";
        public string DialogueId { get; set; } = "";
        public string EnemyId { get; set; } = "";
        public string Intro { get; set; } = "";
        public string WinMessage { get; set; } = "";
        public string QuestId { get; set; } = "";
        public string MissingItemDialogueId { get; set; } = "";

        public bool IsChallenge => ActionType == "challenge_unlimited" || ActionType == "challenge_once";
        public bool GrantsExperience => ActionType == "challenge_once";

        public string InteractionHint => ActionType switch
        {
            "chapter" => "觸發劇情",
            "dialogue" => "交談",
            "side_quest" => "支線任務互動",
            "challenge_unlimited" => "無限切磋（不計經驗）",
            "challenge_once" => "挑戰一次（勝利可獲經驗）",
            _ => "互動"
        };
    }

    public class RandomEncounterEntry
    {
        public string EnemyId { get; set; } = "";
        public List<string> EnemyIds { get; set; } = new List<string>();
        public int Weight { get; set; } = 1;
        public string EncounterMode { get; set; } = "auto";
        public string EncounterType { get; set; } = "normal";
        public string Intro { get; set; } = "";

        public List<string> GetEnemyIds()
        {
            var result = new List<string>();
            if (EnemyIds != null)
            {
                foreach (string id in EnemyIds)
                {
                    if (!string.IsNullOrWhiteSpace(id))
                        result.Add(id.Trim());
                }
            }
            if (result.Count == 0 && !string.IsNullOrWhiteSpace(EnemyId))
                result.Add(EnemyId.Trim());
            return result;
        }
    }

    public class MapEvent
    {
        public int X { get; set; }
        public int Y { get; set; }
        public string Chapter { get; set; } = "";
        public string Hint { get; set; } = "";

        // 事件可以直接指定傳送目的地（例如凌虛峰入口），不必先播一段劇情；
        // 這種事件每次按 Enter 都能重複使用，不受劇情一次性播放的限制。
        public TeleportRequest? Teleport { get; set; }
        public bool IsTeleport => Teleport != null;

        // 走進這一格就自動觸發，不必按 Enter（例如走進木屋）。
        public bool AutoTrigger { get; set; }

        // 章節播過之後，這個事件改成可按 Enter 傳送（例如木屋外：先播第三段，再允許進屋）。
        public TeleportRequest? PlayedTeleport { get; set; }

        // 單純互動提示（例如床、椅子）。有這個且沒有章節就不會進劇情／傳送。
        public string Message { get; set; } = "";

        // 章節已播過之後的互動提示（例如桌上那把劍已經被拿走）。
        public string PlayedMessage { get; set; } = "";

        // 觸發時的獎勵／解鎖（例如桌上拿劍）。
        public string GiveItem { get; set; } = "";
        public bool UnlockBag { get; set; }
        public bool UnlockEquipment { get; set; }

        /// <summary>事件獎勵解鎖玩家技能（skills.json 的 ID）。</summary>
        public string UnlockSkill { get; set; } = "";

        // 事件觸發時的音效：上山、下山、推門、拿劍都可以各都有自己的聲音。
        // SfxVolume 是倍率（1 為原音量），留空用 1；寫在 map.json 而不是 C# 裡。
        public string Sfx { get; set; } = "";
        public float? SfxVolume { get; set; }

        // === A1 地圖即時戰鬥（參數先行，方便劇情/工坊呼叫）===
        // EnemyId 對應 enemies.json；有值就視為可戰鬥遭遇。
        public string EnemyId { get; set; } = "";
        // 多敵人支援：可同時設定多個敵人。若有 EnemyIds 就優先使用；否則回退 EnemyId（相容舊檔）。
        public List<string> EnemyIds { get; set; } = new List<string>();
        // auto = 進入/觸發即開打；optional = 玩家可選擇（Enter 開打）。
        public string EncounterMode { get; set; } = "";
        // boss/story/normal（boss/story 預設自動開打）
        public string EncounterType { get; set; } = "normal";
        public string EncounterIntro { get; set; } = "";
        public string WinMessage { get; set; } = "";
        public string LoseMessage { get; set; } = "";
        public string WinChapter { get; set; } = "";
        public string WinGiveItem { get; set; } = "";
        public bool WinUnlockBag { get; set; }
        public bool WinUnlockEquipment { get; set; }

        /// <summary>戰鬥勝利解鎖玩家技能（skills.json 的 ID）。</summary>
        public string WinUnlockSkill { get; set; } = "";

        public TeleportRequest? WinTeleport { get; set; }
        public TeleportRequest? LoseTeleport { get; set; }
        public bool RemoveAfterWin { get; set; } = true;

        /// <summary>NPC 無限切磋用：打贏不結算敵人經驗值。</summary>
        public bool SuppressExp { get; set; }

        /// <summary>NPC 一次性挑戰用：勝利後寫入已打敗 NPC 清單的鍵值（一般事件為空）。</summary>
        public string? NpcDefeatKey { get; set; }

        /// <summary>支線任務對戰用：勝利後完成指定支線的戰鬥目標。</summary>
        public string? SideQuestBattleId { get; set; }

        /// <summary>觸發本事件可完成的支線任務目標；對應 quests.json 的支線任務 ID。</summary>
        public string QuestObjectiveQuestId { get; set; } = "";

        public List<string> GetEncounterEnemyIds()
        {
            var result = new List<string>();
            if (EnemyIds != null)
            {
                foreach (string id in EnemyIds)
                {
                    if (!string.IsNullOrWhiteSpace(id))
                    {
                        result.Add(id.Trim());
                    }
                }
            }
            if (result.Count == 0 && !string.IsNullOrWhiteSpace(EnemyId))
            {
                result.Add(EnemyId.Trim());
            }
            return result;
        }

        public bool HasEncounter => GetEncounterEnemyIds().Count > 0;
    }

    /// <summary>
    /// 地圖探索畫面（UserControl）。不再另開視窗，由 MainMenuForm 無縫切換進出。
    /// WASD / 方向鍵移動、C 報座標、Enter/G 觸發劇情、Esc 回主選單。
    /// </summary>
    public class MapView : UserControl
    {
        private GameMap? map;
        private int playerX;
        private int playerY;
        private readonly HashSet<string> wallSet = new HashSet<string>();

        // 自動事件（走進去就觸發）在同一執行期間只播一次，避免來回走動被同一段劇情轟炸。
        private readonly HashSet<string> autoTriggeredChapters = new HashSet<string>();
        private readonly HashSet<string> defeatedEncounters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> defeatedNpcIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // NPC 支線對話：留在地圖畫面逐句播，不切換 UserControl。
        private MapNpc? activeDialogueNpc;
        private DialogueDef? activeDialogue;
        private string activeDialogueId = "";
        private bool activeDialogueIsFallback;
        private int dialogueLineIndex;

        private readonly SoundEffectPlayer footsteps = new SoundEffectPlayer();
        private readonly SoundEffectPlayer eventSfx = new SoundEffectPlayer();
        private readonly SoundEffectPlayer battleSfx = new SoundEffectPlayer();
        // 夥伴招式音效走獨立通道，避免與玩家／敵人出招共用單一緩衝被互相洗掉。
        private readonly SoundEffectPlayer allySfx = new SoundEffectPlayer();
        private readonly Label lblStatus;
        private readonly Label lblHint;
        private readonly System.Windows.Forms.Timer battleTimer;
        private readonly Random rng = new Random();

        // A1 地圖即時戰鬥狀態（就在同一張地圖上打）
        private bool inBattle;
        private MapEvent? activeBattleEvent;
        private readonly List<BattleEnemy> battleEnemies = new List<BattleEnemy>();
        private readonly List<CompanionBattleUnit> battleCompanions = new List<CompanionBattleUnit>();
        private int battlePlayerMaxHp;
        private int battlePlayerHp;
        private int battlePlayerMaxMana;
        private int battlePlayerMana;
        private int battlePlayerAttack;
        private int battlePlayerDefense;
        private bool battleFacingRight = true;
        private int battleGuardMsRemaining;
        private readonly Dictionary<string, DateTime> battlePlayerCooldowns = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        /// <summary>本場地圖戰鬥累計擊敗敵人的經驗值，勝利時一次結算（隨機遭遇與固定遭遇共用）。</summary>
        private int pendingBattleExp;
        private DateTime battleLastMoveAt = DateTime.MinValue;
        private DateTime battleLastStatusSpeakAt = DateTime.MinValue;

        // 載入新地圖時，Focus 引发的補報不會重複講一次
        private bool suppressFocusAnnouncement;

        // 傳送進場参数（由劇情引擎傳入）；若為 null 則用 map.json 的預設起點
        private string? pendingMapName;
        private int? pendingX;
        private int? pendingY;
        private string? pendingAnnouncement;

        // 事件給的獎勵（例如飛劍），等劇情播完回到地圖再一起播報，才不會被台詞蓋掉。
        private string pendingRewardMessage = "";

        /// <summary>由劇情結束結算任務經驗後呼叫，排在抵達播報後面念，不插隊打斷 NVDA。</summary>
        public void QueueRewardMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            pendingRewardMessage = pendingRewardMessage.Length == 0
                ? message.Trim()
                : pendingRewardMessage + " " + message.Trim();
        }

        public event Action? ExitRequested;
        public event Action<string>? StoryRequested;
        public event Action<string, string, bool>? SideStoryRequested;
        public event Action? MenuRequested;


        /// <summary>地圖狀態有變化（移動、傳送、載入）時通知主 Form 自動存檔。</summary>
        public event Action? ProgressChanged;

        public bool HasActiveMap => map != null;
        public string CurrentMapName => map?.Name ?? "";
        public int PlayerX => playerX;
        public int PlayerY => playerY;
        public IReadOnlyCollection<string> DefeatedEncounterKeys => defeatedEncounters;
        public IReadOnlyCollection<string> DefeatedNpcKeys => defeatedNpcIds;

        public void RestoreDefeatedNpcIds(IEnumerable<string>? ids)
        {
            defeatedNpcIds.Clear();
            if (ids == null)
            {
                return;
            }

            foreach (string id in ids)
            {
                if (!string.IsNullOrWhiteSpace(id))
                {
                    defeatedNpcIds.Add(id.Trim());
                }
            }
        }

        public MapView()
        {
            this.BackColor = SystemColors.Control;

            // 純 Label + Prism 語音，不依賴任何 UIA 即時通知
            lblStatus = new Label();
            lblStatus.Location = new Point(30, 30);
            lblStatus.Size = new Size(500, 130);
            lblStatus.Font = new Font("微軟正黑體", 13, FontStyle.Bold);
            lblStatus.TabIndex = 0;
            lblStatus.TabStop = true;
            lblStatus.AccessibleName = "地圖狀態播報";
            lblStatus.AccessibleDescription = "顯示目前位置、移動結果與事件提示";
            lblStatus.GotFocus += LblStatus_GotFocus;

            lblHint = new Label();
            lblHint.Text = "操作提示：W/A/S/D 或方向鍵移動，C 鍵查詢座標，Enter 鍵觸發事件或 NPC 對話，對話中 R 重聽、Esc 離開，G 鍵查詢最近的事件，F1 鍵開啟選單，Esc 鍵返回";
            lblHint.Location = new Point(30, 180);
            lblHint.AutoSize = true;
            lblHint.MaximumSize = new Size(500, 0);
            lblHint.Font = new Font("微軟正黑體", 10);
            lblHint.ForeColor = Color.DimGray;
            lblHint.AccessibleName = "地圖操作提示";
            lblHint.AccessibleDescription = "WASD 或方向鍵移動，C 查詢座標，Enter 觸發事件或 NPC 對話，對話中 R 重聽、Esc 離開，G 查詢最近的事件，F1 開啟選單，Esc 返回";

            this.Controls.Add(lblStatus);
            this.Controls.Add(lblHint);

            battleTimer = new System.Windows.Forms.Timer();
            battleTimer.Interval = 120;
            battleTimer.Tick += (_, _) => TickBattle();
        }

        /// <summary>由主 Form 在切換到本畫面後呼叫。</summary>
        public void Activate()
        {
            // 從 F1 選單回到地圖時，如果還在跟 NPC 對話就接回目前那句，別被位置播報蓋掉。
            if (activeDialogueNpc != null)
            {
                ReplayDialogueLine();
                return;
            }

            // 第一次進入、或有新的傳送指令時才載入地圖；單純回來時保留玩家位置。
            bool reload = map == null || !string.IsNullOrEmpty(pendingMapName);

            // 劇情播完才回來的話，把獎勵訊息排在抵達播報後面一起講。
            string rewardMessage = pendingRewardMessage;
            pendingRewardMessage = "";

            // 先把焦點安頓好並暫停「取得焦點自動補報」，
            // 否則焦點事件會在載入地圖後再喊一次座標，把傳送／抵達的播報直接蓋掉。
            suppressFocusAnnouncement = true;
            lblStatus.Focus();

            if (reload)
            {
                LoadMapAndStart(rewardMessage);
            }

            if (map != null)
            {
                BackgroundMusic.Play(map.Music);
            }
            else
            {
                BackgroundMusic.Stop();
            }

            suppressFocusAnnouncement = false;

            // 從劇情或選單回到同一張地圖：補報一次位置，但不插隊打斷剛剛的訊息。
            if (!reload)
            {
                AnnounceLocation(false, rewardMessage, false);
            }
        }

        // 供外部（劇情播完時）呼叫：指定要進入的地圖、座標與語音提示
        public void EnterMap(string mapName, int x, int y, string announcement)
        {
            ClearDialogue();
            pendingMapName = mapName;
            pendingX = x;
            pendingY = y;
            pendingAnnouncement = announcement;
        }

        /// <summary>開始新遊戲時清掉目前地圖與座標，避免舊進度殘留。</summary>
        public void ResetProgress()
        {
            map = null;
            wallSet.Clear();
            autoTriggeredChapters.Clear();
            defeatedEncounters.Clear();
            defeatedNpcIds.Clear();
            ClearDialogue();
            playerX = 0;
            playerY = 0;
            pendingMapName = null;
            pendingX = null;
            pendingY = null;
            pendingAnnouncement = null;
            BackgroundMusic.Stop();
        }

        public void RestoreDefeatedEncounters(IEnumerable<string> keys)
        {
            defeatedEncounters.Clear();
            if (keys == null)
            {
                return;
            }

            foreach (string key in keys)
            {
                if (!string.IsNullOrWhiteSpace(key))
                {
                    defeatedEncounters.Add(key.Trim());
                }
            }
        }

        /// <summary>更新狀態 Label，並透過單一語音通道播報。</summary>
        private void Say(string text, bool interrupt = true)
        {
            lblStatus.Text = text;
            lblStatus.AccessibleName = text;
            ScreenReader.Speak(text, interrupt);
        }

        private void LblStatus_GotFocus(object? sender, EventArgs e)
        {
            if (suppressFocusAnnouncement)
            {
                return;
            }

            // 回到地圖時補報一次位置，但不插隊打斷剛剛的劇情訊息。
            AnnounceLocation(false, "", false);
        }

        private void LoadMapAndStart(string extraSuffix = "")
        {
            // 若有傳送指令，優先載入指定地圖
            if (!string.IsNullOrEmpty(pendingMapName))
            {
                var target = TeleportEngine.FindMap(pendingMapName);
                if (target == null)
                {
                    Say($"找不到名為「{pendingMapName}」的地圖！");
                    return;
                }

                if (!TeleportEngine.IsValidDestination(target, pendingX ?? target.Start.X, pendingY ?? target.Start.Y))
                {
                    Say($"傳送座標無效：{pendingMapName} ({pendingX},{pendingY})。");
                    return;
                }

                map = target;
                wallSet.Clear();
                foreach (var wall in map.Walls)
                {
                    wallSet.Add($"{wall.X},{wall.Y}");
                }
                playerX = pendingX ?? target.Start.X;
                playerY = pendingY ?? target.Start.Y;
                if (GameSettings.FootstepEnabled)
                {
                    footsteps.Prepare(map.Footstep);
                }

                string announce = string.IsNullOrEmpty(pendingAnnouncement)
                    ? $"你被傳送到了{map.Name}。"
                    : pendingAnnouncement;
                string warning = ValidateMapObjects(target);
                Say(JoinHint($"{announce}目前位置：X {playerX}，Y {playerY}。", ArrivalHint()) + warning + extraSuffix);

                // 傳送已消費掉，之後從劇情回來才不會又被丟回起點
                pendingMapName = null;
                pendingX = null;
                pendingY = null;
                pendingAnnouncement = null;
                ProgressChanged?.Invoke();
                return;
            }

            // 沒有傳送指令：載入 map.json 第一張地圖（常恆劍宗）
            LoadDefaultMap(extraSuffix);
        }

        private void LoadDefaultMap(string extraSuffix = "")
        {
            string jsonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "map.json");
            if (!File.Exists(jsonPath))
            {
                jsonPath = "map.json";
            }

            if (!File.Exists(jsonPath))
            {
                Say("找不到 map.json 地圖檔案！");
                return;
            }

            try
            {
                string jsonContent = File.ReadAllText(jsonPath);
                var collection = JsonSerializer.Deserialize<MapCollection>(jsonContent, TeleportEngine.JsonOptions);

                if (collection == null || collection.Maps.Count == 0)
                {
                    Say("map.json 地圖資料格式不正確！");
                    return;
                }

                map = collection.Maps[0];
                wallSet.Clear();
                foreach (var wall in map.Walls)
                {
                    wallSet.Add($"{wall.X},{wall.Y}");
                }

                playerX = map.Start.X;
                playerY = map.Start.Y;
                if (GameSettings.FootstepEnabled)
                {
                    footsteps.Prepare(map.Footstep);
                }
                AnnounceLocation(true, ValidateMapObjects(map) + extraSuffix, true, true);
                ProgressChanged?.Invoke();
            }
            catch (Exception ex)
            {
                Say($"讀取地圖 JSON 失敗：{ex.Message}");
            }
        }

        /// <summary>由唯一的 Form 統一轉送鍵盤事件。</summary>
        public void HandleKey(KeyEventArgs e)
        {
            // F1 開啟遊戲選單；放在地圖檢查之前，連地圖載入失敗都能查看角色資訊
            if (e.KeyCode == Keys.F1)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (inBattle)
                {
                    Say("戰鬥中無法開啟選單。先解決眼前的敵人，或按 Esc 嘗試脫離（若可逃離）。", true);
                    return;
                }
                MenuRequested?.Invoke();
                return;
            }

            if (map == null)
            {
                return;
            }

            if (inBattle)
            {
                HandleBattleKey(e);
                return;
            }

            // NPC 支線對話進行中：Enter/Space 下一句、R 重聽、Esc 離開，其餘按鍵先鎖住。
            if (activeDialogueNpc != null)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                {
                    AdvanceDialogue();
                }
                else if (e.KeyCode == Keys.R)
                {
                    ReplayDialogueLine();
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    string npcName = activeDialogueNpc.Name;
                    ClearDialogue();
                    Say($"已結束與{npcName}的對話。");
                }
                else if (e.KeyCode == Keys.C || e.KeyCode == Keys.G || e.KeyCode == Keys.F1)
                {
                    if (e.KeyCode == Keys.F1)
                    {
                        MenuRequested?.Invoke();
                    }
                    else
                    {
                        Say("對話中，按 Enter 或空白鍵繼續，R 重聽，Esc 離開。");
                    }
                }
                else
                {
                    Say("對話中，按 Enter 或空白鍵繼續，R 重聽，Esc 離開。");
                }

                return;
            }

            int newX = playerX;
            int newY = playerY;

            switch (e.KeyCode)
            {
                case Keys.W:
                case Keys.Up:
                    newY--;
                    break;
                case Keys.S:
                case Keys.Down:
                    newY++;
                    break;
                case Keys.A:
                case Keys.Left:
                    newX--;
                    break;
                case Keys.D:
                case Keys.Right:
                    newX++;
                    break;
                case Keys.C:
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    AnnounceLocation(false);
                    return;
                case Keys.Enter:
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    EnterStoryFromCurrentEvent();
                    return;
                case Keys.G:
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    TriggerEvent();
                    return;
                case Keys.Escape:
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    ExitRequested?.Invoke();
                    return;
                default:
                    return;
            }

            e.Handled = true;
            e.SuppressKeyPress = true;

            if (newX < 0 || newX >= map.Width || newY < 0 || newY >= map.Height)
            {
                Say("撞到邊界了，走不出去！");
                return;
            }

            if (wallSet.Contains($"{newX},{newY}"))
            {
                Say("前面有障礙物，換個方向吧。");
                return;
            }

            playerX = newX;
            playerY = newY;

            if (GameSettings.FootstepEnabled)
            {
                footsteps.Play(map.Footstep);
            }

            // 先把新座標寫進存檔，再決定要進劇情或播報位置。
            ProgressChanged?.Invoke();

            // 自動事件（例如走進木屋/自動遭遇）優先。
            if (!TryAutoTriggerEvent())
            {
                if (!TryRandomEncounter())
                {
                    AnnounceLocation(true);
                }
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible)
            {
                // 切到劇情/選單時先暫停地圖戰鬥計時器；回來後若仍在戰鬥會由戰鬥流程自行繼續。
                battleTimer?.Stop();
            }
            else if (inBattle && battleEnemies.Count > 0)
            {
                battleTimer?.Start();
            }
        }

        private static string EncounterKey(MapEvent ev)
        {
            string enemyPart = string.Join("|", ev.GetEncounterEnemyIds());
            if (string.IsNullOrWhiteSpace(enemyPart))
            {
                enemyPart = ev.EnemyId ?? "";
            }
            return $"{ev.X},{ev.Y}:{enemyPart}:{ev.Chapter}:{ev.Hint}";
        }

                private sealed class BattleEnemy
        {
            public BattleEnemy(EnemyDef def, int x, int y)
            {
                Def = def;
                X = x;
                Y = y;
            }

            public EnemyDef Def { get; }
            public int X { get; set; }
            public int Y { get; set; }
            public int BindMsRemaining { get; set; }
            public DateTime LastMoveAt { get; set; } = DateTime.MinValue;
            public Dictionary<string, DateTime> Cooldowns { get; } = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        }

private static bool IsAutoEncounter(MapEvent ev)
        {
            string mode = (ev.EncounterMode ?? "").Trim().ToLowerInvariant();
            string type = (ev.EncounterType ?? "").Trim().ToLowerInvariant();
            if (mode == "optional" || mode == "manual")
            {
                return false;
            }

            if (mode == "auto")
            {
                return true;
            }

            // 預設：boss/story 自動，普通怪可選
            return type == "boss" || type == "story";
        }

        private static string GetEncounterDisplayName(MapEvent ev)
        {
            List<string> ids = ev.GetEncounterEnemyIds();
            if (ids.Count == 0)
            {
                return string.IsNullOrWhiteSpace(ev.Hint) ? "敵人" : ev.Hint;
            }

            var names = new List<string>();
            foreach (string id in ids)
            {
                EnemyDef? def = BattleCatalog.FindEnemy(id);
                names.Add(def?.Name ?? id);
            }

            if (names.Count == 1)
            {
                return names[0];
            }

            return $"{names[0]}等{names.Count}名敵人";
        }

        private string BuildBattleStatus()
        {
            BattleEnemy? target = GetNearestBattleEnemy();
            if (!inBattle || target == null)
            {
                return BuildLocationText(false, "", false);
            }

            string guard = battleGuardMsRemaining > 0 ? $"護體中 {battleGuardMsRemaining / 1000.0:0.0} 秒。" : "";
            string bind = target.BindMsRemaining > 0 ? $"目標束縛 {target.BindMsRemaining / 1000.0:0.0} 秒。" : "";
            string countInfo = battleEnemies.Count > 1 ? $"敵人剩餘 {battleEnemies.Count} 個。" : "";
            string allyInfo = battleCompanions.Count > 0 ? $"出戰夥伴 {battleCompanions.Count} 名。" : "";
            return $"戰鬥中。{countInfo}{allyInfo}目標{target.Def.Name} HP {target.Def.Hp}/{Math.Max(1, target.Def.MaxHp)}，距離 {BattleDistance(target)}，敵人在 {BattleDirection(target)}。你 HP {battlePlayerHp}/{battlePlayerMaxHp}，靈力 {battlePlayerMana}/{battlePlayerMaxMana}，位置 {playerX}，{playerY}。{guard}{bind}WASD移動，Space普攻，J技能，C戰況，Esc嘗試脫離。";
        }

        private string BuildLocationText(bool includeDescription, string warning = "", bool includeArrivalHint = false)
        {
            if (map == null)
            {
                return "";
            }

            var location = map.Locations.Find(l => l.X == playerX && l.Y == playerY);
            var npc = FindNpcAt(playerX, playerY);
            string message;
            if (location != null || npc != null)
            {
                string subject = npc != null
                    ? $"{npc.Name}（NPC）" + (location != null ? $"，{location.Name}" : "")
                    : location!.Name;
                message = $"{subject}。目前位置：X {playerX}，Y {playerY}。";
                if (includeDescription)
                {
                    if (npc != null && !string.IsNullOrWhiteSpace(npc.Description))
                    {
                        message += npc.Description;
                    }

                    if (location != null && !string.IsNullOrWhiteSpace(location.Description))
                    {
                        message += location.Description;
                    }
                }
            }
            else
            {
                message = $"目前位置：X {playerX}，Y {playerY}。";
            }

            string suffix = includeArrivalHint ? ArrivalHint() : EventPromptAt(playerX, playerY);
            return JoinHint(message, suffix) + warning;
        }

        private BattleEnemy? GetNearestBattleEnemy()
        {
            BattleEnemy? best = null;
            int bestDist = int.MaxValue;
            foreach (BattleEnemy enemy in battleEnemies)
            {
                int d = Math.Abs(playerX - enemy.X) + Math.Abs(playerY - enemy.Y);
                if (best == null || d < bestDist)
                {
                    best = enemy;
                    bestDist = d;
                }
            }
            return best;
        }

        private BattleEnemy? GetEnemyAt(int x, int y)
        {
            foreach (BattleEnemy enemy in battleEnemies)
            {
                if (enemy.X == x && enemy.Y == y)
                {
                    return enemy;
                }
            }
            return null;
        }

        private bool IsBattleCellOccupied(int x, int y, BattleEnemy? ignore = null)
        {
            foreach (BattleEnemy enemy in battleEnemies)
            {
                if (!ReferenceEquals(enemy, ignore) && enemy.X == x && enemy.Y == y)
                {
                    return true;
                }
            }
            foreach (CompanionBattleUnit companion in battleCompanions)
            {
                if (companion.X == x && companion.Y == y)
                {
                    return true;
                }
            }
            return false;
        }

        private CompanionBattleContext BuildCompanionBattleContext()
        {
            return new CompanionBattleContext
            {
                Width = map?.Width ?? 1,
                Height = map?.Height ?? 1,
                PlayerX = playerX,
                PlayerY = playerY,
                IsWall = (x, y) => wallSet.Contains($"{x},{y}"),
                IsOccupied = (x, y, ignore) =>
                    (x == playerX && y == playerY)
                    || GetEnemyAt(x, y) != null
                    || battleCompanions.Any(c => !ReferenceEquals(c, ignore) && c.X == x && c.Y == y),
                PlaySfx = (sfx, volume) => allySfx.Play(sfx, volume ?? 1f),
                Announce = message => { if (inBattle) Say(message, true); }
            };
        }

        private void StartMapBattle(MapEvent ev)
        {
            if (inBattle)
            {
                return;
            }

            List<string> ids = ev.GetEncounterEnemyIds();
            if (ids.Count == 0)
            {
                Say("這個遭遇沒有設定敵人。");
                return;
            }

            PlayerState p = LoadBattlePlayer();
            battlePlayerMaxHp = Math.Max(1, p.Hp);
            battlePlayerHp = battlePlayerMaxHp;
            battlePlayerMaxMana = Math.Max(0, p.Mana);
            battlePlayerMana = battlePlayerMaxMana;
            battlePlayerAttack = Math.Max(1, p.Attack);
            battlePlayerDefense = Math.Max(0, p.Defense);

            // 飛劍加成：有裝備/持有就給被動加成；主動技能在可用性判定時檢查。
            if (PlayerInventory.HasItem("flying_sword"))
            {
                battlePlayerAttack += 8;
                battlePlayerDefense += 2;
            }

            battleEnemies.Clear();
            pendingBattleExp = 0;
            activeBattleEvent = ev;

            var occupied = new HashSet<string>(StringComparer.Ordinal) { $"{playerX},{playerY}" };
            for (int i = 0; i < ids.Count; i++)
            {
                string enemyId = ids[i];
                EnemyDef? def = BattleCatalog.FindEnemy(enemyId);
                if (def == null)
                {
                    battleEnemies.Clear();
                    activeBattleEvent = null;
                    Say($"找不到敵人資料：{enemyId}。請確認 enemies.json。");
                    return;
                }

                int x;
                int y;
                if (!TryFindBattleSpawn(i, occupied, out x, out y))
                {
                    x = playerX;
                    y = playerY;
                }
                occupied.Add($"{x},{y}");
                battleEnemies.Add(new BattleEnemy(def, x, y));
            }

            battleGuardMsRemaining = 0;
            battleFacingRight = battleEnemies.Count > 0 ? battleEnemies[0].X >= playerX : true;
            battlePlayerCooldowns.Clear();
            battleLastMoveAt = DateTime.MinValue;
            battleLastStatusSpeakAt = DateTime.Now;
            battleCompanions.Clear();
            battleCompanions.AddRange(CompanionBattleAI.SpawnUnits(BuildCompanionBattleContext()));
            inBattle = true;
            battleTimer.Start();

            string intro = string.IsNullOrWhiteSpace(ev.EncounterIntro)
                ? (battleEnemies.Count == 1
                    ? $"遭遇{battleEnemies[0].Def.Name}！戰鬥開始。"
                    : $"遭遇{GetEncounterDisplayName(ev)}，共 {battleEnemies.Count} 名敵人！戰鬥開始。")
                : ev.EncounterIntro;
            if (battleCompanions.Count > 0)
            {
                intro += " " + string.Join("、", battleCompanions.Select(c => c.Def.Name)) + " 一同出戰。";
            }
            Say(intro + " " + BuildBattleStatus(), true);
        }

        private bool TryFindBattleSpawn(int index, HashSet<string> occupied, out int x, out int y)
        {
            int width = map?.Width ?? 1;
            int height = map?.Height ?? 1;
            int baseX = Math.Clamp(playerX + (playerX < width - 2 ? 1 : -1), 0, Math.Max(0, width - 1));
            int baseY = playerY;
            int[] dxs = { 0, 1, -1, 0, 0, 1, 1, -1, -1, 2, -2, 0, 0, 2, 2, -2, -2 };
            int[] dys = { 0, 0, 0, 1, -1, 1, -1, 1, -1, 0, 0, 2, -2, 1, -1, 1, -1 };

            for (int ring = 0; ring < 4; ring++)
            {
                for (int i = 0; i < dxs.Length; i++)
                {
                    int nx = Math.Clamp(baseX + dxs[i] + (index % 2 == 0 ? ring : -ring), 0, Math.Max(0, width - 1));
                    int ny = Math.Clamp(baseY + dys[i] + (index / 2) + (ring % 2 == 0 ? 0 : (i % 2 == 0 ? 1 : -1)), 0, Math.Max(0, height - 1));
                    string key = $"{nx},{ny}";
                    if (occupied.Contains(key)) continue;
                    if (map != null && wallSet.Contains(key)) continue;
                    x = nx;
                    y = ny;
                    return true;
                }
            }

            for (int yy = 0; yy < height; yy++)
            {
                for (int xx = 0; xx < width; xx++)
                {
                    string key = $"{xx},{yy}";
                    if (occupied.Contains(key)) continue;
                    if (wallSet.Contains(key)) continue;
                    x = xx;
                    y = yy;
                    return true;
                }
            }

            x = playerX;
            y = playerY;
            return false;
        }

        private void HandleBattleKey(KeyEventArgs e)
        {
            if (!inBattle || battleEnemies.Count == 0 || map == null)
            {
                return;
            }

            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (IsOptionalEncounter(activeBattleEvent))
                {
                    EndBattleToMap("你暫時脫離戰鬥。", false, false);
                }
                else
                {
                    Say("這場戰鬥無法逃離！", true);
                }
                return;
            }

            if (e.KeyCode == Keys.C)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                Say(BuildBattleStatus(), true);
                return;
            }

            if (e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                UseBattlePlayerSkill("basic_slash");
                return;
            }

            if (IsMoveKey(e.KeyCode))
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                TryBattleMovePlayer(e.KeyCode);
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
                    UseBattlePlayerSkill(skillId);
                }
            }
        }

        private static bool IsOptionalEncounter(MapEvent? ev)
        {
            if (ev == null) return true;
            string mode = (ev.EncounterMode ?? "").Trim().ToLowerInvariant();
            string type = (ev.EncounterType ?? "").Trim().ToLowerInvariant();
            if (type == "boss" || type == "story") return false;
            return mode != "auto";
        }

        private void TryBattleMovePlayer(Keys key)
        {
            if (map == null || battleEnemies.Count == 0) return;
            DateTime now = DateTime.Now;
            if ((now - battleLastMoveAt).TotalMilliseconds < 120) return;

            int dx = 0; int dy = 0;
            switch (key)
            {
                case Keys.W:
                case Keys.Up: dy = -1; break;
                case Keys.S:
                case Keys.Down: dy = 1; break;
                case Keys.A:
                case Keys.Left: dx = -1; battleFacingRight = false; break;
                case Keys.D:
                case Keys.Right: dx = 1; battleFacingRight = true; break;
                default: return;
            }

            int nx = Math.Clamp(playerX + dx, 0, map.Width - 1);
            int ny = Math.Clamp(playerY + dy, 0, map.Height - 1);
            if (wallSet.Contains($"{nx},{ny}"))
            {
                Say("前面有障礙物。", true);
                return;
            }
            BattleEnemy? blocker = GetEnemyAt(nx, ny);
            if (blocker != null)
            {
                Say($"{blocker.Def.Name}擋住去路。", true);
                return;
            }
            CompanionBattleUnit? ally = battleCompanions.Find(c => c.X == nx && c.Y == ny);
            if (ally != null)
            {
                Say($"{ally.Def.Name}擋住去路。", true);
                return;
            }
            if (nx == playerX && ny == playerY)
            {
                Say("已到邊界。", true);
                return;
            }

            playerX = nx;
            playerY = ny;
            battleLastMoveAt = now;

            // 戰鬥走位也用地圖自己的腳步聲，走既有 footsteps 通道，不跟 battleSfx/allySfx 搶。
            if (GameSettings.FootstepEnabled)
            {
                footsteps.Play(map.Footstep);
            }

            ProgressChanged?.Invoke();
            if ((now - battleLastStatusSpeakAt).TotalMilliseconds > 900)
            {
                battleLastStatusSpeakAt = now;
                BattleEnemy? target = GetNearestBattleEnemy();
                string distPart = target == null ? "" : $"距離{target.Def.Name} {BattleDistance(target)}。";
                Say($"位置 {playerX}，{playerY}。{distPart}", false);
            }
            else
            {
                lblStatus.Text = BuildBattleStatus();
                lblStatus.AccessibleName = lblStatus.Text;
            }
        }

        private void TickBattle()
        {
            if (!inBattle || battleEnemies.Count == 0 || map == null)
            {
                battleTimer.Stop();
                return;
            }

            if (battleGuardMsRemaining > 0)
            {
                battleGuardMsRemaining = Math.Max(0, battleGuardMsRemaining - battleTimer.Interval);
            }
            foreach (BattleEnemy enemy in battleEnemies)
            {
                if (enemy.BindMsRemaining > 0)
                {
                    enemy.BindMsRemaining = Math.Max(0, enemy.BindMsRemaining - battleTimer.Interval);
                }
            }
            if (battlePlayerMana < battlePlayerMaxMana && rng.NextDouble() < 0.08)
            {
                battlePlayerMana = Math.Min(battlePlayerMaxMana, battlePlayerMana + 1);
            }

            TickBattleEnemyAI();
            TickCompanionBattleAI();
        }

        /// <summary>所有出戰夥伴各自靠近敵人、各自冷卻出擊；擊敗敵人走原本結算流程。</summary>
        private void TickCompanionBattleAI()
        {
            if (!inBattle || map == null || battleEnemies.Count == 0 || battleCompanions.Count == 0)
            {
                return;
            }

            var pairs = new List<(BattleEnemy Enemy, CompanionEnemyView View)>();
            foreach (BattleEnemy enemy in battleEnemies)
            {
                BattleEnemy captured = enemy;
                pairs.Add((captured, new CompanionEnemyView(
                    captured.Def.Name,
                    captured.X,
                    captured.Y,
                    captured.Def.Defense,
                    captured.Def.Hp,
                    damage =>
                    {
                        if (!inBattle || !battleEnemies.Contains(captured)) return;
                        captured.Def.Hp = Math.Max(0, captured.Def.Hp - damage);
                        CheckBattleEnemyDefeat(captured);
                    })));
            }

            CompanionBattleAI.Tick(battleCompanions, pairs.Select(p => p.View).ToList(), BuildCompanionBattleContext());

            // 敵人位置由投影同步回真實物件，讓玩家 C 鍵戰況與技能距離保持一致。
            foreach ((BattleEnemy enemy, CompanionEnemyView view) in pairs)
            {
                if (!inBattle || !battleEnemies.Contains(enemy)) continue;
                enemy.X = view.X;
                enemy.Y = view.Y;
            }
        }

        private void TickBattleEnemyAI()
        {
            if (!inBattle || map == null || battleEnemies.Count == 0)
            {
                return;
            }

            // 用快照避免迭代中移除造成問題（擊敗敵人會改清單）。
            var snapshot = battleEnemies.ToList();
            foreach (BattleEnemy enemy in snapshot)
            {
                if (!inBattle) return;
                if (!battleEnemies.Contains(enemy)) continue;
                if (enemy.BindMsRemaining > 0) continue;

                int dist = BattleDistance(enemy);
                EnemySkillDef? skill = PickBattleEnemySkill(enemy, dist);
                if (skill != null)
                {
                    UseBattleEnemySkill(enemy, skill);
                    if (!inBattle) return;
                    continue;
                }

                DateTime now = DateTime.Now;
                int moveDelay = Math.Max(220, 520 - (Math.Max(1, enemy.Def.Speed) * 40));
                if ((now - enemy.LastMoveAt).TotalMilliseconds < moveDelay)
                {
                    continue;
                }

                int dx = playerX - enemy.X;
                int dy = playerY - enemy.Y;
                int stepX = 0;
                int stepY = 0;
                if (dist > 1)
                {
                    if (Math.Abs(dx) >= Math.Abs(dy) && dx != 0) stepX = Math.Sign(dx);
                    else if (dy != 0) stepY = Math.Sign(dy);
                }

                int nx = enemy.X + stepX;
                int ny = enemy.Y + stepY;
                if (nx == enemy.X && ny == enemy.Y) continue;
                if (nx < 0 || nx >= map.Width || ny < 0 || ny >= map.Height) continue;
                if (wallSet.Contains($"{nx},{ny}")) continue;
                if (nx == playerX && ny == playerY) continue;
                if (IsBattleCellOccupied(nx, ny, enemy)) continue;

                enemy.X = nx;
                enemy.Y = ny;
                enemy.LastMoveAt = now;
                if (dist <= 2 && (DateTime.Now - battleLastStatusSpeakAt).TotalMilliseconds > 1800)
                {
                    battleLastStatusSpeakAt = DateTime.Now;
                    Say($"{enemy.Def.Name}逼近，距離 {BattleDistance(enemy)}，{BattleDirection(enemy)}。", true);
                }
            }
        }

        private EnemySkillDef? PickBattleEnemySkill(BattleEnemy enemy, int dist)
        {
            EnemySkillDef? best = null;
            foreach (EnemySkillDef skill in enemy.Def.Skills)
            {
                if (dist <= Math.Max(1, skill.Range) && IsBattleEnemySkillReady(enemy, skill))
                {
                    if (best == null || skill.Damage > best.Damage) best = skill;
                }
            }
            return best;
        }

        private bool IsBattleEnemySkillReady(BattleEnemy enemy, EnemySkillDef skill)
        {
            string key = enemy.Def.Id + ":" + skill.Id;
            if (!enemy.Cooldowns.TryGetValue(key, out DateTime next)) return true;
            return DateTime.Now >= next;
        }

        private void UseBattleEnemySkill(BattleEnemy enemy, EnemySkillDef skill)
        {
            string key = enemy.Def.Id + ":" + skill.Id;
            enemy.Cooldowns[key] = DateTime.Now.AddMilliseconds(Math.Max(300, skill.CooldownMs));
            battleSfx.Play(skill.Sfx, skill.SfxVolume ?? 1f);
            int dist = BattleDistance(enemy);
            if (dist > Math.Max(1, skill.Range))
            {
                Say($"{enemy.Def.Name}使出{skill.Name}，但沒有打中。", true);
                return;
            }

            int defense = battlePlayerDefense + (battleGuardMsRemaining > 0 ? 8 : 0);
            int damage = CalcBattleDamage(skill.Damage, defense);
            battlePlayerHp = Math.Max(0, battlePlayerHp - damage);
            string prefix = string.IsNullOrWhiteSpace(skill.Message) ? $"{enemy.Def.Name}使出{skill.Name}！" : skill.Message;
            Say($"{prefix} 你受到 {damage} 點傷害，剩餘 HP {battlePlayerHp}。", true);
            if (battlePlayerHp <= 0)
            {
                HandleBattleLose(enemy);
            }
        }

        private void UseBattlePlayerSkill(string skillId)
        {
            if (!inBattle || battleEnemies.Count == 0) return;
            SkillDef? skill = BattleCatalog.FindSkill(skillId);
            if (skill == null)
            {
                Say($"找不到技能資料：{skillId}。", true);
                return;
            }

            // 地圖戰鬥要檢查技能解鎖狀態；純戰鬥模式（BattleView）依舊全技能解鎖。
            if (!PlayerSkills.IsUsable(skill))
            {
                Say(PlayerSkills.LockedReason(skill), true);
                return;
            }

            DateTime now = DateTime.Now;
            string cdKey = "player:" + skill.Id;
            if (battlePlayerCooldowns.TryGetValue(cdKey, out DateTime next) && now < next)
            {
                Say($"{skill.Name}冷卻中，還有 {(next - now).TotalSeconds:0.0} 秒。", true);
                return;
            }
            if (battlePlayerMana < skill.ManaCost)
            {
                Say($"靈力不足，{skill.Name}需要 {skill.ManaCost}，目前 {battlePlayerMana}。", true);
                return;
            }

            battlePlayerMana -= Math.Max(0, skill.ManaCost);
            battlePlayerCooldowns[cdKey] = now.AddMilliseconds(Math.Max(200, skill.CooldownMs));
            battleSfx.Play(skill.Sfx, skill.SfxVolume ?? 1f);

            switch (skill.Effect)
            {
                case "dash":
                    DoBattleDash(skill);
                    return;
                case "guard":
                    battleGuardMsRemaining = Math.Max(1000, skill.GuardMs);
                    Say($"{skill.Name}展開。防禦提升 {skill.DefenseBonus}，持續 {battleGuardMsRemaining / 1000.0:0.0} 秒。", true);
                    return;
                case "bind":
                    DoBattleBind(skill);
                    return;
                default:
                    DoBattleDamage(skill);
                    return;
            }
        }

        private void DoBattleDash(SkillDef skill)
        {
            if (map == null) return;
            int dx = battleFacingRight ? 1 : -1;
            int moved = 0;
            for (int i = 0; i < Math.Max(1, skill.Range); i++)
            {
                int nx = playerX + dx;
                int ny = playerY;
                if (nx < 0 || nx >= map.Width || ny < 0 || ny >= map.Height) break;
                if (wallSet.Contains($"{nx},{ny}")) break;
                if (GetEnemyAt(nx, ny) != null) break;
                if (battleCompanions.Any(c => c.X == nx && c.Y == ny)) break;
                playerX = nx;
                playerY = ny;
                moved++;
            }
            ProgressChanged?.Invoke();
            Say($"{skill.Name}。位移 {moved} 格。{BuildBattleStatus()}", true);
        }

        private void DoBattleBind(SkillDef skill)
        {
            BattleEnemy? target = GetNearestBattleEnemy();
            if (target == null) return;
            int dist = BattleDistance(target);
            if (dist > Math.Max(1, skill.Range))
            {
                Say($"{skill.Name}失手，距離太遠。最近的是{target.Def.Name}，距離 {dist}。", true);
                return;
            }
            int damage = Math.Max(1, (int)Math.Round(battlePlayerAttack * skill.DamageMultiplier) + skill.FlatDamage - Math.Max(0, target.Def.Defense / 3));
            target.Def.Hp = Math.Max(0, target.Def.Hp - damage);
            target.BindMsRemaining = Math.Max(800, skill.BindMs);
            Say($"{skill.Name}命中！{target.Def.Name}受 {damage} 傷並被束縛 {target.BindMsRemaining / 1000.0:0.0} 秒，剩餘 HP {target.Def.Hp}。", true);
            CheckBattleEnemyDefeat(target);
        }

        private void DoBattleDamage(SkillDef skill)
        {
            if (battleEnemies.Count == 0) return;
            int range = Math.Max(1, skill.Range);
            var targets = new List<BattleEnemy>();
            foreach (BattleEnemy enemy in battleEnemies)
            {
                int dist = BattleDistance(enemy);
                bool canHit = skill.Type switch
                {
                    "line" => IsBattleInLine(enemy.X, enemy.Y, range),
                    "melee" => dist <= 1,
                    _ => dist <= range
                };
                if (canHit)
                {
                    targets.Add(enemy);
                }
            }

            if (targets.Count == 0)
            {
                BattleEnemy? nearest = GetNearestBattleEnemy();
                if (nearest == null) return;
                Say($"{skill.Name}落空。距離最近的是{nearest.Def.Name}，距離 {BattleDistance(nearest)}，{BattleDirection(nearest)}。", true);
                return;
            }

            // 自動選最近的目標（無障礙負擔低）；若同距離就取第一個。
            targets.Sort((a, b) => BattleDistance(a).CompareTo(BattleDistance(b)));
            BattleEnemy target = targets[0];

            int baseDamage = (int)Math.Round(battlePlayerAttack * skill.DamageMultiplier) + skill.FlatDamage;
            if (string.Equals(skill.Id, "basic_slash", StringComparison.OrdinalIgnoreCase) && PlayerInventory.HasItem("flying_sword"))
            {
                baseDamage += 4;
            }
            int damage = CalcBattleDamage(baseDamage, target.Def.Defense);
            target.Def.Hp = Math.Max(0, target.Def.Hp - damage);
            string extra = string.Equals(skill.Id, "flying_sword", StringComparison.OrdinalIgnoreCase) ? " 飛劍穿空！" : "";
            Say($"{skill.Name}命中。{target.Def.Name}受到 {damage} 點傷害。{extra}{target.Def.Name}剩餘 HP {target.Def.Hp}。", true);
            CheckBattleEnemyDefeat(target);
        }

        private void CheckBattleEnemyDefeat(BattleEnemy target)
        {
            if (target.Def.Hp > 0)
            {
                return;
            }

            string defeatedName = target.Def.Name;
            int exp = Math.Max(0, target.Def.Exp);
            pendingBattleExp = (int)Math.Min((long)int.MaxValue, pendingBattleExp + exp);
            battleEnemies.Remove(target);
            if (battleEnemies.Count <= 0)
            {
                HandleBattleWin(defeatedName);
                return;
            }

            BattleEnemy? next = GetNearestBattleEnemy();
            string nextPart = next == null
                ? ""
                : $"下一個目標是{next.Def.Name}，距離 {BattleDistance(next)}，{BattleDirection(next)}。";
            string expPart = exp > 0 ? $"獲得 {exp} 點經驗。" : "";
            Say($"{defeatedName}倒下了。{expPart}還剩 {battleEnemies.Count} 個敵人。{nextPart}", true);
        }

        private void HandleBattleWin(string? lastEnemyName = null)
        {
            if (activeBattleEvent == null)
            {
                pendingBattleExp = 0;
                EndBattleToMap("戰鬥結束。", false, false);
                return;
            }

            MapEvent ev = activeBattleEvent;
            if (ev.RemoveAfterWin)
            {
                defeatedEncounters.Add(EncounterKey(ev));
                ProgressChanged?.Invoke();
            }

            if (!string.IsNullOrWhiteSpace(ev.NpcDefeatKey))
            {
                defeatedNpcIds.Add(ev.NpcDefeatKey.Trim());
                ProgressChanged?.Invoke();
            }

            if (!string.IsNullOrWhiteSpace(ev.SideQuestBattleId))
            {
                SideQuestProgress.CompleteObjective(ev.SideQuestBattleId);
                ProgressChanged?.Invoke();
            }

            // 戰鬥型目標事件：勝利當下就記錄支線目標（item_return 用勝利獎勵給物品時靠這條路）。
            string objectiveHint = TryCompleteQuestObjective(ev.QuestObjectiveQuestId, out string battleObjectiveHint)
                ? battleObjectiveHint
                : "";

            string name = !string.IsNullOrWhiteSpace(lastEnemyName) ? lastEnemyName : GetEncounterDisplayName(ev);
            string msg = string.IsNullOrWhiteSpace(ev.WinMessage) ? $"你擊敗了{name}。" : ev.WinMessage;
            int gainedExp = pendingBattleExp;
            pendingBattleExp = 0;
            if (ev.SuppressExp)
            {
                // NPC 無限切磋：可以反覆打，但完全不結算經驗。
                msg += " 切磋不計經驗。";
            }
            else if (gainedExp > 0)
            {
                // 隨機遭遇、固定遭遇與 NPC 一次性挑戰都走這裡；純戰鬥模式不進 GameForm，所以不會拿到經驗。
                PlayerProgress.AddExperience(gainedExp, out int levelsGained);
                msg += $" 獲得 {gainedExp} 點經驗。";
                if (levelsGained > 0)
                {
                    PlayerState p = PlayerProgress.CurrentState();
                    msg += $" 升級了！現在 {p.Level} 等，HP {p.Hp}，靈力 {p.Mana}，攻擊 {p.Attack}，防禦 {p.Defense}。";
                }
                ProgressChanged?.Invoke();
            }
            ApplyBattleReward(ev, ref msg);
            if (objectiveHint.Length > 0)
            {
                msg += " " + objectiveHint;
            }
            EndBattleToMap(msg, true, false);

            // 勝利後可接劇情或傳送（先播勝利訊息，再由現有流程接手）
            if (!string.IsNullOrWhiteSpace(ev.WinChapter) && !StoryView.HasPlayedChapter(ev.WinChapter))
            {
                StoryRequested?.Invoke(ev.WinChapter);
                return;
            }
            if (ev.WinTeleport != null && !string.IsNullOrWhiteSpace(ev.WinTeleport.Map))
            {
                EnterMap(ev.WinTeleport.Map, ev.WinTeleport.X, ev.WinTeleport.Y, ev.WinTeleport.Announcement);
                Activate();
            }
        }

        private void HandleBattleLose(BattleEnemy? attacker)
        {
            if (activeBattleEvent == null)
            {
                EndBattleToMap("你敗下陣來。", false, true);
                return;
            }

            MapEvent ev = activeBattleEvent;
            string enemyName = attacker?.Def.Name ?? GetEncounterDisplayName(ev);
            string msg = string.IsNullOrWhiteSpace(ev.LoseMessage) ? $"你被{enemyName}擊敗了。" : ev.LoseMessage;

            if (ev.LoseTeleport != null && !string.IsNullOrWhiteSpace(ev.LoseTeleport.Map))
            {
                EndBattleToMap(msg, false, true);
                EnterMap(ev.LoseTeleport.Map, ev.LoseTeleport.X, ev.LoseTeleport.Y, ev.LoseTeleport.Announcement);
                Activate();
                return;
            }

            // MVP 失敗回到地圖起點並回滿（避免卡死）
            battleTimer.Stop();
            inBattle = false;
            activeBattleEvent = null;
            battleEnemies.Clear();
            battleCompanions.Clear();
            pendingBattleExp = 0;
            battleGuardMsRemaining = 0;
            battlePlayerCooldowns.Clear();

            if (map != null)
            {
                playerX = map.Start.X;
                playerY = map.Start.Y;
                ProgressChanged?.Invoke();
            }

            Say(msg + " 你勉強退回安全地點，氣息恢復了一些。" + " " + BuildLocationText(false, "", false), true);
        }

        private void ApplyBattleReward(MapEvent ev, ref string msg)
        {
            List<string> parts = new List<string>();
            if (ev.WinUnlockBag && !PlayerInventory.BagUnlocked)
            {
                PlayerInventory.UnlockBag();
                parts.Add("已解鎖背包");
            }
            if (ev.WinUnlockEquipment && !PlayerInventory.EquipmentUnlocked)
            {
                PlayerInventory.UnlockEquipment();
                parts.Add("已解鎖裝備");
            }
            if (!string.IsNullOrWhiteSpace(ev.WinGiveItem))
            {
                ItemDef? def = PlayerInventory.GetDefinition(ev.WinGiveItem);
                if (def != null && PlayerInventory.AddItem(def))
                {
                    parts.Add($"獲得{def.Name}");
                }
            }
            if (PlayerSkills.Unlock(ev.WinUnlockSkill))
            {
                parts.Add($"領悟了{FriendlySkillName(ev.WinUnlockSkill)}");
            }
            if (parts.Count > 0)
            {
                msg += " " + string.Join("，", parts) + "。";
                ProgressChanged?.Invoke();
            }
        }

        private void EndBattleToMap(string message, bool won, bool lost)
        {
            battleTimer.Stop();
            inBattle = false;
            activeBattleEvent = null;
            battleEnemies.Clear();
            battleCompanions.Clear();
            battleGuardMsRemaining = 0;
            battlePlayerCooldowns.Clear();

            // 簡單處理：戰敗回起點時補滿（上面也會補），勝利保留當前血量/靈力感覺不在本次MVP範圍，先回滿避免破關卡死。
            if (lost && map != null)
            {
                // 由 HandleBattleLose 進一步處理位置
            }
            else if (won)
            {
                // 小獎勵：勝利後回一點靈力
                battlePlayerMana = Math.Min(battlePlayerMaxMana, battlePlayerMana + 10);
            }

            string tail = " " + BuildLocationText(false, "", false);
            Say(message + tail, true);
        }

        private int BattleDistance(BattleEnemy enemy)
        {
            return Math.Abs(playerX - enemy.X) + Math.Abs(playerY - enemy.Y);
        }

        private string BattleDirection(BattleEnemy enemy)
        {
            int dx = enemy.X - playerX;
            int dy = enemy.Y - playerY;
            string h = dx > 0 ? "東" : dx < 0 ? "西" : "";
            string v = dy > 0 ? "南" : dy < 0 ? "北" : "";
            string dir = h + v;
            return string.IsNullOrEmpty(dir) ? "同格" : dir + "方";
        }

        private bool IsBattleInLine(int tx, int ty, int range)
        {
            if (tx == playerX && ty != playerY) return Math.Abs(ty - playerY) <= range;
            if (ty == playerY && tx != playerX) return Math.Abs(tx - playerX) <= range;
            return false;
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

        private static int CalcBattleDamage(int attack, int defense)
        {
            int dmg = attack - (defense / 2);
            return Math.Max(1, dmg);
        }

        private static PlayerState LoadBattlePlayer()
        {
            return PlayerProgress.CurrentState();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                battleTimer?.Stop();
                battleTimer?.Dispose();
                footsteps.Dispose();
                eventSfx.Dispose();
                battleSfx.Dispose();
                allySfx.Dispose();
            }

            base.Dispose(disposing);
        }

        // 防呆檢查：地點／事件不可以踩在牆上，否則玩家永遠走不到
        private string ValidateMapObjects(GameMap target)
        {
            var problems = new List<string>();

            foreach (var loc in target.Locations)
            {
                if (wallSet.Contains($"{loc.X},{loc.Y}"))
                {
                    problems.Add($"地點「{loc.Name}」");
                }
            }

            foreach (var ev in target.Events)
            {
                if (wallSet.Contains($"{ev.X},{ev.Y}"))
                {
                    problems.Add($"事件（{ev.X},{ev.Y} → {ev.Chapter}）");
                }
            }

            foreach (var npc in target.Npcs)
            {
                if (wallSet.Contains($"{npc.X},{npc.Y}"))
                {
                    problems.Add($"NPC「{npc.Name}」");
                }
            }

            return problems.Count == 0
                ? ""
                : $"⚠ 警告：地圖「{target.Name}」有物件位於牆壁上，玩家無法抵達：{string.Join("、", problems)}。";
        }

        private void AnnounceLocation(bool includeDescription, string warning = "", bool interrupt = true, bool includeArrivalHint = false)
        {
            if (map == null)
            {
                return;
            }

            var location = map.Locations.Find(l => l.X == playerX && l.Y == playerY);
            var npc = FindNpcAt(playerX, playerY);
            string message;

            if (location != null || npc != null)
            {
                string subject = npc != null
                    ? $"{npc.Name}（NPC）" + (location != null ? $"，{location.Name}" : "")
                    : location!.Name;
                message = $"{subject}。目前位置：X {playerX}，Y {playerY}。";
                if (includeDescription)
                {
                    if (npc != null && !string.IsNullOrWhiteSpace(npc.Description))
                    {
                        message += npc.Description;
                    }

                    if (location != null && !string.IsNullOrWhiteSpace(location.Description))
                    {
                        message += location.Description;
                    }
                }
            }
            else
            {
                message = $"目前位置：X {playerX}，Y {playerY}。";
            }

            // 站在事件格上就補一句「按 Enter」；剛進地圖時再加報最近目標的方向與格數。
            string suffix = includeArrivalHint ? ArrivalHint() : EventPromptAt(playerX, playerY);
            Say(JoinHint(message, suffix) + warning, interrupt);
        }

        /// <summary>句子裡已經講過「按 Enter」就不再重複提示，免得同一件事聽兩次。</summary>
        private static string JoinHint(string message, string hint)
        {
            if (string.IsNullOrEmpty(hint) || message.Contains("Enter", StringComparison.Ordinal))
            {
                return message;
            }

            return message + hint;
        }

        /// <summary>找出指定座標上的事件；沒有就回傳 null。</summary>
        private MapEvent? FindEventAt(int x, int y)
        {
            return map?.Events.Find(ev => ev.X == x && ev.Y == y);
        }

        /// <summary>找出指定座標上的 NPC；沒有就回傳 null。</summary>
        private MapNpc? FindNpcAt(int x, int y)
        {
            return map?.Npcs.Find(npc => npc.X == x && npc.Y == y);
        }

        private static string NpcDefeatKey(string? mapName, MapNpc npc)
        {
            return $"{mapName}:{npc.Name}:{npc.X},{npc.Y}";
        }

        private bool MarkSideQuestEventObjective(MapEvent mapEvent, out string hintMessage)
        {
            hintMessage = "";
            if (string.IsNullOrWhiteSpace(mapEvent.QuestObjectiveQuestId))
            {
                return false;
            }

            return TryCompleteQuestObjective(mapEvent.QuestObjectiveQuestId, out hintMessage);
        }

        /// <summary>
        /// 完成指定支線的事件目標（event_return／item_return 共用）。
        /// 地圖事件與戰鬥勝利都走這裡，規則一致：任務已接取且目標未完成才記錄。
        /// </summary>
        private bool TryCompleteQuestObjective(string questId, out string hintMessage)
        {
            hintMessage = "";
            if (string.IsNullOrWhiteSpace(questId))
            {
                return false;
            }

            QuestDef? quest = QuestCatalog.Load().Side.Find(q =>
                string.Equals(q.Id, questId, StringComparison.OrdinalIgnoreCase));
            if (quest == null
                || (!string.Equals(quest.SideQuestType, "event_return", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(quest.SideQuestType, "item_return", StringComparison.OrdinalIgnoreCase))
                || !SideQuestProgress.IsStarted(quest.Id)
                || SideQuestProgress.IsObjectiveComplete(quest.Id))
            {
                return false;
            }

            SideQuestProgress.CompleteObjective(quest.Id);
            ProgressChanged?.Invoke();
            hintMessage = $"已完成支線任務「{quest.Title}」的一項目標。回去找 NPC 交談。";
            return true;
        }

        private static bool IsQuestObjectiveOnlyEvent(MapEvent mapEvent)
        {
            return !string.IsNullOrWhiteSpace(mapEvent.QuestObjectiveQuestId)
                && string.IsNullOrWhiteSpace(mapEvent.Chapter)
                && string.IsNullOrWhiteSpace(mapEvent.Message)
                && string.IsNullOrWhiteSpace(mapEvent.PlayedMessage)
                && mapEvent.Teleport == null
                && mapEvent.PlayedTeleport == null
                && !mapEvent.HasEncounter
                && string.IsNullOrWhiteSpace(mapEvent.GiveItem)
                && !mapEvent.UnlockBag
                && !mapEvent.UnlockEquipment
                && string.IsNullOrWhiteSpace(mapEvent.UnlockSkill);
        }

        /// <summary>站在事件或 NPC 格時的操作提示；兩者都沒有就回傳空字串。</summary>
        private string EventPromptAt(int x, int y)
        {
            var mapEvent = FindEventAt(x, y);
            if (mapEvent == null)
            {
                return NpcPromptAt(x, y);
            }

            // A1 地圖遭遇：未擊敗時提示戰鬥。
            if (mapEvent.HasEncounter && !defeatedEncounters.Contains(EncounterKey(mapEvent)))
            {
                string enemyName = GetEncounterDisplayName(mapEvent);
                if (IsAutoEncounter(mapEvent))
                {
                    return $"前方有{enemyName}，踏入此格會自動開戰。";
                }

                return $"這裡有{enemyName}，按 Enter 開始戰鬥。";
            }

            // 單純互動（床／椅子）也用 Enter。
            if (IsMessageOnly(mapEvent))
            {
                return "這裡可以互動，按 Enter 查看。";
            }

            // 自動事件：播過之後若可進屋（例如木屋），就提示 Enter；其餘不提示。
            if (mapEvent.AutoTrigger)
            {
                if (HasPlayedChapter(mapEvent) && mapEvent.PlayedTeleport != null)
                {
                    return $"這裡有事件，按 Enter 進入{mapEvent.PlayedTeleport.Map}。";
                }

                if (!HasPlayedChapter(mapEvent) && IsChapterLocked(mapEvent, out string? lockedBy))
                {
                    return $"這裡有事件，但要先完成「{lockedBy}」才會輪到這段劇情。";
                }

                if (!HasPlayedChapter(mapEvent))
                {
                    return "這裡有事件，走進這一格會自動開始劇情。";
                }

                return "";
            }

            if (mapEvent.Teleport != null)
            {
                return $"這裡有事件，按 Enter 前往{mapEvent.Teleport.Map}。";
            }

            if (!string.IsNullOrWhiteSpace(mapEvent.Chapter))
            {
                if (HasPlayedChapter(mapEvent))
                {
                    return string.IsNullOrWhiteSpace(mapEvent.PlayedMessage)
                        ? ""
                        : "這裡可以互動，按 Enter 查看。";
                }

                if (IsChapterLocked(mapEvent, out string? chapterBlock))
                {
                    return $"這裡有事件，要先完成「{chapterBlock}」才會輪到這段劇情。";
                }

                return "這裡有事件，按 Enter 開始劇情。";
            }

            return "";
        }

        /// <summary>腳下 NPC 的 Enter 提示；一次性挑戰打敗過就不再提示可打。</summary>
        private string NpcPromptAt(int x, int y)
        {
            MapNpc? npc = FindNpcAt(x, y);
            if (npc == null)
            {
                return "";
            }

            if (npc.ActionType == "challenge_once" && defeatedNpcIds.Contains(NpcDefeatKey(map?.Name, npc)))
            {
                return "";
            }

            return $"這裡有{npc.Name}，按 Enter {npc.InteractionHint}。";
        }

        /// <summary>只有互動文字、沒有章節也沒有傳送的事件（例如床、椅子）。</summary>
        private static bool IsMessageOnly(MapEvent mapEvent)
        {
            return !string.IsNullOrWhiteSpace(mapEvent.Message)
                && string.IsNullOrWhiteSpace(mapEvent.Chapter)
                && mapEvent.Teleport == null;
        }

        /// <summary>剛抵達一張地圖時的導引：站在事件上就講操作方式，否則報最近目標。</summary>
        private string ArrivalHint()
        {
            string prompt = EventPromptAt(playerX, playerY);
            return string.IsNullOrEmpty(prompt) ? NearestTargetHint() : prompt;
        }

        /// <summary>
        /// 播報最近的事件（整張圖都沒有事件時才退而報景點）。
        /// 距離採曼哈頓距離，因為玩家只能上下左右走，這個數字就是實際需要走的步數。
        /// </summary>
        private string NearestTargetHint()
        {
            if (map == null)
            {
                return "";
            }

            var targets = map.Events.Select(ev => (
                    ev.X,
                    ev.Y,
                    string.IsNullOrWhiteSpace(ev.Hint) ? "事件" : ev.Hint))
                .Concat(map.Npcs.Select(npc => (npc.X, npc.Y, npc.Name)));

            string hint = DescribeNearest(targets);

            if (string.IsNullOrEmpty(hint))
            {
                hint = DescribeNearest(map.Locations.Select(loc => (loc.X, loc.Y, loc.Name)));
            }

            return hint;
        }

        private string DescribeNearest(IEnumerable<(int X, int Y, string Name)> targets)
        {
            int bestDistance = int.MaxValue;
            string bestText = "";

            foreach (var target in targets)
            {
                int dx = target.X - playerX;
                int dy = target.Y - playerY;
                int distance = Math.Abs(dx) + Math.Abs(dy);

                // 距離 0 代表就在腳下，交給 EventPromptAt 處理，不用再報方位。
                if (distance == 0 || distance >= bestDistance)
                {
                    continue;
                }

                bestDistance = distance;
                string direction = DescribeDirection(dx, dy);
                string where = (dx == 0 || dy == 0)
                    ? $"在{direction}方 {distance} 格"
                    : $"在{direction}，距離 {distance} 格";

                bestText = $"最近的『{target.Name}』{where}。";
            }

            return bestText;
        }

        /// <summary>Y 軸往下遞增，所以 dy 為負是北方；東西合併成東北、東南、西北、西南。</summary>
        private static string DescribeDirection(int dx, int dy)
        {
            string horizontal = dx > 0 ? "東" : dx < 0 ? "西" : "";
            string vertical = dy > 0 ? "南" : dy < 0 ? "北" : "";
            return horizontal + vertical;
        }

        /// <summary>
        /// 事件音效只在实际發生動作時播：上山、下山、進門、開劇情各一次。
        /// 音效不叫 NVDA 閉嘴，所以會跟著播報一起響；檔案不存在就安靜跳過。
        /// </summary>
        private void PlayEventSfx(MapEvent mapEvent)
        {
            if (string.IsNullOrWhiteSpace(mapEvent.Sfx))
            {
                return;
            }

            float volume = mapEvent.SfxVolume ?? 1f;
            if (float.IsNaN(volume))
            {
                volume = 1f;
            }

            eventSfx.Play(mapEvent.Sfx, Math.Clamp(volume, 0f, 5f));
        }

        /// <summary>
        /// 走進自動事件格（例如木屋）就直接觸發，不必按 Enter。
        /// 同一章節在一次執行期間只自動觸發一次，避免在格子裡來回走動被同一段劇情轟炸。
        /// </summary>
        private bool TryAutoTriggerEvent()
        {
            var mapEvent = FindEventAt(playerX, playerY);
            if (mapEvent == null)
            {
                return false;
            }

            if (mapEvent.AutoTrigger && IsQuestObjectiveOnlyEvent(mapEvent))
            {
                bool objectiveCompleted = MarkSideQuestEventObjective(mapEvent, out string hint);
                PlayEventSfx(mapEvent);
                if (objectiveCompleted)
                {
                    Say(hint, false);
                }
                else
                {
                    Say("這個支線事件目前沒有可推進的已接取任務。");
                }
                return true;
            }

            // A1：劇情/boss 或 auto 遭遇，走到格子就直接開打（同地圖即時戰鬥）。
            if (mapEvent.HasEncounter && !defeatedEncounters.Contains(EncounterKey(mapEvent)) && IsAutoEncounter(mapEvent))
            {
                StartMapBattle(mapEvent);
                return true;
            }

            if (!mapEvent.AutoTrigger)
            {
                return false;
            }

            if (mapEvent.Teleport != null)
            {
                if (string.IsNullOrWhiteSpace(mapEvent.Teleport.Map))
                {
                    return false;
                }

                if (MarkSideQuestEventObjective(mapEvent, out string teleportHint))
                {
                    // 抵達播報會蓋掉即時語音，改排進待播訊息，落地後一起念。
                    QueueRewardMessage(teleportHint);
                }
                PlayEventSfx(mapEvent);
                EnterMap(mapEvent.Teleport.Map, mapEvent.Teleport.X, mapEvent.Teleport.Y, mapEvent.Teleport.Announcement);
                Activate();
                return true;
            }

            // 播過的章節不再攔截腳步；否則重開遊戲走回木屋會聽到「已經體驗過了」。
            if (string.IsNullOrWhiteSpace(mapEvent.Chapter) || HasPlayedChapter(mapEvent))
            {
                return false;
            }

            // 前置章節沒完成就先別硬闖，免得劇情像被洗牌的撲克牌。
            if (IsChapterLocked(mapEvent, out _))
            {
                return false;
            }

            if (!autoTriggeredChapters.Add(mapEvent.Chapter))
            {
                return false;
            }

            PlayEventSfx(mapEvent);

            // 自動觸發的章節也要發獎勵，否則寫在事件上的 UnlockSkill 會被劇情吃掉。
            // 提示先存著，等劇情播完回到地圖再一起念，不要插隊打斷 NVDA。
            if (ApplyEventReward(mapEvent, out string chapterReward))
            {
                pendingRewardMessage = chapterReward;
            }

            if (MarkSideQuestEventObjective(mapEvent, out string autoHint))
            {
                pendingRewardMessage = pendingRewardMessage.Length == 0
                    ? autoHint
                    : pendingRewardMessage + " " + autoHint;
            }

            StoryRequested?.Invoke(mapEvent.Chapter);
            return true;
        }

        /// <summary>章節是否已經播過（含讀檔還原的紀錄）。</summary>
        private bool TryRandomEncounter()
        {
            if (map == null || inBattle)
                return false;

            if (FindEventAt(playerX, playerY) != null || FindNpcAt(playerX, playerY) != null)
                return false;

            int rate = Math.Clamp(map.RandomEncounterRate, 0, 100);
            if (rate <= 0 || map.RandomEncounters == null || map.RandomEncounters.Count == 0)
                return false;
            if (rng.Next(100) >= rate)
                return false;

            RandomEncounterEntry? picked = PickRandomEncounter(map.RandomEncounters);
            if (picked == null)
                return false;
            List<string> ids = picked.GetEnemyIds();
            if (ids.Count == 0)
                return false;

            var temp = new MapEvent
            {
                X = playerX,
                Y = playerY,
                EnemyIds = ids,
                EncounterMode = string.IsNullOrWhiteSpace(picked.EncounterMode) ? "auto" : picked.EncounterMode.Trim(),
                EncounterType = string.IsNullOrWhiteSpace(picked.EncounterType) ? "normal" : picked.EncounterType.Trim(),
                EncounterIntro = picked.Intro ?? "",
                RemoveAfterWin = false
            };
            StartMapBattle(temp);
            return true;
        }

        private RandomEncounterEntry? PickRandomEncounter(List<RandomEncounterEntry> entries)
        {
            var valid = entries.Where(e => e != null && e.GetEnemyIds().Count > 0).ToList();
            if (valid.Count == 0) return null;

            int total = 0;
            foreach (RandomEncounterEntry e in valid)
                total += e.Weight <= 0 ? 1 : e.Weight;
            if (total <= 0) return valid[0];

            int roll = rng.Next(total);
            int acc = 0;
            foreach (RandomEncounterEntry e in valid)
            {
                acc += e.Weight <= 0 ? 1 : e.Weight;
                if (roll < acc) return e;
            }
            return valid[valid.Count - 1];
        }

        private static bool HasPlayedChapter(MapEvent mapEvent)
        {
            return !string.IsNullOrWhiteSpace(mapEvent.Chapter)
                && StoryView.PlayedChapterNames.Contains(mapEvent.Chapter, StringComparer.Ordinal);
        }

        /// <summary>
        /// 劇情順序鎖：前面的章節沒看完，後面的先別亂跑。
        /// 沒有章節的事件（純傳送／純互動）不受影響。
        /// </summary>
        private static bool IsChapterLocked(MapEvent mapEvent, out string? blockingChapter)
        {
            blockingChapter = null;
            if (string.IsNullOrWhiteSpace(mapEvent.Chapter) || HasPlayedChapter(mapEvent))
            {
                return false;
            }

            blockingChapter = StoryView.GetBlockingChapter(mapEvent.Chapter);
            return blockingChapter != null;
        }

        private void EnterStoryFromCurrentEvent()
        {
            if (map == null)
            {
                return;
            }

            var mapEvent = map.Events.Find(ev => ev.X == playerX && ev.Y == playerY);
            var npc = FindNpcAt(playerX, playerY);
            if (mapEvent == null)
            {
                if (npc != null)
                {
                    InteractWithNpc(npc);
                    return;
                }

                Say("這裡沒有可互動的內容。");
                return;
            }

            // A1：可選普通怪用 Enter 開打；auto/boss/story 也可在站上格子時按 Enter 觸發。
            if (mapEvent.HasEncounter && !defeatedEncounters.Contains(EncounterKey(mapEvent)))
            {
                PlayEventSfx(mapEvent);
                StartMapBattle(mapEvent);
                return;
            }

            bool played = HasPlayedChapter(mapEvent);
            string objectiveHint = "";
            if (played)
            {
                // 玩家可能先看過這段主線，之後才接到支線委託；再次互動仍允許記錄事件目標。
                if (MarkSideQuestEventObjective(mapEvent, out string playedHint))
                {
                    objectiveHint = playedHint;
                }
            }

            // 床、椅子這種一句話互動
            if (IsMessageOnly(mapEvent))
            {
                if (MarkSideQuestEventObjective(mapEvent, out string messageHint))
                {
                    objectiveHint = messageHint;
                }
                PlayEventSfx(mapEvent);
                Say(mapEvent.Message);
                if (objectiveHint.Length > 0)
                {
                    Say(objectiveHint, false);
                }
                return;
            }

            // 自動事件抵達時已經播過音效；同格再按 Enter 只給提示，不重複響。
            // 播完劇情後按 Enter 進屋是另一個動作，開門聲照樣要播。
            if (mapEvent.AutoTrigger && !(played && mapEvent.PlayedTeleport != null))
            {
                string autoHint = string.IsNullOrWhiteSpace(mapEvent.Hint) ? "事件" : mapEvent.Hint;
                if (IsChapterLocked(mapEvent, out string? lockedBy))
                {
                    Say($"{autoHint}。這裡的劇情還沒輪到你，要先完成「{lockedBy}」。");
                    return;
                }

                Say(played
                    ? $"{autoHint}。這裡的劇情已經看過了。"
                    : $"{autoHint}。走進這一格會自動開始劇情。");
                return;
            }

            // 真正發生動作才播：開門、開劇情、拿東西都算。
            // 但順序沒到就先擋下來，不播音效也不放行，避免玩家硬闖。
            if (IsChapterLocked(mapEvent, out string? blockingChapter))
            {
                Say($"你還不能觸發「{mapEvent.Chapter}」，要先完成「{blockingChapter}」。");
                return;
            }

            if (MarkSideQuestEventObjective(mapEvent, out string freshHint))
            {
                objectiveHint = freshHint;
            }
            bool objectiveCompleted = objectiveHint.Length > 0;
            PlayEventSfx(mapEvent);
            if (IsQuestObjectiveOnlyEvent(mapEvent))
            {
                if (objectiveCompleted)
                {
                    Say(objectiveHint, false);
                }
                else
                {
                    Say("這個支線事件目前沒有可推進的已接取任務。");
                }
                return;
            }

            if (played)
            {
                // 章節播過後：若可進屋（木屋）就開門，否則顯示「已拿過／已看過」的訊息。
                if (mapEvent.PlayedTeleport != null)
                {
                    if (objectiveCompleted)
                    {
                        QueueRewardMessage(objectiveHint);
                    }
                    TeleportRequest target = mapEvent.PlayedTeleport;
                    if (string.IsNullOrWhiteSpace(target.Map))
                    {
                        Say("這個傳送事件沒有指定目的地地圖。");
                        return;
                    }

                    EnterMap(target.Map, target.X, target.Y, target.Announcement);
                    Activate();
                    return;
                }

                if (!string.IsNullOrWhiteSpace(mapEvent.PlayedMessage))
                {
                    Say(mapEvent.PlayedMessage);
                    if (objectiveCompleted)
                    {
                        Say(objectiveHint, false);
                    }
                    return;
                }

                if (mapEvent.Teleport != null)
                {
                    TeleportRequest target = mapEvent.Teleport;
                    if (string.IsNullOrWhiteSpace(target.Map))
                    {
                        Say("這個傳送事件沒有指定目的地地圖。");
                        return;
                    }

                    if (objectiveCompleted)
                    {
                        QueueRewardMessage(objectiveHint);
                    }
                    EnterMap(target.Map, target.X, target.Y, target.Announcement);
                    Activate();
                    return;
                }

                string playedName = string.IsNullOrWhiteSpace(mapEvent.Hint) ? "這裡" : mapEvent.Hint;
                Say($"{playedName}的劇情已經看過了。");
                if (objectiveCompleted)
                {
                    Say(objectiveHint, false);
                }
                return;
            }

            if (mapEvent.Teleport != null)
            {
                TeleportRequest target = mapEvent.Teleport;
                if (string.IsNullOrWhiteSpace(target.Map))
                {
                    Say("這個傳送事件沒有指定目的地地圖。");
                    return;
                }

                if (objectiveCompleted)
                {
                    QueueRewardMessage(objectiveHint);
                }

                // 地圖內的傳送不換 Form、不換 UserControl，直接載入新地圖即可。
                EnterMap(target.Map, target.X, target.Y, target.Announcement);
                Activate();
                return;
            }

            if (!string.IsNullOrWhiteSpace(mapEvent.Chapter))
            {
                // 例如木屋桌上：開始第四段，同時解鎖背包／裝備並給予飛劍。
                // 獎勵訊息先存起來，等劇情播完回到地圖再一起播報。
                if (ApplyEventReward(mapEvent, out string chapterReward))
                {
                    pendingRewardMessage = chapterReward;
                }

                if (objectiveCompleted)
                {
                    pendingRewardMessage = pendingRewardMessage.Length == 0
                        ? objectiveHint
                        : pendingRewardMessage + " " + objectiveHint;
                }

                StoryRequested?.Invoke(mapEvent.Chapter);
                return;
            }

            if (ApplyEventReward(mapEvent, out string rewardMessage))
            {
                Say(rewardMessage);
                if (objectiveCompleted)
                {
                    Say(objectiveHint, false);
                }
                return;
            }

            if (npc != null)
            {
                InteractWithNpc(npc);
                return;
            }

            Say("這裡沒有可互動的內容。");
        }

        /// <summary>依 NPC 的下拉互動類型分派：劇情章節／支線對話／無限挑戰／一次挑戰。</summary>
        private void InteractWithNpc(MapNpc npc)
        {
            switch (npc.ActionType)
            {
                case "chapter":
                    if (string.IsNullOrWhiteSpace(npc.Chapter))
                    {
                        Say($"{npc.Name}沒有可觸發的劇情。");
                        return;
                    }

                    if (StoryView.HasPlayedChapter(npc.Chapter))
                    {
                        Say($"{npc.Name}的劇情已經看過了。");
                        return;
                    }

                    string? blocking = StoryView.GetBlockingChapter(npc.Chapter);
                    if (!string.IsNullOrWhiteSpace(blocking))
                    {
                        Say($"你還不能觸發「{npc.Chapter}」，要先完成「{blocking}」。");
                        return;
                    }

                    StoryRequested?.Invoke(npc.Chapter);
                    return;

                case "dialogue":
                    StartNpcDialogue(npc);
                    return;

                case "side_quest":
                    InteractWithSideQuestNpc(npc);
                    return;

                case "challenge_unlimited":
                case "challenge_once":
                    StartNpcChallenge(npc);
                    return;

                default:
                    Say($"{npc.Name}目前沒有互動內容，請在工作坊檢查互動類型。");
                    return;
            }
        }

        private void InteractWithSideQuestNpc(MapNpc npc)
        {
            QuestCatalogFile catalog = QuestCatalog.Load();
            QuestDef? quest = catalog.Side.Find(q => string.Equals(q.Id, npc.QuestId, StringComparison.OrdinalIgnoreCase));
            if (quest == null)
            {
                Say($"{npc.Name}尚未綁定有效的支線任務，請在工坊檢查設定。");
                return;
            }

            if (SideQuestProgress.IsCompleted(quest.Id))
            {
                Say($"支線任務「{quest.Title}」已完成。");
                return;
            }

            if (!SideQuestProgress.IsStarted(quest.Id))
            {
                if (string.IsNullOrWhiteSpace(quest.StartSideStory))
                {
                    Say($"支線任務「{quest.Title}」還沒有設定接任務劇情章節。");
                    return;
                }

                if (StoryView.HasPlayedSideChapter(quest.StartSideStory))
                {
                    // 舊存檔若曾播放支線章節但沒有階段紀錄，補成已接取，避免玩家卡死。
                    SideQuestProgress.Start(quest.Id);
                }
                else
                {
                    SideStoryRequested?.Invoke(quest.StartSideStory, quest.Id, false);
                    return;
                }
            }

            string type = string.IsNullOrWhiteSpace(quest.SideQuestType) ? "talk" : quest.SideQuestType;
            if (type == "talk")
            {
                string recruit = CompleteSideQuest(quest);
                ProgressChanged?.Invoke();
                string reward = QuestRewards.ClaimCompleted();
                if (reward.Length > 0)
                {
                    ProgressChanged?.Invoke();
                }
                string message = reward.Length > 0 ? reward : $"支線任務「{quest.Title}」已完成。";
                Say(recruit.Length > 0 ? message + " " + recruit : message);
                return;
            }

            if (type == "event_return")
            {
                if (!SideQuestProgress.IsObjectiveComplete(quest.Id))
                {
                    Say($"支線任務「{quest.Title}」尚未完成目標。{quest.Hint}");
                    return;
                }

                StartSideQuestTurnIn(quest);
                return;
            }

            if (type == "battle_return")
            {
                if (!SideQuestProgress.IsObjectiveComplete(quest.Id))
                {
                    StartSideQuestChallenge(npc, quest);
                    return;
                }

                StartSideQuestTurnIn(quest);
                return;
            }

            if (type == "item_return")
            {
                if (!SideQuestProgress.IsObjectiveComplete(quest.Id))
                {
                    Say($"支線任務「{quest.Title}」尚未觸發指定事件。{quest.Hint}");
                    return;
                }

                if (!PlayerInventory.HasItem(quest.RequiredItemId))
                {
                    StartMissingItemDialogue(npc, quest);
                    return;
                }

                StartSideQuestTurnIn(quest);
                return;
            }

            Say($"支線任務「{quest.Title}」已完成。");
        }

        private void StartSideQuestTurnIn(QuestDef quest)
        {
            if (string.IsNullOrWhiteSpace(quest.TurnInSideStory))
            {
                Say($"支線任務「{quest.Title}」已完成目標，但沒有設定交付劇情章節。");
                return;
            }

            if (StoryView.HasPlayedSideChapter(quest.TurnInSideStory))
            {
                string recruit = CompleteSideQuest(quest);
                ProgressChanged?.Invoke();
                string reward = QuestRewards.ClaimCompleted();
                if (reward.Length > 0)
                {
                    ProgressChanged?.Invoke();
                }
                string message = reward.Length > 0 ? reward : $"支線任務「{quest.Title}」已完成。";
                Say(recruit.Length > 0 ? message + " " + recruit : message);
                return;
            }

            SideStoryRequested?.Invoke(quest.TurnInSideStory, quest.Id, true);
        }

        private void StartSideQuestChallenge(MapNpc npc, QuestDef quest)
        {
            if (string.IsNullOrWhiteSpace(quest.ChallengeEnemyId))
            {
                Say($"支線任務「{quest.Title}」尚未設定挑戰敵人。");
                return;
            }

            var temp = new MapEvent
            {
                X = playerX,
                Y = playerY,
                EnemyId = quest.ChallengeEnemyId.Trim(),
                EnemyIds = new List<string> { quest.ChallengeEnemyId.Trim() },
                EncounterMode = "optional",
                EncounterType = "normal",
                EncounterIntro = string.IsNullOrWhiteSpace(npc.Intro)
                    ? $"{npc.Name}接受了你的挑戰。這是支線任務的一次性對戰，勝利後再回來交談。"
                    : npc.Intro,
                WinMessage = string.IsNullOrWhiteSpace(npc.WinMessage)
                    ? $"你戰勝了{npc.Name}。回來與他交談，完成支線任務「{quest.Title}」。"
                    : npc.WinMessage,
                RemoveAfterWin = true,
                NpcDefeatKey = NpcDefeatKey(map?.Name, npc),
                SideQuestBattleId = quest.Id
            };
            StartMapBattle(temp);
        }

        /// <summary>主 Form 通知支線劇情完整播放後，推進接取或交付階段。</summary>
        public void OnSideQuestStoryCompleted(string questId, bool isTurnIn)
        {
            QuestDef? quest = QuestCatalog.Load().Side.Find(q => string.Equals(q.Id, questId, StringComparison.OrdinalIgnoreCase));
            if (quest == null)
            {
                return;
            }

            if (isTurnIn)
            {
                QueueRewardMessage(CompleteSideQuest(quest));
            }
            else
            {
                SideQuestProgress.Start(quest.Id);
                if (string.Equals(quest.SideQuestType, "talk", StringComparison.OrdinalIgnoreCase))
                {
                    QueueRewardMessage(CompleteSideQuest(quest));
                }
            }

            ProgressChanged?.Invoke();
        }

        /// <summary>
        /// 統一支線結案入口：標記完成，並在任務綁定招募對象時招募夥伴（已招募過就不重複）。
        /// 回傳要附加在結案播報後的招募訊息。
        /// </summary>
        private static string CompleteSideQuest(QuestDef quest)
        {
            SideQuestProgress.Complete(quest.Id);
            CompanionDef? companion = CompanionProgress.Recruit(quest.RecruitCompanionId);
            return companion == null
                ? ""
                : $"{companion.Name}加入隊伍！按 F1 選「夥伴」可切換出戰或休息，可多名同時出戰。";
        }

        private void StartNpcChallenge(MapNpc npc)
        {
            if (string.IsNullOrWhiteSpace(npc.EnemyId))
            {
                Say($"{npc.Name}還沒設定挑戰敵人。");
                return;
            }

            string key = NpcDefeatKey(map?.Name, npc);
            if (npc.ActionType == "challenge_once" && defeatedNpcIds.Contains(key))
            {
                Say($"你已經打敗過{npc.Name}了，不能重複挑戰。");
                return;
            }

            string enemyId = npc.EnemyId.Trim();
            var temp = new MapEvent
            {
                X = npc.X,
                Y = npc.Y,
                EnemyId = enemyId,
                EnemyIds = new List<string> { enemyId },
                EncounterMode = "optional",
                EncounterType = "normal",
                EncounterIntro = string.IsNullOrWhiteSpace(npc.Intro)
                    ? $"{npc.Name}上前攔住你，準備一較高下！"
                    : npc.Intro,
                WinMessage = string.IsNullOrWhiteSpace(npc.WinMessage)
                    ? $"你擊敗了{npc.Name}。"
                    : npc.WinMessage,
                RemoveAfterWin = npc.ActionType == "challenge_once",
                SuppressExp = npc.ActionType == "challenge_unlimited",
                NpcDefeatKey = npc.ActionType == "challenge_once" ? key : null
            };
            StartMapBattle(temp);
        }

        private void StartNpcDialogue(MapNpc npc)
        {
            StartNpcDialogueById(npc, npc.DialogueId, false, "一般對話");
        }

        private void StartMissingItemDialogue(MapNpc npc, QuestDef quest)
        {
            if (string.IsNullOrWhiteSpace(npc.MissingItemDialogueId))
            {
                Say($"{npc.Name}：「你還沒把我要的東西帶來。」請在工坊設定物品不足時的回應對話。");
                return;
            }

            StartNpcDialogueById(npc, npc.MissingItemDialogueId, true, "物品不足時的回應");
        }

        private void StartNpcDialogueById(MapNpc npc, string dialogueId, bool isFallback, string label)
        {
            DialogueCatalogFile catalog = DialogueCatalog.Load();
            string id = (dialogueId ?? "").Trim();
            if (!catalog.Dialogues.TryGetValue(id, out DialogueDef? dialogue)
                || dialogue == null
                || dialogue.Lines.Count == 0)
            {
                Say($"{npc.Name}的{label}沒有可播放的對話，請先在工坊設定 dialogues.json。");
                return;
            }

            activeDialogueNpc = npc;
            activeDialogue = dialogue;
            activeDialogueId = id;
            activeDialogueIsFallback = isFallback;
            dialogueLineIndex = 0;
            Say($"{npc.Name}：{dialogue.Lines[0]}");
        }

        /// <summary>Enter／空白鍵逐句推進 NPC 對話；最後一句講完自動結算支線任務。</summary>
        private void AdvanceDialogue()
        {
            if (activeDialogue == null || activeDialogueNpc == null)
            {
                return;
            }

            dialogueLineIndex++;
            if (dialogueLineIndex < activeDialogue.Lines.Count)
            {
                Say($"{activeDialogueNpc.Name}：{activeDialogue.Lines[dialogueLineIndex]}");
                return;
            }

            string npcName = activeDialogueNpc.Name;
            bool isFallback = activeDialogueIsFallback;
            if (!isFallback)
            {
                DialogueProgress.MarkPlayed(activeDialogueId);
            }
            ClearDialogue();
            if (!isFallback)
            {
                ProgressChanged?.Invoke();
            }

            if (isFallback)
            {
                Say($"{npcName}的回應結束。");
                return;
            }

            string reward = QuestRewards.ClaimCompleted();
            if (reward.Length > 0)
            {
                ProgressChanged?.Invoke();
                Say(reward);
            }
            else
            {
                Say($"與{npcName}的對話結束。");
            }
        }

        private void ReplayDialogueLine()
        {
            if (activeDialogue == null || activeDialogueNpc == null)
            {
                return;
            }

            if (dialogueLineIndex >= 0 && dialogueLineIndex < activeDialogue.Lines.Count)
            {
                Say($"{activeDialogueNpc.Name}：{activeDialogue.Lines[dialogueLineIndex]}");
            }
        }

        private void ClearDialogue()
        {
            activeDialogueNpc = null;
            activeDialogue = null;
            activeDialogueId = "";
            activeDialogueIsFallback = false;
            dialogueLineIndex = 0;
        }

        /// <summary>套用事件獎勵；若有實際變化時回傳 true 並輸出提示文字。</summary>
        private bool ApplyEventReward(MapEvent mapEvent, out string message)
        {
            var parts = new List<string>();
            bool changed = false;

            if (mapEvent.UnlockBag && !PlayerInventory.BagUnlocked)
            {
                PlayerInventory.UnlockBag();
                parts.Add("已解鎖背包");
                changed = true;
            }

            if (mapEvent.UnlockEquipment && !PlayerInventory.EquipmentUnlocked)
            {
                PlayerInventory.UnlockEquipment();
                parts.Add("已解鎖裝備功能");
                changed = true;
            }

            if (!string.IsNullOrWhiteSpace(mapEvent.GiveItem))
            {
                ItemDef? def = ResolveItemDef(mapEvent.GiveItem);
                if (def != null && PlayerInventory.AddItem(def))
                {
                    parts.Add($"獲得了{def.Name}");
                    changed = true;
                }
            }

            if (PlayerSkills.Unlock(mapEvent.UnlockSkill))
            {
                parts.Add($"領悟了{FriendlySkillName(mapEvent.UnlockSkill)}");
                changed = true;
            }

            if (changed)
            {
                ProgressChanged?.Invoke();
            }

            message = parts.Count == 0
                ? ""
                : string.Join("，", parts) + "。按 F1 開啟遊戲選單查看。";
            return changed;
        }

        private static ItemDef? ResolveItemDef(string id)
        {
            return PlayerInventory.GetDefinition(id);
        }

        /// <summary>解鎖提示念中文技能名，找不到資料時至少念 ID，不要念空白。</summary>
        private static string FriendlySkillName(string skillId)
        {
            SkillDef? skill = BattleCatalog.FindSkill(skillId);
            return skill == null ? skillId : skill.Name;
        }

        private void TriggerEvent()
        {
            if (map == null)
            {
                return;
            }

            var mapEvent = FindEventAt(playerX, playerY);
            if (mapEvent == null)
            {
                MapNpc? npc = FindNpcAt(playerX, playerY);
                if (npc != null)
                {
                    string npcPrompt = NpcPromptAt(playerX, playerY);
                    Say(string.IsNullOrEmpty(npcPrompt)
                        ? $"{npc.Name}。你已經打敗過他了。"
                        : $"{npc.Name}。{npcPrompt}");
                    return;
                }

                string nearest = NearestTargetHint();
                Say(string.IsNullOrEmpty(nearest)
                    ? "這裡沒有可觸發的事件，這附近也沒有其他目標。"
                    : $"這裡沒有可觸發的事件。{nearest}");
                return;
            }

            if (mapEvent.AutoTrigger)
            {
                string autoHint = string.IsNullOrWhiteSpace(mapEvent.Hint) ? "事件" : mapEvent.Hint;
                if (HasPlayedChapter(mapEvent) && mapEvent.PlayedTeleport != null)
                {
                    Say($"{autoHint}。按 Enter 進入{mapEvent.PlayedTeleport.Map}。");
                }
                else if (HasPlayedChapter(mapEvent))
                {
                    Say($"{autoHint}。這裡的劇情已經看過了。");
                }
                else if (IsChapterLocked(mapEvent, out string? blockingChapter))
                {
                    Say($"{autoHint}。需要先完成「{blockingChapter}」，走到這一格還不會自動開始。");
                }
                else
                {
                    Say($"{autoHint}。走進這一格會自動開始劇情。");
                }
                return;
            }

            if (IsMessageOnly(mapEvent))
            {
                Say($"{mapEvent.Hint}。按 Enter 互動。");
                return;
            }

            if (mapEvent.Teleport != null)
            {
                string hint = string.IsNullOrWhiteSpace(mapEvent.Hint) ? "傳送點" : mapEvent.Hint;
                Say($"{hint}。按 Enter 前往{mapEvent.Teleport.Map}。");
                return;
            }

            if (HasPlayedChapter(mapEvent))
            {
                string playedHint = string.IsNullOrWhiteSpace(mapEvent.Hint) ? "這裡" : mapEvent.Hint;
                Say($"{playedHint}的劇情已經看過了。");
                return;
            }

            if (IsChapterLocked(mapEvent, out string? chapterBlock))
            {
                string storyHint = string.IsNullOrWhiteSpace(mapEvent.Hint) ? "事件" : mapEvent.Hint;
                Say($"{storyHint}。要先完成「{chapterBlock}」，才會輪到這段劇情。");
                return;
            }

            string storyName = string.IsNullOrWhiteSpace(mapEvent.Hint) ? "事件" : mapEvent.Hint;
            Say($"{storyName}。按 Enter 開始劇情。");
        }
    }
}
