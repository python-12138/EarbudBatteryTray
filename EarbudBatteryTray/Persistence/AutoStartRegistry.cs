// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System;
using Microsoft.Win32;

namespace EarbudBatteryTray.Persistence
{
    public static class AutoStartRegistry
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "EarbudBatteryTray";

        public static bool IsEnabled()
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            return k?.GetValue(RunValueName) is not null;
        }

        public static void Set(bool on)
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKeyPath);
            if (on) k.SetValue(RunValueName, "\"" + Environment.ProcessPath + "\"");
            else k.DeleteValue(RunValueName, false);
        }
    }
}
