# PLC 字符串回归检查

在仓库根目录运行（需已还原应用的 Paket/NuGet 依赖）：

```powershell
dotnet run --project tests/S7SvrSim.RegressionTests
```

控制台程序失败时返回非零退出码，成功时打印检查数量。检查包括：外部原始字节解析、SMART 单字节长度头、S7-1200 与 Snap7 格式兼容、空字符串和最大长度、非法长度和越界、项目 XML 保存及旧项目默认值、实际 `.s7proj` 文件的加载切换和保存、配置保存通知、自动分配地址，以及 DB/MB/IB/QB 服务和信号监看的集成行为。

本次本机验证通过 98 项检查（PLC 类型已收敛为两种）。补齐仓库根目录的 `NuGet.Config` 并修正 Paket 中失效的包源后，原始解决方案的 Paket/NuGet 依赖还原、标准 Debug 构建（包含 Fody 编织）及本测试项目均已通过。仍存在原有 .NET 6 生命周期和部分依赖的目标框架兼容性警告。

测试项目的 `S7SvrSimProject`、`RegressionReferenceDirectory` 和 `RegressionTargetFramework` 属性保留用于依赖不可用时的离线验证，分别指定临时应用项目、依赖 DLL 路径和目标框架。正常运行不需设置。
