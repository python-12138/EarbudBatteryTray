// @AI-GEN
// Generator: CC
// Date: 2026-12-23
using System.Collections.Generic;
using EarbudBatteryTray.Models;

namespace EarbudBatteryTray.Persistence
{
    public interface IReadingCache
    {
        void MergeStale(List<Reading> readings);
        void SaveFresh(IReadOnlyList<Reading> readings);
    }
}
