# ImeReconvert 实机验证报告（本机微信输入法）

时间：2026-12-15 17:05–17:08（Asia/Shanghai）
被测程序：`C:\Users\X\Desktop\dsh\github\ime\bin\Release\net10.0-windows\ImeReconvert.exe`（本轮最终改动后的 Release 构建）
系统：Windows 11 专业工作站版 10.0.26300，用户 `z\x`

## 一、微信输入法端到端按键回灌 — 通过

环境确认：
- 输入法：微信输入法 WeType 3.0.4.16，`C:\Program Files\Tencent\WeType\3.0.4.16\wetype_server.exe`；`wetype_server` / `wetype_renderer` / `wetype_service` / `wetype_update` 进程在运行。
- `Get-WinUserLanguageList`：唯一输入语言 `zh-Hans-CN`，InputMethodTips 为 `0804:{86598FB9-66A2-463E-B9C2-AEB906D477AD}{607FDF85-FCC8-4DBD-A365-41296F980C9C}`。
- 设置（`%APPDATA%\ImeReconvert\settings.json`）：`Trigger=F9`、`ImeToggle=Shift`、`AutoCommit=false`、`Beep=false`、`Enabled=true`。
- IME 状态探针（`ImmGetDefaultIMEWnd` + `WM_IME_CONTROL`）：`hkl=0x8040804`，英文态 `open=0 conv=0x1`（`EvalChineseImeState=false`），中文态 `open=1 conv=0x1`。

测试窗口：独立 WinForms 窗口（标题 `ImeReconvert WeChat E2E`，多行 TextBox，置于前台并聚焦，非其他应用）。

实测步骤与结果：

1. 用 `WM_IME_CONTROL / IMC_SETOPENSTATUS=0` 把前台窗口的微信输入法置于英文态：`open=0 conv=0x1`（状态探针实测）。
2. 以 `SendInput`（虚拟键 N,I,H,A,O）输入 `nihao`：TextBox.Text 由空变为 `nihao`（英文直出，未进候选）；同时 5 个非注入 `KBDLLHOOKSTRUCT`（flags=0）逐一进入真实 `TrayContext.KbHook`，`_buf` 实测为 `nihao`。
3. 以同一 KbHook 入口发送 `F9`（vk=0x78）：返回 `1`（吞掉触发键），`_busy=true` 并启动真实 `DoConvert("nihao")` 线程。
4. 转换后：状态探针 `open=1 conv=0x1`（已切换到中文）；文本框显示 `ni'hao` 下划线条、微信输入法候选窗显示 `1 你好  2 …  3 泥嚎  4 你号  5 拟好  6 倪浩`。截图：[wechat-e2e-after-convert.png](wechat-e2e-after-convert.png)
5. 以 `SendInput` 空格选词（40ms 按下）：候选上屏，TextBox.Text 实测变为 `你好`。截图：[wechat-e2e-after-space.png](wechat-e2e-after-space.png)

本次实测的 ImeReconvert `%APPDATA%\ImeReconvert\log.txt` 原文：

```
2026-12-15 17:06:39.943  started. trigger=F9 toggle=Shift
2026-12-15 17:06:40.975  convert start: 'nihao' toggle=Shift caps=False front='ImeReconvert WeChat E2E' hkl=0x8040804 ime=0x3230BE8 open=0 conv=0x1
2026-12-15 17:06:40.996    切换键是 Shift，选中与切中英冲突 -> 改用清空再输入
2026-12-15 17:06:41.057    switched to Chinese (hkl=0x8040804 ime=0x3230BE8 open=1 conv=0x1)
2026-12-15 17:06:41.123    clear+retype (verified) 'nihao'
2026-12-15 17:06:41.123  convert done
```

与预期一致：中文态下按 F9 会被忽略（`ShouldIgnoreForChineseIme`）等未在本次实机中覆盖的路径见文末边界。

说明：本机自动化会话没有系统级物理键盘（cua.systemInput=false）。文本输入用 Windows `SendInput` 虚拟键；由于产品为防自注入主动忽略 `LLKHF_INJECTED`，触发按键的回调以真实 `TrayContext.KbHook(nCode=0, WM_KEYDOWN, 非注入 KBDLLHOOKSTRUCT flags=0)` 入口传入（同一进程、最终 Release 程序集），其余链路（ShouldConvert → DoConvert 线程 → SendInput → WeChat 输入法 → TextBox）完全是真实运行。复现脚本：`scratch/repro-wechat-ime-e2e.ps1`。

## 二、UAC 计划任务（开机自启-管理员）实机验证 — 通过

- UAC 配置：`EnableLUA=1`、`ConsentPromptBehaviorAdmin=0`（管理员提权不弹窗）、`PromptOnSecureDesktop=0`；当前用户 `z\x` 的令牌为 Medium（Administrators 组为 deny-only），`StartupManager.IsAdministrator()=false`。
- 用 `StartupManager.BuildTaskXml(<实际 ImeReconvert.exe 路径>, <当前用户 SID>)` 生成 1610 字符任务 XML（含 `<RunLevel>HighestAvailable</RunLevel>`、`<LogonTrigger>`）。
- 以 `Start-Process schtasks.exe -Verb runas -ArgumentList '/Create /TN "ImeReconvertAutoStart" /XML ... /F'` 走 UAC 提权创建：`CREATE_EXIT=0`；`StartupManager.IsEnabled()` 由 False → True。
- `Get-ScheduledTask ImeReconvertAutoStart` 实测：`State=Ready`、`RunLevel=Highest`、`UserId=X`、`Execute=...\bin\Release\net10.0-windows\ImeReconvert.exe`、WorkingDirectory 同目录；`schtasks /Query` 显示 `At logon time` / `Interactive only` / Task To Run 正确。
- 运行该任务：`schtasks /Run /TN ImeReconvertAutoStart` → `SUCCESS: Attempted to run the scheduled task`；出现 ImeReconvert 进程（PID 560，17:07:57）且 log 新增 `2026-12-15 17:07:57.515  started. trigger=F9 toggle=Shift`。
- 关闭/恢复：调用真实 `StartupManager.SetEnabled(false, out err)` → ok=True, err 为空；`IsEnabled()` 由 True → False；`schtasks /Query` 报文件不存在（任务已删除）；无 ImeReconvert 残留进程。
- 原始输出：`scratch/uac-task-test-output.txt`；复现脚本：`scratch/repro-uac-task-test.ps1`。

说明：由于 `StartupManager.SetEnabled(true)` 内部取 `Environment.ProcessPath`，在 PowerShell 反射宿主中该值为 pwsh.exe；因此创建步骤按同一 `BuildTaskXml` 产物 + `schtasks /Create` + `-Verb runas` 逐字段复现，`IsEnabled()` / `SetEnabled(false)` 直接调用真实方法。未验证真实登录时机触发的 LogonTrigger（仅实跑 `/Run` 验证任务可启动）。

## 三、未覆盖边界

- 未验证微软拼音（本机唯一配置的输入法是微信输入法）。
- 未做 ToggleDetector 的实机识别（自动检测）、CapsLock 开启分支、Seamless（Ctrl/Ctrl+Space 等非 Shift 切换键）的实机端到端；以上仍依赖 `--self-test` 的单元覆盖与静态审查。
- 未重启/注销验证真正登录触发（只 `/Run` 了计划任务）。
