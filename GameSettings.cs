using System;
using System.IO;
using System.Text.Json;

namespace AccessibleGridGame
{
    /// <summary>
    /// 遊戲設定的資料模型，對應「文件\My Games\Eternal Immortal Venerable\settings.json」。
    /// </summary>
    public class SettingsData
    {
        public bool VoiceEnabled { get; set; } = true;

        /// <summary>走路時是否播放腳步聲；關掉後地圖會安靜很多，方便只聽 NVDA。</summary>
        public bool FootstepEnabled { get; set; } = true;
    }

    /// <summary>
    /// 全域設定：目前只有配音開關，之後可繼續擴充。
    /// 設定會即時寫入 settings.json，重開遊戲仍然有效；寫檔失敗也不會讓遊戲崩掉。
    /// </summary>
    public static class GameSettings
    {
        private const string FileName = "settings.json";

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        private static SettingsData data = new SettingsData();

        /// <summary>設定檔的完整路徑（文件\My Games\Eternal Immortal Venerable）。</summary>
        public static string SettingsPath => Path.Combine(GameStorage.DataDirectory, FileName);

        /// <summary>第一次使用時把舊版放在 exe 旁邊的設定搬到文件夾。</summary>
        static GameSettings()
        {
            GameStorage.MigrateLegacyFile(FileName);
        }

        /// <summary>開啟時優先播放角色配音；關閉時劇情一律改用 NVDA 朗讀。</summary>
        public static bool VoiceEnabled
        {
            get => data.VoiceEnabled;
            set
            {
                if (data.VoiceEnabled == value)
                {
                    return;
                }

                data.VoiceEnabled = value;
                Save();
            }
        }

        /// <summary>走路是否播放腳步聲；只影響音效，不影響座標播報與劇情。</summary>
        public static bool FootstepEnabled
        {
            get => data.FootstepEnabled;
            set
            {
                if (data.FootstepEnabled == value)
                {
                    return;
                }

                data.FootstepEnabled = value;
                Save();
            }
        }

        /// <summary>啟動時讀取設定；沒有設定檔就維持預設值（配音開啟）。</summary>
        public static void Load()
        {
            try
            {
                if (!File.Exists(SettingsPath))
                {
                    return;
                }

                string json = File.ReadAllText(SettingsPath);
                SettingsData? loaded = JsonSerializer.Deserialize<SettingsData>(json, JsonOptions);
                if (loaded != null)
                {
                    data = loaded;
                }
            }
            catch
            {
                // 設定檔壞掉或沒有讀取權限：使用預設值，遊戲照常啟動。
                data = new SettingsData();
            }
        }

        private static void Save()
        {
            try
            {
                string json = JsonSerializer.Serialize(data, JsonOptions);
                File.WriteAllText(SettingsPath, json);
            }
            catch
            {
                // 唯讀資料夾等情況：這次執行仍然有效，只是下次啟動會回到預設值。
            }
        }
    }
}
