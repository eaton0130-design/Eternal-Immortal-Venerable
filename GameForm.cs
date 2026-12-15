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

        // 每張地圖可指定自己的腳步聲（例如 "sounds/footstep02.ogg"）；
        // 留空表示這張地圖沒有腳步聲，之後想加再補即可。
        public string? Footstep { get; set; }

        // 每張地圖可指定自己的背景音樂；留空表示這張地圖安靜無聲。
        public string? Music { get; set; }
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

        // 事件觸發時的音效：上山、下山、推門、拿劍都可以各都有自己的聲音。
        // SfxVolume 是倍率（1 為原音量），留空用 1；寫在 map.json 而不是 C# 裡。
        public string Sfx { get; set; } = "";
        public float? SfxVolume { get; set; }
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
        private readonly SoundEffectPlayer footsteps = new SoundEffectPlayer();
        private readonly SoundEffectPlayer eventSfx = new SoundEffectPlayer();
        private readonly Label lblStatus;
        private readonly Label lblHint;

        // 載入新地圖時，Focus 引发的補報不會重複講一次
        private bool suppressFocusAnnouncement;

        // 傳送進場参数（由劇情引擎傳入）；若為 null 則用 map.json 的預設起點
        private string? pendingMapName;
        private int? pendingX;
        private int? pendingY;
        private string? pendingAnnouncement;

        // 事件給的獎勵（例如飛劍），等劇情播完回到地圖再一起播報，才不會被台詞蓋掉。
        private string pendingRewardMessage = "";

        public event Action? ExitRequested;
        public event Action<string>? StoryRequested;
        public event Action? MenuRequested;

        /// <summary>地圖狀態有變化（移動、傳送、載入）時通知主 Form 自動存檔。</summary>
        public event Action? ProgressChanged;

        public bool HasActiveMap => map != null;
        public string CurrentMapName => map?.Name ?? "";
        public int PlayerX => playerX;
        public int PlayerY => playerY;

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
            lblHint.Text = "操作提示：W/A/S/D 或方向鍵移動，C 鍵查詢座標，Enter 鍵觸發事件，G 鍵查詢最近的事件，F1 鍵開啟選單，Esc 鍵返回";
            lblHint.Location = new Point(30, 180);
            lblHint.AutoSize = true;
            lblHint.MaximumSize = new Size(500, 0);
            lblHint.Font = new Font("微軟正黑體", 10);
            lblHint.ForeColor = Color.DimGray;
            lblHint.AccessibleName = "地圖操作提示";
            lblHint.AccessibleDescription = "WASD 或方向鍵移動，C 查詢座標，Enter 觸發事件，G 查詢最近的事件，F1 開啟選單，Esc 返回";

            this.Controls.Add(lblStatus);
            this.Controls.Add(lblHint);
        }

        /// <summary>由主 Form 在切換到本畫面後呼叫。</summary>
        public void Activate()
        {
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
            playerX = 0;
            playerY = 0;
            pendingMapName = null;
            pendingX = null;
            pendingY = null;
            pendingAnnouncement = null;
            BackgroundMusic.Stop();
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
                MenuRequested?.Invoke();
                return;
            }

            if (map == null)
            {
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

            // 自動事件（例如走進木屋）優先：直接進劇情，不再多喊一次座標避免被台詞打斷。
            if (!TryAutoTriggerEvent())
            {
                AnnounceLocation(true);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                footsteps.Dispose();
                eventSfx.Dispose();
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
            string message;

            if (location != null)
            {
                message = $"{location.Name}。目前位置：X {playerX}，Y {playerY}。";
                if (includeDescription)
                {
                    message += location.Description;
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

        /// <summary>站在事件格時的操作提示；腳下沒有事件就回傳空字串。</summary>
        private string EventPromptAt(int x, int y)
        {
            var mapEvent = FindEventAt(x, y);
            if (mapEvent == null)
            {
                return "";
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

            string hint = DescribeNearest(map.Events.Select(ev => (
                ev.X,
                ev.Y,
                string.IsNullOrWhiteSpace(ev.Hint) ? "事件" : ev.Hint)));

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
            if (mapEvent == null || !mapEvent.AutoTrigger)
            {
                return false;
            }

            if (mapEvent.Teleport != null)
            {
                if (string.IsNullOrWhiteSpace(mapEvent.Teleport.Map))
                {
                    return false;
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
            StoryRequested?.Invoke(mapEvent.Chapter);
            return true;
        }

        /// <summary>章節是否已經播過（含讀檔還原的紀錄）。</summary>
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
            if (mapEvent == null)
            {
                Say("這裡沒有可互動的內容。");
                return;
            }

            bool played = HasPlayedChapter(mapEvent);

            // 床、椅子這種一句話互動
            if (IsMessageOnly(mapEvent))
            {
                PlayEventSfx(mapEvent);
                Say(mapEvent.Message);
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

            PlayEventSfx(mapEvent);

            if (played)
            {
                // 章節播過後：若可進屋（木屋）就開門，否則顯示「已拿過／已看過」的訊息。
                if (mapEvent.PlayedTeleport != null)
                {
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

                    EnterMap(target.Map, target.X, target.Y, target.Announcement);
                    Activate();
                    return;
                }

                string playedName = string.IsNullOrWhiteSpace(mapEvent.Hint) ? "這裡" : mapEvent.Hint;
                Say($"{playedName}的劇情已經看過了。");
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

                StoryRequested?.Invoke(mapEvent.Chapter);
                return;
            }

            if (ApplyEventReward(mapEvent, out string rewardMessage))
            {
                Say(rewardMessage);
                return;
            }

            Say("這裡沒有可互動的內容。");
        }

        /// <summary>套用事件獎勵；有任何變化時回傳 true 並提供播報文字。</summary>
        private bool ApplyEventReward(MapEvent mapEvent, out string message)
        {
            var parts = new List<string>();
            bool changed = false;

            if ((mapEvent.UnlockBag || mapEvent.UnlockEquipment)
                && (!PlayerInventory.BagUnlocked || !PlayerInventory.EquipmentUnlocked))
            {
                PlayerInventory.UnlockBagAndEquipment();
                parts.Add("已解鎖背包與裝備功能");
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
            if (string.Equals(id, "flying_sword", StringComparison.OrdinalIgnoreCase))
            {
                return PlayerInventory.FlyingSword;
            }

            return null;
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
