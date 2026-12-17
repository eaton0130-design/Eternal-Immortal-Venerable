using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Windows.Forms;
using NAudio.Wave;

namespace AccessibleGridGame
{
    /// <summary>
    /// 劇情畫面（UserControl）。不再另開視窗，由 MainMenuForm 無縫切換進出。
    /// 沒有配音的句子走 ScreenReader.Speak；有配音的句子先讓 NVDA 閉嘴，再用 NAudio 播 wav。
    /// </summary>
    public class StoryView : UserControl
    {
        // 只要遊戲不關閉重開，播放過的劇情段落名稱都會被記在這裡
        private static readonly HashSet<string> playedChapters = new HashSet<string>();
        private static List<string> chapterOrder = new List<string>();

        /// <summary>給存檔使用的已播放章節快照。</summary>
        public static IReadOnlyCollection<string> PlayedChapterNames => playedChapters;

        /// <summary>查詢某章節是否已播放（供地圖事件判斷用）。</summary>
        public static bool HasPlayedChapter(string chapterName)
        {
            if (string.IsNullOrWhiteSpace(chapterName))
            {
                return false;
            }

            return playedChapters.Contains(chapterName);
        }

        /// <summary>讀檔時還原已播放章節，避免玩家被迫重看舊劇情。</summary>
        public static void RestorePlayedChapters(IEnumerable<string> chapters)
        {
            playedChapters.Clear();
            foreach (string chapter in chapters)
            {
                if (!string.IsNullOrWhiteSpace(chapter))
                {
                    playedChapters.Add(chapter);
                }
            }
        }

        /// <summary>新遊戲時清空已播放章節。</summary>
        public static void ResetPlayedChapters()
        {
            playedChapters.Clear();
        }

        /// <summary>
        /// 章節解鎖規則：story.json 裡排在前面的章節都播過，這一章才算解鎖。
        /// 這樣玩家就不會踩到「第五段」卻漏看「第三段」，劇情不會像被洗牌的撲克牌。
        /// </summary>
        public static bool IsChapterUnlocked(string chapterName)
        {
            EnsureChapterOrder();
            if (chapterOrder.Count == 0)
            {
                return true;
            }

            int index = chapterOrder.IndexOf(chapterName);
            if (index <= 0)
            {
                // 第一章、或不在清單裡的章節：不擋路，避免資料異常把人鎖死。
                return true;
            }

            for (int i = 0; i < index; i++)
            {
                if (!playedChapters.Contains(chapterOrder[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>回傳玩家還沒完成的前一章名稱；都解鎖時回傳 null。</summary>
        public static string? GetBlockingChapter(string chapterName)
        {
            EnsureChapterOrder();
            int index = chapterOrder.IndexOf(chapterName);
            if (index <= 0)
            {
                return null;
            }

            for (int i = 0; i < index; i++)
            {
                if (!playedChapters.Contains(chapterOrder[i]))
                {
                    return chapterOrder[i];
                }
            }

            return null;
        }

        private static void EnsureChapterOrder()
        {
            if (chapterOrder.Count > 0)
            {
                return;
            }

            try
            {
                string jsonPath = ResolveStoryPath();
                if (jsonPath.Length == 0)
                {
                    return;
                }

                string jsonContent = File.ReadAllText(jsonPath);
                using var document = JsonDocument.Parse(jsonContent);
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                {
                    return;
                }

                var names = new List<string>();
                foreach (JsonProperty property in document.RootElement.EnumerateObject())
                {
                    names.Add(property.Name);
                }

                chapterOrder = names;
            }
            catch
            {
                // 順序讀不到就不鎖章節，寧可放行也別把玩家卡死。
            }
        }

        private static string ResolveStoryPath()
        {
            string jsonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "story.json");
            if (File.Exists(jsonPath))
            {
                return jsonPath;
            }

            if (File.Exists("story.json"))
            {
                return "story.json";
            }

            return "";
        }

        private List<StoryEntry> currentEntries = new List<StoryEntry>();
        private List<string?> currentLines = new List<string?>();
        private int currentIndex;
        private StoryMusicCue? activeMusicCue;
        private List<StorySfxCue> activeSfx = new List<StorySfxCue>();
        private readonly SoundEffectPlayer sfxPlayer = new SoundEffectPlayer();
        private const string MainMusicSlot = "story:main";
        private string chapterName = "";
        private readonly Label lblDialogue;
        private readonly Label lblHint;
        private TeleportRequest? pendingTeleport;
        private bool finished;

        // NAudio 播放狀態：等語音講完才接受換句，並用 token 擋掉上一句的遲到事件
        private IWavePlayer? wavePlayer;
        private AudioFileReader? audioReader;
        private bool isPlayingVoice;
        private bool pendingAdvance;
        private int voiceToken;

        /// <summary>劇情結束時通知主 Form；有傳送指令時一併帶過去。</summary>
        public event Action<TeleportRequest?>? Completed;

        public StoryView()
        {
            this.BackColor = SystemColors.Control;

            lblDialogue = new Label();
            lblDialogue.Location = new Point(30, 35);
            lblDialogue.Size = new Size(440, 130);
            lblDialogue.Font = new Font("微軟正黑體", 13, FontStyle.Bold);
            lblDialogue.TabIndex = 0;
            lblDialogue.TabStop = true;
            lblDialogue.AccessibleName = "劇情對話";
            UpdateDialogueAccessibility();

            lblHint = new Label();
            SetHint(DefaultHint);
            lblHint.Location = new Point(30, 175);
            lblHint.AutoSize = true;
            lblHint.Font = new Font("微軟正黑體", 10);
            lblHint.ForeColor = Color.DimGray;

            this.Controls.Add(lblDialogue);
            this.Controls.Add(lblHint);
        }

        /// <summary>由主 Form 在切換到本畫面後呼叫，開始播放指定章節。</summary>
        public void Play(string targetChapter)
        {
            StopVoice();
            BackgroundMusic.StopAllStorySlots();
            chapterName = targetChapter;
            currentEntries = new List<StoryEntry>();
            currentLines = new List<string?>();
            currentIndex = 0;
            activeMusicCue = null;
            activeSfx = new List<StorySfxCue>();
            pendingTeleport = null;
            finished = false;
            UpdateDialogueAccessibility();
            SetHint(DefaultHint);
            lblDialogue.Focus();
            LoadAndStartStory();
        }

        /// <summary>
        /// 更新畫面文字。有 voice 就播配音（NVDA 先閉嘴，避免兩張嘴打架）；
        /// 沒有 voice 或音效檔出問題時，降級回原本的 NVDA 朗讀。
        /// </summary>
        private void Say(string text, string? voicePath = null)
        {
            lblDialogue.Text = text;
            lblDialogue.AccessibleName = text;

            if (GameSettings.VoiceEnabled && !string.IsNullOrWhiteSpace(voicePath))
            {
                PlayVoice(text, voicePath);
            }
            else
            {
                StopVoice();
                ScreenReader.Speak(text);
            }
        }

        private void SetHint(string text)
        {
            lblHint.Text = text;
            lblHint.AccessibleName = "劇情操作提示";
            lblHint.AccessibleDescription = text;
        }

        /// <summary>依配音開關決定提示，避免配音關閉時還教玩家按 V。</summary>
        private static string DefaultHint => GameSettings.VoiceEnabled
            ? "操作提示：Enter 下一句，R 用 NVDA 重聽文字，V 重聽配音"
            : "操作提示：Enter 下一句，R 用 NVDA 重聽文字（配音已在設定中關閉）";

        /// <summary>配音關閉時，朗讀畫面的無障礙說明不該再提到 V 鍵。</summary>
        private void UpdateDialogueAccessibility()
        {
            lblDialogue.AccessibleDescription = GameSettings.VoiceEnabled
                ? "顯示目前劇情句子，按 Enter 換下一句，按 R 用 NVDA 重聽文字，按 V 重聽配音"
                : "顯示目前劇情句子，按 Enter 換下一句，按 R 用 NVDA 重聽文字；配音已在設定中關閉";
        }

        /// <summary>停止目前語音並釋放資源，同時讓還在路上的完成事件失效。</summary>
        private void StopVoice()
        {
            voiceToken++;
            isPlayingVoice = false;
            pendingAdvance = false;

            try
            {
                wavePlayer?.Stop();
            }
            catch
            {
                // 音效裝置臨時消失也不該讓劇情崩掉。
            }

            DisposeVoice();
        }

        private void DisposeVoice()
        {
            try
            {
                wavePlayer?.Dispose();
            }
            catch
            {
                // 靜默降級。
            }
            finally
            {
                wavePlayer = null;
            }

            try
            {
                audioReader?.Dispose();
            }
            catch
            {
                // 靜默降級。
            }
            finally
            {
                audioReader = null;
            }
        }

        /// <summary>用 NAudio 播放角色配音；檔案不存在或格式不對時自動改回 NVDA 唸字。</summary>
        private void PlayVoice(string fallbackText, string voicePath)
        {
            if (!GameSettings.VoiceEnabled)
            {
                StopVoice();
                ScreenReader.Speak(fallbackText);
                SetHint("配音已在設定中關閉，已用 NVDA 朗讀文字。");
                return;
            }

            StopVoice();
            int token = voiceToken;

            // 玩家選擇「只播配音」：先叫 NVDA 閉嘴，文字仍留在畫面上給低視角玩家看。
            ScreenReader.Stop();

            string fullPath = Path.IsPathRooted(voicePath)
                ? voicePath
                : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, voicePath);

            if (!File.Exists(fullPath))
            {
                ScreenReader.Speak(fallbackText);
                SetHint("配音檔還沒準備好，已用 NVDA 朗讀文字；按 V 可再試一次。");
                return;
            }

            try
            {
                audioReader = new AudioFileReader(fullPath);
                wavePlayer = new WaveOut();
                wavePlayer.Init(audioReader);
                wavePlayer.PlaybackStopped += (_, _) => OnPlaybackStopped(token);
                wavePlayer.Play();
                isPlayingVoice = true;
                SetHint("配音播放中，播放完畢後按 Enter 繼續。");
            }
            catch (Exception)
            {
                // 音檔壞了、沒有音效裝置都當成沒配音，劇情照樣能走。
                DisposeVoice();
                ScreenReader.Speak(fallbackText);
                SetHint("配音播放失敗，已用 NVDA 朗讀文字；按 V 可再試一次。");
            }
        }

        /// <summary>語音播完（背景執行緒）後，回到 UI 執行緒處理排隊的換句。</summary>
        private void OnPlaybackStopped(int token)
        {
            if (token != voiceToken || IsDisposed || !IsHandleCreated)
            {
                return;
            }

            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => OnVoiceFinishedOnUiThread(token)));
            }
            else
            {
                OnVoiceFinishedOnUiThread(token);
            }
        }

        private void OnVoiceFinishedOnUiThread(int token)
        {
            if (token != voiceToken || finished)
            {
                return;
            }

            isPlayingVoice = false;
            DisposeVoice();

            if (pendingAdvance)
            {
                // 玩家在語音播放中按過 Enter：等它講完再自動換句，不漏聽也不卡住。
                pendingAdvance = false;
                SetHint(DefaultHint);
                Advance();
            }
            else
            {
                SetHint("配音播放完畢：Enter 下一句，R 用 NVDA 重聽文字，V 重聽配音。");
            }
        }

        private void Complete()
        {
            if (finished)
            {
                return;
            }

            finished = true;
            BackgroundMusic.StopAllStorySlots();
            StopVoice();
            Completed?.Invoke(pendingTeleport);
        }

        private void LoadAndStartStory()
        {
            // 1. 檢查這段劇情是否已經播放過（本次執行期間不重複觸發）
            if (playedChapters.Contains(chapterName))
            {
                Say($"「{chapterName}」已經體驗過了，無法再次觸發（重開遊戲後重置）。");
                Complete();
                return;
            }

            // 1.5 順序鎖：前一章沒看完，後面的先排隊，別插隊。
            string? blockingChapter = GetBlockingChapter(chapterName);
            if (blockingChapter != null)
            {
                Say($"現在還不能觸發「{chapterName}」，要先完成「{blockingChapter}」。");
                Complete();
                return;
            }

            // 2. 讀取 story.json 檔案
            string jsonPath = ResolveStoryPath();
            if (jsonPath.Length == 0)
            {
                Say("找不到 story.json 劇情檔案！請確認檔案放在程式同目錄下。");
                Complete();
                return;
            }

            try
            {
                string jsonContent = File.ReadAllText(jsonPath);
                using var document = JsonDocument.Parse(jsonContent);

                if (document.RootElement.TryGetProperty(chapterName, out var chapterElement)
                    && chapterElement.ValueKind == JsonValueKind.Array)
                {
                    currentEntries = TeleportEngine.ParseEntries(chapterElement);

                    // 從結尾找出傳送指令（可在章節最後加入 { "teleport": {...} }）
                    pendingTeleport = currentEntries.FindLast(e => e.IsTeleport)?.Teleport;

                    // 只保留文字句子用來播放
                    currentEntries = currentEntries.FindAll(e => !e.IsTeleport);

                    // 配樂改由 story_music.json 決定：
                    // 整段播、某句開始、某句停止、音量與循環都是資料，不再是 C# 常數。
                    Dictionary<string, StoryMusicCue> musicTable = StoryMusic.Load();
                    activeMusicCue = musicTable.TryGetValue(chapterName, out StoryMusicCue? cue) ? cue : null;

                    // 音效改由 story_sfx.json 決定：哪一句播哪個檔、多大聲，全是資料不是常數。
                    Dictionary<string, List<StorySfxCue>> sfxTable = StorySfx.Load();
                    activeSfx = sfxTable.TryGetValue(chapterName, out List<StorySfxCue>? sfxCues)
                        ? sfxCues
                        : new List<StorySfxCue>();
                    foreach (StorySfxCue sfxCue in activeSfx)
                    {
                        sfxPlayer.Prepare(sfxCue.Sound);
                    }

                    currentLines = new List<string?>();
                    foreach (StoryEntry entry in currentEntries)
                    {
                        currentLines.Add(entry.Text);
                    }

                    if (currentEntries.Count > 0)
                    {
                        currentIndex = 0;
                        UpdateMusic();
                        UpdateSfx();
                        Say(currentEntries[0].Text ?? "", currentEntries[0].Voice);
                    }
                    else if (pendingTeleport != null)
                    {
                        // 章節只有傳送指令、沒有文字：直接通知主 Form 傳送
                        Complete();
                    }
                    else
                    {
                        // 章節尚未撰寫（例如先留空佔位的「第二段」）：安全離開
                        Say($"「{chapterName}」劇情尚未撰寫。");
                        Complete();
                    }
                }
                else
                {
                    Say($"在 story.json 中找不到「{chapterName}」的劇情資料。");
                    Complete();
                }
            }
            catch (Exception ex)
            {
                Say($"讀取劇情 JSON 失敗：{ex.Message}");
                Complete();
            }
        }

        private void Advance()
        {
            currentIndex++;

            if (currentIndex < currentEntries.Count)
            {
                UpdateMusic();
                UpdateSfx();
                Say(currentEntries[currentIndex].Text ?? "", currentEntries[currentIndex].Voice);
            }
            else
            {
                UpdateMusic();
                playedChapters.Add(chapterName);
                Say("本段劇情結束。");
                Complete();
            }
        }

        /// <summary>
        /// 每換一句就問一次 story_music.json：現在該播、該停，還是這章根本沒配樂。
        /// 播到最後一句會在這裡停掉；接著主 Form 的 Completed 事件會讓地圖接手它自己的音樂。
        /// </summary>
        private void UpdateMusic()
        {
            if (finished || activeMusicCue == null || currentIndex < 0 || currentIndex >= currentLines.Count)
            {
                BackgroundMusic.StopAllStorySlots();
                return;
            }

            UpdateMusicTrack(MainMusicSlot, activeMusicCue, currentLines, currentIndex);

            for (int i = 0; i < activeMusicCue.Layers.Count; i++)
            {
                UpdateMusicTrack($"story:layer:{i}", activeMusicCue.Layers[i], currentLines, currentIndex);
            }
        }

        /// <summary>
        /// 一條音軌各自判斷 startAt／stopAt，並播在自己的插槽。
        /// 同一插槽同一首只調音量，避免每按一次 Enter 就把旋律重頭斬掉。
        /// </summary>
        private static void UpdateMusicTrack(
            string slot,
            StoryMusicCue cue,
            IReadOnlyList<string?> lines,
            int currentIndex)
        {
            bool shouldPlay = StoryMusic.ShouldPlay(
                cue,
                lines,
                currentIndex,
                out int _,
                out int _);

            if (!shouldPlay)
            {
                BackgroundMusic.Stop(slot);
                return;
            }

            BackgroundMusic.Play(
                slot,
                cue.Music,
                StoryMusic.ResolveVolume(cue),
                cue.Loop);
        }

        /// <summary>
        /// 只有 Enter 走到新句子才音效；R／V 重聽刻意不叫，免得同一句被音效轟三次。
        /// 寫在 story_sfx.json 的每筆 cue 各自比對句子，命中就播，沒命中就安靜。
        /// </summary>
        private void UpdateSfx()
        {
            if (finished || activeSfx.Count == 0
                || currentIndex < 0 || currentIndex >= currentLines.Count)
            {
                return;
            }

            string? line = currentLines[currentIndex];
            foreach (StorySfxCue cue in activeSfx)
            {
                if (StorySfx.Matches(cue, line))
                {
                    sfxPlayer.Play(cue.Sound, StorySfx.ResolveVolume(cue));
                }
            }
        }

        /// <summary>R 鍵：中斷配音，改由 NVDA 把目前句子念一次（沒配音的句子也適用）。</summary>
        private void ReplayText()
        {
            if (currentIndex >= currentEntries.Count)
            {
                ScreenReader.Speak("已經是最後一句，按 Enter 結束本段劇情。");
                return;
            }

            StopVoice();
            string text = currentEntries[currentIndex].Text ?? "";
            lblDialogue.Text = text;
            lblDialogue.AccessibleName = text;
            ScreenReader.Speak(text);
            SetHint(GameSettings.VoiceEnabled
                ? "已用 NVDA 重聽文字；按 V 重聽配音，按 Enter 繼續下一句。"
                : "已用 NVDA 重聽文字；按 Enter 繼續下一句。");
        }

        /// <summary>V 鍵：重播目前句子的配音；沒有配音或檔案失效時自動降級回 NVDA 朗讀。</summary>
        private void ReplayVoice()
        {
            if (currentIndex >= currentEntries.Count)
            {
                ScreenReader.Speak("已經是最後一句，按 Enter 結束本段劇情。");
                return;
            }

            StoryEntry entry = currentEntries[currentIndex];
            string text = entry.Text ?? "";
            lblDialogue.Text = text;
            lblDialogue.AccessibleName = text;

            if (!GameSettings.VoiceEnabled)
            {
                StopVoice();
                ScreenReader.Speak("配音已在設定中關閉，按 R 可重聽文字。");
                SetHint("配音已在設定中關閉；按 R 用 NVDA 重聽文字，按 Enter 繼續下一句。");
                return;
            }

            if (string.IsNullOrWhiteSpace(entry.Voice))
            {
                StopVoice();
                ScreenReader.Speak(text);
                SetHint("這句還沒有配音，已用 NVDA 朗讀文字；按 R 可再聽一次。");
                return;
            }

            PlayVoice(text, entry.Voice);
        }

        /// <summary>由唯一的 Form 統一轉送鍵盤事件。</summary>
        public void HandleKey(KeyEventArgs e)
        {
            if (finished)
            {
                return;
            }

            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;

                if (isPlayingVoice)
                {
                    // 語音還在講：先排隊，播完自動換句。玩家按了有反應，才不會以為當機。
                    pendingAdvance = true;
                    SetHint("配音播放中，結束後將自動換下一句，請稍候…");
                    return;
                }

                Advance();
            }
            else if (e.KeyCode == Keys.R)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;

                if (isPlayingVoice)
                {
                    // 配音還沒講完，不讓玩家插隊中斷；用 NVDA 回一句吐槽，按幾次就嗆幾次。
                    SetHint("系統提示：播放配音呢，你吵什麼吵，等配音播完再按。");
                    ScreenReader.Speak("系統提示：播放配音呢，你吵什麼吵，等配音播完再按。");
                    return;
                }

                ReplayText();
            }
            else if (e.KeyCode == Keys.V)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;

                if (isPlayingVoice)
                {
                    SetHint("系統提示：播放配音呢，你要叫它重播你等它播完在按。");
                    ScreenReader.Speak("系統提示：播放配音呢，你要叫它重播你等它播完在按。");
                    return;
                }

                ReplayVoice();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                StopVoice();
                sfxPlayer.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
