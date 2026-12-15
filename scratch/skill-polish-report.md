# ImeReconvert 技能打磨记录

时间：2026-12-15

按已加载技能 `winforms`、`ponytail`、`ponytail-review`、`ui-ux-pro-max` 的规范，对全部源码做的审查与最小化整改。

## 正确性修复（ponytail / 代码审查）

1. `Hotkey.KeyName` → `Hotkey.TryResolveKey` 往返断裂（P1）：补全 11 个标点键与 `Esc` / `Backspace` 的反向映射；拒绝纯数字与修饰键；`SettingsForm` 保存前用 `Hotkey.TryParse` 校验，失败不再丢设置。
2. `DoClearRetype` 失败后仍执行 `AutoCommit` 空格：改为返回 `bool`，`DoConvert` 仅在 `converted` 成功时自动敲空格。
3. `UiTheme.Font` / `SettingsForm.TitleFont` 的字体回退：`new Font(缺名字体)` 不抛异常而静默回退 `Microsoft Sans Serif`。新增 `UiTheme.CreateFont`，逐项校验 `f.Name` 后再采用；`Font` 与 `TitleFont` 改用它。
4. `IsBoundary` 补 `Tab`(0x09)、反引号(0xC0)、Insert(0x2D)、小键盘数字(0x60–0x69)；`KbHook` 的 `modHeld` 补 `VK_LWIN/VK_RWIN`。
5. `StartupManager`：`IsEnabled` 去掉未消费的重定向并检查 `WaitForExit(5000)`；`RunSchtasks` 改为异步读 stdout/stderr，并处理等待超时。
6. `ToggleDetector`：`ControlBox=false`、循环前检查窗口是否已关闭、按键保持 20ms、检测期间禁用相关按钮。
7. `SettingsForm` 切换键下拉：`Auto` / 空值不再追加为选项，默认选 `Shift`。
8. 托盘菜单 `_openMenu` 记录当前实例，重开前关闭旧菜单；`TrayContext.Dispose` 兜底卸载钩子；`OpenFile` 改 `ArgumentList`；`Log` 加锁并按 1MB 轮转；普通运行加单实例 Mutex。

## UI / 无障碍细节（ui-ux-pro-max / winforms）

- `FluentButton`、`FluentToggleSwitch`、`FluentComboBox` 增加 `OnGotFocus` / `OnLostFocus` 重绘与可见焦点框（键盘 Tab 可见）。
- 设置页控件补 `AccessibleName`（触发快捷键、录入、中/英切换键、自动检测及 3 个开关），`FluentToggleSwitch` 设 `AccessibleRole.CheckButton`、`FluentComboBox` 设 `AccessibleRole.ComboBox` 并显式 `TabStop=true`。
- `FluentToggleSwitch` 补 `OnMouseCaptureChanged`，鼠标捕获丢失时清理 `_pressed` / `_dragging` 状态。
- `SettingsCard` 折叠头标题/描述加 `TextFormatFlags.EndEllipsis`。

## 清理（ponytail：删除多于新增）

- 删除全仓零引用的 `FluentCheckBox`（约 90 行）与 `TrayContext.TypeAscii`、`UiTheme.IconFont`。
- 删除 `AppSettings.Seamless` 幽灵字段（Load/Save 原先始终强制 true，不可配置）：直接走原来的默认无缝路径。
- 删除未使用的 `using System.Threading.Tasks`（Program.cs）。

## 未采纳 / 保留项

- `ForceChineseNative`（跨进程 `ImmGetContext` 兜底）保留：低风险系统 API 调用，失败静默返回；不属于本轮可证明无用的死代码。
- 跨文件重复（`SendImeToggle` 与 `ToggleDetector.SendToggle` 等）未合并：两处按键时序语义略有差异，合并收益低于回归风险。
- `TrySelectReplace` 的富文本剪贴板恢复未改：需要 IDataObject 深层拷贝，改动大于收益，留待专项。

## 第二轮审核后补修

- `Hotkey.IsModifierKey` 显式拒绝 `ControlKey`/`ShiftKey`/`Menu`/左右修饰键/`LWin`/`RWin`，并拒绝含逗号的组合串（单字符 `,` 键仍可用）；`SettingsForm.ProcessCmdKey` 用同一判定过滤。
- `FluentToggleSwitch` 焦点框改为向内收缩 `RectangleF.Inflate(trackR, -1.5f, -1.5f)`，ON 时用黑/白高对比色，避免被 `ClientRectangle` 裁剪/同色。
- 自动检测期间同时禁用 `_ok`/`_cancel`/`_btnRec` 并在 finally 恢复；撤回 `Alt` 自动检测候选；`Ctrl+Space`/`Shift+Space` 统一 `Tap(..., 15)`；气球提示前判 `_tray != null`。
- `Hotkey.NamedKeys` 静态表单表驱动 `KeyName`/`TryResolveKey` 双向映射。
