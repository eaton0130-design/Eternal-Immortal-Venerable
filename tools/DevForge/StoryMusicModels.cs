using System;
using System.Collections.Generic;

namespace DevForge
{
    /// <summary>
    /// 工坊版的劇情配樂資料（跟遊戲的 AccessibleGridGame.StoryMusicCue 是同一份資料契約）。
    /// 兩個專案各自獨立，所以用結構對應而不是直接參考型別。
    /// </summary>
    public sealed class StoryMusicCueData
    {
        /// <summary>音樂路徑；空白代表這章不播。</summary>
        public string? Music { get; set; }

        /// <summary>0～1；空白代表用遊戲預設 0.2。</summary>
        public float? Volume { get; set; }

        /// <summary>是否循環，預設 true。</summary>
        public bool Loop { get; set; } = true;

        /// <summary>從包含這段文字的句子開始播；空白代表從頭。</summary>
        public string? StartAt { get; set; }

        /// <summary>播到包含這段文字的句子為止；空白代表到劇情結束。</summary>
        public string? StopAt { get; set; }

        public StoryMusicCueData Clone()
        {
            return new StoryMusicCueData
            {
                Music = Music,
                Volume = Volume,
                Loop = Loop,
                StartAt = StartAt,
                StopAt = StopAt
            };
        }

        public string Summary()
        {
            string volume = Volume.HasValue ? $"{Volume.Value:P0}" : "預設 20%";
            string loop = Loop ? "循環" : "播一次";
            string start = string.IsNullOrWhiteSpace(StartAt) ? "從頭" : $"從「{Clip(StartAt)}」";
            string stop = string.IsNullOrWhiteSpace(StopAt) ? "到結束" : $"到「{Clip(StopAt)}」";
            return $"音樂 {PathName(Music)}，音量 {volume}，{loop}，{start}開始，{stop}停止";
        }

        private static string PathName(string? path)
        {
            return string.IsNullOrWhiteSpace(path) ? "無" : System.IO.Path.GetFileName(path);
        }

        private static string Clip(string text)
        {
            return text.Length <= 12 ? text : text.Substring(0, 12) + "…";
        }
    }
}
