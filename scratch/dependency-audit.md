# ImeReconvert 组件依赖审计

- 仓库：https://github.com/tom613951/ImeReconvert
- 基线：main @ 64207c5（v1.0.1）
- 审计时间：2026-12-15

## 直接依赖

| 依赖 | 升级前 | 升级后 | 结论 |
| --- | --- | --- | --- |
| .NET Windows Desktop 框架（Microsoft.WindowsDesktop.App） | net9.0-windows / 9.0.23 | net10.0-windows / 10.0.16 | 升级到当前 LTS 版 |
| NuGet 包（PackageReference） | 0 个 | 0 个 | 无第三方组件依赖 |

`dotnet list package --outdated --include-transitive`：项目没有任何包引用，无过期包。
`dotnet list package --vulnerable --include-transitive`：没有易受攻击的包。
`dotnet list package --deprecated --include-transitive`：没有已弃用的包。

## 升级依据

- .NET 9（STS）已于 2026-11-10 结束支持；.NET 10 为 LTS（2025-11-11 发布，支持至 2028-11-14）。
- 本机已安装 .NET SDK 10.0.405，Microsoft.WindowsDesktop.App 10.0.16。
- 本项目是纯 WinForms 应用，无 NuGet 依赖、无传递依赖；唯一需要升级的组件是目标框架。

## 兼容性结论

- [ImeReconvert.csproj](../ImeReconvert.csproj#L5)：`TargetFramework` 由 `net9.0-windows` 升级为 `net10.0-windows`，`UseWindowsForms=true` 保持不变。
- 源码只使用 WinForms / System.Drawing / P/Invoke（user32、imm32、dwmapi），不依赖 .NET 9 已移除 API。
- Release 构建：0 个警告，0 个错误；`--self-test` 输出 SELF_TEST_PASS（退出码 0）。
- .NET 10 WinForms 的 dark mode 等新 API 未强制采用（自绘 UI 已有独立的主题判定与配色），保持最小改动。

## 变更位置

- [ImeReconvert.csproj](../ImeReconvert.csproj#L5)：`net9.0-windows` → `net10.0-windows`
- [README.md](../README.md#L6)：框架徽章、运行时/ SDK 要求与默认输出路径同步为 .NET 10（共 5 处）

## 未处理项

- 无第三方 NuGet 包可升级。
- `dotnet list package --outdated --include-transitive` 无法给出框架级更新建议；框架升级依据采用 .NET 官方支持策略与本地 SDK 版本核对。
