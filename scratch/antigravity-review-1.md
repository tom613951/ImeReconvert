# ImeReconvert 第一轮只读代码审核报告

## 1. 审核对象

- **目标仓库**：`C:\Users\X\Desktop\dsh\github\ime`（基线 `main @ 64207c5` / v1.0.1，含当前未提交的 .NET 10 升级改动）
- **审核范围**：
  - 工程与文档：`ImeReconvert.csproj`、`README.md`、`scratch/dependency-audit.md`、`.gitignore`
  - 全部 C# 源码：`Program.cs`、`SettingsForm.cs`、`SettingsControls.cs`、`SettingsCard.cs`、`Win11Menu.cs`、`StartupManager.cs`、`ToggleDetector.cs`
- **审核准则**：`winforms` 技能规范、`ponytail` 精简与最小完整改动原则，以及运行时/Win32 API 正确性
- **审核性质**：只读审核，未修改任何项目源码或工程配置

---

## 2. 审核结论

1. **依赖升级成立，但尚有“收尾细节”待补**：
   - `ImeReconvert.csproj` 第 5 行已将 `<TargetFramework>` 从 `net9.0-windows` 升级为 `net10.0-windows`；项目为纯 WinForms 应用，无任何 NuGet `PackageReference`（0 过期、0 漏洞、0 弃用）。
   - Release 全量构建（`dotnet build .\ImeReconvert.csproj -c Release --no-incremental`）**0 个警告、0 个错误**；`--self-test` 在重定向标准输出后返回退出码 `0` 并输出 `SELF_TEST_PASS`。
   - 排除 `.git/`、`bin/`、`obj/` 后，全仓 `.NET 9` 引用仅残留在历史审计记录 `scratch/dependency-audit.md`（共 5 处，属预期记录）；`README.md` 已同步为 .NET 10，但 `bin\Release\net9.0-windows` 与 `obj\Release\net9.0-windows` 旧构建目录仍在本地工作区（已被 `.gitignore` 忽略）。
2. **源码整体质量可用，但存在 1 个 P1 功能缺陷及多项 P2/P3 可打磨点**：
   - **P1（1 项）**：设置页录制标点/特殊键快捷键（如 `Ctrl+;`、`Ctrl+/`、`Ctrl+Backspace` 等）时，`Hotkey.KeyName` 生成的名称无法被 `Hotkey.TryResolveKey` 解析，导致保存必定失败并连带丢失同次其它设置修改。
   - **P2（8 项）**：涵盖 `DoClearRetype` 中止后仍误发 `AutoCommit` 空格、Win10 下字体回退静默变为 `Microsoft Sans Serif`、`IsBoundary` 漏掉 `Tab`/`\``、`StartupManager` 管道读取与超时读取 `ExitCode` 隐患、`ToggleDetector` 提前关窗后向后台窗口泄放按键、设置页下拉框可能填入 `Auto`/空值、托盘菜单多开/短防抖滞留，以及非文本剪贴板被清空等问题。
   - **P3（6 项）**：主要为 `FluentCheckBox` / `TypeAscii` / `UiTheme.IconFont` / 跨进程 `ImmGetContext` 等死代码或重复代码、`AppSettings.Seamless` 幽灵字段、日志并发写入与无单实例锁、控件键盘焦点与鼠标捕获细节。

---

## 3. 依赖升级核查详情

| 检查项 | 结果 | 说明 |
| --- | --- | --- |
| 目标框架 | 通过 | [ImeReconvert.csproj](file:///C:/Users/X/Desktop/dsh/github/ime/ImeReconvert.csproj#L5) 为 `net10.0-windows`，本地已装 .NET SDK `10.0.405` 与 `Microsoft.WindowsDesktop.App 10.0.16` |
| NuGet 包审计 | 通过 | `--outdated` / `--vulnerable` / `--deprecated --include-transitive` 均确认 0 个包引用 |
| `.NET 9` 文本残留 | 通过（仅历史文档） | 排除 `.git/bin/obj` 后仅 [dependency-audit.md](file:///C:/Users/X/Desktop/dsh/github/ime/scratch/dependency-audit.md) 命中 5 处升级对比记录；本地另存有未清理的 `bin/Release/net9.0-windows` 与 `obj/Release/net9.0-windows` 构建目录 |
| README 一致性 | 基本一致（2 处提示） | [README.md](file:///C:/Users/X/Desktop/dsh/github/ime/README.md#L6) 徽章、Runtime/SDK 要求、自测路径已更新为 .NET 10；注意两点：<br>1. [README.md#L59-L60](file:///C:/Users/X/Desktop/dsh/github/ime/README.md#L59-L60) 的 Release 包名仍为 `v1.0.1`，若本次升级发版需同步版本号；<br>2. [README.md#L103](file:///C:/Users/X/Desktop/dsh/github/ime/README.md#L103) 直接执行 `WinExe` 的 `--self-test` 在交互式终端不回显 stdout，需通过管道/重定向或检查退出码确认 `SELF_TEST_PASS` |
| 编译与自测 | 通过 | Release 构建 `0 个警告 / 0 个错误`；`--self-test` 退出码 `0`、stdout 为 `SELF_TEST_PASS` |

---

## 4. 源码问题清单

### P1（真实功能缺陷，影响核心可用性）

#### [P1-1] 快捷键录制与字符串解析往返断裂，标点及特殊键保存必定失败
- **位置**：
  - [Program.cs#L284-L353](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L284-L353)（`Hotkey.TryParse` / `TryResolveKey` / `KeyName`）
  - [SettingsForm.cs#L150-L160](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsForm.cs#L150-L160)（`_ok.Click`）、[SettingsForm.cs#L285-L307](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsForm.cs#L285-L307)（`ProcessCmdKey`）
  - [Program.cs#L491-L496](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L491-L496)（`OpenSettings`）
- **问题**：
  1. 用户点击“录入”按下常见标点或组合键（例如 `Ctrl+;`、`Ctrl+/`、`` Ctrl+` ``、`Alt+-`、`Ctrl+Backspace` 等）时，`SettingsForm.ProcessCmdKey` 调用 `Hotkey.Build(mods, code)`，`Hotkey.KeyName`（`L335-L350`）将其格式化为 `` ` ``、`-`、`=`、`[`、`]`、`\`、`;`、`'`、`,`、`.`、`/`、`Esc`、`Backspace`；但 `Hotkey.TryResolveKey`（`L302-L316`）仅处理单字母数字、`F1..F24` 与 `Enum.TryParse<Keys>`，完全没有反向映射表，全部返回 `false`。
  2. `SettingsForm` 在点击“保存”时未先校验快捷键直接 `DialogResult = DialogResult.OK` 关闭窗口，导致回到 `TrayContext.OpenSettings` 后触发 `ApplyTrigger` 失败弹窗“触发快捷键无法识别，未保存”，连同用户同次修改的 `ImeToggle`、`AutoCommit`、`Beep`、`AutoStart` 一起丢失。
  3. 附加细节：`ProcessCmdKey` 未过滤 `LWin`/`RWin`/`CapsLock` 等系统键；`Enum.TryParse<Keys>` 会把纯数字串（如 `"999"`）当合法键码解析。
- **最小修复建议**：
  - 用同一组键名映射表同时驱动 `Hotkey.KeyName` 与 `Hotkey.TryResolveKey`（含 `` ` ``..`/` 及 `Esc`、`Backspace`），并限制 `Enum.TryParse` 不接受纯数字/修饰键；
  - 在 `SettingsForm` 的 `_ok.Click` 中先调用 `Hotkey.TryParse(_txtTrigger.Value, out _)` 校验，失败时提示并阻止关闭窗体；
  - 在 `--self-test` 补充 `Hotkey.Build` -> `Hotkey.TryParse` 往返测试。

---

### P2（高概率边缘 Bug、线程/子进程隐患、UI 与资源缺陷）

#### [P2-1] `DoClearRetype` 切换失败中止后，`DoConvert` 仍执行 `AutoCommit` 误敲空格
- **位置**：[Program.cs#L878-L884](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L878-L884)、[Program.cs#L1024-L1037](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L1024-L1037)
- **问题**：当 `AutoCommit = true` 且走清空重打分支（`Shift` 切换键或 `Seamless` 返回 `0` 回退）时，若 `SwitchToChineseAndVerify` 失败，`DoClearRetype` 会提前 `return` 以保护原英文文本不被删除；但因其返回 `void`，`DoConvert` 第 883 行仍会执行 `Thread.Sleep(130); Native.Tap(Native.VK_SPACE);`，在失败后向文档误输入一个空格。
- **最小修复建议**：将 `DoClearRetype` 改为返回 `bool`（`SwitchToChineseAndVerify` 失败返回 `false`），`DoConvert` 仅在成功完成回灌时触发 `AutoCommit`。

#### [P2-2] Windows 10 下 `Segoe UI Variable` 回退逻辑失效，界面退化为 `Microsoft Sans Serif`
- **位置**：[SettingsControls.cs#L31-L35](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsControls.cs#L31-L35)（`UiTheme.Font`）、[SettingsForm.cs#L244-L248](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsForm.cs#L244-L248)（`SettingsForm.TitleFont`）
- **问题**：两处试图用 `try { new Font("Segoe UI Variable ...", ...); } catch { new Font("Segoe UI", ...); }` 在旧系统回退字体。但 GDI+ `new Font` 遇到缺失字体名**不会抛出异常**，而是静默回退到 `Microsoft Sans Serif`（已在当前环境通过缺失字体名实测确认）。在 `README.md` 声明支持的 Windows 10 上（无 `Segoe UI Variable`），设置页与托盘菜单会全部变成 `Microsoft Sans Serif`。同仓 [SettingsControls.cs#L39-L48](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsControls.cs#L39-L48) 与 [Win11Menu.cs#L136-L150](file:///C:/Users/X/Desktop/dsh/github/ime/Win11Menu.cs#L136-L150) 已用 `f.Name == name` 校验处理过图标字体。
- **最小修复建议**：抽取 `UiTheme.CreateFont(string[] families, float size, FontStyle style)`，按候选列表创建并检查 `f.Name == name`（不匹配则 `Dispose`），统一供 `UiTheme.Font`、`SettingsForm.TitleFont` 和图标字体复用。

#### [P2-3] `IsBoundary` 遗漏 `Tab` 与反引号键，`KbHook` 字符追踪忽略 `Win` 修饰键
- **位置**：[Program.cs#L581-L596](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L581-L596)、[Program.cs#L622-L635](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L622-L635)
- **问题**：`IsBoundary` 未包含 `0x09`（`VK_TAB`）与 `0xC0`（`VK_OEM_3`，`` ` ``/`~`）。用户敲完几个字母后按 `Tab` 跳到下一个输入框再继续输入，缓冲区不会清空，触发回灌时会在新焦点框发送累计长度的退格；此外按 `Win+R` 等组合键时 `IsLetter` 分支未检查 `VK_LWIN`/`VK_RWIN`，会把 `r` 记入缓冲。
- **最小修复建议**：在 `IsBoundary` 补充 `0x09` 和 `0xC0`，并在 `KbHook` 的 `modHeld` 判断中纳入 `VK_LWIN (0x5B)` / `VK_RWIN (0x5C)`。

#### [P2-4] `StartupManager` 子进程重定向未消费管道、同步读双流风险及超时后强读 `ExitCode`
- **位置**：[StartupManager.cs#L30-L52](file:///C:/Users/X/Desktop/dsh/github/ime/StartupManager.cs#L30-L52)（`IsEnabled`）、[StartupManager.cs#L175-L225](file:///C:/Users/X/Desktop/dsh/github/ime/StartupManager.cs#L175-L225)（`RunSchtasks`）
- **问题**：
  1. `IsEnabled()` 开启了 `RedirectStandardOutput`/`RedirectStandardError` 却未消费输出，且未判断 `p.WaitForExit(5000)` 返回值；若子进程输出堵塞或超时未退出，读取 `p.ExitCode` 会直接抛出 `InvalidOperationException`（被吞掉后误返回 `false`）。
  2. `RunSchtasks()` 在 `isAdmin` 路径先同步调用 `StandardError.ReadToEnd()` 再 `StandardOutput.ReadToEnd()`，存在标准双流死锁风险；非管理员路径若用户在 UAC 弹窗停留超过 15 秒，`WaitForExit(15000)` 返回 `false` 后访问 `p.ExitCode` 同样抛 `InvalidOperationException`。
  3. 上述同步 `WaitForExit` 运行在托盘与钩子所在的 UI 线程，等待期间会阻塞消息泵。
- **最小修复建议**：`IsEnabled()` 无需读取输出时去掉流重定向并检查 `if (!p.WaitForExit(5000)) return false;`；`RunSchtasks()` 用异步读取输出并检查 `WaitForExit(15000)` 返回值，超时返回明确错误信息。

#### [P2-5] `ToggleDetector` 窗口可在探测途中被关闭，导致测试按键注入后台窗口，且存在重入与 `CapsLock` 干扰
- **位置**：[ToggleDetector.cs#L30-L40](file:///C:/Users/X/Desktop/dsh/github/ime/ToggleDetector.cs#L30-L40)、[ToggleDetector.cs#L86-L141](file:///C:/Users/X/Desktop/dsh/github/ime/ToggleDetector.cs#L86-L141)、[SettingsForm.cs#L108-L123](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsForm.cs#L108-L123)、[Program.cs#L400-L417](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L400-L417)
- **问题**：
  1. `FixedToolWindow` 右上角带有关闭按钮，而 `Pump()` 内部调用 `Application.DoEvents()`。若用户在探测期间关闭小窗，循环不判断 `f.IsDisposed`，`EnglishMode(tb)` 吞掉 `ObjectDisposedException` 后继续向已获得焦点的用户前台窗口发送 `Q`、`Esc` 与 `Shift`/`Ctrl+Space`。
  2. `SettingsForm` 点击“自动检测”未禁用控件，`DoEvents` 期间可重复触发重入；托盘菜单触发 `DetectAndSaveToggle` 若遇用户退出程序，`_tray` 释放后调用 `ShowBalloonTip` 会抛异常。
  3. 探测未检查 `CapsLock` 状态（开启时 `Tap(0x51)` 可能直接上屏大写 `Q`），且 `SendToggle` 用默认 `8ms` 按键保持而非 `Program.cs:721` 的 `20ms`。
- **最小修复建议**：测试窗体设 `ControlBox = false` 并在每轮探测前检查 `if (f.IsDisposed || !f.Visible) break;`；在 `SettingsForm` 探测期间禁用 `btnDetect`/`_ok`；对 `_tray` 调用前检查窗体/托盘是否已释放；统一 `20ms` 按键保持时间并提示/处理 `CapsLock` 开启态。

#### [P2-6] `SettingsForm` 下拉框未过滤 `"Auto"` 或空值，可能出现空白或无效选项
- **位置**：[SettingsForm.cs#L95-L103](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsForm.cs#L95-L103)
- **问题**：若用户在启动后 600ms 自动探测完成前打开设置，或配置里 `ImeToggle` 为 `"Auto"` / `""` / `null`，`SelectedIndex < 0` 分支会将其追加进 `_cbToggle.Items` 并选中，导致下拉框出现空白项或不可切换的 `"Auto"` 项。
- **最小修复建议**：仅当 `imeToggle` 非空且不等于 `"Auto"` 时才追加并选中，否则默认选中 `"Shift"`。

#### [P2-7] 托盘右键菜单与下拉弹层在失焦防抖窗口内可能滞留，且托盘菜单可多次叠加打开
- **位置**：[Win11Menu.cs#L313-L318](file:///C:/Users/X/Desktop/dsh/github/ime/Win11Menu.cs#L313-L318)、[SettingsControls.cs#L1126-L1131](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsControls.cs#L1126-L1131)、[Program.cs#L449-L475](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L449-L475)
- **问题**：`OnDeactivate` 在弹出后 150ms / 120ms 内直接忽略失焦关闭且无后续补偿，若弹出瞬间焦点被其它窗口抢走，TopMost 菜单或弹层会滞留在屏幕上；同时 `ShowTrayMenu()` 每次直接 `new Win11MenuForm(items)`，未关闭上一实例。
- **最小修复建议**：在 `TrayContext` 记录当前 `_openMenu`，重开前先关闭旧菜单；防抖期内失焦可启用一次短延时检查（若仍非当前激活窗口则关闭）。

#### [P2-8] `TrayContext` 缺少 `Dispose` 兜底卸载钩子；`TrySelectReplace` 无条件清除非文本剪贴板
- **位置**：[Program.cs#L356-L398](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L356-L398)、[Program.cs#L541-L547](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L541-L547)、[Program.cs#L898-L952](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L898-L952)
- **问题**：
  1. `TrayContext` 仅在 `ExitApp()` 中卸载全局钩子和释放 `_tray`，未重写 `ApplicationContext.Dispose(bool)`，若以 `Application.Exit()` 等方式退出会遗漏清理。
  2. `TrySelectReplace` 仅备份纯文本（`Clipboard.ContainsText()`），若原剪贴板是图片、文件或富文本，`finally` 会执行 `Clipboard.Clear()` 将其清空；另第 934 行 `SwitchToChineseAndVerify` 失败返回 `-1` 时，`DoConvert` 日志误记为 `"selection lost after toggle"` 且无条件发送 `VK_END` 改变行内光标位置。
- **最小修复建议**：在 `TrayContext.Dispose(bool)` 中幂等卸载钩子与释放 `_tray`；区分 `SwitchToChineseAndVerify` 失败与选区丢失返回值/日志，剪贴板非纯文本时考虑通过 `Clipboard.GetDataObject()` 尝试恢复或至少规避无意义清空。

---

### P3（`ponytail` / `winforms` 规范打磨、死代码与细节优化）

#### [P3-1] 死代码与幽灵配置字段清理（Ponytail）
- **位置**：
  - [SettingsControls.cs#L481-L571](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsControls.cs#L481-L571)：`FluentCheckBox` 全仓零引用（90 行未使用控件）。
  - [Program.cs#L1039-L1042](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L1039-L1042)：`TrayContext.TypeAscii` 全仓零引用。
  - [Program.cs#L815-L827](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L815-L827)：`ForceChineseNative()` 跨进程对前台窗口调用 `ImmGetContext` 在现代 Windows 下通常恒返回 `IntPtr.Zero`。
  - [Program.cs#L253](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L253)、[L267](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L267)、[L500](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L500)：`AppSettings.Seamless` 在加载和保存时均强制覆写为 `true`（`README.md` 配置表已不列出该字段），属于既不可配置又占序列化字段的幽灵开关。
- **建议**：删除确认无用的 `FluentCheckBox`、`TypeAscii`；决定 `AppSettings.Seamless` 是彻底移除字段还是真正尊重 `settings.json` 中的用户配置。

#### [P3-2] 跨文件重复实现收敛（Ponytail）
- **位置**：
  - 切换键发送逻辑重复：[Program.cs#L716-L732](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L716-L732)（`SendImeToggle`）与 [ToggleDetector.cs#L128-L141](file:///C:/Users/X/Desktop/dsh/github/ime/ToggleDetector.cs#L128-L141)（`SendToggle`）。
  - DWM 窗口圆角/暗色标题栏重复：[SettingsForm.cs#L269-L283](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsForm.cs#L269-L283) 与 [ToggleDetector.cs#L65-L76](file:///C:/Users/X/Desktop/dsh/github/ime/ToggleDetector.cs#L65-L76)。
  - 图标字体创建重复：[SettingsControls.cs#L37-L50](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsControls.cs#L37-L50)（未使用）与 [Win11Menu.cs#L136-L150](file:///C:/Users/X/Desktop/dsh/github/ime/Win11Menu.cs#L136-L150)。
- **建议**：各自收口为 1 个共享 helper（`UiTheme` / `Native`）。

#### [P3-3] `OpenFile` 参数未加引号
- **位置**：[Program.cs#L535-L539](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L535-L539)
- **建议**：改用 `new ProcessStartInfo("notepad.exe") { ArgumentList = { path } }`，避免用户名/路径含空格时的解析歧义。

#### [P3-4] `Log` 并发写与无上限增长
- **位置**：[Program.cs#L1051-L1060](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L1051-L1060)
- **问题**：`Log` 在 UI 钩子线程与 `DoConvert` 后台线程并发执行 `File.AppendAllText`，无锁时可能因文件占用被 `catch { }` 静默丢日志，且长期使用无日志截断/轮转。
- **建议**：加简单 `lock (_logLock)`，需要时在启动时检测超过阈值（如 1 MB）做一次截断或备份轮转。

#### [P3-5] 缺少单实例保护
- **位置**：[Program.cs#L1080](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L1080)
- **问题**：重复启动会产生两个托盘图标与两套 `WH_KEYBOARD_LL` 钩子并发拦截同一触发键。
- **建议**：普通运行分支（非 `--self-test`/`--render-*`）在 `Main` 入口加命名 `Mutex` 单实例判断。

#### [P3-6] WinForms 控件交互与无障碍细节
- **位置**：
  - [SettingsCard.cs#L441-L758](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsCard.cs#L441-L758)（`FluentToggleSwitch`）：未重写 `OnMouseCaptureChanged`，拖拽期间失焦会导致 `_pressed` 状态残留；[SettingsCard.cs#L137-L141](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsCard.cs#L137-L141) 展开时无条件重设 `r.Right.Enabled = _expanded`，且折叠头不支持键盘 `Tab`/回车展开。
  - [SettingsControls.cs#L175-L370](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsControls.cs#L175-L370)（`FluentButton`）：自绘未绘制焦点框（`Focused && ShowFocusCues`），键盘 `Tab` 导航不可见。
  - [SettingsCard.cs#L349-L354](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsCard.cs#L349-L354)：折叠头标题/描述缺少 `TextFormatFlags.EndEllipsis`（行内容已加）。

---

## 5. 验证记录与覆盖边界

### 已执行验证

| 验证命令 / 检查动作 | 结果 | 实测输出摘要 |
| --- | --- | --- |
| `dotnet --info` | 成功 | `.NET SDK 10.0.405`、`Microsoft.WindowsDesktop.App 10.0.16` |
| `dotnet list ImeReconvert.csproj package --outdated / --vulnerable / --deprecated --include-transitive` | 成功 | 无过期包、无易受攻击包、无已弃用包（0 NuGet 包） |
| `dotnet build ImeReconvert.csproj -c Release --no-incremental` | 通过 | `已成功生成。0 个警告 0 个错误` |
| `ImeReconvert.exe --self-test`（stdout/stderr 重定向及 `Start-Process`） | 通过 | `ExitCode=0`，`StdOut=[SELF_TEST_PASS]`，`StdErr=[]` |
| 全仓正则扫描 `net9\|\.NET\s*9\|v9\.0\|9\.0\.23\|dotnet/9\.0`（排除 `.git/bin/obj`） | 完成 | 仅 `scratch/dependency-audit.md` 命中 5 处升级前对比说明 |
| `System.Drawing.Font` 缺失字体实测（`pwsh` 脚本） | 完成 | `new Font("NonExistentFontForAuditTest", 10.5).Name == "Microsoft Sans Serif"`，未抛异常 |

### 覆盖边界（未实测项）
- 未运行 `dotnet publish`（便携版/轻量版单文件打包输出）及 `dist/`、`dist-lite/` 实包启动验证。
- 未在实际桌面环境中端到端触发微信输入法（WeType）/ 微软拼音实时按键回灌、`ToggleDetector` 实机识别及 `StartupManager` UAC 提权创建计划任务。
- 未在 Windows 10 或多显示器异构 DPI 环境下运行图形界面截图与肉眼验收。
