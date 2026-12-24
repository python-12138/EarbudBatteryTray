# 设备兼容性

EarbudBatteryTray 通过多个 Windows 和硬件数据来源读取电量。设备是否可用取决于型号、固件、连接方式、驱动程序以及 Windows 是否公开电池属性。

## 数据来源

| 来源 | 适用范围 | 说明 |
|---|---|---|
| BLE GATT Battery Service | 支持标准 BLE 电池服务的设备 | 通常需要设备已连接，并公开 `0x180F` 服务 |
| Windows Battery Class | 向 Windows 电池类驱动注册的设备 | 由 SetupAPI 和电池 IOCTL 读取 |
| Bluetooth/HID | 暴露蓝牙 HID 电量属性的设备 | 设备可能只提供整体电量 |
| Logitech HID++ | Logitech USB 接收器及兼容设备 | 需要设备支持 HID++ 电量特性 |
| Vendor HID | 已适配的厂商 2.4G HID 协议 | 不同厂商和固件可能需要单独适配 |
| XInput | XInput 手柄 | 用于手柄电量，不代表所有蓝牙手柄都支持 |

## 已验证设备

目前仓库没有提交完整的硬件实验室清单。欢迎通过 Issue 或 Pull Request 补充下表：

| 设备型号 | 连接方式 | 左右耳 | 充电盒 | 数据来源 | Windows 版本 | 状态 |
|---|---|---:|---:|---|---|---|
| 待补充 | | | | | | |

## 遇到设备无法识别时

1. 确认设备已连接，并等待 Windows 完成蓝牙配对。
2. 在托盘菜单运行探测报告。
3. 推荐使用结构化报告：

   ```powershell
   EarbudBatteryTray.exe --probe --json
   ```

4. 将 `probe.json`、Windows 版本、设备型号和连接方式附加到 Issue。
5. 删除报告中的个人设备名称、序列号或路径信息后再公开提交。

探测报告只用于诊断，不保证所有硬件协议都能被识别。
