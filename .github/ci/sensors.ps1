# Датчики на панели и импорт из чата
. "$PSScriptRoot/lib.ps1"
Known 'sens:*=ct,cl,gt,gl,rm', 'drift=1'
$p = Start-Process ./Slova.exe -PassThru; Start-Sleep 14; Shot sens1.png
$h = [W]::FindWindowEx([IntPtr]::Zero, [IntPtr]::Zero, [NullString]::Value, 'SlovaSensors'); $r = New-Object W+R; [void][W]::GetWindowRect($h, [ref]$r); "sensors at $($r.L),$($r.T) - $($r.Rt),$($r.B), visible $([W]::IsWindowVisible($h))"; if (-not [W]::IsWindowVisible($h)) { throw 'No sensors' }
[void][W]::SetCursorPos(($r.L + $r.Rt) / 2, ($r.T + $r.B) / 2); Start-Sleep 4; Shot sens0.png; Click; Start-Sleep 9; Shot sens2.png
[void][W]::SetCursorPos(1500, 300); Start-Sleep -Milliseconds 300; Click; Start-Sleep 3; Shot sens3.png
# импорт: ответ чата в буфере подхватывается, когда возвращаешься в окно
Start-Process ./Slova.exe; Start-Sleep 8; $big = Big; [void][W]::GetWindowRect($big, [ref]$r); $cx = [int](($r.L + $r.Rt) / 2); "window $($r.L),$($r.T) - $($r.Rt),$($r.B)"
[void][W]::SetCursorPos($r.Rt - 30, $r.B - 40); Start-Sleep -Milliseconds 300; Click; Start-Sleep 1; [void][W]::SetCursorPos($cx - 16, $r.T + 35); Start-Sleep -Milliseconds 400; Click; Start-Sleep 2; Shot sens4.png; [void][W]::SetCursorPos($cx + 172, $r.T + 104); Start-Sleep -Milliseconds 400; Click; Start-Sleep 2; Shot sens7.png
$ru = [string]::new([char[]](0x442,0x430,0x447,0x43A,0x430)); [Windows.Forms.Clipboard]::SetText("die Schubkarre | wheelbarrow | $ru | Die Schubkarre ist voll. | The wheelbarrow is full. | $ru.`r`nder Kran | crane | $ru`r`nder Bagger | digger | $ru")
[void][W]::SetCursorPos(1880, 200); Start-Sleep -Milliseconds 300; Click; Start-Sleep 1; [void][W]::SetCursorPos($r.L + 60, $r.T + 14); Start-Sleep -Milliseconds 300; Click; Start-Sleep 2; Shot sens5.png
$by = $r.T + 607; [void][W]::SetCursorPos($cx + 196, $by); Start-Sleep -Milliseconds 400; Click; [void](Until { Has my-words.txt Bagger } 10); Start-Sleep 1; Shot sens6.png
$own = Get-Content "$env:APPDATA\SlovaWidget\my-words.txt" -Encoding utf8 -ErrorAction SilentlyContinue | Where-Object { $_ -like '*Bagger*' }; if (-not $own) { throw "Import did not add words" }; "import: $([bool]$own) $((''+$own).Split('|').Count) columns"
if ($p.HasExited) { throw "Slova.exe exited with $($p.ExitCode)" }; "cpu time $($p.TotalProcessorTime.TotalSeconds) s"; Stop-Process $p
