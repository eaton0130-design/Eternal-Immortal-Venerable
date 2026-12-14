using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace DevForge
{
    /// <summary>執行外部指令（dotnet、git、VS Code）的統一入口，全部使用 UTF-8 讀輸出。</summary>
    public static class Proc
    {
        public static (int ExitCode, string Output) Run(
            string fileName,
            string arguments,
            string workingDirectory,
            int timeoutMs = 180000)
        {
            return RunCore(fileName, workingDirectory, timeoutMs, psi => psi.Arguments = arguments);
        }

        public static (int ExitCode, string Output) Run(
            string fileName,
            IEnumerable<string> arguments,
            string workingDirectory,
            int timeoutMs = 180000)
        {
            return RunCore(fileName, workingDirectory, timeoutMs, psi =>
            {
                foreach (string argument in arguments)
                {
                    psi.ArgumentList.Add(argument);
                }
            });
        }

        private static (int ExitCode, string Output) RunCore(
            string fileName,
            string workingDirectory,
            int timeoutMs,
            Action<ProcessStartInfo> configure)
        {
            var output = new StringBuilder();

            try
            {
                var psi = new ProcessStartInfo(fileName)
                {
                    WorkingDirectory = workingDirectory,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                configure(psi);

                using Process process = new Process { StartInfo = psi };
                process.OutputDataReceived += (_, e) =>
                {
                    if (e.Data != null)
                    {
                        lock (output)
                        {
                            output.AppendLine(e.Data);
                        }
                    }
                };
                process.ErrorDataReceived += (_, e) =>
                {
                    if (e.Data != null)
                    {
                        lock (output)
                        {
                            output.AppendLine(e.Data);
                        }
                    }
                };

                if (!process.Start())
                {
                    return (-1, "無法啟動程序：" + fileName);
                }

                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                if (!process.WaitForExit(timeoutMs))
                {
                    try
                    {
                        process.Kill(true);
                    }
                    catch
                    {
                        // 關不掉也只能放棄。
                    }

                    return (-1, output.ToString() + Environment.NewLine + "（逾時）");
                }

                // 再等一下讓非同步輸出讀完。
                process.WaitForExit();

                lock (output)
                {
                    return (process.ExitCode, output.ToString());
                }
            }
            catch (Exception ex)
            {
                return (-1, "執行失敗：" + ex.Message);
            }
        }
    }
}
