using System;
using System.Diagnostics;
namespace RemoteMouse_Server
{

    internal static class Program
    {
        static Program()
        {
            Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.AboveNormal;
        }
        private const string MutexName = "RemoteMouse_Server_SingleInstance";
        private static readonly string LogPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop),"remotemouse_startup.txt");
        
        [STAThread]
        static void Main()
        {
            var log = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                "remotemouse_startup.txt");

            try
            {
                File.WriteAllText(log, $"Started at {DateTime.Now}\nPath: {Application.ExecutablePath}\n");

                KillExistingInstance();  // ← defined below in same class
                ApplicationConfiguration.Initialize();

                File.AppendAllText(log, "Initialization OK\n");
                Application.Run(new TrayApp());
            }
            catch (Exception ex)
            {
                File.AppendAllText(log, $"FAILED: {ex}\n");
            }
            // Catch any unhandled exception that would kill the process
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                File.AppendAllText(LogPath, $"UNHANDLED EXCEPTION: {e.ExceptionObject}\n");
            };

            Application.ThreadException += (s, e) =>
            {
                File.AppendAllText(LogPath, $"THREAD EXCEPTION: {e.Exception}\n");
            };
        }

        private static void KillExistingInstance()
        {
            var current = System.Diagnostics.Process.GetCurrentProcess();
            var existing = System.Diagnostics.Process.GetProcessesByName(current.ProcessName);

            foreach (var process in existing)
            {
                if (process.Id != current.Id)
                {
                    try
                    {
                        process.Kill();
                        process.WaitForExit(2000);
                    }
                    catch { }
                }
            }
        }
    }
}