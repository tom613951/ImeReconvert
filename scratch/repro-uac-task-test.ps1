$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$OutputEncoding = [Text.Encoding]::UTF8
$repo = 'C:\Users\X\Desktop\dsh\github\ime'
$exe = Join-Path $repo 'bin\Release\net10.0-windows\ImeReconvert.exe'
$asm = [Reflection.Assembly]::LoadFrom((Join-Path $repo 'bin\Release\net10.0-windows\ImeReconvert.dll'))
$t = $asm.GetType('ImeReconvert.StartupManager')
$isEnabled = $t.GetMethod('IsEnabled')
$buildXml = $t.GetMethod('BuildTaskXml')
$setEnabled = $t.GetMethod('SetEnabled')

Write-Output ("BEFORE IsEnabled=" + $isEnabled.Invoke($null, @()))
$sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$xml = $buildXml.Invoke($null, [object[]]@([string]$exe, [string]$sid))
Write-Output ("XML_HAS_HIGHEST=" + $xml.Contains('<RunLevel>HighestAvailable</RunLevel>') + " XML_HAS_LOGON=" + $xml.Contains('<LogonTrigger>') + " XML_LEN=" + $xml.Length)

$xmlPath = Join-Path $env:TEMP 'ime_startup_task_test.xml'
[IO.File]::WriteAllText($xmlPath, $xml, [Text.Encoding]::Unicode)
$argsStr = "/Create /TN `"ImeReconvertAutoStart`" /XML `"$xmlPath`" /F"
$p = Start-Process -FilePath 'schtasks.exe' -ArgumentList $argsStr -Verb runas -PassThru -Wait -WindowStyle Hidden
Write-Output ("CREATE_EXIT=" + $p.ExitCode)
Write-Output ("AFTER_CREATE IsEnabled=" + $isEnabled.Invoke($null, @()))
$st = Get-ScheduledTask -TaskName ImeReconvertAutoStart
Write-Output ("SCHEDULED_TASK State=" + $st.State + " RunLevel=" + $st.Principal.RunLevel + " UserId=" + $st.Principal.UserId + " Execute=" + $st.Actions[0].Execute + " WorkingDirectory=" + $st.Actions[0].WorkingDirectory)

if ($p.ExitCode -eq 0) {
    $q = & schtasks.exe /Query /TN ImeReconvertAutoStart /V /FO LIST 2>&1
    Write-Output '---TASK QUERY---'
    $q | Select-String -Pattern 'TaskName|Status|Task To Run|Run As User|Schedule Type|Logon Mode|Run Level|任务名|状态|要运行的任务|作为用户运行|计划类型|登录模式|运行级别' | ForEach-Object { $_.Line }
    Write-Output '---XML---'
    $qx = & schtasks.exe /Query /TN ImeReconvertAutoStart /XML 2>&1
    ($qx -join "`n") | Select-String -Pattern '<RunLevel>|<Command>|<UserId>|<LogonTrigger>' -AllMatches | ForEach-Object { $_.Matches.Value } | Out-Null
    Write-Output (($qx -join "`n") -replace '(?s)^.*?(<Triggers>.*</Actions>).*$','$1')
    Write-Output '---RUN TASK---'
    & schtasks.exe /Run /TN ImeReconvertAutoStart 2>&1 | Out-String | Write-Output
    Start-Sleep -Seconds 2
    Get-Process | Where-Object { $_.ProcessName -like 'ImeReconvert*' } | Select-Object Id, ProcessName, StartTime | Format-Table -AutoSize | Out-String | Write-Output
    $logTail = Get-Content (Join-Path $env:APPDATA 'ImeReconvert\log.txt') -Tail 3
    Write-Output ('LOG_TAIL=' + ($logTail -join ' | '))
    Get-Process | Where-Object { $_.ProcessName -like 'ImeReconvert*' } | ForEach-Object { Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue }
}
Write-Output '---DISABLE---'
$outArgs = [object[]]@($false, $null)
$ok = $setEnabled.Invoke($null, $outArgs)
Write-Output ("SETENABLED_FALSE ok=" + $ok + " err=" + $outArgs[1])
Write-Output ("AFTER_DISABLE IsEnabled=" + $isEnabled.Invoke($null, @()))
& schtasks.exe /Query /TN ImeReconvertAutoStart 2>&1 | Select-Object -First 3 | Out-String | Write-Output
Remove-Item -LiteralPath $xmlPath -ErrorAction SilentlyContinue
