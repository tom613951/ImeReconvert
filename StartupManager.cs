using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Text;

namespace ImeReconvert
{
    internal static class StartupManager
    {
        public const string TaskName = "ImeReconvertAutoStart";

        public static bool IsAdministrator()
        {
            try
            {
                using (var id = WindowsIdentity.GetCurrent())
                {
                    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool IsEnabled()
        {
            try
            {
                var psi = new ProcessStartInfo("schtasks.exe", $"/Query /TN \"{TaskName}\"")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return false;
                    if (!p.WaitForExit(5000)) { try { p.Kill(); } catch { } return false; }
                    return p.ExitCode == 0;
                }
            }
            catch
            {
                return false;
            }
        }

        public static string BuildTaskXml(string exePath, string userSid)
        {
            string escapedExe = SecurityElement.Escape(exePath ?? "") ?? "";
            string dir = Path.GetDirectoryName(exePath ?? "");
            string escapedDir = SecurityElement.Escape(string.IsNullOrEmpty(dir) ? Environment.CurrentDirectory : dir) ?? "";
            string escapedSid = SecurityElement.Escape(userSid ?? "") ?? "";

            return
$@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <Triggers>
    <LogonTrigger>
      <Enabled>true</Enabled>
      <UserId>{escapedSid}</UserId>
    </LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id=""Author"">
      <UserId>{escapedSid}</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>HighestAvailable</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>true</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <IdleSettings>
      <StopOnIdleEnd>false</StopOnIdleEnd>
      <RestartOnIdle>false</RestartOnIdle>
    </IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <RunOnlyIfIdle>false</RunOnlyIfIdle>
    <WakeToRun>false</WakeToRun>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>7</Priority>
  </Settings>
  <Actions Context=""Author"">
    <Exec>
      <Command>{escapedExe}</Command>
      <WorkingDirectory>{escapedDir}</WorkingDirectory>
    </Exec>
  </Actions>
</Task>";
        }

        public static bool SetEnabled(bool enable, out string error)
        {
            error = null;
            string tmp = null;
            try
            {
                if (enable)
                {
                    string exePath = Environment.ProcessPath;
                    if (string.IsNullOrEmpty(exePath))
                    {
                        error = "无法获取当前程序路径。";
                        return false;
                    }
                    string sid;
                    using (var id = WindowsIdentity.GetCurrent())
                    {
                        sid = id.User?.Value;
                    }
                    if (string.IsNullOrEmpty(sid))
                    {
                        error = "无法获取当前用户 SID。";
                        return false;
                    }

                    tmp = Path.Combine(Path.GetTempPath(), $"imereconvert_task_{Guid.NewGuid():N}.xml");
                    File.WriteAllText(tmp, BuildTaskXml(exePath, sid), Encoding.Unicode);

                    if (!RunSchtasks($"/Create /TN \"{TaskName}\" /XML \"{tmp}\" /F", out string errMsg))
                    {
                        error = errMsg;
                        return false;
                    }
                    if (!IsEnabled())
                    {
                        error = "计划任务创建后未能通过校验。";
                        return false;
                    }
                    return true;
                }
                else
                {
                    if (!IsEnabled()) return true;
                    if (!RunSchtasks($"/Delete /TN \"{TaskName}\" /F", out string errMsg))
                    {
                        error = errMsg;
                        return false;
                    }
                    if (IsEnabled())
                    {
                        error = "计划任务未能成功移除。";
                        return false;
                    }
                    return true;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                if (!string.IsNullOrEmpty(tmp))
                {
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                }
            }
        }

        private static bool RunSchtasks(string args, out string error)
        {
            error = null;
            try
            {
                bool isAdmin = IsAdministrator();
                var psi = new ProcessStartInfo("schtasks.exe", args);
                if (isAdmin)
                {
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                }
                else
                {
                    psi.UseShellExecute = true;
                    psi.Verb = "runas";
                    psi.WindowStyle = ProcessWindowStyle.Hidden;
                }

                using (var p = Process.Start(psi))
                {
                    if (p == null)
                    {
                        error = "无法启动 schtasks.exe。";
                        return false;
                    }
                    string stdErr = "", stdOut = "";
                    if (isAdmin)
                    {
                        var stdErrTask = p.StandardError.ReadToEndAsync();
                        var stdOutTask = p.StandardOutput.ReadToEndAsync();
                        if (!p.WaitForExit(15000))
                        {
                            try { p.Kill(); } catch { }
                            error = "schtasks 执行超时。";
                            return false;
                        }
                        stdErr = stdErrTask.GetAwaiter().GetResult();
                        stdOut = stdOutTask.GetAwaiter().GetResult();
                    }
                    else if (!p.WaitForExit(15000))
                    {
                        error = "等待管理员授权超时。";
                        return false;
                    }
                    if (p.ExitCode != 0)
                    {
                        string detail = (stdErr + " " + stdOut).Trim();
                        error = string.IsNullOrEmpty(detail) ? $"schtasks 返回退出码 {p.ExitCode}" : detail;
                        return false;
                    }
                    return true;
                }
            }
            catch (Win32Exception wex) when (wex.NativeErrorCode == 1223)
            {
                error = "已取消管理员授权";
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
