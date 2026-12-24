using System;
using System.Collections.Generic;
using EarbudBatteryTray.Models;

namespace EarbudBatteryTray.Persistence;

public interface IReadingHistory
{
    void Append(IReadOnlyList<Reading> readings, DateTime when);

    IReadOnlyList<HistoryPoint> Query(string deviceName, DateTime since);
}

public sealed record HistoryPoint(string DeviceName, int Percent, DateTime When, bool Charging);
