// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace EarbudBatteryTray.Infrastructure
{
    internal static class SetupApi
    {
        public const int DIGCF_PRESENT = 0x00000002;
        public const int DIGCF_DEVICEINTERFACE = 0x00000010;
        public const int DIGCF_ALLCLASSES = 0x00000100;
        public static readonly IntPtr INVALID_HANDLE_VALUE = new(-1);
        private const int ERROR_INSUFFICIENT_BUFFER = 122;

        [StructLayout(LayoutKind.Sequential)]
        public struct DEVPROPKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVICE_INTERFACE_DATA
        {
            public int cbSize;
            public Guid InterfaceClassGuid;
            public int flags;
            public IntPtr reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVINFO_DATA
        {
            public int cbSize;
            public Guid classGuid;
            public int devInst;
            public IntPtr reserved;
        }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevsW(ref Guid ClassGuid, IntPtr Enumerator, IntPtr hwndParent, int Flags);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetupDiEnumDeviceInterfaces(IntPtr DeviceInfoSet, IntPtr DeviceInfoData,
            ref Guid InterfaceClassGuid, int MemberIndex, ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr DeviceInfoSet,
            ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData, IntPtr DeviceInterfaceDetailData,
            int DeviceInterfaceDetailDataSize, out int RequiredSize, ref SP_DEVINFO_DATA DeviceInfoData);

        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetupDiEnumDeviceInfo(IntPtr DeviceInfoSet, int MemberIndex, ref SP_DEVINFO_DATA DeviceInfoData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetupDiGetDeviceRegistryPropertyW(IntPtr DeviceInfoSet, ref SP_DEVINFO_DATA DeviceInfoData,
            int Property, out int RegPropertyType, byte[]? PropertyBuffer, int PropertyBufferSize, out int RequiredSize);

        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        // ClassGuid=null variant: needed for DIGCF_ALLCLASSES whole-machine scans.
        [DllImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevsAll(IntPtr ClassGuid, IntPtr Enumerator, IntPtr hwndParent, int Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetupDiGetDevicePropertyW(IntPtr DeviceInfoSet, ref SP_DEVINFO_DATA DeviceInfoData,
            ref DEVPROPKEY PropertyKey, out int PropertyType, byte[]? PropertyBuffer, uint PropertyBufferSize,
            out uint RequiredSize, uint GetPropertyFlags);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetupDiGetDeviceInstanceIdW(IntPtr DeviceInfoSet, ref SP_DEVINFO_DATA DeviceInfoData,
            System.Text.StringBuilder DeviceInstanceId, uint DeviceInstanceIdSize, out uint RequiredSize);

        public static bool GetProp(IntPtr hset, ref SP_DEVINFO_DATA di, Guid fmt, uint pid, out int type, byte[] buf)
        {
            var key = new DEVPROPKEY { fmtid = fmt, pid = pid };
            type = 0;
            return SetupDiGetDevicePropertyW(hset, ref di, ref key, out type, buf, (uint)buf.Length, out _, 0);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode,
            IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DeviceIoControl(IntPtr hDevice, uint dwIoControlCode,
            byte[] InBuffer, int nInBufferSize, byte[] OutBuffer, int nOutBufferSize,
            out int pBytesReturned, IntPtr lpOverlapped);

        public static string? InterfacePath(IntPtr hset, ref SP_DEVICE_INTERFACE_DATA iface, out SP_DEVINFO_DATA devInfo, out bool hasDid)
        {
            devInfo = new SP_DEVINFO_DATA { cbSize = Marshal.SizeOf<SP_DEVINFO_DATA>() };
            hasDid = false;
            if (!SetupDiGetDeviceInterfaceDetailW(hset, ref iface, IntPtr.Zero, 0, out int req, ref devInfo))
            {
                if (Marshal.GetLastWin32Error() != ERROR_INSUFFICIENT_BUFFER || req <= 0) return null;
            }
            IntPtr buf = Marshal.AllocHGlobal(req);
            try
            {
                Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                devInfo.cbSize = Marshal.SizeOf<SP_DEVINFO_DATA>();
                if (!SetupDiGetDeviceInterfaceDetailW(hset, ref iface, buf, req, out _, ref devInfo)) return null;
                hasDid = true;
                return Marshal.PtrToStringUni(buf + 4);
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        public static string? FriendlyName(IntPtr hset, ref SP_DEVINFO_DATA di) => RegProp(hset, ref di, 18);
        public static string? DeviceDesc(IntPtr hset, ref SP_DEVINFO_DATA di) => RegProp(hset, ref di, 0);

        private static string? RegProp(IntPtr hset, ref SP_DEVINFO_DATA di, int prop)
        {
            byte[] buf = new byte[1024];
            if (!SetupDiGetDeviceRegistryPropertyW(hset, ref di, prop, out _, buf, buf.Length, out _))
                return null;
            if (buf[0] == 0 && buf[1] == 0) return null;
            int end = Array.IndexOf(buf, (byte)0);
            int len = end < 0 ? buf.Length : end;
            return Encoding.Unicode.GetString(buf, 0, len);
        }
    }
}
