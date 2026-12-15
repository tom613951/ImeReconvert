### 更新内容
- **升级 .NET 10**：目标框架由 `net9.0-windows` 升级为 `net10.0-windows`，同步 SDK / 运行时与自测路径说明。
- **稳定性与细节打磨**：修复快捷键标点/特殊键往返解析、切换失败后误敲 AutoCommit 空格、Win10 字体回退、边界键遗漏、StartupManager 超时与 ToggleDetector 重入等；补齐键盘焦点/无障碍细节与单实例保护。
- **实机验证**：微信输入法 WeType 3.0.4.16 端到端按键回灌与 UAC 开机自启计划任务实测通过。

### 发行包说明
| 文件 | 说明 | SHA256 |
|---|---|---|
| `ImeReconvert-v1.0.2-portable-win-x64.exe` | 便携版（自包含 .NET 10 运行时，双击即用） | `28A18A177E855606FBB1D1AEB1265605DAEFE37A6BEBFF0D6FFFC4DD7253B113` |
| `ImeReconvert-v1.0.2-lite-win-x64.exe` | 轻量版（需本机已安装 .NET 10 Desktop Runtime x64） | `500017A8BD806412520555857657B5FE44B93A85553D3A036D4DF5E1FDF7D5AD` |
