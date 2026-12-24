// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EarbudBatteryTray.Infrastructure;
using EarbudBatteryTray.Models;

namespace EarbudBatteryTray.Sources
{
    // Backend D: vendor 2.4G dongle battery protocols, ported from two local
    // reference projects (ai-periph-monitor / wirelessPower). Each protocol is
    // gated on exact VID + usage page (+ report lengths), so devices we don't
    // know about are never poked. Frame/parsing offsets verified byte-for-byte
    // against those projects' live-tested adapters:
    //  - CompX family (page FF02): dozens of CN brands share one query
    //    [08 04 00.. 49] -> reply [08 04 .. sub] level=r[6], charge=r[7].
    //  - ATK fast (page FF05): [08 7D 72 02 00 01 07 01] -> level=r[7].
    //  - Evision/VGN (page FF1C usage 92): RID4/5 [.. 1A] -> level=r[8].
    //  - "page" protocol (usage page FFFF, feature): set [00 00 00 02 02 00 83]
    //    get -> reply A1..83, charge=r[6], level=r[7].
    internal sealed class VendorHidSource : IBatterySource
    {
        public string DisplayName => "厂商 HID";

        public Task<IReadOnlyList<Reading>> ReadAsync(string keyword, CancellationToken ct = default)
            => Task.Run<IReadOnlyList<Reading>>(() => ScanLive(keyword), ct);

        private static readonly ushort[] CompxVids = { 0x373B, 0x3554, 0x3710, 0x260D, 0x3770, 0x391D, 0x320F };
        private static readonly ushort[] AtkVids = { 0x373B, 0x3554, 0x3710 };
        private static readonly ushort[] PageVids = { 0x373E, 0x2023, 0x36A7, 0x33E4 };

        public static List<Reading> ScanLive(string keyword)
        {
            var result = new List<Reading>();
            foreach (var c in HidPlusPlusSource.Enumerate(0))
            {
                if (c.Vid == 0x046D) continue; // Logitech already has HID++ backend
                if (!Applicable(c)) continue;
                string disp = c.Name.Length >= 3 ? c.Name : $"{c.Vid:X4}:{c.Pid:X4}";
                if (keyword.Length > 0 && disp.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) < 0) continue;
                var hit = Probe(c, null);
                if (hit is null) continue;
                var (pct, label, charging, src) = hit.Value;
                result.Add(new Reading(disp, label, pct, src, false, charging));
            }
            return result;
        }

        public static List<string> ProbeLines()
        {
            var log = new List<string>();
            foreach (var c in HidPlusPlusSource.Enumerate(0))
            {
                if (c.Vid == 0x046D || !Applicable(c)) continue;
                string disp = c.Name.Length >= 3 ? c.Name : $"{c.Vid:X4}:{c.Pid:X4}";
                log.Add($"接口 {disp} pid={c.Pid:X4} page=0x{c.UsagePage:X4} usage=0x{c.Usage:X} in={c.InputLen} out={c.OutputLen} feat={c.FeatureLen}");
                var hit = Probe(c, log);
                if (hit is null) log.Add("    >>> 无应答");
                else
                {
                    var (pct, label, _, src) = hit.Value;
                    log.Add($"    >>> {pct}%{(label is null ? "" : " " + label)} [{src}]");
                }
            }
            if (log.Count == 0) log.Add("(未发现已知厂商电量协议的 HID 接口)");
            return log;
        }

        // Cheap pre-filter on caps — never open a handle for irrelevant pages.
        private static bool Applicable(HidPlusPlusSource.Candidate c)
        {
            if (Array.IndexOf(CompxVids, c.Vid) >= 0 && c.UsagePage == 0xFF02 && (c.OutputLen == 17 || c.OutputLen >= 64)) return true;
            if (Array.IndexOf(AtkVids, c.Vid) >= 0 && c.UsagePage == 0xFF05 && c.OutputLen >= 64) return true;
            if (c.UsagePage == 0xFF1C && c.Usage == 0x0092 && c.OutputLen >= 9) return true;
            if (Array.IndexOf(PageVids, c.Vid) >= 0 && c.UsagePage == 0xFFFF && c.FeatureLen >= 8) return true;
            return false;
        }

        private static (int, string?, bool, string)? Probe(HidPlusPlusSource.Candidate c, List<string>? log)
        {
            if (Array.IndexOf(PageVids, c.Vid) >= 0 && c.UsagePage == 0xFFFF) return TryPage(c, log);
            IntPtr h = HidPlusPlusSource.Open(c.Path, 0x40000000);
            if (h == IntPtr.Zero) { log?.Add("    打不开"); return null; }
            try
            {
                int inLen = Math.Max(c.InputLen, 64);
                HidPlusPlusSource.Drain(h, inLen);
                if (Array.IndexOf(AtkVids, c.Vid) >= 0 && c.UsagePage == 0xFF05) return TryAtk(h, c, inLen, log);
                if (Array.IndexOf(CompxVids, c.Vid) >= 0 && c.UsagePage == 0xFF02) return TryCompX(h, c, inLen, log);
                if (c.UsagePage == 0xFF1C && c.Usage == 0x0092) return TryEvision(h, c, inLen, log);
                return null;
            }
            finally { SetupApi.CloseHandle(h); }
        }

        // CompX family: one output query covers most CN 2.4G keyboards/mice.
        private static (int, string?, bool, string)? TryCompX(IntPtr h, HidPlusPlusSource.Candidate c, int inLen, List<string>? log)
        {
            var f = new byte[Math.Max(c.OutputLen, 17)];
            f[0] = 0x08; f[1] = 0x04; f[^1] = 0x49;
            if (!HidPlusPlusSource.Send(h, f)) { log?.Add("    CompX 发送失败"); return null; }
            log?.Add($"    CompX req=08 04 .. 49 (len {f.Length})");
            int end = Environment.TickCount + 700;
            while (Environment.TickCount < end)
            {
                byte[]? r = HidPlusPlusSource.Read(h, inLen, 60);
                if (r is null || r.Length < 8) continue;
                if (r[0] == 0x08 && r[1] == 0x04 && r[5] is >= 2 and <= 10 && r[6] <= 100)
                {
                    log?.Add($"    CompX IN: {Hex(r, 10)}");
                    bool charging = r[7] != 0;
                    return (r[6], charging ? "充电中" : null, charging, "vendor-compx");
                }
                log?.Add($"    CompX IN(杂): {Hex(r, 10)}");
            }
            log?.Add("    CompX 超时");
            return null;
        }

        // ATK/VXE "fast" protocol: page FF05, level in r[7].
        private static (int, string?, bool, string)? TryAtk(IntPtr h, HidPlusPlusSource.Candidate c, int inLen, List<string>? log)
        {
            var f = new byte[c.OutputLen];
            byte[] q = { 0x08, 0x7D, 0x72, 0x02, 0x00, 0x01, 0x07, 0x01 };
            Array.Copy(q, f, q.Length);
            if (!HidPlusPlusSource.Send(h, f)) { log?.Add("    ATK 发送失败"); return null; }
            log?.Add("    ATK req=08 7D 72 02 00 01 07 01");
            int end = Environment.TickCount + 700;
            while (Environment.TickCount < end)
            {
                byte[]? r = HidPlusPlusSource.Read(h, inLen, 60);
                if (r is null || r.Length < 8) continue;
                if (r[1] == 0x72 && r[5] == 0x07 && r[7] <= 100)
                {
                    log?.Add($"    ATK IN: {Hex(r, 10)}");
                    return (r[7], null, false, "vendor-atk");
                }
                log?.Add($"    ATK IN(杂): {Hex(r, 10)}");
            }
            log?.Add("    ATK 超时");
            return null;
        }

        // VGN/Weisheng (Evision方案): RID 4 (fallback 5), reply echo [3]=0x1A,
        // level=r[8], charge=r[9] when the report is longer than 9.
        private static (int, string?, bool, string)? TryEvision(IntPtr h, HidPlusPlusSource.Candidate c, int inLen, List<string>? log)
        {
            foreach (byte rid in new byte[] { 4, 5 })
            {
                var f = new byte[Math.Max(c.OutputLen, 9)];
                f[0] = rid; f[1] = 0x01; f[3] = 0x1A; f[4] = 0x06;
                if (!HidPlusPlusSource.Send(h, f)) { log?.Add($"    Evision RID{rid} 发送失败"); continue; }
                log?.Add($"    Evision req RID={rid:X2} [.. 1A 06]");
                int end = Environment.TickCount + 900;
                while (Environment.TickCount < end)
                {
                    byte[]? r = HidPlusPlusSource.Read(h, inLen, 60);
                    if (r is null || r.Length < 9) continue;
                    if (r[0] == rid && r[3] == 0x1A && r[8] <= 100)
                    {
                        log?.Add($"    Evision IN: {Hex(r, 11)}");
                        bool charging = r.Length > 9 && r[9] != 0;
                        return (r[8], charging ? "充电中" : null, charging, "vendor-evision");
                    }
                }
                log?.Add($"    Evision RID{rid} 超时");
            }
            return null;
        }

        // "page" protocol (Lamzu/MCHOSE/WLmouse/G-Wolves): feature set+get on a
        // usage-page-FFFF interface; reply A1 00 02 02 00 83, charge=r[6],
        // level=r[7]. Feature reports are synchronous, no read handle needed.
        private static (int, string?, bool, string)? TryPage(HidPlusPlusSource.Candidate c, List<string>? log)
        {
            IntPtr h = HidPlusPlusSource.Open(c.Path, 0);
            if (h == IntPtr.Zero) { log?.Add("    page 打不开"); return null; }
            try
            {
                int len = Math.Max(c.FeatureLen, 64);
                var set = new byte[len];
                byte[] q = { 0x00, 0x00, 0x00, 0x02, 0x02, 0x00, 0x83 };
                Array.Copy(q, set, q.Length);
                if (!HidPlusPlusSource.HidD_SetFeature(h, set, set.Length)) { log?.Add("    page SET_FEATURE 失败"); return null; }
                Thread.Sleep(120);
                var get = new byte[len];
                if (!HidPlusPlusSource.HidD_GetFeature(h, get, get.Length)) { log?.Add("    page GET_FEATURE 失败"); return null; }
                log?.Add($"    page IN: {Hex(get, 10)}");
                if (get.Length >= 8 && get[0] == 0xA1 && get[5] == 0x83 && get[7] <= 100)
                {
                    bool charging = get[6] != 0;
                    return (get[7], charging ? "充电中" : null, charging, "vendor-page");
                }
                return null;
            }
            finally { SetupApi.CloseHandle(h); }
        }

        private static string Hex(byte[] b, int n)
        {
            var sb = new System.Text.StringBuilder(n * 3);
            for (int i = 0; i < n && i < b.Length; i++) sb.Append(b[i].ToString("X2")).Append(' ');
            return sb.ToString().Trim();
        }
    }
}
