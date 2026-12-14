using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace AccessibleGridGame
{
    /// <summary>
    /// 一筆劇情音效：目前句子包含 Line 時，用 Sound 指定的檔案播一次。
    /// 對應 story_sfx.json 裡的 { "line": "...", "sound": "...", "volume": 1.0 }。
    /// Volume 是倍率不是百分比，1 為原音量；像 choice.ogg 那種太小聲的可以拉高。
    /// </summary>
    public sealed class StorySfxCue
    {
        /// <summary>句子包含這段文字就播；空白代表不匹配任何句子（避免意外整章亂響）。</summary>
        public string? Line { get; set; }

        /// <summary>音效檔路徑，相對於輸出目錄；空白等於不播。</summary>
        public string? Sound { get; set; }

        /// <summary>音量倍率，預設 1；會被限制在 0～5。</summary>
        public float? Volume { get; set; }
    }

    /// <summary>
    /// 劇情音效的唯讀資料層。跟 StoryMusic 同一個調性：
    /// 檔案不見、格式壞掉、路徑打錯都只能讓音效安靜，不能把劇情拖下水。
    /// </summary>
    public static class StorySfx
    {
        private const string FileName = "story_sfx.json";
        private const float DefaultVolume = 1f;
        private const float MaxVolume = 5f;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        public static float MaxVolumeFactor => MaxVolume;

        /// <summary>載入全章節音效；找不到檔案時回空表，不噴例外。</summary>
        public static Dictionary<string, List<StorySfxCue>> Load()
        {
            try
            {
                string path = ResolvePath();
                if (!File.Exists(path))
                {
                    return Empty();
                }

                Dictionary<string, List<StorySfxCue>>? data =
                    JsonSerializer.Deserialize<Dictionary<string, List<StorySfxCue>>>(
                        File.ReadAllText(path), JsonOptions);

                return data ?? Empty();
            }
            catch
            {
                // 音效是加分項，壞了就當沒音效，千萬別讓劇情當機。
                return Empty();
            }
        }

        private static Dictionary<string, List<StorySfxCue>> Empty()
        {
            return new Dictionary<string, List<StorySfxCue>>(StringComparer.Ordinal);
        }

        /// <summary>輸出目錄優先，開發時也接受工作目錄，跟 story.json／story_music.json 一致。</summary>
        public static string ResolvePath()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string path = Path.Combine(baseDir, FileName);
            if (File.Exists(path))
            {
                return path;
            }

            string local = Path.Combine(Directory.GetCurrentDirectory(), FileName);
            return File.Exists(local) ? local : path;
        }

        public static float ResolveVolume(StorySfxCue cue)
        {
            float volume = cue.Volume ?? DefaultVolume;
            if (float.IsNaN(volume))
            {
                return DefaultVolume;
            }

            return Math.Clamp(volume, 0f, MaxVolume);
        }

        /// <summary>句子包含指定文字就算命中；大小寫不分，注音與中文不受影響。</summary>
        public static bool Matches(StorySfxCue cue, string? line)
        {
            return !string.IsNullOrWhiteSpace(cue.Line)
                && !string.IsNullOrWhiteSpace(cue.Sound)
                && line != null
                && line.IndexOf(cue.Line, StringComparison.Ordinal) >= 0;
        }
    }
}
