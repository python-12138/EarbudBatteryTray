// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System;
using System.IO;
using System.Collections.Generic;
using System.Text.Json;

namespace EarbudBatteryTray.Persistence
{
    public sealed class Config
    {
        public string Keyword { get; set; } = "";
        public int PollSeconds { get; set; } = 60;
        public bool ShowNumber { get; set; } = true;
        public int LowBatteryThreshold { get; set; } = 50;
        public bool LowBatteryNotification { get; set; } = true;
        public Dictionary<string, int> DeviceLowBatteryThresholds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> DeviceOrder { get; set; } = new();

        private static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EarbudBatteryTray");
        public static string ConfigPath => Path.Combine(Dir, "config.json");

        public static Config Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                    return JsonSerializer.Deserialize<Config>(File.ReadAllText(ConfigPath)) ?? new Config();
            }
            catch { }
            var cfg = new Config();
            cfg.Save();
            return cfg;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(ConfigPath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }
    }
}
