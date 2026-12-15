using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace AccessibleGridGame
{
    /// <summary>
    /// 一條劇情音軌的設定（主配樂或疊加層都共用）。
    /// 全部可選：沒寫 music 就安靜，沒寫 startAt 就從第一句，沒寫 stopAt 就播到劇情結束。
    /// </summary>
    public sealed class StoryMusicCue
    {
        /// <summary>音樂檔路徑，相對於輸出目錄；留空等於這條音軌不播。</summary>
        public string? Music { get; set; }

        /// <summary>音量 0～1，預設 0.2。</summary>
        public float? Volume { get; set; }

        /// <summary>是否循環，預設 true。</summary>
        public bool Loop { get; set; } = true;

        /// <summary>碰到「包含這段文字」的句子時開始播；不填代表從第一句就播。</summary>
        public string? StartAt { get; set; }

        /// <summary>碰到「包含這段文字」的句子時停止；不填代表播到本段結束。</summary>
        public string? StopAt { get; set; }

        /// <summary>
        /// 可疊加的附加音軌（環境音、砍殺聲、第二首旋律……）。
        /// 每層有自己的 startAt／stopAt，會和主配樂同時響，不會互相替代。
        /// </summary>
        public List<StoryMusicCue> Layers { get; set; } = new List<StoryMusicCue>();
    }

    /// <summary>
    /// 劇情配樂的唯讀資料層。設計重點：檔案壞掉或找不到時，劇情照樣能播，只是沒音樂。
    /// 這樣就不會因為一個 mp3 路徑打錯，把整段故事拖下水。
    /// </summary>
    public static class StoryMusic
    {
        private const string FileName = "story_music.json";
        private const float DefaultVolume = 0.2f;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        public static float DefaultMusicVolume => DefaultVolume;

        /// <summary>載入全章節配樂；找不到檔案時回空表，不噴例外。</summary>
        public static Dictionary<string, StoryMusicCue> Load()
        {
            try
            {
                string path = ResolvePath();
                if (!File.Exists(path))
                {
                    return Empty();
                }

                Dictionary<string, StoryMusicCue>? data =
                    JsonSerializer.Deserialize<Dictionary<string, StoryMusicCue>>(
                        File.ReadAllText(path), JsonOptions);

                return data ?? Empty();
            }
            catch
            {
                // 配樂是加分項，壞了就當沒配樂，千萬別讓劇情當機。
                return Empty();
            }
        }

        private static Dictionary<string, StoryMusicCue> Empty()
        {
            return new Dictionary<string, StoryMusicCue>(StringComparer.Ordinal);
        }

        /// <summary>輸出目錄優先，開發時也接受工作目錄，跟 story.json 的找法一致。</summary>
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

        public static float ResolveVolume(StoryMusicCue cue)
        {
            float volume = cue.Volume ?? DefaultVolume;
            return Math.Clamp(volume, 0f, 1f);
        }

        /// <summary>
        /// 依目前句子判斷該不該播音樂。
        /// startAt 找不到 → 從頭播；stopAt 找不到 → 播到結束；兩個順序相反 → 當沒設 stopAt。
        /// </summary>
        public static bool ShouldPlay(
            StoryMusicCue cue,
            IReadOnlyList<string?> lines,
            int currentIndex,
            out int startIndex,
            out int stopIndex)
        {
            startIndex = FindMarker(lines, cue.StartAt, 0);
            stopIndex = FindMarker(lines, cue.StopAt, -1);

            if (stopIndex >= 0 && stopIndex < startIndex)
            {
                stopIndex = -1;
            }

            if (string.IsNullOrWhiteSpace(cue.Music) || lines.Count == 0 || currentIndex < 0)
            {
                return false;
            }

            bool afterStart = currentIndex >= startIndex;
            bool beforeStop = stopIndex < 0 || currentIndex <= stopIndex;
            return afterStart && beforeStop;
        }

        private static int FindMarker(IReadOnlyList<string?> lines, string? marker, int fallback)
        {
            if (string.IsNullOrWhiteSpace(marker))
            {
                return fallback;
            }

            for (int i = 0; i < lines.Count; i++)
            {
                string? line = lines[i];
                if (line != null && line.IndexOf(marker, StringComparison.Ordinal) >= 0)
                {
                    return i;
                }
            }

            return fallback;
        }
    }
}
