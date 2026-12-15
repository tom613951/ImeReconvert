# ImeReconvert 第三轮最终只读复审报告

## 1. 审核对象

- **目标仓库**：`C:\Users\X\Desktop\dsh\github\ime`（基线 `main @ 64207c5` / v1.0.1，含三轮整改后的未提交工作区变更）
- **复审焦点**：核对第二轮遗留项 `R2-P2-1`、`R2-P2-2`、`R2-P2-3`、`R2-P3-1` 是否全部闭环，检查是否引入新回归，并验证 Release 构建与 `--self-test`
- **审核性质**：只读复审，未修改任何项目源码

---

## 2. 最终审核结论

**结论：通过（建议准予提交/进入发版打包验收）。**

1. **构建与自测通过**：
   - `dotnet build C:\Users\X\Desktop\dsh\github\ime\ImeReconvert.csproj -c Release --no-incremental`：**0 个警告，0 个错误**。
   - `ImeReconvert.exe --self-test`（stdout/stderr 重定向实测）：退出码 `0`，标准输出 `SELF_TEST_PASS`，无错误输出。
2. **第二轮 3 个 P2 问题与 1 个 P3 映射去重项全部闭环，未发现新的功能或编译回归**：
   - 仅余 1 处低优先级视觉细节（`FluentToggleSwitch` 处于 ON 状态时内缩焦点框与轨道同为 Accent 色，对比度偏弱）以及首轮即已标明、按最小改动策略延后的低优先级打磨项，均不阻塞本次升级与修复落地。

---

## 3. 第二轮问题闭环核验

| 第二轮编号 | 核验内容 | 核验位置 | 状态 | 复核说明 |
| --- | --- | --- | --- | --- |
| **R2-P2-1** | `Hotkey.IsModifierKey`、拒绝逗号列表、过滤 `CapsLock`/`Win`、`Test 12c2` / `12c3` | [Program.cs#L311-L340](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L311-L340)、[L1424-L1427](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L1424-L1427)；[SettingsForm.cs#L329](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsForm.cs#L329) | **已闭环** | `IsModifierKey` 覆盖全部左右/通用修饰键及 `LWin`/`RWin`；`name.Length > 1 && name.IndexOf(',') >= 0` 精确拦截 `"A, B"` 同时保留单字符 `","`（`Keys.Oemcomma`）；`Test 12c2`/`12c3` 已覆盖拒绝修饰键名/逗号串及 `"Ctrl+;"` 往返 |
| **R2-P2-2** | `FluentToggleSwitch` 焦点框向内收缩绘制 | [SettingsCard.cs#L764-L769](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsCard.cs#L764-L769) | **已闭环** | `RectangleF.Inflate(trackR, -1.5f, -1.5f)` 严格落在 `ClientRectangle` 内部，圆角半径 `Math.Max(1f, (h - 3f) / 2f)` 有下界保护，不再被裁剪 |
| **R2-P2-3** | 检测期间禁用操作按钮、撤销 `"Alt"`、统一 15ms、`_tray` 空保护 | [SettingsForm.cs#L118-L143](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsForm.cs#L118-L143)；[ToggleDetector.cs#L87](file:///C:/Users/X/Desktop/dsh/github/ime/ToggleDetector.cs#L87)、[L138-L140](file:///C:/Users/X/Desktop/dsh/github/ime/ToggleDetector.cs#L138-L140)；[Program.cs#L417](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L417)、[L424](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L424) | **已闭环** | 探测前禁用 `btnDetect`/`_ok`/`_cancel`/`_btnRec` 并在 `finally` 恢复；候选恢复 `{ "Shift", "Ctrl", "Ctrl+Space", "Shift+Space" }`；`Ctrl+Space`/`Shift+Space` 均已改为 `15ms`；气球提示前已判空 `_tray != null` |
| **R2-P3-1** | `Hotkey.NamedKeys` 单表统一双向映射 | [Program.cs#L284-L291](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L284-L291)、[L324-L325](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L324-L325)、[L357-L358](file:///C:/Users/X/Desktop/dsh/github/ime/Program.cs#L357-L358) | **已闭环** | `TryResolveKey` 与 `KeyName` 共用静态 `NamedKeys` 数组，消除双份 `switch` 漂移风险 |

---

## 4. 残留观察（非阻塞 / P3 级）

1. **视觉对比度细节（P3）**：[SettingsCard.cs#L764-L769](file:///C:/Users/X/Desktop/dsh/github/ime/SettingsCard.cs#L764-L769) 的内缩焦点框在开启处于 `Checked == true`（ON）时与轨道背景同为 `Accent`/`AccentDark` 色，视觉对比度较弱（类似 `FluentButton` 在 `Primary == true` 时可切为黑/白高对比色，可选后续微调）。
2. **延后打磨项（延续前两轮说明）**：`TrySelectReplace` 清空非文本剪贴板与切换失败日志文案、跨文件 DWM/切换键发送逻辑合并、`Win11MenuForm` 150ms 防抖期失焦补偿，以及 `ToggleDetector` 期间用户仍可点标题栏关闭按钮关闭设置页等低概率场景，不影响本轮发布。

---

## 5. 验证记录与覆盖边界

| 验证项 | 命令 / 方法 | 结果 |
| --- | --- | --- |
| Release 全量编译 | `dotnet build C:\Users\X\Desktop\dsh\github\ime\ImeReconvert.csproj -c Release --no-incremental` | **通过**：`0 个警告 0 个错误` |
| 内置自测（含 Test 12c2/12c3） | `Start-Process ImeReconvert.exe --self-test` 重定向 stdout/stderr | **通过**：`ExitCode=0`，`StdOut=[SELF_TEST_PASS]`，`StdErr=[]` |
| 变更核对 | 读取 `git diff -- Program.cs SettingsCard.cs SettingsForm.cs ToggleDetector.cs`（601 行）及目标源码上下文 | 完成 |

### 覆盖边界
- 仍未执行 `dotnet publish` 单文件发布实测、GUI `--render-*` 截图肉眼检查，以及实际桌面环境下与微信输入法（WeType）/ 微软拼音 / UAC 计划任务的端到端实机联调。
- 本地遗留构建产物目录 `bin\Release\net9.0-windows` 与 `obj\Release\net9.0-windows` 若准备干净打包发布可按需手动删除。
