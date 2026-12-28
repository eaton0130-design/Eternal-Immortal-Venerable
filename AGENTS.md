# AGENTS.md — 《八荒大陸》

全鍵盤、NVDA 優先的 Windows 文字冒險 RPG（C# / .NET 10 / WinForms）。另有獨立開發工坊 `tools\DevForge`。

## AI 協作風格（換 AI 也要照做）
- 討論與回報要**幽默有趣、活潑吐槽，但不失專業**；**做每件事前都要先問使用者意見**、確認方向再動手，不要悶頭自作主張。
- 未經確認不要刪除或覆蓋既有檔案、未追蹤檔案與玩家存檔；回報時講清楚改了什麼、如何驗證，並主動問下一步想怎麼調。

## 兩個獨立專案
- 遊戲：`萬古仙尊.csproj`（`net10.0-windows`、WinExe、`UseWindowsForms`、`Nullable=enable`、`ImplicitUsings`；NAudio 3.3.0 + NAudio.Vorbis 3.0.0）。根目錄 `.cs` 全是 `namespace AccessibleGridGame`；`tools\**` 已從編譯排除。
- 工坊：`tools\DevForge\DevForge.csproj`（獨立 WinExe，`UseWindowsForms` + `UseWPF`，`namespace DevForge`）。16 個模組在 `tools\DevForge\Views\`，快捷鍵詳見 `工坊快捷鍵.txt` 與 `devforge help\`。

## 遊戲不可違反的架構約束
- 唯一 `Form` 是 `Program.cs` 的 `MainMenuForm`（標題固定「八荒大陸」，`KeyPreview = true`）；12 個 `UserControl` 畫面只靠 `Visible` + `BringToFront()` 切換，`KeyDown` 依目前畫面分派到 `HandleKey(KeyEventArgs e)`。禁止另開 `Form`、`.Show()`/`.Hide()`、Designer 或 `.resx`。
- 自訂按鍵處理完要設 `e.Handled = true; e.SuppressKeyPress = true;`；控制項要有 `TabIndex`、`AccessibleName`、`AccessibleDescription`；按鈕 `GotFocus` 要 `ScreenReader.Speak(...)`。
- 動態語音一律走 `ScreenReader.Speak(...)`（`prism.dll` + `nvdaControllerClient64.dll`，UTF-8 `LPUTF8Str`，`interrupt = true` 單通道），不用 UIA Live Region。改 P/Invoke 前先對照 `prism.h`；`prism_backend_initialize` 回傳 `15`（已初始化）視為成功。
- 內容由根目錄 JSON 驅動（`story.json`、`map.json`、`character.json`、`items.json`、`enemies.json`、`companions.json`、`skills.json`、`quests.json`、`dialogues.json`、`side_story.json`、`story_music.json`、`story_sfx.json`），不要把台詞或關卡硬寫進 C#。新增資料／音效／DLL 必須在 `萬古仙尊.csproj` 加 `CopyToOutputDirectory`（資料另加 `CopyToPublishDirectory`），否則 `dotnet run` / 單檔 publish 會漏檔。
- 存檔在 `文件\My Games\Eternal Immortal Venerable\`（`save.json`、`save.bak.json`、`settings.json`），不放在程式目錄。

## 怎麼做這個專案（標準流程）
1. **先分清改內容還是改程式**：劇情／地圖／角色／道具／敵人／技能／任務／對話／配樂／音效／夥伴都在根目錄 JSON，改完重啟遊戲（或工坊 `Ctrl+S` → `F5`）即可，不用重新編譯；大量台詞與關卡禁止硬寫進 C#。
2. **改程式**：遊戲根目錄 `.cs`（`AccessibleGridGame`）或 `tools\DevForge`（`DevForge`）；VS Code 純 C# 排版，不生 `.Designer.cs`／`.resx`。
3. **驗證順序**：`dotnet build` 兩專案零警告 → 工坊 `F9` 健檢 → `F6` 測試跑車 → `Ctrl+S` 存目前模組 → `Ctrl+U` 確認沒有漏存模組。
4. **打包**：`dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true`，或工坊 `F7` 發佈到 `publish\app`、`F8` 壓 zip；記得帶上 JSON、`prism.dll`、`nvdaControllerClient64.dll`、`sounds\`、`music\`。

## 常用指令與驗證
- `dotnet build`（遊戲）、`dotnet build tools\DevForge\DevForge.csproj`（工坊）、`dotnet run`（啟動遊戲）。`<Nullable>enable</Nullable>` 零警告：事件處理器用 `object? sender`。
- 單檔打包：`dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true`（工坊 F7 會把遊戲 publish 到 `publish\app`，F8 壓 zip）。
- **沒有 xUnit/NUnit 專案**。煙霧測試寫在 `tools\DevForge\GameTests.cs`，由工坊「測試跑車」執行：`F6` 跑選取、「跑全部」跑全部，`F9` 跑全專案健檢。測試會先 `dotnet build`（可取消勾選）、備份並種入 `save.json`、關掉配音與腳步聲、用 Win32 送按鍵給真實遊戲 exe，最後原樣還原——別和正在玩的遊戲或另一輪測試同時跑。
- 工坊快捷鍵：`Alt+1..9` / `Alt+0` / `Alt+Shift+1..6` 跳模組，`Ctrl+S` 存目前模組，`Ctrl+U` 列出未存檔模組，`F2` 重載，`F5` 建置並啟動遊戲，`Shift+F5` 停遊戲，`Ctrl+B` 只建置。
- 工坊 `publish\DevForge\DevForge.exe` 啟動時會比對 `tools\DevForge` 原始碼時間戳，較新就背景重新 publish 並重啟自己（只動工坊、不碰遊戲 exe；失敗記錄在 `%LOCALAPPDATA%\DevForge\self-update.log`）。改工坊請改原始碼。工坊 `Ctrl+S` 備份在 `%LOCALAPPDATA%\DevForge\backups\時間戳\`。

## 容易踩的坑
- 工坊有一份與遊戲平行的資料模型（`CompanionModels.cs`、`BattleModels.cs` 等）與 `Checks.cs`：新增或修改 JSON 欄位時，要同步更新遊戲載入器、工坊模型／編輯器／健檢／`devforge help`，否則工坊一存檔就會把新欄位洗掉。
- 夥伴招式是 `companions.json` 的 `skills[]`（與 `enemies.json` 同構，逐招冷卻、傷害、距離、音效）；無 `skills` 的舊檔會由單招欄位自動補一招。夥伴音效走獨立 `allySfx` 通道，不跟玩家／敵人共用 `battleSfx`。
- PowerShell 終端機 `Get-Content` 在本環境會把 UTF-8 繁中顯示成亂碼；讀檔用 `read` 工具或 `[System.IO.File]::ReadAllText(path, [Text.Encoding]::UTF8)`，寫 JSON 用 UTF-8 無 BOM。
