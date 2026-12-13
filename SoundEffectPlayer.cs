using System;
using System.Collections.Generic;
using System.IO;
using NAudio.Vorbis;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace AccessibleGridGame
{
    /// <summary>
    /// 短音效播放器（腳步聲、選單音效共用同一套機制）。
    /// 只用一個常駐的 WaveOut + BufferedWaveProvider，播放時把「已解碼好的 PCM」
    /// 直接丟進緩衝區重播，避免每次發聲都重新開啟音效裝置造成的延遲與爆音。
    /// 播放不會呼叫 ScreenReader.Stop()，所以音效會和語音播報同時存在。
    /// </summary>
    public sealed class SoundEffectPlayer : IDisposable
    {
        private const int TargetSampleRate = 44100;
        private const float MaxClipSeconds = 3f;

        private readonly Dictionary<string, byte[]> pcmCache =
            new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> failedPaths =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private WaveOut? output;
        private BufferedWaveProvider? buffer;
        private string? preparedSpec;
        private bool disposed;

        /// <summary>切換場景時先解碼並暖機，讓第一個音效沒有額外延遲；檔案不存在就安靜跳過。</summary>
        public void Prepare(string? spec)
        {
            if (disposed || string.IsNullOrWhiteSpace(spec))
            {
                return;
            }

            if (string.Equals(preparedSpec, spec, StringComparison.OrdinalIgnoreCase) && buffer != null)
            {
                return;
            }

            preparedSpec = spec;

            try
            {
                byte[]? pcm = GetPcm(spec);
                if (pcm == null)
                {
                    return;
                }

                EnsureDevice();
                buffer!.ClearBuffer();
            }
            catch
            {
                // 音效只是點綴，任何錯誤都不該影響遊戲流程。
                buffer = null;
            }
        }

        /// <summary>
        /// 播放一次音效；同一瞬間的多次播放會以最新一個為準。
        /// volume 只影響這一次播放，用來把特別小聲的音效（例如 choice.ogg）單獨拉高。
        /// </summary>
        public void Play(string? spec, float volume = 1f)
        {
            if (disposed || string.IsNullOrWhiteSpace(spec))
            {
                return;
            }

            try
            {
                if (!string.Equals(preparedSpec, spec, StringComparison.OrdinalIgnoreCase) || buffer == null)
                {
                    Prepare(spec);
                }

                if (buffer == null)
                {
                    return;
                }

                byte[]? pcm = GetPcm(spec);
                if (pcm == null)
                {
                    return;
                }

                EnsureDevice();
                if (buffer == null)
                {
                    return;
                }

                byte[] playable = ApplyVolume(pcm, volume);

                // 從頭重播：清空殘留的上一段，再塞入完整的音效。
                buffer.ClearBuffer();
                buffer.AddSamples(playable, 0, playable.Length);

                if (output != null && output.PlaybackState != PlaybackState.Playing)
                {
                    output.Play();
                }
            }
            catch
            {
                // 同上，靜默降級。
            }
        }

        /// <summary>把 16-bit PCM 樣本乘上指定倍率，並防止破音。</summary>
        private static byte[] ApplyVolume(byte[] pcm, float volume)
        {
            if (volume <= 0f)
            {
                return Array.Empty<byte>();
            }

            if (Math.Abs(volume - 1f) < 0.001f)
            {
                return pcm;
            }

            byte[] adjusted = new byte[pcm.Length];
            for (int i = 0; i + 1 < pcm.Length; i += 2)
            {
                short sample = (short)(pcm[i] | (pcm[i + 1] << 8));
                int scaled = (int)Math.Round(sample * volume);
                if (scaled > short.MaxValue)
                {
                    scaled = short.MaxValue;
                }
                else if (scaled < short.MinValue)
                {
                    scaled = short.MinValue;
                }

                adjusted[i] = (byte)(scaled & 0xFF);
                adjusted[i + 1] = (byte)((scaled >> 8) & 0xFF);
            }

            return adjusted;
        }

        private void EnsureDevice()
        {
            if (buffer != null)
            {
                return;
            }

            var newBuffer = new BufferedWaveProvider(
                new WaveFormat(TargetSampleRate, 16, 1),
                TimeSpan.FromSeconds(1))
            {
                DiscardOnBufferOverflow = true
            };

            var newOutput = new WaveOut
            {
                BufferMilliseconds = 40,
                NumberOfBuffers = 2
            };

            try
            {
                newOutput.Init(newBuffer);
            }
            catch
            {
                newOutput.Dispose();
                throw;
            }

            buffer = newBuffer;
            output = newOutput;
        }

        /// <summary>把檔案解碼成 44.1 kHz、16-bit、單聲道 PCM；找不到或格式怪異回傳 null。</summary>
        private byte[]? GetPcm(string spec)
        {
            string? path = ResolvePath(spec);
            if (path == null || failedPaths.Contains(spec))
            {
                return null;
            }

            if (pcmCache.TryGetValue(spec, out byte[]? cached))
            {
                return cached;
            }

            try
            {
                byte[] pcm = DecodeToPcm16(path);
                pcmCache[spec] = pcm;
                return pcm;
            }
            catch
            {
                failedPaths.Add(spec);
                return null;
            }
        }

        private static byte[] DecodeToPcm16(string path)
        {
            WaveStream reader = path.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase)
                ? new VorbisWaveReader(path)
                : new AudioFileReader(path);

            using (reader)
            {
                ISampleProvider samples = reader.ToSampleProvider();

                if (samples.WaveFormat.Channels == 2)
                {
                    samples = new StereoToMonoSampleProvider(samples)
                    {
                        LeftVolume = 0.5f,
                        RightVolume = 0.5f
                    };
                }
                else if (samples.WaveFormat.Channels > 2)
                {
                    // 多聲道檔案直接取前兩聲道混成單聲道，避免格式不合。
                    samples = new StereoToMonoSampleProvider(
                        new ChannelSelectSampleProvider(samples, 2))
                    {
                        LeftVolume = 0.5f,
                        RightVolume = 0.5f
                    };
                }

                if (samples.WaveFormat.SampleRate != TargetSampleRate)
                {
                    samples = new WdlResamplingSampleProvider(samples, TargetSampleRate);
                }

                const float gain = 0.75f;
                int maxSamples = (int)(TargetSampleRate * MaxClipSeconds);
                var floats = new float[4096];
                using var ms = new MemoryStream();

                int total = 0;
                int read;
                while (total < maxSamples && (read = samples.Read(floats.AsSpan(0, floats.Length))) > 0)
                {
                    if (read > maxSamples - total)
                    {
                        read = maxSamples - total;
                    }

                    for (int i = 0; i < read; i++)
                    {
                        float value = floats[i] * gain;
                        if (value > 1f) value = 1f;
                        else if (value < -1f) value = -1f;

                        short pcm16 = (short)(value * short.MaxValue);
                        ms.WriteByte((byte)(pcm16 & 0xFF));
                        ms.WriteByte((byte)((pcm16 >> 8) & 0xFF));
                    }

                    total += read;
                }

                return ms.ToArray();
            }
        }

        /// <summary>支援絕對路徑、專案根目錄相對路徑，以及只寫檔名（自動到 sounds/、sounds/footsteps/ 找）。</summary>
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
                candidates.Add(Path.Combine(baseDir, "sounds", cleaned));
                candidates.Add(Path.Combine(baseDir, "sounds", "footsteps", cleaned));

                // 開發時從專案目錄啟動也能直接吃到原始音檔。
                candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), cleaned));
                candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), "sounds", cleaned));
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

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;

            try
            {
                output?.Stop();
            }
            catch
            {
                // 關閉時裝置可能已被移除，忽略即可。
            }

            output?.Dispose();
            output = null;
            buffer = null;
        }

        /// <summary>把多聲道樣本只留下前兩聲道，交給 StereoToMonoSampleProvider 混音。</summary>
        private sealed class ChannelSelectSampleProvider : ISampleProvider
        {
            private readonly ISampleProvider source;
            private readonly int channels;
            private readonly float[] sourceBuffer = new float[8192];

            public ChannelSelectSampleProvider(ISampleProvider source, int channels)
            {
                this.source = source;
                this.channels = channels;
                WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate, channels);
            }

            public WaveFormat WaveFormat { get; }

            public int Read(Span<float> buffer)
            {
                int required = (buffer.Length / channels) * source.WaveFormat.Channels;
                int wanted = required > sourceBuffer.Length ? sourceBuffer.Length : required;
                if (wanted <= 0)
                {
                    return 0;
                }

                int read = source.Read(sourceBuffer.AsSpan(0, wanted));
                int frames = read / source.WaveFormat.Channels;
                int written = frames * channels;

                for (int frame = 0; frame < frames; frame++)
                {
                    int src = frame * source.WaveFormat.Channels;
                    int dst = frame * channels;
                    for (int ch = 0; ch < channels; ch++)
                    {
                        buffer[dst + ch] = sourceBuffer[src + ch];
                    }
                }

                return written;
            }
        }
    }
}
