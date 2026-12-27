using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace AccessibleGridGame
{
    /// <summary>
    /// 存檔資料模型，對應「文件\My Games\Eternal Immortal Venerable\save.json」。
    /// </summary>
    public class SaveData
    {
        public int Version { get; set; } = 1;
        public string Map { get; set; } = "";
        public int X { get; set; }
        public int Y { get; set; }
        public List<string> PlayedChapters { get; set; } = new List<string>();
        public List<string> DefeatedEncounters { get; set; } = new List<string>();
        public bool BagUnlocked { get; set; }
        public bool EquipmentUnlocked { get; set; }
        public List<string> InventoryItems { get; set; } = new List<string>();
        public string? EquippedItemId { get; set; }

        /// <summary>已領悟的技能 ID；起手招由 PlayerSkills.StarterSkillIds 自動補上。</summary>
        public List<string> UnlockedSkills { get; set; } = new List<string>();

        /// <summary>主角等級、歷程經驗與目前數值；舊存檔沒有這些欄位時會用 character.json 初始。</summary>
        public int Level { get; set; }
        public int Experience { get; set; }
        public int Hp { get; set; }
        public int Mana { get; set; }
        public int Attack { get; set; }
        public int Defense { get; set; }

        /// <summary>已結算過完成經驗的任務 ID，避免劇情重播或反覆開任務頁時重複領。</summary>
        public List<string> ClaimedQuestIds { get; set; } = new List<string>();

        /// <summary>已講完的 NPC 支線對話 ID（用來判定支線任務完成）。</summary>
        public List<string> PlayedDialogueIds { get; set; } = new List<string>();

        /// <summary>已打敗過的一次性 NPC 挑戰，讀檔後不能重刷經驗。</summary>
        public List<string> DefeatedNpcIds { get; set; } = new List<string>();

        public List<string> StartedSideQuestIds { get; set; } = new List<string>();
        public List<string> SideQuestObjectiveIds { get; set; } = new List<string>();
        public List<string> CompletedSideQuestIds { get; set; } = new List<string>();
        public List<string> PlayedSideChapters { get; set; } = new List<string>();

        /// <summary>已招募的夥伴 ID；舊存檔沒有這個欄位時視為空清單。</summary>
        public List<string> RecruitedCompanionIds { get; set; } = new List<string>();

        /// <summary>目前出戰中的夥伴 ID（可多名）；舊存檔沒有這個欄位時視為空清單。</summary>
        public List<string> DeployedCompanionIds { get; set; } = new List<string>();
        public Dictionary<string, string> StoryChoices { get; set; } = new Dictionary<string, string>();
        public List<string> StoryFlags { get; set; } = new List<string>();

        public DateTime SavedAt { get; set; } = DateTime.Now;
    }

    /// <summary>
    /// 單一存檔槽：記錄目前地圖、座標與已看過的章節。
    /// 自動存檔會頻繁呼叫，因此所有失敗都靜默處理；手動存檔則會回傳結果讓 UI 播報。
    /// </summary>
    public static class SaveGame
    {
        private const int CurrentVersion = 1;
        private const string FileName = "save.json";
        private const string BackupFileName = "save.bak.json";

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        public static string SavePath => Path.Combine(GameStorage.DataDirectory, FileName);
        public static string BackupPath => Path.Combine(GameStorage.DataDirectory, BackupFileName);

        /// <summary>第一次使用時把舊版放在 exe 旁邊的存檔搬到文件夾，玩家進度不流失。</summary>
        static SaveGame()
        {
            GameStorage.MigrateLegacyFile(FileName);
            GameStorage.MigrateLegacyFile(BackupFileName);
        }

        /// <summary>目前是否已有存檔。</summary>
        public static bool Exists => File.Exists(SavePath);

        /// <summary>寫入存檔；成功回傳 true，失敗（例如唯讀資料夾）回傳 false。</summary>
        public static bool Save(
            string mapName,
            int x,
            int y,
            IEnumerable<string> playedChapters,
            IEnumerable<string> defeatedEncounters,
            IEnumerable<string>? unlockedSkills = null,
            IEnumerable<string>? defeatedNpcIds = null,
            IEnumerable<string>? playedSideChapters = null)
        {
            string tempPath = SavePath + ".tmp";

            try
            {
                var data = new SaveData
                {
                    Version = CurrentVersion,
                    Map = mapName,
                    X = x,
                    Y = y,
                    PlayedChapters = new List<string>(playedChapters),
                    DefeatedEncounters = new List<string>(defeatedEncounters),
                    BagUnlocked = PlayerInventory.BagUnlocked,
                    EquipmentUnlocked = PlayerInventory.EquipmentUnlocked,
                    InventoryItems = PlayerInventory.ExportItemIds(),
                    EquippedItemId = PlayerInventory.GetEquipped()?.Id,
                    UnlockedSkills = unlockedSkills == null
                        ? PlayerSkills.Export()
                        : new List<string>(unlockedSkills),
                    Level = PlayerProgress.Level,
                    Experience = PlayerProgress.Experience,
                    Hp = PlayerProgress.Hp,
                    Mana = PlayerProgress.Mana,
                    Attack = PlayerProgress.Attack,
                    Defense = PlayerProgress.Defense,
                    ClaimedQuestIds = new List<string>(QuestRewards.ClaimedIds),
                    PlayedDialogueIds = new List<string>(DialogueProgress.PlayedIds),
                    DefeatedNpcIds = defeatedNpcIds == null
                        ? new List<string>()
                        : new List<string>(defeatedNpcIds),
                    StartedSideQuestIds = new List<string>(SideQuestProgress.StartedIds),
                    SideQuestObjectiveIds = new List<string>(SideQuestProgress.ObjectiveIds),
                    CompletedSideQuestIds = new List<string>(SideQuestProgress.CompletedIds),
                    PlayedSideChapters = playedSideChapters == null
                        ? new List<string>()
                        : new List<string>(playedSideChapters),
                    RecruitedCompanionIds = CompanionProgress.ExportRecruited(),
                    DeployedCompanionIds = CompanionProgress.ExportDeployed(),
                    StoryChoices = new Dictionary<string, string>(StoryDecisionState.Choices, StringComparer.OrdinalIgnoreCase),
                    StoryFlags = new List<string>(StoryDecisionState.Flags),
                    SavedAt = DateTime.Now
                };

                // 先寫暫存檔再替換，避免寫到一半斷電把正式存檔弄成半截。
                File.WriteAllText(tempPath, JsonSerializer.Serialize(data, JsonOptions));
                File.Move(tempPath, SavePath, true);
                return true;
            }
            catch
            {
                try
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
                catch
                {
                    // 暫存檔清不掉也不影響遊戲，下次存檔會覆蓋。
                }

                return false;
            }
        }

        /// <summary>
        /// 讀取存檔。沒有檔案時回傳 false 且 corrupt 為 false；
        /// 檔案存在但格式壞掉或版本不支援時，corrupt 為 true。
        /// </summary>
        public static bool TryLoad(out SaveData? data, out bool corrupt)
        {
            data = null;
            corrupt = false;

            if (!File.Exists(SavePath))
            {
                return false;
            }

            try
            {
                string json = File.ReadAllText(SavePath);
                SaveData? loaded = JsonSerializer.Deserialize<SaveData>(json, JsonOptions);
                if (loaded == null
                    || string.IsNullOrWhiteSpace(loaded.Map)
                    || loaded.Version > CurrentVersion)
                {
                    corrupt = true;
                    return false;
                }

                loaded.PlayedChapters ??= new List<string>();
                loaded.DefeatedEncounters ??= new List<string>();
                loaded.InventoryItems ??= new List<string>();
                loaded.UnlockedSkills ??= new List<string>();
                loaded.ClaimedQuestIds ??= new List<string>();
                loaded.PlayedDialogueIds ??= new List<string>();
                loaded.DefeatedNpcIds ??= new List<string>();
                loaded.StartedSideQuestIds ??= new List<string>();
                loaded.SideQuestObjectiveIds ??= new List<string>();
                loaded.CompletedSideQuestIds ??= new List<string>();
                loaded.PlayedSideChapters ??= new List<string>();
                loaded.RecruitedCompanionIds ??= new List<string>();
                loaded.DeployedCompanionIds ??= new List<string>();
                loaded.StoryChoices ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                loaded.StoryFlags ??= new List<string>();
                data = loaded;
                return true;
            }
            catch
            {
                corrupt = true;
                return false;
            }
        }

        /// <summary>在覆蓋存檔前把舊進度備份成 save.bak.json；沒有舊存檔時回傳 false。</summary>
        public static bool Backup()
        {
            try
            {
                if (!File.Exists(SavePath))
                {
                    return false;
                }

                File.Copy(SavePath, BackupPath, true);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>刪除目前存檔（新遊戲使用）；備份檔不會被刪除。</summary>
        public static bool Delete()
        {
            try
            {
                if (File.Exists(SavePath))
                {
                    File.Delete(SavePath);
                }

                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
