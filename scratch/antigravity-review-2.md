# ImeReconvert 第二轮只读复审报告

## 1. 审核对象

- **目标仓库**：`C:\Users\X\Desktop\dsh\github\ime`（基线 `main @ 64207c5` / v1.0.1，含第一轮整改后的未提交工作区变更）
- **核对范围**：全量 `git diff`（`ImeReconvert.csproj`、`README.md`、`Program.cs`、`SettingsForm.cs`、`SettingsControls.cs`、`SettingsCard.cs`、`StartupManager.cs`、`ToggleDetector.cs`）及对应上下文源码
- **审核性质**：只读复审，未修改任何项目源码

---

## 2. 复审结论

1. **构建与自测全部通过**：
   - `dotnet build .\ImeReconvert.csproj -c Release --no-incremental`：**0 个警告，0 个错误**。
   - `ImeReconvert.exe --self-test`（stdout/stderr 重定向实测）：退出码 `0`，标准输出 `SELF_TEST_PASS`，无标准错误输出。
2. **第一轮整改主体到位，P1 主路径已打通，但仍发现 2 处真实未闭环/新引入问题与数项次要细节**：
   - **P1-1 往返与校验已修复**（标点/`Esc`/`Backspace` 往返及保存前拦截均生效，Test 12 覆盖），但**“拒绝修饰键”未完全落到 `Hotkey.TryResolveKey`**（`ControlKey`/`ShiftKey`/`Menu`/`LControlKey` 等 `<= 0xFFFF` 的修饰键仍可通过 `TryParse`），且 `SettingsForm.ProcessCmdKey` 仍未过滤 `Win` 键。
   - **新引入的 UI 绘制缺陷（P2）**：`FluentToggleSwitch` 新增的焦点框使用 `RectangleF.Inflate(trackR, 2f, 2f)`（[SettingsCard.cs#L764-L769](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsCard.cs#L764-L769)），但 `trackR` 本身已贴满 `0..Width-1, 0..Height-1`，向外膨胀 2px 会完全超出 `ClientRectangle` 而被 WinForms 裁剪，导致开关获得焦点时几乎看不到外框。
   - **P2-5 `ToggleDetector` 残留风险**：候选新增 `"Alt"`（单按左 Alt 在无系统菜单工具窗上仍需实机观察是否干扰文本框焦点），且“自动检测”期间仅禁用了 `btnDetect` 未禁用“保存/取消”，以及 `Ctrl+Space`/`Shift+Space` 仍用默认 8ms 按键保持。
   - 另有若干首轮已指出的次要问题本轮按最小改动策略暂未处理（如 `TrySelectReplace` 清空非文本剪贴板、`StartupManager` 在 UI 线程同步等待、以及 `Hotkey` 双向映射表/跨文件 DWM 重复等），下文逐一标注状态。

---

## 3. 第一轮整改逐项核验矩阵

| 第一轮编号 | 整改内容摘要 | 当前核验位置 | 状态 | 复核说明 |
| --- | --- | --- | --- | --- |
| **P1-1** | `Hotkey.TryResolveKey` 补标点/`Esc`/`Backspace` 映射并拒绝纯数字/修饰键；保存前校验；`Test 12` | [Program.cs#L302-L369](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L302-L369)、[L1426-L1441](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L1426-L1441)；[SettingsForm.cs#L168-L173](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsForm.cs#L168-L173) | **部分完成** | 标点与 `Esc`/`Backspace` 往返、保存前校验及 `"999"` 拒绝均正确；但 `TryResolveKey` 仍放行 `ControlKey`/`ShiftKey`/`Menu`/`LControlKey` 等修饰键（见下文问题 #1） |
| **P2-1** | `DoClearRetype` 改 `bool`，仅 `converted == true` 时 `AutoCommit` | [Program.cs#L875-L922](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L875-L922)、[L1062-L1076](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L1062-L1076) | **已修复** | `Seamless` 成功、`Seamless` 回退及 `Shift` 路径均正确汇总到 `converted` |
| **P2-2** | `UiTheme.CreateFont` 校验 `f.Name` 后回退，`Font`/`TitleFont` 复用 | [SettingsControls.cs#L31-L47](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsControls.cs#L31-L47)；[SettingsForm.cs#L272-L275](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsForm.cs#L272-L275) | **已修复** | 缺失字体时会正确 `Dispose` 并退回 `"Segoe UI"`，不再静默变为 `Microsoft Sans Serif` |
| **P2-3** | `IsBoundary` 增 `0x09`/`0xC0`/`0x2D`/小键盘；`KbHook` 增 `LWIN`/`RWIN` | [Program.cs#L617-L632](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L617-L632)、[L658-L674](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L658-L674) | **已修复** | 同时顺手把 `char.ToLower` 改为了 `char.ToLowerInvariant`，且 `Test 12e` 覆盖了新边界键 |
| **P2-4** | `StartupManager.IsEnabled` 去重定向+超时处理；`RunSchtasks` 异步读流+超时处理 | [StartupManager.cs#L30-L50](file:///C:/Users/X/Desktop/dsh/github/ime/StartupManager.cs#L30-L50)、[L201-L225](file:///C:/Users/X/Desktop/dsh/github/ime/StartupManager.cs#L201-L225) | **已修复（主隐患）** | 消除了管道阻塞死锁与超时强读 `ExitCode` 异常；同步阻塞 UI 线程问题仍存在（按最小改动可接受） |
| **P2-5** | `ToggleDetector` 去 `ControlBox`、判 `IsDisposed/Visible`、加 `"Alt"`、`Tap 20ms`；禁用 `btnDetect` | [ToggleDetector.cs#L35](file:///C:/Users/X/Desktop/dsh/github/ime/ToggleDetector.cs#L35)、[L87-L90](file:///C:/Users/X/Desktop/dsh/github/ime/ToggleDetector.cs#L87-L90)、[L134-L140](file:///C:/Users/X/Desktop/dsh/github/ime/ToggleDetector.cs#L134-L140)；[SettingsForm.cs#L118-L137](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsForm.cs#L118-L137) | **部分完成** | 关闭按钮与按钮重入已处理；但探测中仍可点“保存/取消”关闭设置页，且 `"Alt"` 与 `Ctrl+Space`/`Shift+Space` 的 8ms 细节需留意（见问题 #3） |
| **P2-6** | 下拉框过滤 `"Auto"` 与空值 | [SettingsForm.cs#L98-L110](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsForm.cs#L98-L110) | **已修复** | `"Auto"` 或空值时默认选中 `"Shift"` |
| **P2-7** | 托盘菜单用 `_openMenu` 防多开 | [Program.cs#L467-L500](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L467-L500) | **已修复（主隐患）** | 打开新菜单前会关闭旧菜单并清空引用；短防抖失焦滞留未动 |
| **P2-8** | `TrayContext` 重写 `Dispose` 兜底卸载钩子与托盘 | [Program.cs#L568-L583](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L568-L583) | **已修复（钩子清理）** | `ExitApp` 复用 `Dispose()`；非文本剪贴板清空与失败日志区分本轮未改动 |
| **P3-1** | 删除 `FluentCheckBox`、`TypeAscii`、`UiTheme.IconFont`、`AppSettings.Seamless` | [Program.cs](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs)、[SettingsControls.cs](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsControls.cs) | **已修复** | `System.Text.Json` 默认忽略旧 `settings.json` 中的多余 `Seamless` 字段，向后兼容无问题 |
| **P3-3/4/5** | `OpenFile` 改 `ArgumentList`；`Log` 加锁+1MB 轮转；单实例 `Mutex` | [Program.cs#L556-L566](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L556-L566)、[L1085-L1100](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L1085-L1100)、[L1228-L1232](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L1228-L1232) | **已修复** | `Mutex` 放在 `--self-test`/`--render-*` 之后，不阻断自测与截图命令行 |
| **P3-6** | 焦点框、`AccessibleName`、`OnMouseCaptureChanged`、表头 `EndEllipsis` | [SettingsCard.cs](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsCard.cs)、[SettingsControls.cs](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsControls.cs)、[SettingsForm.cs](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsForm.cs) | **部分完成（有回归）** | `FluentButton` / `FluentComboBox` / `AccessibleName` / `OnMouseCaptureChanged` / `EndEllipsis` 均正常；**`FluentToggleSwitch` 焦点框被控件边界裁剪**（见问题 #2） |

---

## 4. 新发现与未闭环问题清单

### P2（需修复或高注意项）

#### [R2-P2-1] `Hotkey.TryResolveKey` 仍接受修饰键枚举名，且与 `KeyName` 存在双份映射
- **位置**：[Program.cs#L302-L332](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L302-L332)、[Program.cs#L1431-L1432](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L1431-L1432)；[SettingsForm.cs#L323](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsForm.cs#L323)
- **问题**：
  1. `Program.cs:330` 的 `(int)k > 0 && (int)k <= 0xFFFF` 仅能排除 `Keys.Control` (`0x20000`) / `Keys.Alt` (`0x40000`) / `Keys.Shift` (`0x10000`) 等高位掩码，**不能排除**虚拟键码落在 `0..0xFFFF` 的修饰键：`ControlKey` (`0x11`)、`ShiftKey` (`0x10`)、`Menu` (`0x12`)、`LControlKey`/`RControlKey`/`LShiftKey`/`RShiftKey`/`LMenu`/`RMenu`（`0xA0..0xA5`）以及 `LWin`/`RWin`（`0x5B`/`0x5C`）。例如 `Hotkey.TryParse("Ctrl+ControlKey", out _)`、`Hotkey.TryParse("ShiftKey", out _)` 依然返回 `true`。
  2. `Test 12c` 仅测了 `"Ctrl+Alt"`（主段 `"Alt"` 被 `<= 0xFFFF` 挡住），未覆盖 `"ControlKey"` / `"ShiftKey"` / `"LWin"`。
  3. `Enum.TryParse<Keys>` 还会把逗号分隔字符串（如 `"A, B"`）按标志位组合解析为 `Keys.C`，且 `SettingsForm.ProcessCmdKey` 未过滤 `LWin`/`RWin`/`CapsLock`。
- **最小修复建议**：
  - 在 `TryResolveKey` 拒绝逗号输入（`name.IndexOf(',') >= 0`）并显式排除修饰键（`ControlKey`、`ShiftKey`、`Menu`、`L*/R*` 修饰键、`LWin`、`RWin`）；
  - 在 `SettingsForm.ProcessCmdKey` 同样忽略 `LWin`/`RWin`/`CapsLock`；
  - 在 `Test 12` 补一条拒绝 `"ControlKey"` / `"ShiftKey"` 及带修饰符往返（`Hotkey.Build(Keys.Control, Keys.OemSemicolon)` -> `Hotkey.TryParse`）的断言。

#### [R2-P2-2] `FluentToggleSwitch` 新增的键盘焦点框完全落在控件边界外而被裁剪
- **位置**：[SettingsCard.cs#L688-L690](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsCard.cs#L688-L690)、[SettingsCard.cs#L764-L769](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsCard.cs#L764-L769)
- **问题**：`trackR` 的矩形为 `(0f, 0f, Width - 1f, Height - 1f)`，第 767 行绘制焦点框时使用 `RectangleF.Inflate(trackR, 2f, 2f)`，坐标变成 `(-2f, -2f, Width + 3f, Height + 3f)`。由于 WinForms 控件绘制被严格裁剪在 `ClientRectangle (0, 0, Width, Height)` 内，四条边会全部被切掉，Tab 切换到开关时用户几乎看不到焦点指示。
- **最小修复建议**：将开关控件的焦点框向内画（或把 `trackR` 内缩留出 2px 边距，或参考 `FluentButton` 在 `trackR` 内缩 1px / 沿外缘内侧绘制高对比度焦点环）。

#### [R2-P2-3] `ToggleDetector` 运行期间设置页仍可点击“保存/取消”，且新增 `"Alt"` 候选有实机风险
- **位置**：[SettingsForm.cs#L115-L138](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsForm.cs#L115-L138)；[ToggleDetector.cs#L87-L141](file:///C:/Users/X/Desktop/dsh/github/ime/ToggleDetector.cs#L87-L141)
- **问题**：
  1. `ToggleDetector.Detect()` 内部依赖 `Application.DoEvents()` 循环约 1.5~2.5 秒；`SettingsForm` 仅禁用了 `btnDetect`，未禁用 `_ok`/`_cancel`/`_btnRec`。若用户在检测中途点击“保存”或“取消”关闭设置窗体，`finally { btnDetect.Enabled = true; }` 与后续 `MessageBox.Show(this, ...)` 会在已释放窗体上运行并可能抛 `ObjectDisposedException`。
  2. `ToggleDetector.cs:87` 新增了 `"Alt"` 候选：Windows 下单按 `Alt`（`VK_LMENU`）即便窗口 `ControlBox = false`，仍可能激活窗体菜单模式或导致紧随其后的 `Q` 被菜单拦截/响铃，从而误判为中文输入法态；另外 `Ctrl+Space`/`Shift+Space` 在第 138、140 行仍用 `Tap(VK_SPACE)`（8ms）而非 `Program.cs:763` 的 15ms。
  3. 托盘菜单触发 `DetectAndSaveToggle()` 时，若用户在探测途中通过其他方式退出，`_tray.ShowBalloonTip` 前未检查 `_tray != null`。
- **最小修复建议**：探测期间在 `SettingsForm` 临时禁用 `_ok` / `_cancel`（或使用 `Enabled = false` 禁用自身窗体操作并注意恢复），`DetectAndSaveToggle()` 中加 `_tray != null` 空保护；`Ctrl+Space`/`Shift+Space` 统一保持时长，并在真实桌面实测 `"Alt"` 候选在测试窗体上不会触发误判后再保留。

---

### P3（本轮遗留 / 细节打磨项）

1. **[R2-P3-1] `Hotkey` 符号映射双份维护**：[Program.cs#L314-L329](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L314-L329) 与 [Program.cs#L349-L367](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L349-L367) 分别手写了 13 项 `switch`；若按 `ponytail` 原则可抽成一张静态只读数组遍历双向解析，避免以后漏改一边。
2. **[R2-P3-2] 第一轮已记录、本轮按最小改动暂未动项**（供后续排期参考）：
   - `TrySelectReplace`（[Program.cs#L935-L985](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L935-L985)）仍会清空非文本剪贴板，且切换中文失败返回 `-1` 时日志仍误记为 `"selection lost after toggle"`。
   - `ToggleDetector.SendToggle` 与 `Program.SendImeToggle`、DWM 圆角暗色标题栏属性、`Win11MenuForm.MakeIconFont` 与 `UiTheme.CreateFont` 仍为跨文件重复实现。
   - `Win11MenuForm` / `FluentListPopup` 在 150ms / 120ms 失焦防抖窗口内无延迟复核。

---

## 5. 验证记录与覆盖边界

### 已执行验证

| 验证项 | 命令 / 方法 | 结果 |
| --- | --- | --- |
| Release 全量编译 | `dotnet build C:\Users\X\Desktop\dsh\github\ime\ImeReconvert.csproj -c Release --no-incremental` | **通过**：`0 个警告 0 个错误` |
| 内置自测（含新增 Test 12） | `Start-Process ImeReconvert.exe --self-test` 重定向 stdout/stderr | **通过**：`ExitCode=0`，`StdOut=[SELF_TEST_PASS]`，`StdErr=[]` |
| 改动全量核对 | 读取工作区 `git diff`（805 行，8 个文件）并核对当前源码行号 | 完成 |

### 覆盖边界
- 未执行 `dotnet publish` 打包或 GUI `--render-*` 截图渲染人工检查（包括未肉眼截图核对 `FluentToggleSwitch` 焦点框裁剪效果，仅通过坐标数学 `Inflate(trackR, 2, 2)` 超出 `ClientRectangle` 静态确认）。
- 未在实际桌面环境中实测 `"Alt"` 在 `ToggleDetector` 中的焦点表现、真实输入法回灌与 UAC 计划任务提权。
