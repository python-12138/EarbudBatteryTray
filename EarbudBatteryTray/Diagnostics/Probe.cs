// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using EarbudBatteryTray.Sources;

namespace EarbudBatteryTray.Diagnostics
{
    internal static class Probe
    {
        private sealed record ProbeSection(string Name, IReadOnlyList<string> Lines, string? Error = null);

        private sealed record ProbeReport(DateTime GeneratedAt, int ProcessId, string? Executable, IReadOnlyList<ProbeSection> Sections);

        public static async Task RunAsync(bool json = false)
        {
            var sections = new List<ProbeSection>();

            try
            {
                var lines = BatteryClassSource.Scan();
                sections.Add(CreateSection("A. Battery 类设备 (SetupAPI + IOCTL)", lines.Select(line => line.ToString())));
            }
            catch (Exception e) { sections.Add(new ProbeSection("A. Battery 类设备 (SetupAPI + IOCTL)", Array.Empty<string>(), e.Message)); }

            try
            {
                var lines = BtNames.List();
                sections.Add(CreateSection("B. 已配对蓝牙类设备 (SetupAPI 名称)", lines));
            }
            catch (Exception e) { sections.Add(new ProbeSection("B. 已配对蓝牙类设备 (SetupAPI 名称)", Array.Empty<string>(), e.Message)); }

            sections.Add(await RunAsync("C. BLE GATT Battery Service 扫描", () => BleSource.ProbeAllAsync()));
            sections.Add(Run("D. 罗技 HID++ (VID_046D USB)", () => HidPlusPlusSource.ProbeLines()));
            sections.Add(Run("E. 厂商 2.4G HID 协议 (CompX/ATK/Evision/page)", () => VendorHidSource.ProbeLines()));
            sections.Add(Run("F. 蓝牙设备属性电池 (系统已解析)", () => BtBatterySource.ProbeLines()));
            sections.Add(Run("G. XInput 手柄", () => XInputSource.ProbeLines()));

            var report = new ProbeReport(DateTime.Now, Environment.ProcessId, Environment.ProcessPath, sections);
            string exeDir = Path.GetDirectoryName(Environment.ProcessPath ?? AppContext.BaseDirectory) ?? AppContext.BaseDirectory;
            string textPath = Path.Combine(exeDir, "probe.txt");
            string jsonPath = Path.Combine(exeDir, "probe.json");
            string text = FormatText(report);
            try { File.WriteAllText(textPath, text, Encoding.UTF8); } catch { }

            string output;
            string outputPath;
            if (json)
            {
                output = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
                outputPath = jsonPath;
                try { File.WriteAllText(jsonPath, output, Encoding.UTF8); } catch { }
            }
            else
            {
                output = text;
                outputPath = textPath;
            }

            if (AttachConsole(ATTACH_PARENT_PROCESS))
            {
                try
                {
                    using var stdout = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
                    Console.SetOut(stdout);
                    Console.Out.Write(output);
                }
                catch { }
            }
            Console.Error.WriteLine("probe written to " + outputPath);
        }

        private static ProbeSection CreateSection(string name, IEnumerable<string> lines)
        {
            var list = lines.ToList();
            return new(name, list.Count == 0 ? new[] { "(无)" } : list);
        }

        private static ProbeSection Run(string name, Func<List<string>> probe)
        {
            try { return CreateSection(name, probe()); }
            catch (Exception e) { return new ProbeSection(name, Array.Empty<string>(), e.Message); }
        }

        private static async Task<ProbeSection> RunAsync(string name, Func<Task<List<string>>> probe)
        {
            try { return CreateSection(name, await probe()); }
            catch (Exception e) { return new ProbeSection(name, Array.Empty<string>(), e.Message); }
        }

        private static string FormatText(ProbeReport report)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"probe at {report.GeneratedAt:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"pid={report.ProcessId} exe={report.Executable}");
            foreach (var section in report.Sections)
            {
                sb.AppendLine("== " + section.Name + " ==");
                foreach (var line in section.Lines) sb.AppendLine("  " + line);
                if (section.Error is not null) sb.AppendLine("  异常: " + section.Error);
            }
            return sb.ToString();
        }

        private const uint ATTACH_PARENT_PROCESS = 0xFFFFFFFF;

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(uint dwProcessId);
    }
}
