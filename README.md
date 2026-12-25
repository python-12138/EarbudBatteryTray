# EarbudBatteryTray

Windows 系统托盘电池监视工具，用于集中查看耳机、蓝牙设备及其他受支持输入设备的电池电量。

## 功能

- 在 Windows 系统托盘中显示设备电池状态
- 通过 BLE、Windows Battery Class、蓝牙 HID、厂商 HID 和 XInput 等来源读取电量
- 支持多个设备同时监测
- 支持设备重命名
- 支持配置持久化和开机自启动
- 支持自定义低电量提醒阈值（默认 50%）和通知开关
- 支持在设备卡片中为单个设备设置独立提醒阈值，留空可恢复通用阈值
- 提供 `--probe` 模式，用于探测和诊断设备电池信息

## 技术栈

- .NET 10
- WPF / Windows Forms
- Windows 10 SDK `10.0.19041.0` 或更高版本
- C# 最新语言版本
- [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet)
- [HandyControl](https://github.com/HandyOrg/HandyControl)

## 系统要求

- Windows 10 版本 2004（内部版本 19041）或更高版本
- x64 操作系统和运行环境
- 已安装 .NET 10 SDK（从源码构建时）

## 构建

```powershell
dotnet restore .\EarbudBatteryTray\EarbudBatteryTray.csproj
dotnet build .\EarbudBatteryTray\EarbudBatteryTray.csproj -c Release -p:Platform=x64
```

## 运行

```powershell
dotnet run --project .\EarbudBatteryTray\EarbudBatteryTray.csproj -c Release
```

探测模式：

```powershell
dotnet run --project .\EarbudBatteryTray\EarbudBatteryTray.csproj -- --probe
```

生成结构化诊断报告：

```powershell
dotnet run --project .\EarbudBatteryTray\EarbudBatteryTray.csproj -- --probe --json
```

探测模式会在程序目录生成 `probe.txt`；使用 `--json` 时还会生成按数据来源分组的 `probe.json`，适合提交 Issue 时附带。

## 项目结构

- `Diagnostics`：诊断和探测功能
- `Sources`：不同硬件协议和 Windows API 的电池数据来源
- `Services`：电池监测服务
- `Presentation`：托盘图标、窗口和 ViewModel
- `Persistence`：配置、缓存和设备名称持久化
- `Infrastructure`：Windows 系统基础设施和日志

## 文档

- [设备兼容性](COMPATIBILITY.md)
- [贡献指南](CONTRIBUTING.md)

## 开源协议

本项目使用 [MIT License](LICENSE) 发布。第三方依赖仍受其各自许可证约束。

## 状态说明

本项目目前面向 Windows 桌面环境。不同设备是否能够显示电量，取决于设备支持的协议、驱动程序以及 Windows 对该设备的暴露方式。
