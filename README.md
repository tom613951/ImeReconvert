# ImeReconvert

> **英文 / CapsLock 状态下误打的拼音，一键回灌给系统输入法转为中文候选。**

![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-0078D4?style=flat-square)
![Framework](https://img.shields.io/badge/.NET-10.0%20Windows-512BD4?style=flat-square)
![Architecture](https://img.shields.io/badge/IME-Win32%20%2F%20IMM32%20%2F%20TSF-2EA44F?style=flat-square)
![License](https://img.shields.io/badge/License-MIT-blue?style=flat-square)

> 当前版本：**v1.0.2** · [Release Notes](https://github.com/tom613951/ImeReconvert/releases/tag/v1.0.2)

在专注看键盘打字时，经常会在输入法处于**英文状态**或误开 **`CapsLock`** 的情况下敲出一整串拼音（例如 `nihao`）。**ImeReconvert** 通过低级键盘钩子记录最近 3 秒内的连续字母输入，按下自定义触发键后，自动校验/切换至中文输入态并将原拼音回灌给当前系统输入法重新组词，**不内置自研词库，完全复用系统输入法引擎**。

> **测试范围说明**：本项目已在本地 Windows 环境基于 **微信输入法（WeType 3.0.4.16）** 完成端到端实测；其它基于标准 Windows IME 接口的输入法（如微软拼音、搜狗等）理论兼容但**尚未实测**，欢迎提交反馈或 PR。

---

## 核心特性

- **复用系统输入法引擎**：不维护本地拼音词库，保留你当前的词频习惯、云候选与快捷键体系。
- **英文态 & `CapsLock` 双场景支持**：
  - 正常中文态下按下触发键自动忽略并原样放行，不干扰正常打字（例如回车输入字母）。
  - `CapsLock` 开启时支持触发：先自动关闭大写锁定；若关闭后本身已处于中文态则跳过切换键，否则切至中文后再回灌。
- **切换校验与防误覆盖**：通过跨进程 `WM_IME_CONTROL`（`IMC_GETOPENSTATUS` / `IMC_GETCONVERSIONMODE`）校验确实进入中文态后再删字重打，失败时自动重试或安全中止，避免把原字母删掉后重打一遍英文。
- **支持空格与中途退格修正**：输入过程中按 `Space` 不会在空格处截断（回灌时会完整删除含空格在内的整段文本并合并拼音重新输入），按 `Backspace` 会同步修正内部字符缓冲而非整串丢弃（`Ctrl/Alt+Backspace`、方向键、标点或鼠标点击仍会重置缓冲）。
- **中/英切换键自动探测**：首次启动（`ImeToggle = "Auto"`）或手动点击“自动检测”，通过受控测试输入框实测识别当前输入法的切换键（`Shift / Ctrl / Ctrl+Space / Shift+Space`）。
- **Win11 风格托盘与设置界面**：自绘深/浅色主题自适应、Per-System DPI 缩放、WinUI 3 风格设置页（可折叠卡片、下拉弹层、开关滑块），支持**双击托盘打开设置**与**管理员权限开机自启**（基于计划任务 `HighestAvailable`，登录后免 UAC 弹窗）。

## 更新日志

### v1.0.2（2026-12-15）

- **升级 .NET 10**：目标框架由 `net9.0-windows` 升级为 `net10.0-windows`，同步 SDK / 运行时与自测路径说明。
- **稳定性与细节打磨**：修复快捷键标点/特殊键往返解析、切换失败后误敲 AutoCommit 空格、Win10 字体回退、边界键遗漏、StartupManager 超时与 ToggleDetector 重入等；补齐键盘焦点/无障碍细节与单实例保护。
- **实机验证**：微信输入法 WeType 3.0.4.16 端到端按键回灌与 UAC 开机自启计划任务实测通过；详见 [verification-report.md](scratch/verification-report.md) 与 [real-machine-verification-report.md](scratch/real-machine-verification-report.md)。

---

## 工作原理

```text
用户连续输入拼音字母（3 秒内，支持 Backspace 修正）
  │
  ▼  按下触发快捷键（默认 Ctrl+Alt+R，可自定义如 F9）
[1] 状态门控：!CapsLock 且处于中文 IME 态 → 忽略并放行按键
  │
  ▼  英文态 或 CapsLock 开启
[2] 状态切换与校验：
     ├─ 若 CapsLock 开启 → 关闭 CapsLock 并等待输入法恢复状态
     ├─ 若仍非中文态 → 发送设置的切换键（20ms 按键保持）→ 轮询校验中文态
     └─ 校验未通过 → 尝试 IMC 置位 / 重试切换 → 仍失败则中止，保护原文本
  │
  ▼  已确认中文态
[3] 文本回灌：
     ├─ 切换键为 Shift / CapsLock → 原子退格清空 → 延迟 15ms → 重新键入拼音出候选
     └─ 切换键非 Shift（如 Ctrl）→ 优先 Shift+Left 选中+剪贴板哨兵校验就地替换，失败则安全回退
```

---

## 快速开始

### 1. 选择发行包

可直接前往 [Releases](https://github.com/tom613951/ImeReconvert/releases) 下载，或使用本地打包输出：

| 版本 | Release 文件名 / 本地路径 | 说明 |
|---|---|---|
| **便携版**（推荐） | `ImeReconvert-v1.0.2-portable-win-x64.exe`（本地 `dist\ImeReconvert.exe`） | 自包含 .NET 10 运行时，单文件约 100 MB，双击即用 |
| **轻量版** | `ImeReconvert-v1.0.2-lite-win-x64.exe`（本地 `dist-lite\ImeReconvert.exe`） | 约 0.4 MB，需本机已安装 [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) |

### 2. 首次配置

1. 启动程序后，系统托盘出现图标；**双击托盘图标**（或右键 → **设置…**）打开设置页。
2. **触发快捷键**：点击 **录入** 按下目标按键或组合键（建议避开 `Ctrl+C` 等高频键；若输入法用 `Ctrl` 切中英，建议使用 `F9` 等无修饰键）。
3. **中/英切换键**：必须与你的输入法实际配置一致（本地基于微信输入法测试，通常为 `Shift`），也可点击 **自动检测** 自动识别。
4. 如需在**以管理员身份运行的窗口**（如管理员终端、任务管理器等）中生效，请右键以管理员身份运行本程序，或在设置中开启 **开机自启（管理员）**。

---

## 配置与日志

配置文件与运行日志位于 `%APPDATA%\ImeReconvert\`：

- **配置文件**（`settings.json`）：

| 字段 | 类型 | 默认值 | 说明 |
|---|---|---|---|
| `Trigger` | `string` | `"Ctrl+Alt+R"` | 触发回灌的全局快捷键（支持单键与组合键） |
| `ImeToggle` | `string` | `"Auto"` | 中/英切换键：`Auto` / `Shift` / `Ctrl` / `Alt` / `Ctrl+Space` / `Shift+Space` / `CapsLock` |
| `AutoCommit` | `bool` | `false` | 回灌完成约 130ms 后是否自动敲空格上屏首个候选词 |
| `Beep` | `bool` | `true` | 触发回灌时是否播放系统提示音 |
| `Enabled` | `bool` | `true` | 是否启用全局快捷键拦截（也可在托盘菜单即时切换） |

- **运行日志**（`log.txt`）：记录启动参数、自动探测结果、中文态忽略原因、IME 句柄诊断值（`hkl` / `open` / `conv`）及每次回灌耗时与路径，可通过托盘右键 → **打开日志** 快速查看。

---

## 源码构建与测试

### 环境要求

- Windows 10 / 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)（或兼容编译目标 `net10.0-windows` 的更高版本 .NET SDK）
- 无第三方 NuGet 依赖，仅使用 .NET 10 Windows Desktop 框架（`Microsoft.WindowsDesktop.App`）

### 构建、自测与打包

```powershell
# 1. 编译 Release
dotnet build .\ImeReconvert.csproj -c Release

# 2. 运行内置单元测试与 UI/状态机自测（输出 SELF_TEST_PASS 且退出码为 0）
.\bin\Release\net10.0-windows\ImeReconvert.exe --self-test

# 3. 发布轻量单文件版（依赖桌面运行时）
dotnet publish .\ImeReconvert.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o .\dist-lite

# 4. 发布便携单文件版（自包含运行时）
dotnet publish .\ImeReconvert.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o .\dist
```

### 项目结构

| 文件 | 职责 |
|---|---|
| `Program.cs` | 全局键鼠钩子（`WH_KEYBOARD_LL` / `WH_MOUSE_LL`）、IME 状态探测与回灌核心、托盘上下文与自测入口 |
| `ToggleDetector.cs` | 受控输入框内的切换键自动探测 |
| `StartupManager.cs` | 基于 `schtasks.exe` 的高权限（`HighestAvailable`）开机自启计划任务管理 |
| `SettingsForm.cs` | WinUI 3 风格设置窗口与快捷键录入 |
| `SettingsCard.cs` | 可折叠设置卡片（`SettingsExpander`）与自定义开关控件（`FluentToggleSwitch`） |
| `SettingsControls.cs` | 主题 Token、DPI 缩放、按钮、文本框、自定义下拉框与弹层（`FluentComboBox` / `FluentListPopup`） |
| `Win11Menu.cs` | Win11 风格自绘托盘右键菜单 |

---

## 已知限制与排查

| 现象 | 原因与处理 |
|---|---|
| 管理员窗口内按触发键无反应 | 受 Windows UIPI 安全机制限制，普通权限进程无法向高权限窗口注入按键。请开启 **开机自启（管理员）** 或以管理员身份运行本程序。 |
| 已删除并切换，但某些沙箱/游戏窗口仍无效 | 游戏直读驱动输入（DirectInput）或强隔离控件不响应 `SendInput`；部分纯 TSF 宿主窗口若未返回标准 IMM32 状态，可查看 `log.txt` 里的 `ime=` / `open=` / `conv=` 诊断字段。 |
| 使用独立“英语(美国)”键盘布局误打 | 若整套键盘布局已切至 `en-US`（`0x0409`）而非中文输入法内的英文态，单一中/英切换键无法切回中文输入法，需先切回中文键盘布局（此类场景可配合按窗口自动切输入法工具使用）。 |

---

## 开源协议

本项目基于 [MIT License](LICENSE) 开源。
