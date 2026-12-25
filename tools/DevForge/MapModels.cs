using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DevForge
{
    /// <summary>
    /// map.json 的資料模型。所有型別都保留 JsonExtensionData，
    /// 遊戲之後新增欄位時，工坊存檔不會把不認識的欄位吃掉。
    /// </summary>
    public sealed class CellCoord
    {
        public int X { get; set; }
        public int Y { get; set; }

        public CellCoord()
        {
        }

        public CellCoord(int x, int y)
        {
            X = x;
            Y = y;
        }
    }

    public sealed class TeleportDef
    {
        public string Map { get; set; } = "";
        public int X { get; set; }
        public int Y { get; set; }
        public string? Announcement { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }

        public TeleportDef Clone()
        {
            return new TeleportDef
            {
                Map = Map,
                X = X,
                Y = Y,
                Announcement = Announcement
            };
        }

        public override string ToString()
        {
            return $"{Map}（X {X}，Y {Y}）";
        }
    }

    public sealed class LocationDef
    {
        public int X { get; set; }
        public int Y { get; set; }
        public string Name { get; set; } = "";
        public string? Description { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }

        public LocationDef Clone()
        {
            return new LocationDef
            {
                X = X,
                Y = Y,
                Name = Name,
                Description = Description
            };
        }
    }

    /// <summary>地圖 NPC：互動類型由工坊下拉選擇，資料與遊戲端 GameForm.cs 的 MapNpc 對齊。</summary>
    public sealed class NpcDef
    {
        public int X { get; set; }
        public int Y { get; set; }
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public string ActionType { get; set; } = "chapter";
        public string? Chapter { get; set; }
        public string? DialogueId { get; set; }
        public string? EnemyId { get; set; }
        public string? Intro { get; set; }
        public string? WinMessage { get; set; }
        public string? QuestId { get; set; }
        public string? MissingItemDialogueId { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }

        public NpcDef Clone()
        {
            return new NpcDef
            {
                X = X,
                Y = Y,
                Name = Name,
                Description = Description,
                ActionType = ActionType,
                Chapter = Chapter,
                DialogueId = DialogueId,
                EnemyId = EnemyId,
                Intro = Intro,
                WinMessage = WinMessage,
                QuestId = QuestId,
                MissingItemDialogueId = MissingItemDialogueId,
                Extra = Extra
            };
        }

        public override string ToString() => $"{Name}（{X},{Y}）";
    }

    public sealed class EventDef
    {
        public int X { get; set; }
        public int Y { get; set; }
        public string? Chapter { get; set; }
        public string? Hint { get; set; }

        /// <summary>觸發事件時推進的支線任務 ID；event_return 與 item_return 類型使用。</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? QuestObjectiveQuestId { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool AutoTrigger { get; set; }

        public string? Message { get; set; }
        public string? PlayedMessage { get; set; }
        public string? GiveItem { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool UnlockBag { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool UnlockEquipment { get; set; }

        /// <summary>事件獎勵解鎖玩家技能（skills.json 的 ID）。</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? UnlockSkill { get; set; }

        public TeleportDef? Teleport { get; set; }
        public TeleportDef? PlayedTeleport { get; set; }

        /// <summary>事件真正觸發時播的音效；空白代表安靜。</summary>
        public string? Sfx { get; set; }

        /// <summary>音量倍率，1 為原音量；空白用遊戲預設。</summary>
        public float? SfxVolume { get; set; }

        // === A1 地圖即時戰鬥（供劇情/boss/普通怪遭遇使用）===
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? EnemyId { get; set; }

        /// <summary>多敵人同場遭遇；有值時優先於 EnemyId（保留 EnemyId 相容舊檔）。</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<string>? EnemyIds { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? EncounterMode { get; set; } // auto / optional

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? EncounterType { get; set; } // normal / boss / story

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? EncounterIntro { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? WinMessage { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? LoseMessage { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? WinChapter { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? WinGiveItem { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool WinUnlockBag { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool WinUnlockEquipment { get; set; }

        /// <summary>戰鬥勝利解鎖玩家技能（skills.json 的 ID）。</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? WinUnlockSkill { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public TeleportDef? WinTeleport { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public TeleportDef? LoseTeleport { get; set; }

        public bool RemoveAfterWin { get; set; } = true;

        /// <summary>NPC 無限切磋用：打贏不結算敵人經驗值。</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool SuppressExp { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }

        public EventDef Clone()
        {
            return new EventDef
            {
                X = X,
                Y = Y,
                Chapter = Chapter,
                Hint = Hint,
                QuestObjectiveQuestId = QuestObjectiveQuestId,
                AutoTrigger = AutoTrigger,
                Message = Message,
                PlayedMessage = PlayedMessage,
                GiveItem = GiveItem,
                UnlockBag = UnlockBag,
                UnlockEquipment = UnlockEquipment,
                UnlockSkill = UnlockSkill,
                Teleport = Teleport?.Clone(),
                PlayedTeleport = PlayedTeleport?.Clone(),
                Sfx = Sfx,
                SfxVolume = SfxVolume,
                EnemyId = EnemyId,
                EnemyIds = EnemyIds == null ? null : new List<string>(EnemyIds),
                EncounterMode = EncounterMode,
                EncounterType = EncounterType,
                EncounterIntro = EncounterIntro,
                WinMessage = WinMessage,
                LoseMessage = LoseMessage,
                WinChapter = WinChapter,
                WinGiveItem = WinGiveItem,
                WinUnlockBag = WinUnlockBag,
                WinUnlockEquipment = WinUnlockEquipment,
                WinUnlockSkill = WinUnlockSkill,
                WinTeleport = WinTeleport?.Clone(),
                LoseTeleport = LoseTeleport?.Clone(),
                RemoveAfterWin = RemoveAfterWin,
                SuppressExp = SuppressExp,
                Extra = Extra
            };
        }
    }

    public sealed class RandomEncounterDef
    {
        public string? EnemyId { get; set; }
        public List<string>? EnemyIds { get; set; }
        public int Weight { get; set; } = 1;
        public string? EncounterMode { get; set; }
        public string? EncounterType { get; set; }
        public string? Intro { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }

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

    public sealed class MapDef
    {
        public string Name { get; set; } = "";
        public int Width { get; set; }
        public int Height { get; set; }
        public CellCoord Start { get; set; } = new CellCoord();
        public string? Footstep { get; set; }
        public string? Music { get; set; }
        public List<CellCoord> Walls { get; set; } = new List<CellCoord>();
        public List<LocationDef> Locations { get; set; } = new List<LocationDef>();
        public List<EventDef> Events { get; set; } = new List<EventDef>();

        /// <summary>NPC 清單；只在有放 NPC 的地圖才寫進 map.json，避免把舊地圖全部洗一遍。</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<NpcDef>? Npcs { get; set; }

        // 隨機遇敵：每次成功移動後以 RandomEncounterRate% 擲骰，從 RandomEncounters 依權重抽一組開戰。
        public int RandomEncounterRate { get; set; } = 0;
        public List<RandomEncounterDef> RandomEncounters { get; set; } = new List<RandomEncounterDef>();


        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }

        public bool IsWall(int x, int y)
        {
            return Walls.Exists(w => w.X == x && w.Y == y);
        }

        public EventDef? EventAt(int x, int y)
        {
            return Events.Find(e => e.X == x && e.Y == y);
        }

        public LocationDef? LocationAt(int x, int y)
        {
            return Locations.Find(l => l.X == x && l.Y == y);
        }

        public NpcDef? NpcAt(int x, int y)
        {
            return Npcs?.Find(n => n.X == x && n.Y == y);
        }

        public override string ToString()
        {
            return Name;
        }
    }

    public sealed class MapFile
    {
        public List<MapDef> Maps { get; set; } = new List<MapDef>();

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }
    }
}
