using System;
using System.Collections.Generic;
using System.IO;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace AccessibleGridGame
{
    /// <summary>
    /// 背景音樂播放器：同一個時間只播一首，支援無限循環。
    /// 預設音量 20%，避免把 NVDA 或角色配音蓋掉。
    /// </summary>
    public sealed class BackgroundMusicPlayer : IDisposable
    {
        public const float DefaultVolume = 0.2f;

        private WaveOut? output;
        private AudioFileReader? reader;
        private VolumeSampleProvider? volumeProvider;
        private string? currentSpec;
        private float currentVolume = DefaultVolume;
        private bool currentLoop = true;
        private bool disposed;

        /// <summary>播放指定音樂；傳入 null 或空字串會停止目前音樂。</summary>
        public void Play(string? spec, float volume = DefaultVolume, bool loop = true)
        {
            if (disposed)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(spec))
            {
                Stop();
                return;
            }

            // 同一首還在播就不要重新開檔，否則每次回到地圖都會從頭開始。
            if (!string.IsNullOrWhiteSpace(currentSpec)
                && string.Equals(currentSpec, spec, StringComparison.OrdinalIgnoreCase)
                && output != null
                && output.PlaybackState == PlaybackState.Playing
                && loop == currentLoop)
            {
                // 同一首但音量不同時，直接調音量，不要讓音樂重頭來一遍。
                if (volumeProvider != null && Math.Abs(currentVolume - volume) > 0.0005f)
                {
                    currentVolume = Math.Clamp(volume, 0f, 1f);
                    volumeProvider.Volume = currentVolume;
                }

                return;
            }

            Stop();

            string? path = ResolvePath(spec);
            if (path == null)
            {
                return;
            }

            try
            {
                reader = new AudioFileReader(path);

                // loop=false 時直接吃 reader，播完就安靜；LoopingSampleProvider 才會一直繞回去。
                ISampleProvider source = loop ? new LoopingSampleProvider(reader) : reader;
                volumeProvider = new VolumeSampleProvider(source)
                {
                    Volume = Math.Clamp(volume, 0f, 1f)
                };

                output = new WaveOut
                {
                    BufferMilliseconds = 200,
                    NumberOfBuffers = 3
                };
                output.Init(volumeProvider);
                output.Play();
                currentSpec = spec;
                currentVolume = volumeProvider.Volume;
                currentLoop = loop;
            }
            catch
            {
                // 音樂是氣氛加分項，檔案壞掉或沒有音效裝置都不該讓遊戲崩掉。
                Stop();
            }
        }

        public void Stop()
        {
            currentSpec = null;
            volumeProvider = null;
            currentVolume = DefaultVolume;
            currentLoop = true;

            try
            {
                output?.Stop();
            }
            catch
            {
                // 音效裝置臨時消失時忽略即可。
            }

            try
            {
                output?.Dispose();
            }
            catch
            {
                // 同上。
            }
            finally
            {
                output = null;
            }

            try
            {
                reader?.Dispose();
            }
            catch
            {
                // 同上。
            }
            finally
            {
                reader = null;
            }
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            Stop();
        }

        /// <summary>支援絕對路徑、專案根目錄相對路徑，以及只寫檔名（自動到 music/ 找）。</summary>
        private static string? ResolvePath(string spec)
        {
            string cleaned = spec.Trim().Replace('/', Path.DirectorySeparatorChar);
            var candidates = new List<string>();

            if (Path.IsPathRooted(cleaned))
            {
                candidates.Add(cleaned);
            }
            else
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                candidates.Add(Path.Combine(baseDir, cleaned));
                candidates.Add(Path.Combine(baseDir, "music", cleaned));
                candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), cleaned));
                candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), "music", cleaned));
            }

            foreach (string candidate in candidates)
            {
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        /// <summary>讀到檔尾就跳回開頭，讓背景音樂無限循環。</summary>
        private sealed class LoopingSampleProvider : ISampleProvider
        {
            private readonly AudioFileReader reader;

            public LoopingSampleProvider(AudioFileReader reader)
            {
                this.reader = reader;
                WaveFormat = reader.WaveFormat;
            }

            public WaveFormat WaveFormat { get; }

            public int Read(Span<float> buffer)
            {
                int total = 0;

                while (total < buffer.Length)
                {
                    int read = reader.Read(buffer.Slice(total));
                    if (read > 0)
                    {
                        total += read;
                        continue;
                    }

                    // 空檔案或解碼失敗：不要再原地打轉。
                    if (reader.Position == 0)
                    {
                        break;
                    }

                    reader.Position = 0;
                }

                return total;
            }
        }
    }

    /// <summary>
    /// 全域背景音樂：預設插槽給地圖/選單共用（同一時間一首，互不打架），
    /// 也支援具名插槽讓劇情把多條音軌疊起來（BGM + 環境音 + 砍殺氛圍之類）。
    /// </summary>
    public static class BackgroundMusic
    {
        private const string DefaultSlot = "__default__";
        private static readonly Dictionary<string, BackgroundMusicPlayer> players =
            new Dictionary<string, BackgroundMusicPlayer>(StringComparer.Ordinal);

        private static BackgroundMusicPlayer GetPlayer(string slot)
        {
            if (!players.TryGetValue(slot, out BackgroundMusicPlayer? player))
            {
                player = new BackgroundMusicPlayer();
                players[slot] = player;
            }

            return player;
        }

        public static void Play(
            string? spec,
            float volume = BackgroundMusicPlayer.DefaultVolume,
            bool loop = true)
        {
            Play(DefaultSlot, spec, volume, loop);
        }

        /// <summary>播放到指定插槽；同插槽同一首只調音量不重播，不同插槽可同時響。</summary>
        public static void Play(
            string slot,
            string? spec,
            float volume = BackgroundMusicPlayer.DefaultVolume,
            bool loop = true)
        {
            if (string.IsNullOrWhiteSpace(slot))
            {
                slot = DefaultSlot;
            }

            if (string.IsNullOrWhiteSpace(spec))
            {
                Stop(slot);
                return;
            }

            GetPlayer(slot).Play(spec, volume, loop);
        }

        public static void Stop()
        {
            Stop(DefaultSlot);
        }

        public static void Stop(string slot)
        {
            if (string.IsNullOrWhiteSpace(slot))
            {
                slot = DefaultSlot;
            }

            if (players.TryGetValue(slot, out BackgroundMusicPlayer? player))
            {
                player.Stop();
            }
        }

        /// <summary>
        /// 停掉所有劇情插槽（劇情結束/切場景時用），保留預設插槽讓地圖音樂無縫接手。
        /// </summary>
        public static void StopAllStorySlots()
        {
            var slots = new List<string>();
            foreach (string slot in players.Keys)
            {
                if (!string.Equals(slot, DefaultSlot, StringComparison.Ordinal))
                {
                    slots.Add(slot);
                }
            }

            foreach (string slot in slots)
            {
                players[slot].Stop();
            }
        }

        public static void Shutdown()
        {
            foreach (BackgroundMusicPlayer player in players.Values)
            {
                player.Dispose();
            }

            players.Clear();
        }
    }
}
