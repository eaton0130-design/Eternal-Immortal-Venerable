using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DevForge
{
    /// <summary>
    /// save.json 的資料模型，欄位跟遊戲的 SaveGame.SaveData 保持一致。
    /// 工坊只負責讀寫，不直接引用遊戲組件，避免兩邊編譯互相打架。
    /// </summary>
    public sealed class SaveData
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
        public List<string> UnlockedSkills { get; set; } = new List<string>();
        public List<string> ClaimedQuestIds { get; set; } = new List<string>();
        public List<string> PlayedDialogueIds { get; set; } = new List<string>();
        public List<string> DefeatedNpcIds { get; set; } = new List<string>();
        public List<string> StartedSideQuestIds { get; set; } = new List<string>();
        public List<string> SideQuestObjectiveIds { get; set; } = new List<string>();
        public List<string> CompletedSideQuestIds { get; set; } = new List<string>();
        public List<string> PlayedSideChapters { get; set; } = new List<string>();
        public Dictionary<string, string> StoryChoices { get; set; } = new Dictionary<string, string>();
        public List<string> StoryFlags { get; set; } = new List<string>();
        public DateTime SavedAt { get; set; } = DateTime.Now;
    }

    /// <summary>存檔與設定檔的讀寫工具，全部走 UTF-8 與 camelCase。</summary>
    public static class SaveStore
    {
        public static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static SaveData? Load(string path, out string? error)
        {
            error = null;
            try
            {
                if (!File.Exists(path))
                {
                    return null;
                }

                string json = File.ReadAllText(path);
                SaveData? data = JsonSerializer.Deserialize<SaveData>(json, Options);
                if (data == null)
                {
                    error = "存檔內容是空的。";
                    return null;
                }

                data.PlayedChapters ??= new List<string>();
                data.DefeatedEncounters ??= new List<string>();
                data.InventoryItems ??= new List<string>();
                data.UnlockedSkills ??= new List<string>();
                data.ClaimedQuestIds ??= new List<string>();
                data.PlayedDialogueIds ??= new List<string>();
                data.DefeatedNpcIds ??= new List<string>();
                data.StartedSideQuestIds ??= new List<string>();
                data.SideQuestObjectiveIds ??= new List<string>();
                data.CompletedSideQuestIds ??= new List<string>();
                data.PlayedSideChapters ??= new List<string>();
                data.StoryChoices ??= new Dictionary<string, string>();
                data.StoryFlags ??= new List<string>();
                return data;
            }
            catch (Exception ex)
            {
                error = "讀取存檔失敗：" + ex.Message;
                return null;
            }
        }

        public static bool Save(string path, SaveData data, out string? error)
        {
            error = null;
            string temp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                data.SavedAt = DateTime.Now;
                string json = JsonSerializer.Serialize(data, Options).Replace("\n", "\r\n") + "\r\n";
                File.WriteAllText(temp, json, new UTF8Encoding(false));

                if (File.Exists(path))
                {
                    File.Replace(temp, path, null, true);
                }
                else
                {
                    File.Move(temp, path);
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                try
                {
                    if (File.Exists(temp))
                    {
                        File.Delete(temp);
                    }
                }
                catch
                {
                    // 暫存檔清不掉不影響主要流程。
                }

                return false;
            }
        }

        public static bool Delete(string path, out string? error)
        {
            error = null;
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }

    /// <summary>settings.json 只需要這兩個開關，工坊跑測試時會暫時關掉配音與腳步聲。</summary>
    public sealed class SettingsData
    {
        public bool VoiceEnabled { get; set; } = true;
        public bool FootstepEnabled { get; set; } = true;
    }

    public static class SettingsStore
    {
        public static SettingsData? Load(string path, out string? error)
        {
            error = null;
            try
            {
                if (!File.Exists(path))
                {
                    return null;
                }

                return JsonSerializer.Deserialize<SettingsData>(File.ReadAllText(path), SaveStore.Options);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }

        public static bool Save(string path, SettingsData data, out string? error)
        {
            error = null;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                string json = JsonSerializer.Serialize(data, SaveStore.Options).Replace("\n", "\r\n") + "\r\n";
                File.WriteAllText(path, json, new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
