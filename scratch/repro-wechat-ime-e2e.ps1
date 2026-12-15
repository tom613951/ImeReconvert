Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class ImeE2E {
    [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Explicit)] public struct InputUnion { [FieldOffset(0)] public KEYBDINPUT ki; [FieldOffset(0)] public MOUSEINPUT mi; }
    [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public InputUnion U; }
    [DllImport("user32.dll", SetLastError=true)] public static extern uint SendInput(uint n, INPUT[] arr, int cb);
    [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint mapType);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool f);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] public static extern IntPtr GetKeyboardLayout(uint idThread);
    [DllImport("imm32.dll")] public static extern IntPtr ImmGetDefaultIMEWnd(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);
    public const uint WM_IME_CONTROL=0x0283, IMC_GETOPENSTATUS=0x0005, IMC_GETCONVERSIONMODE=0x0001, IMC_SETOPENSTATUS=0x0006;
    public static void ForceForeground(IntPtr h) { uint pid; uint tid=GetWindowThreadProcessId(GetForegroundWindow(), out pid); uint cur=GetCurrentThreadId(); AttachThreadInput(cur, tid, true); BringWindowToTop(h); SetForegroundWindow(h); AttachThreadInput(cur, tid, false); }
    public static string State() { IntPtr fg=GetForegroundWindow(); uint pid; uint tid=GetWindowThreadProcessId(fg,out pid); IntPtr ime=ImmGetDefaultIMEWnd(fg); IntPtr o,c; SendMessageTimeout(ime,WM_IME_CONTROL,(IntPtr)IMC_GETOPENSTATUS,IntPtr.Zero,2,100,out o); SendMessageTimeout(ime,WM_IME_CONTROL,(IntPtr)IMC_GETCONVERSIONMODE,IntPtr.Zero,2,100,out c); var sb=new StringBuilder(256); GetWindowText(fg,sb,256); return string.Format("fg=0x{0:X} ime=0x{1:X} open={2} conv=0x{3:X} hkl=0x{4:X} title={5}",fg.ToInt64(),ime.ToInt64(),o.ToInt64(),c.ToInt64(),GetKeyboardLayout(tid).ToInt64(),sb.ToString()); }
    public static long SetOpen(int v) { IntPtr fg=GetForegroundWindow(); IntPtr ime=ImmGetDefaultIMEWnd(fg); IntPtr r; SendMessageTimeout(ime,WM_IME_CONTROL,(IntPtr)IMC_SETOPENSTATUS,(IntPtr)v,2,100,out r); return r.ToInt64(); }
    public static uint Vk(byte vk) { var a=new INPUT[2]; a[0].type=1; a[0].U.ki.wVk=vk; a[0].U.ki.wScan=(ushort)MapVirtualKey(vk,0); a[1].type=1; a[1].U.ki.wVk=vk; a[1].U.ki.wScan=a[0].U.ki.wScan; a[1].U.ki.dwFlags=2; return SendInput(2,a,Marshal.SizeOf(typeof(INPUT))); }
    public static uint TapSlow(byte vk, int ms) { var a=new INPUT[1]; a[0].type=1; a[0].U.ki.wVk=vk; a[0].U.ki.wScan=(ushort)MapVirtualKey(vk,0); var n1=SendInput(1,a,Marshal.SizeOf(typeof(INPUT))); System.Threading.Thread.Sleep(ms); a[0].U.ki.dwFlags=2; var n2=SendInput(1,a,Marshal.SizeOf(typeof(INPUT))); return n1+n2; }
}
"@
Add-Type -AssemblyName System.Windows.Forms

$assemblies = [Reflection.Assembly]::LoadFrom('C:\Users\X\Desktop\dsh\github\ime\bin\Release\net10.0-windows\ImeReconvert.dll')
$t = $assemblies.GetType('ImeReconvert.TrayContext')
$bf = [Reflection.BindingFlags]'Instance,NonPublic'
$ctx = [Activator]::CreateInstance($t, $true)
Write-Output "TrayContext created: $($ctx.GetType().FullName)"
$kb = $t.GetMethod('KbHook', $bf)
$bufField = $t.GetField('_buf', $bf)
$busyField = $t.GetField('_busy', $bf)

$form = New-Object System.Windows.Forms.Form; $form.Text='ImeReconvert WeChat E2E'; $form.StartPosition='Manual'; $form.Location=New-Object System.Drawing.Point(100,100); $form.Size=New-Object System.Drawing.Size(1000,480); $form.TopMost=$true
$tb = New-Object System.Windows.Forms.TextBox; $tb.Multiline=$true; $tb.Dock='Fill'; $tb.Font=New-Object System.Drawing.Font('Microsoft YaHei UI',22); $form.Controls.Add($tb)
$form.Show(); $form.Activate(); [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 200
[ImeE2E]::ForceForeground($form.Handle); [System.Windows.Forms.Application]::DoEvents(); $tb.Select(); $tb.Focus(); [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 100
Write-Output ('STATE1 ' + [ImeE2E]::State())
[void][ImeE2E]::SetOpen(0); [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 150
Write-Output ('STATE2 after set open0 ' + [ImeE2E]::State())

function Send-HookKey([int]$vk, [int]$flags=0) {
    $ptr=[Runtime.InteropServices.Marshal]::AllocHGlobal(24)
    for($i=0;$i -lt 24;$i++){ [Runtime.InteropServices.Marshal]::WriteByte($ptr,$i,0) }
    [Runtime.InteropServices.Marshal]::WriteInt32($ptr,0,$vk)
    [Runtime.InteropServices.Marshal]::WriteInt32($ptr,8,$flags)
    try { return $kb.Invoke($ctx, [object[]]@([int]0,[IntPtr]0x0100,$ptr)) } finally { [Runtime.InteropServices.Marshal]::FreeHGlobal($ptr) }
}

foreach($ch in 'nihao'.ToCharArray()){
    $vk=[int][char]([string]$ch).ToUpperInvariant()[0]
    [void][ImeE2E]::Vk([byte]$vk)
    [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 20
    $r=Send-HookKey $vk 0
    Start-Sleep -Milliseconds 20
}
Write-Output ('BUF_AFTER_LETTERS=[' + $bufField.GetValue($ctx).ToString() + ']')
Write-Output ('TEXT_AFTER_LETTERS=[' + $tb.Text + ']')
$r=Send-HookKey 0x78 0
Write-Output ('TRIGGER_RETURN=' + $r.ToInt64().ToString())
$end=[Environment]::TickCount+4000
while([Environment]::TickCount -lt $end){ [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 20; if(-not $busyField.GetValue($ctx)){ break } }
Start-Sleep -Milliseconds 200
Write-Output ('AFTER_TRIGGER text=[' + $tb.Text + '] ' + [ImeE2E]::State())
# screenshot after conversion (candidate visible?)
$screen=[System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$bmp=New-Object System.Drawing.Bitmap $screen.Width,$screen.Height
$g=[System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($screen.Location,[System.Drawing.Point]::Empty,$screen.Size); $g.Dispose()
$bmp.Save('C:\Users\X\Desktop\dsh\github\ime\scratch\wechat-e2e-after-convert.png')
$bmp.Dispose()
# Commit first candidate via Space through normal SendInput (hook ignores injected flag).
$rr=[ImeE2E]::TapSlow(0x20,40); Write-Output "SPACE_RET=$rr"; for($i=0;$i -lt 20;$i++){[System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 30}
Write-Output ('AFTER_SPACE text=[' + $tb.Text + '] ' + [ImeE2E]::State())
$bmp2=New-Object System.Drawing.Bitmap $screen.Width,$screen.Height
$g2=[System.Drawing.Graphics]::FromImage($bmp2); $g2.CopyFromScreen($screen.Location,[System.Drawing.Point]::Empty,$screen.Size); $g2.Dispose()
$bmp2.Save('C:\Users\X\Desktop\dsh\github\ime\scratch\wechat-e2e-after-space.png'); $bmp2.Dispose()
$form.Close()
$ctx.Dispose()
