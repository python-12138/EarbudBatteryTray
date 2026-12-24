// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using EarbudBatteryTray.Infrastructure;
using EarbudBatteryTray.Models;

namespace EarbudBatteryTray.Sources
{
    // Backend E: battery that the Windows Bluetooth stack already parsed for us.
    // Win writes GATT BAS / HFP battery into a private PnP device property
    // {104EA319-…},2 (0-100) on the BTHENUM/BTHLE node — the same source
    // Settings > Bluetooth shows. No pairing, no WinRT, no driver needed: this
    // covers earbuds/headsets whose vendor app is absent (our original case).
    internal sealed class BtBatterySource : IBatterySource
    {
        public string DisplayName => "蓝牙属性";

        public Task<IReadOnlyList<Reading>> ReadAsync(string keyword, CancellationToken ct = default)
            => Task.Run<IReadOnlyList<Reading>>(() => ReadMatched(keyword), ct);

        private static readonly Guid BatteryProp = new("104EA319-6EE2-4701-BD47-8DDBF425BBE5");
        private const uint BatteryPid = 2;
        private static readonly Guid DevKeyName = new("B725F130-47EF-101A-A5F1-02608C9EEBAC");
        private const uint NamePid = 10;
        private static readonly Guid DevKeyIsConnected = new("83DA6326-9033-4BFA-8B66-A42B775064A4");
        private const uint IsConnectedPid = 15;

        public static List<Reading> ReadMatched(string keyword)
        {
            var result = new List<Reading>();
            var byName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var (name, pct, connected) in Enumerate())
            {
                if (keyword.Length > 0 && name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) < 0) continue;
                // same device may sit on transport + service nodes; prefer the connected one
                int rank = connected ? 1 : 0;
                if (byName.TryGetValue(name, out int old) && old >= rank) continue;
                byName[name] = rank;
                string? label = connected ? null : "可能为缓存值";
                result.RemoveAll(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
                result.Add(new Reading(name, label, pct, "bt-property"));
            }
            result.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return result;
        }

        public static List<(string Name, int Pct, bool Connected)> Enumerate()
        {
            var list = new List<(string, int, bool)>();
            IntPtr hset = SetupApi.SetupDiGetClassDevsAll(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                SetupApi.DIGCF_PRESENT | SetupApi.DIGCF_ALLCLASSES);
            if (hset == SetupApi.INVALID_HANDLE_VALUE) return list;
            try
            {
                var di = new SetupApi.SP_DEVINFO_DATA { cbSize = Marshal.SizeOf<SetupApi.SP_DEVINFO_DATA>() };
                var sb = new StringBuilder(256);
                byte[] buf = new byte[512];
                for (int i = 0; SetupApi.SetupDiEnumDeviceInfo(hset, i, ref di); i++)
                {
                    di.cbSize = Marshal.SizeOf<SetupApi.SP_DEVINFO_DATA>();
                    sb.Clear();
                    if (!SetupApi.SetupDiGetDeviceInstanceIdW(hset, ref di, sb, 256, out _)) continue;
                    string instance = sb.ToString();
                    if (!instance.StartsWith("BTHENUM", StringComparison.OrdinalIgnoreCase) &&
                        !instance.StartsWith("BTHLE", StringComparison.OrdinalIgnoreCase)) continue;

                    if (!SetupApi.GetProp(hset, ref di, BatteryProp, BatteryPid, out int type, buf)) continue;
                    int pct = type switch
                    {
                        3 => buf[0],                                    // DEVPROP_TYPE_BYTE
                        0x17 => (int)BitConverter.ToUInt32(buf, 0),     // DEVPROP_TYPE_UINT32
                        _ => -1,
                    };
                    if (pct is < 0 or > 100) continue;

                    bool connected = false;
                    if (SetupApi.GetProp(hset, ref di, DevKeyIsConnected, IsConnectedPid, out _, buf))
                        connected = buf[0] != 0;
                    // BLE nodes cache values after disconnect; only drop when the
                    // system explicitly says "not connected".
                    if (!connected && instance.StartsWith("BTHENUM", StringComparison.OrdinalIgnoreCase)) continue;

                    string name = "";
                    if (SetupApi.GetProp(hset, ref di, DevKeyName, NamePid, out int ntype, buf) && ntype == 0x12)
                        name = FromUtf16(buf);
                    if (name.Length == 0) name = SetupApi.FriendlyName(hset, ref di) ?? instance;
                    name = name.Trim('\0', ' ');
                    if (name.Length == 0) continue;
                    list.Add((name, pct, connected));
                }
            }
            finally { SetupApi.SetupDiDestroyDeviceInfoList(hset); }
            return list;
        }

        public static List<string> ProbeLines()
        {
            var log = new List<string>();
            foreach (var (name, pct, connected) in Enumerate())
                log.Add($"[{(connected ? "已连接" : "未确认")}] {name} = {pct}%");
            if (log.Count == 0) log.Add("(BTHENUM/BTHLE 节点上无电池属性)");
            return log;
        }

        private static string FromUtf16(byte[] b)
        {
            int end = Array.IndexOf(b, (byte)0);
            if (end >= 0 && end < 2) end = Array.FindIndex(b, 2, x => x == 0);
            int len = end < 0 ? b.Length : end;
            return Encoding.Unicode.GetString(b, 0, len & ~1);
        }
    }
}
