// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Foundation;
using Windows.Storage.Streams;
using EarbudBatteryTray.Models;

namespace EarbudBatteryTray.Sources
{
    // Backend B: BLE GATT Battery Service (0x180F), level char 0x2A19, user description 0x2A69 (L/R/case)
    internal sealed class BleSource : IBatterySource
    {
        public string DisplayName => "BLE GATT";

        public async Task<IReadOnlyList<Reading>> ReadAsync(string keyword, CancellationToken ct = default)
            => await ReadAllAsync(keyword);

        private static readonly Guid BasUuid = new("0000180f-0000-1000-8000-00805f9b34fb");
        private static readonly Guid LevelUuid = new("00002a19-0000-1000-8000-00805f9b34fb");
        private static readonly Guid DescUuid = new("00002a69-0000-1000-8000-00805f9b34fb");

        public static async Task<List<string>> ProbeAllAsync()
        {
            var log = new List<string>();
            DeviceInformation[] devs;
            try
            {
                devs = (await DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelectorFromPairingState(true)).AsTask()).ToArray();
            }
            catch (Exception e) { log.Add("枚举失败: " + e.Message); return log; }

            log.Add($"已配对LE设备数: {devs.Length}");
            foreach (var d in devs)
            {
                log.Add($"- {d.Name ?? "(无名)"} [{d.Id}]");
                try
                {
                    using var ble = await BluetoothLEDevice.FromIdAsync(d.Id).AsTask();
                    if (ble is null) { log.Add("    FromIdAsync=null (经典蓝牙/无法建LE连接)"); continue; }
                    var svc = await ble.GetGattServicesForUuidAsync(BasUuid).AsTask();
                    log.Add($"    BAS服务: {svc.Status}");
                    if (svc.Status != GattCommunicationStatus.Success) continue;
                    foreach (var s in svc.Services)
                    {
                        var ch = await s.GetCharacteristicsAsync().AsTask();
                        if (ch.Status != GattCommunicationStatus.Success) { log.Add("    枚举特征失败: " + ch.Status); continue; }
                        foreach (var c in ch.Characteristics)
                        {
                            log.Add($"    特征 {c.Uuid}");
                            if (c.Uuid == LevelUuid)
                            {
                                var r = await c.ReadValueAsync().AsTask();
                                log.Add(r.Status == GattCommunicationStatus.Success
                                    ? $"    0x2A19 读取= {Byte0(r.Value)}%"
                                    : $"    0x2A19 读取失败: {r.Status}");
                            }
                            if (c.Uuid == DescUuid)
                            {
                                var r = await c.ReadValueAsync().AsTask();
                                if (r.Status == GattCommunicationStatus.Success)
                                    log.Add("    0x2A69 描述: " + Utf8(r.Value));
                            }
                        }
                    }
                }
                catch (Exception e) { log.Add("    异常: " + e.GetType().Name + " " + e.Message); }
            }
            return log;
        }

        public static async Task<List<Reading>> ReadAllAsync(string keyword)
        {
            var result = new List<Reading>();
            DeviceInformation[] devs;
            try
            {
                devs = (await DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelectorFromPairingState(true)).AsTask()).ToArray();
            }
            catch { return result; }

            foreach (var d in devs)
            {
                if (string.IsNullOrEmpty(d.Name)) continue;
                if (keyword.Length > 0 && d.Name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) < 0) continue;
                try
                {
                    using var ble = await BluetoothLEDevice.FromIdAsync(d.Id).AsTask();
                    if (ble is null) continue;
                    var svc = await ble.GetGattServicesForUuidAsync(BasUuid).AsTask();
                    if (svc.Status != GattCommunicationStatus.Success) continue;

                    foreach (var s in svc.Services)
                    {
                        var ch = await s.GetCharacteristicsAsync().AsTask();
                        if (ch.Status != GattCommunicationStatus.Success) continue;
                        var levels = ch.Characteristics.Where(c => c.Uuid == LevelUuid).ToList();
                        var descs = ch.Characteristics.Where(c => c.Uuid == DescUuid).ToList();
                        for (int idx = 0; idx < levels.Count; idx++)
                        {
                            string? label = null;
                            if (idx < descs.Count)
                            {
                                var dr = await descs[idx].ReadValueAsync().AsTask();
                                if (dr.Status == GattCommunicationStatus.Success) label = Utf8(dr.Value);
                            }
                            var r = await levels[idx].ReadValueAsync().AsTask();
                            if (r.Status == GattCommunicationStatus.Success)
                                result.Add(new Reading(d.Name, label, Byte0(r.Value), "ble-gatt"));
                        }
                    }
                }
                catch { /* device offline / link setup failed */ }
            }
            return result;
        }

        private static int Byte0(IBuffer buf)
        {
            if (buf.Length == 0) return -1;
            var reader = DataReader.FromBuffer(buf);
            return reader.ReadByte();
        }

        private static string Utf8(IBuffer buf)
        {
            if (buf.Length == 0) return "";
            var reader = DataReader.FromBuffer(buf);
            byte[] data = new byte[buf.Length];
            reader.ReadBytes(data);
            int start = data.Length > 0 ? 1 : 0;
            return Encoding.UTF8.GetString(data, start, data.Length - start);
        }
    }
}
