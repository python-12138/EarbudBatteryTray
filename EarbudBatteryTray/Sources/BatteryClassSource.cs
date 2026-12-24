// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using EarbudBatteryTray.Infrastructure;
using EarbudBatteryTray.Models;

namespace EarbudBatteryTray.Sources
{
    // Backend A: Windows Battery class devices via SetupAPI + IOCTL_BATTERY_*
    internal sealed class BatteryClassSource : IBatterySource
    {
        public string DisplayName => "系统电池";

        public Task<IReadOnlyList<Reading>> ReadAsync(string keyword, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Reading>>(ReadMatched(keyword));

        public sealed record Item(string Name, int? Percent, string Detail);

        public static List<Item> Scan()
        {
            var items = new List<Item>();
            var guid = new Guid("60b48cff-fa86-408d-9312-76f37adf6c64");
            IntPtr hset = SetupApi.SetupDiGetClassDevsW(ref guid, IntPtr.Zero, IntPtr.Zero,
                SetupApi.DIGCF_PRESENT | SetupApi.DIGCF_DEVICEINTERFACE);
            if (hset == SetupApi.INVALID_HANDLE_VALUE) return items;
            try
            {
                for (int i = 0; ; i++)
                {
                    var iface = new SetupApi.SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<SetupApi.SP_DEVICE_INTERFACE_DATA>() };
                    var g = guid;
                    if (!SetupApi.SetupDiEnumDeviceInterfaces(hset, IntPtr.Zero, ref g, i, ref iface)) break;

                    string? path = SetupApi.InterfacePath(hset, ref iface, out var did, out bool hasDid);
                    if (path is null) continue;

                    string? name = hasDid ? SetupApi.FriendlyName(hset, ref did) : null;
                    name ??= hasDid ? SetupApi.DeviceDesc(hset, ref did) : null;
                    name ??= path;
                    items.Add(Query(path, name));
                }
            }
            finally { SetupApi.SetupDiDestroyDeviceInfoList(hset); }
            return items;
        }

        public static List<Reading> ReadMatched(string keyword)
        {
            var list = new List<Reading>();
            foreach (var it in Scan())
            {
                if (it.Percent is not int p) continue;
                if (keyword.Length > 0 && it.Name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) < 0) continue;
                list.Add(new Reading(it.Name, null, p, "battery-class"));
            }
            return list;
        }

        private const uint IOCTL_QUERY_TAG = 0x007D0004;
        private const uint IOCTL_QUERY_INFO = 0x007D0008;
        private const uint IOCTL_QUERY_STATUS = 0x007D000C;

        private static Item Query(string path, string name)
        {
            IntPtr h = SetupApi.CreateFileW(path, 0xC0000000u, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (h == new IntPtr(-1))
                h = SetupApi.CreateFileW(path, 0x80000000u, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (h == new IntPtr(-1)) return new Item(name, null, $"打开失败 err={Marshal.GetLastWin32Error()}");
            try
            {
                byte[] inTag = { 0xFF, 0xFF, 0xFF, 0xFF };
                byte[] outTag = new byte[4];
                if (!SetupApi.DeviceIoControl(h, IOCTL_QUERY_TAG, inTag, inTag.Length, outTag, outTag.Length, out _, IntPtr.Zero))
                    return new Item(name, null, $"QUERY_TAG失败 err={Marshal.GetLastWin32Error()}");
                uint tag = BitConverter.ToUInt32(outTag, 0);
                if (tag == 0xFFFFFFFF) return new Item(name, null, "tag=无电池");

                byte[] inInfo = new byte[8];
                BitConverter.GetBytes(tag).CopyTo(inInfo, 0);
                byte[] outInfo = new byte[256];
                if (!SetupApi.DeviceIoControl(h, IOCTL_QUERY_INFO, inInfo, inInfo.Length, outInfo, outInfo.Length, out _, IntPtr.Zero))
                    return new Item(name, null, $"QUERY_INFO失败 err={Marshal.GetLastWin32Error()}");
                uint full = BitConverter.ToUInt32(outInfo, 0);

                byte[] inStatus = new byte[32];
                BitConverter.GetBytes(tag).CopyTo(inStatus, 0);
                byte[] outStatus = new byte[64];
                if (!SetupApi.DeviceIoControl(h, IOCTL_QUERY_STATUS, inStatus, inStatus.Length, outStatus, outStatus.Length, out _, IntPtr.Zero))
                    return new Item(name, null, $"QUERY_STATUS失败 err={Marshal.GetLastWin32Error()}");
                uint flag = BitConverter.ToUInt32(outStatus, 4);
                uint remain = BitConverter.ToUInt32(outStatus, 8);

                int? pct = full > 0 ? (int)Math.Round(remain * 100.0 / full) : null;
                string state = (flag & 0x08) != 0 ? "放电" : (flag & 0x04) != 0 ? "充电" : "已接通";
                return new Item(name, pct, $"满={full} 剩={remain} {state}");
            }
            finally { SetupApi.CloseHandle(h); }
        }
    }

    internal static class BtNames
    {
        public static List<string> List()
        {
            var result = new List<string>();
            var guid = new Guid("e0cbf06c-cd57-4623-8c99-fa71dc4e6364");
            IntPtr hset = SetupApi.SetupDiGetClassDevsW(ref guid, IntPtr.Zero, IntPtr.Zero, SetupApi.DIGCF_PRESENT);
            if (hset == SetupApi.INVALID_HANDLE_VALUE) return result;
            try
            {
                var did = new SetupApi.SP_DEVINFO_DATA { cbSize = Marshal.SizeOf<SetupApi.SP_DEVINFO_DATA>() };
                for (int i = 0; SetupApi.SetupDiEnumDeviceInfo(hset, i, ref did); i++)
                {
                    string? friendly = SetupApi.FriendlyName(hset, ref did) ?? SetupApi.DeviceDesc(hset, ref did);
                    if (!string.IsNullOrWhiteSpace(friendly)) result.Add(friendly!);
                    did.cbSize = Marshal.SizeOf<SetupApi.SP_DEVINFO_DATA>();
                }
            }
            finally { SetupApi.SetupDiDestroyDeviceInfoList(hset); }
            return result;
        }
    }
}
