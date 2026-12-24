// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System;
using System.IO;

namespace EarbudBatteryTray.Infrastructure
{
    public static class AppLog
    {
        public static void Write(string msg)
        {
            try
            {
                string dir = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
                File.AppendAllText(Path.Combine(dir, "startup.log"), $"{DateTime.Now:HH:mm:ss.fff} {msg}\n");
            }
            catch { }
        }
    }
}
