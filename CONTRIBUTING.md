# 贡献指南

感谢参与 EarbudBatteryTray。提交代码前请先阅读项目的 [README](README.md) 和 [设备兼容性说明](COMPATIBILITY.md)。

## 开发环境

- Windows 10 版本 2004 或更高版本
- .NET 10 SDK
- Visual Studio 2026 或支持 .NET 10 的开发环境

## 本地验证

```powershell
dotnet restore .\EarbudBatteryTray.slnx
dotnet build .\EarbudBatteryTray.slnx -c Release -p:Platform=x64
dotnet test .\EarbudBatteryTray.Tests\EarbudBatteryTray.Tests.csproj -c Release
```

如果修改硬件来源，请使用真实设备运行：

```powershell
dotnet run --project .\EarbudBatteryTray\EarbudBatteryTray.csproj -- --probe --json
```

## 提交设备兼容性问题

请尽量提供：

- 设备品牌、完整型号和固件版本
- 连接方式（BLE、蓝牙、USB 接收器等）
- Windows 版本和系统架构
- `probe.json` 诊断报告
- 期望结果和实际结果

请先删除诊断报告中的个人信息、序列号和本地路径。

## 代码约定

- 保持硬件访问位于 `Sources` 层，不要把 Windows API 调用直接放入 ViewModel。
- 新增硬件来源时实现 `IBatterySource`，并补充不依赖真实硬件的单元测试。
- 不要让单个来源异常阻断其他来源；需要让 `BatteryMonitor` 记录并隔离失败。
- 配置和持久化格式变化时考虑向后兼容。
- 每个独立需求使用一个清晰的 Git 提交。

## Pull Request

Pull Request 应说明：

- 变更目的和影响范围
- 已执行的构建和测试命令
- 是否需要真实硬件验证
- 是否修改了用户配置或数据格式
