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
    // Backend C: Logitech HID++ battery over USB receiver vendor collections.
    // Framing mirrors solaar lib/logitech_receiver/base.py: rides on OUTPUT
    // reports (real C547 vendor collections expose no feature reports), frame =
    // [RID 0x10 short / 0x11 long, dev, req_hi, req_lo, params...].
    // H2 request_id = (featureIndex << 8 | function) with low nibble patched to
    // 0x0B (only for ids < 0x8000); H1 register reads use 0x8100|reg unpatched.
    // Replies echo req id at [2..3]; error replies carry 0x8F/0xFF at [2] and
    // shift the echo right by one. Battery sources: H1 reg 0x07 (coarse) and
    // 0x0D (exact % at params[0], mode at params[2]&0xF0), H2 BatteryStatus
    // 0x1000 GET (level at params[0]) and UnifiedBattery 0x1004 func 0x10
    // (level at params[1]).
    internal sealed class HidPlusPlusSource : IBatterySource
    {
        public string DisplayName => "罗技 HID++";

        public Task<IReadOnlyList<Reading>> ReadAsync(string keyword, CancellationToken ct = default)
            => Task.Run<IReadOnlyList<Reading>>(() => ScanLive(keyword), ct);

        private const ushort LogiVid = 0x046D;
        private const int HIDP_STATUS_SUCCESS = 0x00110000;
        private static readonly Guid HidClassGuid = new("4d1e55b2-f16f-11cf-88cb-001111000030");

        private static readonly byte[] SlotDevs = { 1, 2, 3, 4, 5, 6 };

        public sealed class Candidate
        {
            public string Path = "";
            public string Name = "";
            public ushort Vid, Pid;
            public ushort UsagePage, Usage;
            public int InputLen, OutputLen, FeatureLen;
            public bool Vendor => UsagePage >= 0xFF00;
        }

        public static List<Reading> ScanLive(string keyword)
        {
            var result = new List<Reading>();
            var seenSlot = new HashSet<string>();
            foreach (var c in Enumerate(LogiVid))
            {
                if (!c.Vendor || c.OutputLen < 7) continue;
                string disp = c.Name.Length >= 3 ? c.Name : $"罗技 {c.Vid:X4}:{c.Pid:X4}";
                if (keyword.Length > 0 && disp.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) < 0) continue;
                foreach (var (dev, pct, label) in BatteryScan(c, null))
                {
                    if (!seenSlot.Add($"{c.Pid:X4}:{dev}")) continue;
                    result.Add(new Reading($"{disp} #{dev}", label, pct, "logi-hidpp", false, label == "充电中"));
                }
            }
            return result;
        }

        public static List<string> ProbeLines()
        {
            var log = new List<string>();
            foreach (var c in Enumerate(LogiVid))
            {
                log.Add($"接口 pid={c.Pid:X4} usage=0x{c.Usage:X} page=0x{c.UsagePage:X} " +
                        $"in={c.InputLen} out={c.OutputLen} feat={c.FeatureLen} name=[{c.Name}] " +
                        $"path=...{c.Path.Substring(Math.Max(0, c.Path.Length - 46))}");
                if (!c.Vendor) { log.Add("    (非供应商集合，跳过)"); continue; }
                if (c.OutputLen < 7) { log.Add("    (无 HID++ 输出报告，跳过)"); continue; }
                foreach (var (dev, pct, label) in BatteryScan(c, log))
                    log.Add($"    >>> dev{dev} 电量 {pct}%{(label is null ? "" : " " + label)}");
            }
            if (log.Count == 0) log.Add("(未发现 VID_046D 的 HID 接口)");
            return log;
        }

        // One handle per interface; batch protocol detect then per-slot battery
        // read. log != null => verbose probe trace of every frame.
        private static List<(int dev, int pct, string? label)> BatteryScan(Candidate c, List<string>? log)
        {
            var found = new List<(int, int, string?)>();
            IntPtr h = Open(c.Path, 0x40000000); // FILE_FLAG_OVERLAPPED
            if (h == IntPtr.Zero) { log?.Add("    打不开"); return found; }
            try
            {
                int inLen = Math.Max(c.InputLen, 64);
                Drain(h, inLen);
                double[] proto = PingSlots(h, c, inLen, log);
                foreach (byte dev in SlotDevs)
                {
                    if (proto[dev] <= 0) continue;
                    log?.Add($"    dev{dev} 协议 HID++ {proto[dev]:0.0}");
                    if (proto[dev] < 1.5) TryH1(h, c, dev, inLen, found, log);
                    else TryH2(h, c, dev, inLen, found, log);
                }
            }
            finally { SetupApi.CloseHandle(h); }
            return found;
        }

        // solaar _ping (request 00 1B params [0,0,mark]) but fired for all six
        // slots up front: the C547 answers device traffic on the 20-byte
        // endpoint with 600ms+ latency, so per-dev sequential waits miss it.
        // Reply echo 00 1B with mark at [6], protocol = params[0].params[1]
        // (Unifying devices report 4.x); error 0x01 = HID++1.0 device.
        private static double[] PingSlots(IntPtr h, Candidate c, int inLen, List<string>? log)
        {
            var proto = new double[7];
            var mark = new byte[7];
            var rng = new Random();
            foreach (byte dev in SlotDevs)
            {
                mark[dev] = (byte)rng.Next(1, 256);
                var req = Frame(c, dev, 0x00, 0x1B, new byte[] { 0, 0, mark[dev] });
                if (Send(h, req)) log?.Add($"    dev{dev} PING req={Hex(req, Math.Min(req.Length, 8))}");
                else log?.Add($"    dev{dev} PING SET_OUT 失败 err={Marshal.GetLastWin32Error()}");
            }
            int end = Environment.TickCount + 900;
            while (Environment.TickCount < end)
            {
                byte[]? r = Read(h, inLen, 80);
                if (r is null || r.Length < 7) continue;
                int d = r[1];
                if (d < 1 || d > 6 || proto[d] > 0) continue;
                if (r[2] == 0x00 && r[3] == 0x1B && r[6] == mark[d])
                {
                    proto[d] = r[4] + r[5] / 10.0;
                    log?.Add($"    dev{d} PING IN: {Hex(r, 10)} → 协议 {proto[d]:0.0}");
                }
                else if ((r[2] == 0x8F || r[2] == 0xFF) && r[3] == 0x00 && r[4] == 0x1B)
                {
                    if (r[5] == 1) { proto[d] = 1.0; log?.Add($"    dev{d} PING 错误0x01 → HID++1.0"); }
                    else log?.Add($"    dev{d} PING 错误0x{r[5]:X2}");
                }
            }
            return proto;
        }

        // HID++1.0: read register 0x0D (exact %) preferred, 0x07 coarse backup.
        private static void TryH1(IntPtr h, Candidate c, byte dev, int inLen,
                                  List<(int, int, string?)> found, List<string>? log)
        {
            int? exact = null, approx = null;
            string? mode = null;
            byte[]? r = Transact(h, c, dev, 0x81, 0x0D, new byte[] { 0, 0, 0 }, inLen, 650, log, $"dev{dev} H1-read0x0D");
            if (r is not null && r.Length >= 7 && r[4] <= 100)
            {
                exact = r[4];
                mode = (r[6] & 0xF0) switch { 0x50 => "充电中", 0x90 => "已充满", _ => null };
            }
            if (exact is null)
            {
                r = Transact(h, c, dev, 0x81, 0x07, new byte[] { 0, 0, 0 }, inLen, 650, log, $"dev{dev} H1-read0x07");
                if (r is not null && r.Length >= 5)
                    approx = r[4] switch { 7 => 95, 5 => 65, 3 => 35, 1 => 10, 0 => 5, _ => -1 };
            }

            if (exact is not null) found.Add((dev, exact.Value, mode));
            else if (approx is > 0) found.Add((dev, approx.Value, "约"));
        }

        // HID++2.0 classic enumeration (solaar hidpp20.py FeaturesArray):
        // ROOT.GetFeature(FEATURE_SET=0x0001) -> fs index; FeatureSet GetCount
        // (func 0) -> n; GetFeatureId (func 0x10) -> [feat_hi, feat_lo, flags,
        // version] at params. Then GET BatteryStatus(0x1000) func 0x00 or
        // UnifiedBattery(0x1004) func 0x10.
        private static void TryH2(IntPtr h, Candidate c, byte dev, int inLen,
                                  List<(int, int, string?)> found, List<string>? log)
        {
            byte[]? r = Transact(h, c, dev, 0x00, 0x0B, new byte[] { 0x00, 0x01, 0 }, inLen, 650, log,
                                 $"dev{dev} ROOT.GetFeature(FEATURE_SET)");
            if (r is null || r.Length < 5 || r[4] == 0) return;
            byte fs = r[4];
            log?.Add($"    dev{dev} FeatureSet index={fs}");
            r = Transact(h, c, dev, fs, 0x0B, new byte[] { 0, 0, 0 }, inLen, 650, log, $"dev{dev} FS.GetCount");
            int count = r is not null && r.Length >= 5 ? Math.Min((int)r[4] + 1, 30) : 16;

            byte idxStatus = 0xFF, idxUnified = 0xFF;
            for (byte idx = 1; idx <= count; idx++)
            {
                r = Transact(h, c, dev, fs, 0x1B, new byte[] { idx, 0, 0 }, inLen, 650, log,
                             $"dev{dev} FS.GetFeatureId[{idx}]");
                if (r is null || r.Length < 6) continue;
                ushort feat = (ushort)(r[4] << 8 | r[5]);
                log?.Add($"    dev{dev} idx{idx} -> 0x{feat:X4} flags=0x{r[6]:X2}");
                if (feat == 0x1000) { idxStatus = idx; break; }
                if (feat == 0x1004 && idxUnified == 0xFF) idxUnified = idx;
            }

            if (idxStatus != 0xFF)
            {
                r = Transact(h, c, dev, idxStatus, 0x0B, new byte[] { 0, 0, 0 }, inLen, 650, log,
                             $"dev{dev} H2-BatteryStatus[{idxStatus}]");
                if (r is not null && r.Length >= 5 && r[4] is > 0 and <= 100)
                {
                    found.Add((dev, r[4], null));
                    return;
                }
            }
            if (idxUnified != 0xFF)
            {
                // solaar decipher_battery_unified: params = [percent, coarse,
                // status] — percent is params[0]; params[1] is the
                // approximation enum (8 full/4 good/2 low/1 crit/0 empty).
                r = Transact(h, c, dev, idxUnified, 0x1B, new byte[] { 0, 0, 0 }, inLen, 650, log,
                             $"dev{dev} H2-Unified[{idxUnified}]");
                if (r is not null && r.Length >= 7)
                {
                    string? mode = r[6] switch { 0x01 => "充电中", 0x03 => "已充满", 0x02 => "接近充满", _ => null };
                    if (r[4] is > 0 and <= 100) found.Add((dev, r[4], mode));
                    else
                    {
                        int approx = r[5] switch { >= 8 => 90, >= 4 => 50, >= 2 => 20, 1 => 5, _ => 2 };
                        found.Add((dev, approx, "约"));
                    }
                }
            }
        }

        // Send a request, return the reply whose [2..3] echo rh/rl; null on
        // error/timeout. The receiver answers slowly right after a device
        // wakes, so a first request can time out while a resend lands — retry
        // once on timeout (error replies are terminal, never resent).
        private static byte[]? Transact(IntPtr h, Candidate c, byte dev, byte rh, byte rl,
                                        byte[] ps, int inLen, int ms, List<string>? log, string label)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                var req = Frame(c, dev, rh, rl, ps);
                if (!Send(h, req))
                {
                    log?.Add($"    {label} SET_OUT 失败 err={Marshal.GetLastWin32Error()}");
                    return null;
                }
                log?.Add($"    {label} req={Hex(req, Math.Min(req.Length, 8))}{(attempt > 0 ? " (重发)" : "")}");
                int end = Environment.TickCount + ms;
                while (Environment.TickCount < end)
                {
                    byte[]? r = Read(h, inLen, 60);
                    if (r is null) continue;
                    if (r.Length >= 4 && r[2] == rh && r[3] == rl)
                    {
                        log?.Add($"    {label} IN: {Hex(r, Math.Min(r.Length, 10))}");
                        return r;
                    }
                    if (r.Length >= 6 && (r[2] == 0x8F || r[2] == 0xFF) && r[3] == rh && r[4] == rl)
                    {
                        log?.Add($"    {label} 错误码=0x{r[5]:X2}");
                        return null;
                    }
                    log?.Add($"    {label} IN(杂): {Hex(r, Math.Min(r.Length, 10))}");
                }
                log?.Add($"    {label} 超时{(attempt > 0 ? "" : "，重发")}");
            }
            return null;
        }

        private static byte[] Frame(Candidate c, byte dev, byte rh, byte rl, byte[] ps)
        {
            var f = new byte[c.OutputLen];
            f[0] = c.OutputLen >= 20 ? (byte)0x11 : (byte)0x10;
            f[1] = dev; f[2] = rh; f[3] = rl;
            for (int i = 0; i < ps.Length && 4 + i < f.Length; i++) f[4 + i] = ps[i];
            return f;
        }

        internal static bool Send(IntPtr h, byte[] f) => HidD_SetOutputReport(h, f, f.Length);

        // Discard queued stale replies: read until 60ms of quiet (max 400ms).
        internal static void Drain(IntPtr h, int inLen)
        {
            int quiet = 0, end = Environment.TickCount + 400;
            while (Environment.TickCount < end && quiet < 60)
                if (Read(h, inLen, 30) is null) quiet += 30; else quiet = 0;
        }

        // vid=0 enumerates every vendor-page HID interface (for VendorHid probes);
        // a specific vid pre-filters on the device path so we rarely even open a handle.
        public static List<Candidate> Enumerate(ushort vid)
        {
            var list = new List<Candidate>();
            var guid = HidClassGuid;
            IntPtr hset = SetupApi.SetupDiGetClassDevsW(ref guid, IntPtr.Zero, IntPtr.Zero,
                SetupApi.DIGCF_PRESENT | SetupApi.DIGCF_DEVICEINTERFACE);
            if (hset == SetupApi.INVALID_HANDLE_VALUE) return list;
            try
            {
                for (int i = 0; ; i++)
                {
                    var iface = new SetupApi.SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<SetupApi.SP_DEVICE_INTERFACE_DATA>() };
                    var g = guid;
                    if (!SetupApi.SetupDiEnumDeviceInterfaces(hset, IntPtr.Zero, ref g, i, ref iface)) break;
                    string? path = SetupApi.InterfacePath(hset, ref iface, out _, out _);
                    if (path is null) continue;
                    if (vid != 0 && path.IndexOf($"vid_{vid:x4}", StringComparison.OrdinalIgnoreCase) < 0) continue;

                    var c = new Candidate { Path = path };
                    IntPtr h = Open(path, 0);
                    if (h == IntPtr.Zero) continue;
                    try
                    {
                        var attr = new HIDD_ATTRIBUTES { Size = Marshal.SizeOf<HIDD_ATTRIBUTES>() };
                        if (!HidD_GetAttributes(h, ref attr)) continue;
                        if (vid != 0 && attr.VendorID != vid) continue;
                        c.Vid = attr.VendorID;
                        c.Pid = attr.ProductID;
                        c.Name = ProductString(h);
                        if (HidD_GetPreparsedData(h, out IntPtr prep) && prep != IntPtr.Zero)
                        {
                            try
                            {
                                IntPtr p = Marshal.AllocHGlobal(96);
                                try
                                {
                                    for (int k = 0; k < 96; k++) Marshal.WriteByte(p, k, 0);
                                    if (HidP_GetCaps(prep, p) == HIDP_STATUS_SUCCESS)
                                    {
                                        byte[] raw = new byte[32];
                                        Marshal.Copy(p, raw, 0, 32);
                                        c.Usage = (ushort)(raw[0] | raw[1] << 8);
                                        c.UsagePage = (ushort)(raw[2] | raw[3] << 8);
                                        c.InputLen = raw[4] | raw[5] << 8;
                                        c.OutputLen = raw[6] | raw[7] << 8;
                                        c.FeatureLen = raw[8] | raw[9] << 8;
                                    }
                                }
                                finally { Marshal.FreeHGlobal(p); }
                            }
                            finally { HidD_FreePreparsedData(prep); }
                        }
                        list.Add(c);
                    }
                    finally { SetupApi.CloseHandle(h); }
                }
            }
            finally { SetupApi.SetupDiDestroyDeviceInfoList(hset); }
            return list;
        }

        internal static IntPtr Open(string path, uint flags)
        {
            IntPtr h = SetupApi.CreateFileW(path, 0xC0000000u, 3, IntPtr.Zero, 3, flags, IntPtr.Zero);
            return h == new IntPtr(-1) ? IntPtr.Zero : h;
        }

        internal static string ProductString(IntPtr h)
        {
            byte[] buf = new byte[256];
            if (!HidD_GetProductString(h, buf, buf.Length)) return "";
            int end = Array.IndexOf(buf, (byte)0);
            string s = Encoding.Unicode.GetString(buf, 0, end < 0 ? buf.Length : end);
            return s.Trim('\0', ' ');
        }

        // One overlapped ReadFile with timeout; null when nothing arrived.
        internal static byte[]? Read(IntPtr h, int len, int ms)
        {
            byte[] buf = new byte[len];
            var ov = new OVERLAPPED { hEvent = CreateEventW(IntPtr.Zero, false, false, null) };
            try
            {
                if (!ReadFile(h, buf, (uint)len, out uint got, ref ov))
                {
                    int err = Marshal.GetLastWin32Error();
                    if (err != 997) return null; // ERROR_IO_PENDING
                    if (WaitForSingleObject(ov.hEvent, (uint)ms) != 0)
                    {
                        CancelIoEx(h, IntPtr.Zero);
                        return null;
                    }
                    if (!GetOverlappedResult(h, ref ov, out got, false) || got == 0) return null;
                }
                if (got == 0) return null;
                var outBuf = new byte[got];
                Array.Copy(buf, outBuf, got);
                return outBuf;
            }
            finally { SetupApi.CloseHandle(ov.hEvent); }
        }

        private static string Hex(byte[] b, int n)
        {
            var sb = new StringBuilder(n * 3);
            for (int i = 0; i < n && i < b.Length; i++) sb.Append(b[i].ToString("X2")).Append(' ');
            return sb.ToString().Trim();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HIDD_ATTRIBUTES
        {
            public int Size;
            public ushort VendorID;
            public ushort ProductID;
            public ushort VersionNumber;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct OVERLAPPED
        {
            public IntPtr Internal;
            public IntPtr InternalHigh;
            public uint Offset;
            public uint OffsetHigh;
            public IntPtr hEvent;
        }

        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool HidD_GetAttributes(IntPtr hidDeviceObject, ref HIDD_ATTRIBUTES attributes);

        [DllImport("hid.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool HidD_GetProductString(IntPtr hidDeviceObject, byte[] buffer, int bufferLength);

        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool HidD_SetOutputReport(IntPtr hidDeviceObject, byte[] reportBuffer, int reportBufferLength);

        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        public static extern bool HidD_SetFeature(IntPtr hidDeviceObject, byte[] featureReportBuffer, int featureReportBufferLength);

        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        public static extern bool HidD_GetFeature(IntPtr hidDeviceObject, byte[] featureReportBuffer, int featureReportBufferLength);

        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool HidD_GetPreparsedData(IntPtr hidDeviceObject, out IntPtr preparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern int HidD_FreePreparsedData(IntPtr preparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern int HidP_GetCaps(IntPtr preparsedData, IntPtr capsBuffer);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadFile(IntPtr hFile, byte[] buffer, uint bytesToRead, out uint bytesRead, ref OVERLAPPED overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetOverlappedResult(IntPtr hFile, ref OVERLAPPED overlapped, out uint bytesRead, bool wait);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CancelIoEx(IntPtr hFile, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr CreateEventW(IntPtr sa, bool manualReset, bool initialState, string? name);

        [DllImport("kernel32.dll")]
        private static extern uint WaitForSingleObject(IntPtr handle, uint ms);
    }
}
