# ImeReconvert 验证报告

时间：2026-12-15
基线：main @ 64207c5（v1.0.1）

## 构建

```powershell
dotnet build .\ImeReconvert.csproj -c Release
```

结果：成功，0 个警告，0 个错误。

## 依赖图（升级后）

- TargetFramework：`net10.0-windows`（原 `net9.0-windows`）
- .NET SDK：10.0.405；Microsoft.WindowsDesktop.App 10.0.16
- NuGet PackageReference：0 个（`--outdated` / `--vulnerable` / `--deprecated` 均为空）

详见 [dependency-audit.md](dependency-audit.md)。

## 自动化测试（内置 --self-test）

```powershell
.\bin\Release\net10.0-windows\ImeReconvert.exe --self-test
```

结果：标准输出 `SELF_TEST_PASS`，退出码 0。原有 Test 1–11 全通过；新增 Test 12a–12g（含 12c2、12c3）：
`Hotkey.TryParse` 的 Ctrl+Alt+R / F9 解析、纯修饰键拒绝、`Hotkey.Build` 往返、特殊键
`Hotkey.KeyName` → `Hotkey.TryParse` 全量往返（16 个键：标点 + Space/Enter/Tab/Esc/Backspace）、
`IsBoundary` 的 Tab/反引号/小键盘补全。

## 发布冒烟

```powershell
dotnet publish .\ImeReconvert.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o <temp>\imereconvert_publish_lite
dotnet publish .\ImeReconvert.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o <temp>\imereconvert_publish_full
```

结果：轻量版 `ImeReconvert.exe` 449,215 字节，自包含版 107,976,068 字节；两版 `--self-test` 均退出码 0、输出 SELF_TEST_PASS。

## 代码审查（winforms / ponytail / ui-ux-pro-max skill）

- 修复 `Hotkey.KeyName` → `Hotkey.TryResolveKey` 标点/特殊键往返断裂（P1）：补全反向映射，`SettingsForm` 保存前校验快捷键，self-test 补往返断言。
- 修复 `DoClearRetype` 切换失败后仍执行 `AutoCommit` 误敲空格：改返回 bool，仅成功才敲空格。
- 修复 `UiTheme.Font` / `TitleFont` 的 `new Font(缺字体)` 静默回退 `Microsoft Sans Serif`：新增 `UiTheme.CreateFont` 校验 `f.Name`。
- `IsBoundary` 补 Tab / 反引号 / Insert / 小键盘；`modHeld` 补 Win 键。
- `StartupManager` 管道读取/超时 `ExitCode` 隐患修复；`ToggleDetector` 防窗口关闭后泄放按键、20ms 保持、检测期间禁用相关按钮；下拉框过滤 `Auto`/空值；托盘菜单防多开；`TrayContext.Dispose` 兜底。
- 无障碍细节：FluentButton/ToggleSwitch/ComboBox 可见焦点框 + AccessibleName + AccessibleRole；ToggleSwitch OnMouseCaptureChanged；SettingsCard 表头 EndEllipsis。
- 清理：删 `FluentCheckBox`、`TypeAscii`、`UiTheme.IconFont`、`AppSettings.Seamless` 幽灵字段；`OpenFile` 用 ArgumentList；`Log` 加锁 + 1MB 轮转；单实例 Mutex。
- 完整记录见 [skill-polish-report.md](skill-polish-report.md)。

## 按 Antigravity 第一轮审核的整改

第一轮只读审核共 15 项（P1 × 1、P2 × 8、P3 × 6）：
- P1-1 快捷键标点往返断裂 → 已修（见上），并补 self-test。
- P2-1 → DoClearRetype 改 bool + AutoCommit 门控；P2-2 → UiTheme.CreateFont；P2-3 → IsBoundary + Win 键；
  P2-4 → StartupManager 超时/异步读流；P2-5 → ToggleDetector 窗口关闭/重入/Alt/20ms；P2-6 → 下拉框过滤 Auto/空；
  P2-7 → 托盘菜单 `_openMenu`；P2-8 → TrayContext.Dispose 兜底。
- P3-1 死代码/幽灵字段 → 已清理；P3-3 OpenFile → ArgumentList；P3-4 Log → 锁+轮转；P3-5 → 单实例 Mutex；
  P3-6 → 焦点框/无障碍/捕获丢失/EndEllipsis。
- 未采纳：P3-2 跨文件重复合并（语义差异，收益低于回归风险）、ForceChineseNative 删除；详见 skill-polish-report.md。
- 第一轮报告：scratch/antigravity-review-1.md

## Antigravity 多轮审核结论

- 第一轮（antigravity-review-1.md）：P1 × 1、P2 × 8、P3 × 6，逐项整改。
- 第二轮（antigravity-review-2.md）：确认第一轮主体到位；提出 R2-P2-1（TryResolveKey 修饰键枚举名）、R2-P2-2（ToggleSwitch 焦点框越界被裁）、R2-P2-3（检测期间可点保存/取消）与 R2-P3-1（NamedKeys 单表）→ 已全部整改。
- 第三轮（antigravity-review-3.md）：**通过（建议准予提交/进入发版打包验收）**，无新增阻断；唯一 P3 对比度观察已顺手改为 ON 状态用黑/白高对比焦点色。

## 实机验证（2026-12-15 追加，本机微信输入法）

- 微信输入法 WeType 3.0.4.16 端到端按键回灌：**通过** — 英文态（open=0 conv=0x1）输入 `nihao` → F9 → 微信输入法候选窗出现「1 你好」→ 空格选词得到 `你好`（实测状态 open=1 conv=0x1）。截图：[wechat-e2e-after-convert.png](wechat-e2e-after-convert.png)、[wechat-e2e-after-space.png](wechat-e2e-after-space.png)。
- UAC 计划任务（开机自启-管理员）：**通过** — `StartupManager.BuildTaskXml` 生成含 `RunLevel=HighestAvailable` 的 XML，`schtasks /Create /XML ... /F`（-Verb runas 实机创建）→ `IsEnabled()=True`，`Get-ScheduledTask` 显示 `RunLevel=Highest`、`State=Ready`；`/Run` 成功启动 ImeReconvert 并写 log `started`；`SetEnabled(false)` 删除成功、`IsEnabled()=False`。
- 全部细节与原始输出见 [real-machine-verification-report.md](real-machine-verification-report.md)、[wechat-ime-e2e-output.txt](wechat-ime-e2e-output.txt)、[uac-task-test-output.txt](uac-task-test-output.txt)。

## 覆盖边界

- 已按用户要求用本机微信输入法完成端到端按键回灌与 UAC 计划任务实机验证（见上）。
- 仍未验证微软拼音（本机唯一输入法是微信输入法）、ToggleDetector 实机自动识别、CapsLock 分支、非 Shift 切换键的实机路径，以及真正注销/登录触发的 LogonTrigger（只实跑 `/Run`）。
- 已实测 Release 构建、内置 --self-test、轻量版与自包含版单文件 publish 及各自 --self-test。

## v1.0.2 发布打包

- 版本元数据：`Version=1.0.2`、`AssemblyVersion=1.0.2.0`、`FileVersion=1.0.2.0`（`ProductVersion=1.0.2`）。
- `dist\ImeReconvert-v1.0.2-portable-win-x64.exe`：107,976,068 字节，SHA256 `28A18A177E855606FBB1D1AEB1265605DAEFE37A6BEBFF0D6FFFC4DD7253B113`，`--self-test` 退出码 0 / SELF_TEST_PASS。
- `dist-lite\ImeReconvert-v1.0.2-lite-win-x64.exe`：449,727 字节，SHA256 `500017A8BD806412520555857657B5FE44B93A85553D3A036D4DF5E1FDF7D5AD`，`--self-test` 退出码 0 / SELF_TEST_PASS。
