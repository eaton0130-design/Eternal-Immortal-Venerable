using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace DevForge
{
    /// <summary>
    /// 工坊自我更新：開 exe 時比對 tools\DevForge 的原始碼與 publish\DevForge\DevForge.exe。
    /// 原始碼比較新就由一支背景 PowerShell 接力——等目前進程結束、重新 publish、再啟動新版。
    /// Windows 不允許 exe 覆蓋自己，所以不能在同一個進程裡直接 publish。
    /// 只檢查工坊自己，絕對不碰遊戲 exe。
    /// </summary>
    internal static class SelfUpdater
    {
        private static string DataDirectory => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DevForge");

        private static string LockPath => Path.Combine(DataDirectory, "self-update.lock");
        private static string FlagPath => Path.Combine(DataDirectory, "updated.flag");
        private static string LogPath => Path.Combine(DataDirectory, "self-update.log");
        private static string ScriptPath => Path.Combine(Path.GetTempPath(), "DevForge-selfupdate.ps1");

        /// <summary>
        /// 回傳 true 表示已經安排好接力更新，呼叫端應該立刻結束目前程式。
        /// 任何失敗都當成「不更新」，讓工坊照常開——更新是加分項，不是載入門檻。
        /// </summary>
        public static bool TryBeginUpdate()
        {
            ForgeProject project = ForgeProject.Locate();
            if (!project.Found)
            {
                return false;
            }

            string root = project.RootDirectory;
            string forgeDirectory = Path.Combine(root, "tools", "DevForge");
            string csproj = Path.Combine(forgeDirectory, "DevForge.csproj");
            string publishExe = Path.Combine(root, "publish", "DevForge", "DevForge.exe");

            if (!File.Exists(csproj))
            {
                return false;
            }

            bool needsUpdate = !File.Exists(publishExe) || HasNewerSource(forgeDirectory, publishExe);
            return needsUpdate && LaunchUpdater(root, publishExe);
        }

        /// <summary>新版啟動時呼叫；有更新成功的標記就消掉並回 true，讓 Main 念一句。</summary>
        public static bool ConsumeUpdatedFlag()
        {
            try
            {
                if (!File.Exists(FlagPath))
                {
                    return false;
                }

                File.Delete(FlagPath);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool HasNewerSource(string forgeDirectory, string publishExe)
        {
            try
            {
                DateTime exeTime = File.GetLastWriteTimeUtc(publishExe);
                foreach (string file in SourceFiles(forgeDirectory))
                {
                    if (File.GetLastWriteTimeUtc(file) > exeTime)
                    {
                        return true;
                    }
                }

                return false;
            }
            catch
            {
                // 時間比不出來就別亂更新，讓使用者手動 F7，至少不會把鹹魚的時間岩漿當成新版本。
                return false;
            }
        }

        private static System.Collections.Generic.IEnumerable<string> SourceFiles(string forgeDirectory)
        {
            foreach (string file in Directory.GetFiles(forgeDirectory, "*", SearchOption.AllDirectories))
            {
                string extension = Path.GetExtension(file);
                if (!extension.Equals(".cs", StringComparison.OrdinalIgnoreCase)
                    && !extension.Equals(".csproj", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string relative = Path.GetRelativePath(forgeDirectory, file).Replace('\\', '/');
                if (relative.Split('/').Any(part =>
                        part.Equals("bin", StringComparison.OrdinalIgnoreCase)
                        || part.Equals("obj", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                yield return file;
            }
        }

        private static bool LaunchUpdater(string root, string publishExe)
        {
            try
            {
                Directory.CreateDirectory(DataDirectory);
                if (!TryAcquireLock())
                {
                    // 已經有一支 updater 在跑，別再排一隊，否則 publish 會互相踩尾巴。
                    return false;
                }

                WriteScript();
                string arguments =
                    "-NoProfile -ExecutionPolicy Bypass -File " + Quote(ScriptPath)
                    + " -WaitPid " + Process.GetCurrentProcess().Id
                    + " -Root " + Quote(root)
                    + " -Exe " + Quote(publishExe)
                    + " -LockFile " + Quote(LockPath)
                    + " -FlagFile " + Quote(FlagPath)
                    + " -LogFile " + Quote(LogPath);

                var start = new ProcessStartInfo("powershell.exe", arguments)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = root
                };

                Process? updater = Process.Start(start);
                if (updater == null)
                {
                    ReleaseLock();
                    return false;
                }

                return true;
            }
            catch
            {
                ReleaseLock();
                return false;
            }
        }

        private static bool TryAcquireLock()
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    using var stream = new FileStream(
                        LockPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                    byte[] pid = Encoding.ASCII.GetBytes(Process.GetCurrentProcess().Id.ToString());
                    stream.Write(pid, 0, pid.Length);
                    return true;
                }
                catch (IOException)
                {
                    if (LockOwnerAlive())
                    {
                        return false;
                    }

                    try
                    {
                        File.Delete(LockPath);
                    }
                    catch
                    {
                        return false;
                    }
                }
            }

            return false;
        }

        private static bool LockOwnerAlive()
        {
            try
            {
                if (!File.Exists(LockPath))
                {
                    return false;
                }

                string text = File.ReadAllText(LockPath).Trim();
                if (!int.TryParse(text, out int pid) || pid <= 0)
                {
                    return false;
                }

                using Process? owner = Process.GetProcessById(pid);
                return !owner.HasExited;
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }

        private static void ReleaseLock()
        {
            try
            {
                if (File.Exists(LockPath))
                {
                    File.Delete(LockPath);
                }
            }
            catch
            {
                // 刪不掉就算了，下次會檢查 PID 是否還活著。
            }
        }

        private static void WriteScript()
        {
            // 內容刻意全用 ASCII：Windows PowerShell 5.1 對UTF-8 無 BOM 的中文很挑剔，
            // 與其跟編碼打架，不如讓 log 也講英文，使用者聽的是 NVDA 那句中文就好。
            const string script = @"param(
  [Parameter(Mandatory=$true)][int]$WaitPid,
  [Parameter(Mandatory=$true)][string]$Root,
  [Parameter(Mandatory=$true)][string]$Exe,
  [Parameter(Mandatory=$true)][string]$LockFile,
  [Parameter(Mandatory=$true)][string]$FlagFile,
  [Parameter(Mandatory=$true)][string]$LogFile
)
$ErrorActionPreference = 'Continue'
function Write-UpdateLog([string]$message) {
  Add-Content -Path $LogFile -Value ((Get-Date).ToString('s') + ' ' + $message) -Encoding UTF8
}
try {
  Set-Content -Path $LockFile -Value $PID -Encoding ASCII
  Write-UpdateLog ('update started, waiting for pid ' + $WaitPid)
  $deadline = (Get-Date).AddMinutes(10)
  while ((Get-Date) -lt $deadline) {
    $old = Get-Process -Id $WaitPid -ErrorAction SilentlyContinue
    if ($null -eq $old) { break }
    Start-Sleep -Milliseconds 250
  }
  $project = Join-Path $Root 'tools\DevForge\DevForge.csproj'
  $output = Join-Path $Root 'publish\DevForge'
  Write-UpdateLog ('publish ' + $project + ' -> ' + $output)
  & dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=none -o $output -v minimal --nologo 2>&1 | Tee-Object -FilePath $LogFile -Append
  if ($LASTEXITCODE -ne 0) {
    Write-UpdateLog ('publish failed with code ' + $LASTEXITCODE)
    exit 1
  }
  if (-not (Test-Path $Exe)) {
    Write-UpdateLog 'publish finished but exe is missing'
    exit 1
  }
  Set-Content -Path $FlagFile -Value '1' -Encoding ASCII
  Write-UpdateLog 'publish ok, starting new DevForge'
  Start-Process -FilePath $Exe
  exit 0
}
catch {
  Write-UpdateLog ('error: ' + $_.Exception.Message)
  exit 1
}
finally {
  Remove-Item -Path $LockFile -Force -ErrorAction SilentlyContinue
}
";

            File.WriteAllText(ScriptPath, script, new ASCIIEncoding());
        }

        private static string Quote(string value)
        {
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }
    }
}
