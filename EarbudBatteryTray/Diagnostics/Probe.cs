// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using EarbudBatteryTray.Sources;

namespace EarbudBatteryTray.Diagnostics
{
    internal static class Probe
    {
        public static async Task RunAsync()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"probe at {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"pid={Environment.ProcessId} exe={Environment.ProcessPath}");

            sb.AppendLine("== A. Battery 类设备 (SetupAPI + IOCTL) ==");
            var batt = BatteryClassSource.Scan();
            if (batt.Count == 0) sb.AppendLine("  (无)");
            foreach (var b in batt) sb.AppendLine("  " + b);

            sb.AppendLine("== B. 已配对蓝牙类设备 (SetupAPI 名称) ==");
            var names = BtNames.List();
            if (names.Count == 0) sb.AppendLine("  (无)");
            foreach (var n in names) sb.AppendLine("  " + n);

            sb.AppendLine("== C. BLE GATT Battery Service 扫描 ==");
            try
            {
                foreach (var line in await BleSource.ProbeAllAsync())
                    sb.AppendLine("  " + line);
            }
            catch (Exception e)
            {
                sb.AppendLine("  BLE扫描异常: " + e.Message);
            }

            sb.AppendLine("== D. 罗技 HID++ (VID_046D USB) ==");
            try
            {
                foreach (var line in HidPlusPlusSource.ProbeLines())
                    sb.AppendLine("  " + line);
            }
            catch (Exception e)
            {
                sb.AppendLine("  HID探测异常: " + e.Message);
            }

            sb.AppendLine("== E. 厂商 2.4G HID 协议 (CompX/ATK/Evision/page) ==");
            try
            {
                foreach (var line in VendorHidSource.ProbeLines())
                    sb.AppendLine("  " + line);
            }
            catch (Exception e)
            {
                sb.AppendLine("  厂商协议探测异常: " + e.Message);
            }

            sb.AppendLine("== F. 蓝牙设备属性电池 (系统已解析) ==");
            try
            {
                foreach (var line in BtBatterySource.ProbeLines())
                    sb.AppendLine("  " + line);
            }
            catch (Exception e)
            {
                sb.AppendLine("  蓝牙属性探测异常: " + e.Message);
            }

            sb.AppendLine("== G. XInput 手柄 ==");
            try
            {
                foreach (var line in XInputSource.ProbeLines())
                    sb.AppendLine("  " + line);
            }
            catch (Exception e)
            {
                sb.AppendLine("  XInput探测异常: " + e.Message);
            }

            string exeDir = Path.GetDirectoryName(Environment.ProcessPath ?? AppContext.BaseDirectory) ?? AppContext.BaseDirectory;
            var path = Path.Combine(exeDir, "probe.txt");
            try { File.WriteAllText(path, sb.ToString(), Encoding.UTF8); } catch { }

            if (AttachConsole(ATTACH_PARENT_PROCESS))
            {
                try
                {
                    using var stdout = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
                    Console.SetOut(stdout);
                    Console.Out.Write(sb.ToString());
                }
                catch { }
            }
            Console.Error.WriteLine("probe written to " + path);
        }

        private const uint ATTACH_PARENT_PROCESS = 0xFFFFFFFF;

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(uint dwProcessId);
    }
}
