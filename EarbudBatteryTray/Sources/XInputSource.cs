// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using EarbudBatteryTray.Models;

namespace EarbudBatteryTray.Sources
{
    // Backend F: XInput gamepads. XInputGetBatteryInformation is the only OS
    // call that reports wireless-adapter/controller battery; the level is a
    // 3-step enum (empty/low/full), so we surface it as an approximation.
    internal sealed class XInputSource : IBatterySource
    {
        public string DisplayName => "XInput";

        public Task<IReadOnlyList<Reading>> ReadAsync(string keyword, CancellationToken ct = default)
            => Task.Run<IReadOnlyList<Reading>>(() => Read(), ct);

        [StructLayout(LayoutKind.Sequential)]
        private struct XINPUT_BATTERY_INFORMATION
        {
            public byte BatteryType;
            public byte BatteryLevel;
        }

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetBatteryInformation", SetLastError = false)]
        private static extern int XInputGetBatteryInformation4(uint userIndex, byte type,
            out XINPUT_BATTERY_INFORMATION info);

        [DllImport("xinput1_3.dll", EntryPoint = "XInputGetBatteryInformation", SetLastError = false)]
        private static extern int XInputGetBatteryInformation3(uint userIndex, byte type,
            out XINPUT_BATTERY_INFORMATION info);

        private const int ERROR_DEVICE_NOT_CONNECTED = 1167;

        public static List<Reading> Read()
        {
            var list = new List<Reading>();
            for (uint slot = 0; slot < 4; slot++)
            {
                int hr;
                XINPUT_BATTERY_INFORMATION info;
                try
                {
                    hr = XInputGetBatteryInformation4(slot, 0, out info);
                }
                catch (DllNotFoundException)
                {
                    try { hr = XInputGetBatteryInformation3(slot, 0, out info); }
                    catch (DllNotFoundException) { return list; }
                }
                if (hr == ERROR_DEVICE_NOT_CONNECTED) continue;
                // 0=none 1=wired 2=alkaline 3=NiMH 255=unknown — only real
                // battery types have meaningful levels
                if (info.BatteryType is not (2 or 3)) continue;
                int pct = info.BatteryLevel switch { 0 => 5, 1 => 25, 2 => 90, _ => -1 };
                if (pct < 0) continue;
                list.Add(new Reading($"XInput 手柄 {slot + 1}", "约(档位)", pct, "xinput"));
            }
            return list;
        }

        public static List<string> ProbeLines()
        {
            var log = new List<string>();
            for (uint slot = 0; slot < 4; slot++)
            {
                try
                {
                    int hr = XInputGetBatteryInformation4(slot, 0, out var info);
                    if (hr == ERROR_DEVICE_NOT_CONNECTED) continue;
                    log.Add($"slot{slot}: type={info.BatteryType} level={info.BatteryLevel} hr={hr}");
                }
                catch (DllNotFoundException)
                {
                    try
                    {
                        int hr = XInputGetBatteryInformation3(slot, 0, out var info);
                        if (hr == ERROR_DEVICE_NOT_CONNECTED) continue;
                        log.Add($"slot{slot}: type={info.BatteryType} level={info.BatteryLevel} hr={hr} (xinput1_3)");
                    }
                    catch (DllNotFoundException) { log.Add("(无 xinput1_4/xinput1_3)"); return log; }
                }
            }
            if (log.Count == 0) log.Add("(未发现 XInput 手柄)");
            return log;
        }
    }
}
