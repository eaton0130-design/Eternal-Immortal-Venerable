using System;
using System.Collections.Generic;
using System.IO;

namespace DevForge
{
    /// <summary>
    /// 工坊版劇情音效資料（跟遊戲的 AccessibleGridGame.StorySfxCue 是同一份資料契約）。
    /// 兩個專案各自獨立編譯，所以用結構對應而不是直接參考型別。
    /// </summary>
    public sealed class StorySfxCueData
    {
        /// <summary>句子包含這段文字時播音效；空白不會匹配任何句子。</summary>
        public string? Line { get; set; }

        /// <summary>音效檔路徑，相對於專案根目錄。</summary>
        public string? Sound { get; set; }

        /// <summary>音量倍率，空白代表用遊戲預設 1。</summary>
        public float? Volume { get; set; }

        public StorySfxCueData Clone()
        {
            return new StorySfxCueData
            {
                Line = Line,
                Sound = Sound,
                Volume = Volume
            };
        }

        public string Summary()
        {
            string volume = Volume.HasValue ? $"{Volume.Value:0.##} 倍" : "原音量";
            return $"「{Clip(Line)}」→ {PathName(Sound)}（{volume}）";
        }

        private static string PathName(string? path)
        {
            return string.IsNullOrWhiteSpace(path) ? "無音效" : System.IO.Path.GetFileName(path);
        }

        private static string Clip(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return "未指定句子";
            }

            return text.Length <= 12 ? text : text.Substring(0, 12) + "…";
        }
    }
}
