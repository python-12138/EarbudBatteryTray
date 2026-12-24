// @AI-GEN
// Generator: CC
// Date: 2026-12-23
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace EarbudBatteryTray.Persistence
{
    public sealed class RenameStore : IRenameStore
    {
        private static string FilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "EarbudBatteryTray", "device-names.json");

        private readonly Dictionary<string, string> _map = Load();

        private static Dictionary<string, string> Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var raw = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(FilePath));
                    if (raw is not null)
                        return new Dictionary<string, string>(raw, StringComparer.OrdinalIgnoreCase);
                }
            }
            catch { }
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        public string? GetCustomName(string deviceName)
            => _map.TryGetValue(deviceName, out var custom) ? custom : null;

        public void SetCustomName(string deviceName, string customName)
        {
            _map[deviceName] = customName;
            Save();
        }

        public void RemoveCustomName(string deviceName)
        {
            if (_map.Remove(deviceName)) Save();
        }

        private void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(_map, new JsonSerializerOptions { WriteIndented = true }));
                File.Move(tmp, FilePath, true);
            }
            catch { }
        }
    }
}
