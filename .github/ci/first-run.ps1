. "$PSScriptRoot/lib.ps1"
$env:SLOVA_FPS = '1'
$p = Start-Process ./Slova.exe -ArgumentList '--open' -PassThru; Start-Sleep 15; Shot screen1.png
if ($p.HasExited) { throw "Slova.exe exited with $($p.ExitCode)" }
# путь новичка: знакомство, потом подсказки над словом
1..4 | ForEach-Object { [Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 2; if ($_ -lt 4) { Shot "hello$_.png" } }
# щелчок по слову, пока окно ещё стекает в него: раньше карточка могла застрять пустой
OnWord; Click; Start-Sleep 3; Shot coach1.png
Away; Must { -not (Card) } 10 'The card got stuck after the introduction'
OnWord; Click; Must { Card } 15 'The card did not open'; Start-Sleep 4; Shot coach2.png
Away; Must { -not (Card) } 10 'The card did not close'; Start-Sleep 1; Shot coach3.png
OnWord; [W]::mouse_event(0x800, 0, 0, -120, [IntPtr]::Zero); Start-Sleep 3; Shot coach4.png
OnWord; Start-Sleep 1; Middle; Must { (Big) -ne [IntPtr]::Zero } 10 'The big window did not open'; Start-Sleep 5; Shot coach5.png
[Windows.Forms.SendKeys]::SendWait('%{F4}'); Must { (Big) -eq [IntPtr]::Zero -and -not (Card) } 10 'The big window did not close'; Shot coach6.png
# то же с разными паузами между закрытием окна и щелчком
foreach ($ms in 0, 150, 400, 900) {
  OnWord; Middle; Must { (Big) -ne [IntPtr]::Zero } 10 "No big window ($ms)"; Start-Sleep 3
  [Windows.Forms.SendKeys]::SendWait('%{F4}'); Start-Sleep -Milliseconds $ms; Click; Start-Sleep 3; $was = Card; Shot "race$ms.png"
  Away; Must { -not (Card) } 10 "The card got stuck ($ms)"; Must { (Big) -eq [IntPtr]::Zero } 5 "The big window got stuck ($ms)"; "race: $ms ms, card shown $was"
}
# Alt+F4 на карточке сворачивает её, и она открывается снова
OnWord; Click; Must { Card } 10 'The card did not open'; Start-Sleep 3; [Windows.Forms.SendKeys]::SendWait('%{F4}'); Must { -not (Card) } 10 'Alt+F4 did not close the card'
Start-Sleep 1; OnWord; Click; Must { Card } 10 'The card did not open after Alt+F4'; Start-Sleep 3; Shot coach7.png
Get-Content "$env:APPDATA\SlovaWidget\settings.txt"
Fine $p
Stop-Process $p
