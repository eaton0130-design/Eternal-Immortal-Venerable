using System;
using System.IO;

namespace AccessibleGridGame
{
    /// <summary>
    /// 玩家資料（存檔、設定）的統一存放位置：文件\My Games\Eternal Immortal Venerable。
    /// 放在使用者文件夾而不是 exe 旁邊，覆蓋安裝或更新清空安裝目錄時都不會把進度一起帶走，
    /// 一般使用者對這裡也有寫入權限，不必要求管理員。
    /// </summary>
    public static class GameStorage
    {
        private const string AppFolderName = "Eternal Immortal Venerable";

        private static string? resolvedDirectory;

        /// <summary>存檔與設定的資料夾；建立失敗時退回程式執行目錄，至少還能玩。</summary>
        public static string DataDirectory => resolvedDirectory ??= ResolveDirectory();

        private static string ResolveDirectory()
        {
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrWhiteSpace(documents))
            {
                // 極少數環境拿不到文件夾路徑（例如被系統原則擋掉），退回程式目錄。
                return AppDomain.CurrentDomain.BaseDirectory;
            }

            string target = Path.Combine(documents, "My Games", AppFolderName);
            try
            {
                Directory.CreateDirectory(target);
                return target;
            }
            catch
            {
                return AppDomain.CurrentDomain.BaseDirectory;
            }
        }

        /// <summary>
        /// 舊版把存檔／設定放在 exe 同目錄；新版第一次執行時複製一份到新位置，
        /// 玩家不用手動搬檔，也不會因為更新而失去進度。
        /// </summary>
        public static void MigrateLegacyFile(string fileName)
        {
            try
            {
                string legacyPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName);
                if (!File.Exists(legacyPath))
                {
                    return;
                }

                string targetDirectory = DataDirectory;
                if (string.Equals(
                    Path.GetFullPath(targetDirectory).TrimEnd(Path.DirectorySeparatorChar),
                    Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase))
                {
                    // 已經在同一個位置，沒有搬的必要。
                    return;
                }

                string targetPath = Path.Combine(targetDirectory, fileName);
                if (File.Exists(targetPath))
                {
                    return;
                }

                File.Copy(legacyPath, targetPath, false);
            }
            catch
            {
                // 搬家失敗就當作沒有舊檔，遊戲照常啟動。
            }
        }
    }
}
