// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using EarbudBatteryTray.Models;

namespace EarbudBatteryTray.Persistence
{
    // 2.4G devices vanish from HID the moment they sleep, and BT nodes drop their
    // battery property on disconnect — a plain scan therefore shows "nothing"
    // while the device is merely idle. Remember the last good value per name and
    // re-surface it flagged stale (gray in the window, excluded from the tray
    // number) for up to 36h. (Pattern taken from wirelessPower's last-readings.)
    internal sealed class ReadingCache : IReadingCache
    {
        private const int MaxAgeHours = 36;

        private sealed class Entry
        {
            public int Pct { get; set; }
            public string? Label { get; set; }
            public DateTime When { get; set; }
        }

        private static string FilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "EarbudBatteryTray", "last-readings.json");

        private readonly Dictionary<string, Entry> _map = Load();

        private static Dictionary<string, Entry> Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    return JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(FilePath))
                           ?? new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            }
            catch { }
            return new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        }

        // Append remembered readings for devices that answered with nothing now.
        public void MergeStale(List<Reading> readings)
        {
            var freshNames = new HashSet<string>(readings.Select(r => r.Name), StringComparer.OrdinalIgnoreCase);
            DateTime cutoff = DateTime.Now.AddHours(-MaxAgeHours);
            foreach (var (name, e) in _map)
            {
                if (freshNames.Contains(name) || e.When < cutoff) continue;
                readings.Add(new Reading(name, $"上次 {e.When:MM-dd HH:mm}", e.Pct, "记忆", true, false));
            }
        }

        public void SaveFresh(IReadOnlyList<Reading> readings)
        {
            bool changed = false;
            foreach (var r in readings)
            {
                if (r.Stale || r.Percent < 0) continue;
                if (_map.TryGetValue(r.Name, out var old) && old.Pct == r.Percent &&
                    (DateTime.Now - old.When).TotalMinutes < 10) continue;
                _map[r.Name] = new Entry { Pct = r.Percent, Label = r.Label, When = DateTime.Now };
                changed = true;
            }
            DateTime cutoff = DateTime.Now.AddHours(-MaxAgeHours);
            foreach (var k in _map.Where(kv => kv.Value.When < cutoff).Select(kv => kv.Key).ToList())
                _map.Remove(k);
            if (!changed) return;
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
