// @AI-GEN
// Generator: CC
// Date: 2026-12-23
namespace EarbudBatteryTray.Persistence
{
    // Maps a device's system-reported name to a user-defined display name.
    // Keyed on the original name so dedup/caching in BatteryMonitor stay
    // untouched; renames are applied purely at the presentation layer.
    public interface IRenameStore
    {
        string? GetCustomName(string deviceName);
        void SetCustomName(string deviceName, string customName);
        void RemoveCustomName(string deviceName);
    }
}
