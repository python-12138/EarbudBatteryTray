// @AI-GEN
// Generator: CC
// Date: 2026-12-22
namespace EarbudBatteryTray.Models
{
    // Stale = remembered last-good value (device sleeping/offline), shown gray.
    // Charging = transport said so (HID++ mode, vendor byte, BT status).
    public sealed record Reading(string Name, string? Label, int Percent, string Source,
                                 bool Stale = false, bool Charging = false);
}
