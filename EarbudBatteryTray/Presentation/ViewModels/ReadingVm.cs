// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System.Linq;

namespace EarbudBatteryTray.Presentation.ViewModels
{
    public sealed class ReadingVm
    {
        public string Name { get; init; } = "";
        public string DeviceKey { get; init; } = "";
        public string? Label { get; init; }
        public int Pct { get; init; }
        public string? Source { get; init; }
        public bool Stale { get; init; }
        public bool Low => Pct >= 0 && Pct <= 20 && !Stale;
        // gray out remembered values: device sleeping, not necessarily idle-low
        public string Sub => string.Join(" · ", new[]
            { Label, Stale ? "记忆值（设备可能休眠）" : null }.Where(s => !string.IsNullOrEmpty(s)));
    }
}
