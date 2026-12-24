// @AI-GEN
// Generator: CC
// Date: 2026-12-23
using System;
using System.Collections.Generic;

namespace EarbudBatteryTray.Models
{
    public sealed record BatterySnapshot(
        IReadOnlyList<Reading> Readings,
        string SourceSummary,
        int MainPercent,
        bool MainCharging,
        bool AnyLow,
        DateTime When,
        IReadOnlyList<string> FailedSources);
}
