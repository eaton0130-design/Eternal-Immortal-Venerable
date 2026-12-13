using System;

namespace AccessibleGridGame
{
    /// <summary>
    /// 選單共用音效：上下移動播 choice、確認播 configure、關閉選單播 close。
    /// 全部走同一個常駐播放器，避免每次按鍵都重新開啟音效裝置。
    /// 音效只做即時回饋，不會呼叫 ScreenReader.Stop()。
    /// </summary>
    public static class UiSounds
    {
        private const string ChoicePath = "sounds/choice.ogg";
        private const string ConfigurePath = "sounds/configure.ogg";
        private const string ClosePath = "sounds/close.ogg";

        private static SoundEffectPlayer? player;

        private static SoundEffectPlayer Player => player ??= new SoundEffectPlayer();

        /// <summary>上下方向鍵切換選項。choice.ogg 原始音量偏小，這裡單獨放大約 12 dB。</summary>
        public static void Choice()
        {
            Player.Play(ChoicePath, 4f);
        }

        /// <summary>Enter 確認選項。</summary>
        public static void Configure()
        {
            Player.Play(ConfigurePath);
        }

        /// <summary>關閉 F1 選單或角色資訊。</summary>
        public static void Close()
        {
            Player.Play(ClosePath);
        }

        /// <summary>程式結束時釋放音效裝置。</summary>
        public static void Shutdown()
        {
            player?.Dispose();
            player = null;
        }
    }
}
