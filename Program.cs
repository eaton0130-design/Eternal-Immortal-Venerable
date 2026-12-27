using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace AccessibleGridGame
{
    /// <summary>
    /// 主選單畫面。它不是視窗，而是被嵌在唯一 Form 裡的 UserControl。
    /// </summary>
    public class MenuView : UserControl
    {
        private readonly Button[] menuButtons;
        private readonly Button btnSettings;
        private int selectedIndex;

        public event Action? ContinueRequested;
        public event Action? NewGameRequested;
        public event Action? BattleModeRequested;
        public event Action? SettingsRequested;
        public event Action? ExitRequested;

        public MenuView()
        {
            this.BackColor = SystemColors.Control;

            Label lblTitle = new Label();
            lblTitle.Text = "八荒大陸";
            lblTitle.Font = new Font("微軟正黑體", 18, FontStyle.Bold);
            lblTitle.Location = new Point(115, 25);
            lblTitle.AutoSize = true;
            lblTitle.TabIndex = 0;

            string[] labels = { "繼續遊戲(&C)", "新遊戲(&N)", "純戰鬥模式(&B)", "設定(&O)", "結束遊戲(&Q)" };
            string[] accessibleNames = { "繼續遊戲", "新遊戲", "純戰鬥模式", "設定", "結束遊戲" };
            string[] descriptions =
            {
                "按下 Enter 讀取上次的存檔進度",
                "按下 Enter 重新開始遊戲；已有存檔時會先自動備份舊進度",
                "按下 Enter 進入純戰鬥模式，用葉凌天選擇對手進行即時戰鬥，所有技能全解鎖",
                "按下 Enter 開啟設定選單",
                "按下 Enter 關閉並離開遊戲"
            };

            menuButtons = new Button[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                Button btn = new Button();
                btn.Text = labels[i];
                btn.Location = new Point(80, 78 + i * 50);
                btn.Size = new Size(180, 42);
                btn.Font = new Font("微軟正黑體", 12);
                btn.TabIndex = i + 1;
                btn.AccessibleName = accessibleNames[i];
                btn.AccessibleDescription = descriptions[i];
                btn.GotFocus += (_, _) =>
                {
                    selectedIndex = index;
                    ScreenReader.Speak($"{accessibleNames[index]}。{descriptions[index]}");
                };

                menuButtons[i] = btn;
                this.Controls.Add(btn);
            }

            btnSettings = menuButtons[3];

            // 繼續遊戲：沒有存檔時直接給玩家明確提示，不要讓他對著空氣按 Enter。
            menuButtons[0].Click += (_, _) =>
            {
                if (!SaveGame.Exists)
                {
                    UiSounds.Choice();
                    ScreenReader.Speak("目前沒有存檔。請選擇新遊戲開始冒險。");
                    return;
                }

                UiSounds.Configure();
                ContinueRequested?.Invoke();
            };

            // 新遊戲：舊存檔會由主 Form 自動備份後再重新開始。
            menuButtons[1].Click += (_, _) =>
            {
                UiSounds.Configure();
                NewGameRequested?.Invoke();
            };

            menuButtons[2].Click += (_, _) =>
            {
                UiSounds.Configure();
                BattleModeRequested?.Invoke();
            };

            btnSettings.Click += (_, _) =>
            {
                UiSounds.Configure();
                SettingsRequested?.Invoke();
            };
            menuButtons[4].Click += async (_, _) =>
            {
                UiSounds.Configure();
                ScreenReader.Speak("結束遊戲。");
                // 留一點時間讓確認音效被聽見，再真的關閉程式。
                await Task.Delay(250);
                ExitRequested?.Invoke();
            };
        }

        /// <summary>主選單回到最前面：有存檔就停在「繼續遊戲」，沒有就停在「新遊戲」。</summary>
        public void FocusDefault()
        {
            selectedIndex = SaveGame.Exists ? 0 : 1;
            menuButtons[selectedIndex].Focus();
        }

        /// <summary>從設定畫面返回時，把焦點停在「設定」，玩家比較不會迷路。</summary>
        public void FocusSettings()
        {
            selectedIndex = 3;
            btnSettings.Focus();
        }

        /// <summary>由唯一的 Form 統一轉送鍵盤事件。</summary>
        public void HandleKey(KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Up && e.KeyCode != Keys.Down)
            {
                return;
            }

            // 四顆按鈕循環移動；Enter 留給按鈕自己觸發 Click。
            e.Handled = true;
            e.SuppressKeyPress = true;
            int delta = e.KeyCode == Keys.Up ? -1 : 1;
            selectedIndex = (selectedIndex + delta + menuButtons.Length) % menuButtons.Length;
            menuButtons[selectedIndex].Focus();
            UiSounds.Choice();
        }
    }

    /// <summary>
    /// 唯一的視窗：主選單、劇情、地圖、遊戲選單、角色資訊都在這裡面無縫切換，不另開任何視窗。
    /// 標題固定為「八荒大陸」，不透露目前是哪一種畫面。
    /// </summary>
    public class MainMenuForm : Form
    {
        // 主選單的音樂走「氣氛底噪」路線，比地圖的 20% 再低一點，避免和 NVDA 導航互相蓋台。
        private const string MainMenuMusicPath = "music/main menu.mp3";
        private const float MainMenuMusicVolume = 0.15f;

        private readonly MenuView menuView;
        private readonly StoryView storyView;
        private readonly MapView mapView;
        private readonly GameMenuView gameMenuView;
        private readonly CharacterView characterView;
        private readonly BagView bagView;
        private readonly EquipmentView equipmentView;
        private readonly SkillsView skillsView;
        private readonly QuestView questView;
        private readonly SettingsView settingsView;
        private readonly BattleView battleView;
        private readonly CompanionView companionView;
        private readonly List<UserControl> allViews;
        private UserControl? currentView;

        // 劇情結束後要回主選單還是回地圖
        private bool storyReturnToMap;
        private string activeSideQuestStoryId = "";
        private bool activeSideQuestStoryIsTurnIn;

        public MainMenuForm()
        {
            this.Text = "八荒大陸";
            this.Size = new Size(600, 480);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.KeyPreview = true;
            this.KeyDown += MainForm_KeyDown;
            this.FormClosing += MainForm_FormClosing;

            menuView = new MenuView();
            storyView = new StoryView();
            mapView = new MapView();
            gameMenuView = new GameMenuView();
            characterView = new CharacterView();
            bagView = new BagView();
            equipmentView = new EquipmentView();
            skillsView = new SkillsView();
            questView = new QuestView();
            settingsView = new SettingsView();
            battleView = new BattleView();
            companionView = new CompanionView();

            allViews = new List<UserControl> { menuView, storyView, mapView, gameMenuView, characterView, bagView, equipmentView, skillsView, questView, settingsView, battleView, companionView };

            menuView.ContinueRequested += ContinueGame;
            menuView.NewGameRequested += StartNewGame;
            menuView.BattleModeRequested += ShowBattleMode;
            menuView.SettingsRequested += ShowSettings;
            menuView.ExitRequested += () => Application.Exit();

            storyView.Completed += OnStoryCompleted;
            storyView.DecisionChanged += SaveProgress;

            mapView.ExitRequested += () =>
            {
                SaveProgress();
                ShowMenu();
            };
            mapView.StoryRequested += chapter => StartStory(chapter, true);
            mapView.SideStoryRequested += (chapter, questId, isTurnIn) => StartSideQuestStory(chapter, questId, isTurnIn);
            mapView.MenuRequested += ShowGameMenu;
            mapView.ProgressChanged += SaveProgress;

            gameMenuView.ItemSelected += OnGameMenuItemSelected;
            gameMenuView.SaveRequested += SaveFromGameMenu;
            gameMenuView.BackRequested += ReturnToMap;
            skillsView.BackRequested += ReturnToGameMenu;
            questView.BackRequested += ReturnToGameMenu;
            questView.ProgressChanged += SaveProgress;
            characterView.BackRequested += ShowGameMenu;
            bagView.BackRequested += ShowGameMenu;
            bagView.Changed += SaveProgress;
            equipmentView.BackRequested += ShowGameMenu;
            equipmentView.Changed += SaveProgress;
            settingsView.BackRequested += ReturnFromSettings;
            battleView.BackRequested += ShowMenu;
            companionView.BackRequested += ReturnToGameMenu;
            companionView.ProgressChanged += SaveProgress;

            foreach (UserControl view in allViews)
            {
                view.Dock = DockStyle.Fill;
                view.Visible = false;
                this.Controls.Add(view);
            }

            ShowMenu();
        }

        private void MainForm_KeyDown(object? sender, KeyEventArgs e)
        {
            // 只有目前畫面會收到鍵盤，所以 Player 感覺不到畫面切換。
            if (currentView == menuView)
            {
                menuView.HandleKey(e);
            }
            else if (currentView == storyView)
            {
                storyView.HandleKey(e);
            }
            else if (currentView == mapView)
            {
                mapView.HandleKey(e);
            }
            else if (currentView == gameMenuView)
            {
                gameMenuView.HandleKey(e);
            }
            else if (currentView == skillsView)
            {
                skillsView.HandleKey(e);
            }
            else if (currentView == questView)
            {
                questView.HandleKey(e);
            }
            else if (currentView == characterView)
            {
                characterView.HandleKey(e);
            }
            else if (currentView == bagView)
            {
                bagView.HandleKey(e);
            }
            else if (currentView == equipmentView)
            {
                equipmentView.HandleKey(e);
            }
            else if (currentView == settingsView)
            {
                settingsView.HandleKey(e);
            }
            else if (currentView == battleView)
            {
                battleView.HandleKey(e);
            }
            else if (currentView == companionView)
            {
                companionView.HandleKey(e);
            }
        }

        private void SwitchTo(UserControl view)
        {
            foreach (UserControl item in allViews)
            {
                item.Visible = item == view;
            }

            currentView = view;
            view.BringToFront();
        }

        private void ShowMenu()
        {
            // 回到主選單就換上主選單的曲目；同一首還在播時不會從頭來過。
            BackgroundMusic.Play(MainMenuMusicPath, MainMenuMusicVolume);
            SwitchTo(menuView);
            menuView.FocusDefault();
        }

        private void StartStory(string chapter, bool returnToMap)
        {
            // 進劇情先關掉地圖音樂；StoryView 會照 story_music.json 接手這章的配樂。
            // 播完後 OnStoryCompleted 再呼叫 mapView.Activate()，地圖音樂無縫接回來。
            BackgroundMusic.Stop();
            storyReturnToMap = returnToMap;
            SwitchTo(storyView);
            storyView.Play(chapter);
        }

        private void StartSideQuestStory(string chapter, string questId, bool isTurnIn)
        {
            BackgroundMusic.Stop();
            storyReturnToMap = true;
            activeSideQuestStoryId = questId;
            activeSideQuestStoryIsTurnIn = isTurnIn;
            SwitchTo(storyView);
            storyView.PlaySideStory(chapter);
        }

        private void OnStoryCompleted(TeleportRequest? teleport)
        {
            // 支線階段只在指定 side_story.json 章節完整播完後更新；缺章或中途退出不會誤結案。
            if (storyView.IsSideStory && StoryView.HasPlayedSideChapter(storyView.ActiveChapterName))
            {
                mapView.OnSideQuestStoryCompleted(activeSideQuestStoryId, activeSideQuestStoryIsTurnIn);
            }
            activeSideQuestStoryId = "";
            activeSideQuestStoryIsTurnIn = false;

            // 劇情播完立刻結算已完成任務的經驗，排在抵達播報後面念，不插隊打斷 NVDA。
            string questReward = QuestRewards.ClaimCompleted();

            if (teleport != null)
            {
                // 劇情尾端的傳送指令：直接把玩家放進指定地圖
                mapView.EnterMap(teleport.Map, teleport.X, teleport.Y, teleport.Announcement);
                SwitchTo(mapView);
                mapView.QueueRewardMessage(questReward);
                mapView.Activate();
            }
            else if (storyReturnToMap)
            {
                // 從地圖內的事件進入劇情，播完就回原來的地圖
                SwitchTo(mapView);
                mapView.QueueRewardMessage(questReward);
                mapView.Activate();
            }
            else
            {
                ShowMenu();
                if (questReward.Length > 0)
                {
                    ScreenReader.Speak(questReward, true);
                }
            }

            // 章節播放完畢，順手把「已看過的章節」寫進存檔。
            SaveProgress();
        }

        private void ShowGameMenu()
        {
            SwitchTo(gameMenuView);
            gameMenuView.FocusFirst();
        }

        private void ShowSettings()
        {
            SwitchTo(settingsView);
            settingsView.Activate();
        }

        private void ShowBattleMode()
        {
            // 純戰鬥模式是獨立練習場，不碰主線地圖進度。
            BackgroundMusic.Stop();
            SwitchTo(battleView);
            battleView.Activate();
        }

        private void ReturnFromSettings()
        {
            // 設定畫面不會停音樂，這裡再喊一次只是保險；同一首還在播時直接略過，不會重播。
            BackgroundMusic.Play(MainMenuMusicPath, MainMenuMusicVolume);
            SwitchTo(menuView);
            menuView.FocusSettings();
        }

        /// <summary>讀取存檔並直接回到上次的位置；存檔失效時留在主選單，不讓玩家卡在空白地圖。</summary>
        private void ContinueGame()
        {
            if (!SaveGame.TryLoad(out SaveData? data, out bool corrupt) || data == null)
            {
                ScreenReader.Speak(corrupt
                    ? "存檔已損壞，無法讀取。請選擇新遊戲重新開始。"
                    : "目前沒有可繼續的存檔。");
                return;
            }

            GameMap? target = TeleportEngine.FindMap(data.Map);
            if (target == null || !TeleportEngine.IsValidDestination(target, data.X, data.Y))
            {
                ScreenReader.Speak($"存檔指向的地圖或座標已失效：{data.Map}，X {data.X}，Y {data.Y}。請選擇新遊戲。");
                return;
            }

            StoryView.RestorePlayedChapters(data.PlayedChapters);
            StoryView.RestorePlayedSideChapters(data.PlayedSideChapters);
            StoryDecisionState.Restore(data.StoryChoices, data.StoryFlags);
            SideQuestProgress.Restore(data.StartedSideQuestIds, data.SideQuestObjectiveIds, data.CompletedSideQuestIds);
            DialogueProgress.Restore(data.PlayedDialogueIds);
            PlayerProgress.Restore(data);
            QuestRewards.Restore(data.ClaimedQuestIds);
            PlayerInventory.Restore(data.BagUnlocked, data.EquipmentUnlocked, data.InventoryItems, data.EquippedItemId);
            PlayerSkills.Restore(data.UnlockedSkills);
            CompanionProgress.Restore(data.RecruitedCompanionIds, data.DeployedCompanionIds);
            mapView.RestoreDefeatedEncounters(data.DefeatedEncounters);
            mapView.RestoreDefeatedNpcIds(data.DefeatedNpcIds);
            mapView.EnterMap(data.Map, data.X, data.Y, "讀取存檔。");

            // 舊存檔播完過的章節還沒領過任務經驗，讀檔時一次補發，並寫回已領清單。
            string retroactiveReward = QuestRewards.ClaimCompleted(true);
            if (retroactiveReward.Length > 0)
            {
                mapView.QueueRewardMessage(retroactiveReward);
            }

            SwitchTo(mapView);
            mapView.Activate();
            if (retroactiveReward.Length > 0)
            {
                SaveProgress();
            }
        }

        /// <summary>新遊戲：舊存檔先備份成 save.bak.json，再清空章節記錄重新開始。</summary>
        private void StartNewGame()
        {
            if (SaveGame.Exists && !SaveGame.Backup())
            {
                // 備份失敗就別刪舊檔，避免「新遊戲」變成「進度火葬場」。
                ScreenReader.Speak("舊存檔備份失敗，為避免進度遺失，已取消新遊戲。");
                return;
            }

            SaveGame.Delete();
            StoryView.ResetPlayedChapters();
            StoryDecisionState.Reset();
            DialogueProgress.Reset();
            SideQuestProgress.Reset();
            PlayerProgress.Reset();
            QuestRewards.Reset();
            PlayerInventory.Reset();
            PlayerSkills.Reset();
            CompanionProgress.Reset();
            mapView.ResetProgress();
            StartStory("第一段", false);
        }

        /// <summary>F1 選單的手動存檔：存完留在選單裡，讓玩家自己按 Esc 回去。</summary>
        private void SaveFromGameMenu()
        {
            if (!mapView.HasActiveMap)
            {
                gameMenuView.ShowNotice("目前沒有地圖進度可以儲存。");
                return;
            }

            bool ok = SaveGame.Save(
                mapView.CurrentMapName,
                mapView.PlayerX,
                mapView.PlayerY,
                StoryView.PlayedChapterNames,
                mapView.DefeatedEncounterKeys,
                PlayerSkills.Export(),
                mapView.DefeatedNpcKeys,
                StoryView.PlayedSideChapterNames);

            gameMenuView.ShowNotice(ok
                ? "進度已儲存。"
                : "存檔失敗，請確認遊戲資料夾可以寫入。");
        }

        /// <summary>自動存檔：移動、傳送、章節結束、關閉遊戲時都會呼叫；失敗時安靜吞掉。</summary>
        private void SaveProgress()
        {
            if (!mapView.HasActiveMap)
            {
                return;
            }

            SaveGame.Save(
                mapView.CurrentMapName,
                mapView.PlayerX,
                mapView.PlayerY,
                StoryView.PlayedChapterNames,
                mapView.DefeatedEncounterKeys,
                PlayerSkills.Export(),
                mapView.DefeatedNpcKeys,
                StoryView.PlayedSideChapterNames);
        }

        private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            SaveProgress();
            BackgroundMusic.Stop();
        }

        private void OnGameMenuItemSelected(int index)
        {
            if (index == 0)
            {
                SwitchTo(characterView);
                characterView.Activate();
            }
            else if (index == 1)
            {
                if (!PlayerInventory.BagUnlocked)
                {
                    gameMenuView.ShowLocked(index);
                    return;
                }

                SwitchTo(bagView);
                bagView.Activate();
            }
            else if (index == 2)
            {
                if (!PlayerInventory.EquipmentUnlocked)
                {
                    gameMenuView.ShowLocked(index);
                    return;
                }

                SwitchTo(equipmentView);
                equipmentView.Activate();
            }
            else if (index == 3)
            {
                if (!SkillsView.HasAnyLearnedSkill())
                {
                    gameMenuView.ShowLocked(index);
                    return;
                }

                SwitchTo(skillsView);
                skillsView.Activate();
            }
            else if (index == 4)
            {
                SwitchTo(questView);
                questView.Activate();
            }
            else if (index == 6)
            {
                SwitchTo(companionView);
                companionView.Activate();
            }
            else
            {
                gameMenuView.ShowNotImplemented(index);
            }
        }

        private void ReturnToGameMenu()
        {
            SwitchTo(gameMenuView);
            gameMenuView.FocusSelected();
        }

        private void ReturnToMap()
        {
            SwitchTo(mapView);
            mapView.Activate();
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            ScreenReader.Initialize();
            GameSettings.Load();
            try
            {
                Application.Run(new MainMenuForm());
            }
            finally
            {
                BackgroundMusic.Shutdown();
                UiSounds.Shutdown();
                ScreenReader.Shutdown();
            }
        }
    }
}
