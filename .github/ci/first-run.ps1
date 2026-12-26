. "$PSScriptRoot/lib.ps1"
$env:SLOVA_FPS = '1'
$p = Start-Process ./Slova.exe -ArgumentList '--open' -PassThru; Start-Sleep 15; Shot screen1.png
if ($p.HasExited) { throw "Slova.exe exited with $($p.ExitCode)" }
# путь новичка: знакомство, потом подсказки над словом
1..4 | ForEach-Object { [Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 2; if ($_ -lt 4) { Shot "hello$_.png" } }
Start-Sleep 3; Shot coach1.png; $c = Bar; [void][W]::SetCursorPos($c[0], $c[1]); Start-Sleep 1; Click; Start-Sleep 5; Shot coach2.png
[void][W]::SetCursorPos(300, 900); Start-Sleep -Milliseconds 300; Click; Start-Sleep 4; Shot coach3.png
$c = Bar; [void][W]::SetCursorPos($c[0], $c[1]); Start-Sleep -Milliseconds 300; [W]::mouse_event(0x800, 0, 0, -120, [IntPtr]::Zero); Start-Sleep 4; Shot coach4.png
$c = Bar; [void][W]::SetCursorPos($c[0], $c[1]); Start-Sleep 1; [W]::mouse_event(0x20,0,0,0,[IntPtr]::Zero); [W]::mouse_event(0x40,0,0,0,[IntPtr]::Zero); Start-Sleep 7; Shot coach5.png
[Windows.Forms.SendKeys]::SendWait('%{F4}'); Start-Sleep 5; Shot coach6.png; Start-Sleep 9; Shot coach7.png
Get-Content "$env:APPDATA\SlovaWidget\settings.txt"
if ($p.HasExited) { throw "Slova.exe exited with $($p.ExitCode)" }
Stop-Process $p
