. "$PSScriptRoot/lib.ps1"
$env:SLOVA_FPS = '1'
Known @()
# страница в масштабе 150% на экране 100%: программа должна это исправить
$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = '--enable-unsafe-swiftshader --force-device-scale-factor=1.5'
$p = Start-Process ./Slova.exe -PassThru; Start-Sleep 12; Shot screen2.png
$h = [IntPtr]::Zero; $r = New-Object W+R; $found = $false
while (($h = [W]::FindWindowEx([IntPtr]::Zero, $h, [NullString]::Value, 'SlovaWidget')) -ne [IntPtr]::Zero) { if ([W]::IsWindowVisible($h)) { [void][W]::GetWindowRect($h, [ref]$r); $found = $true; "word at $($r.L),$($r.T) - $($r.Rt),$($r.B)" } }
if (-not $found) { throw 'No word on the taskbar' }
[void][W]::SetCursorPos(($r.L + $r.Rt) / 2, ($r.T + $r.B) / 2); Start-Sleep -Milliseconds 420; Shot tip1.png; Start-Sleep 3; Shot screen3.png
$lnk = Get-ChildItem ([Environment]::GetFolderPath('Desktop')) -Filter *.lnk | Select-Object -Expand Name; "desktop: $($lnk -join ', ')"; if ($lnk -notcontains ([string]::new([char[]](0x421,0x43B,0x43E,0x432,0x430)) + '.lnk')) { 'no shortcut' }
$wx = ($r.L + $r.Rt) / 2; $wy = ($r.T + $r.B) / 2; $top = $r.T
[W]::mouse_event(0x800, 0, 0, -120, [IntPtr]::Zero); Start-Sleep -Milliseconds 170; Shot roll.png; Start-Sleep 2; Shot screen4.png                                   # колёсико: другое слово
# правая кнопка: запись слов. Первый раз окно на чистой машине открывается долго, поэтому печатаем, пока слово не запишется
RClick; Start-Sleep 4; $noted = $false
for ($n = 0; $n -lt 5 -and -not $noted; $n++) { [Windows.Forms.SendKeys]::SendWait('Schubkarre, contract, xqzvw{ENTER}'); $noted = Until { (Has inbox.txt Schubkarre) -or (Has my-words.txt Schubkarre) } 4 }
if (-not $noted) { Shot note1.png; throw 'The word was not noted' }
$tr = Until { Has my-words.txt Schubkarre } 15; Start-Sleep 3; Shot note1.png; "noted: attempt $n, translated $tr"   # перевод зависит от чужих сайтов, без него выпуск не держим
# подробный разбор: кнопка в той же панели, потом ответ чата в буфере
[void][W]::SetCursorPos($wx, $top - 133); Start-Sleep -Milliseconds 400; Click; Start-Sleep 1; Shot note2.png
$sent = Until { try { [Windows.Forms.Clipboard]::GetText().Length -gt 1500 } catch { $false } } 12; Start-Sleep 5; Shot note3.png
$t = [string]::new([char[]](0x442,0x430,0x447,0x43A,0x430)); [Windows.Forms.Clipboard]::SetText("die Schubkarre | wheelbarrow | $t | Die Schubkarre ist voll. | The wheelbarrow is full. | $t. | der Schubkarre, die Schubkarren | - | - | schieben + Karre | - | Die Schubkarre rollt. = $t. | wheelbarrow: $t")
$full = Until { Has my-words.txt 'die Schubkarren' } 10; Start-Sleep 1; Shot note4.png; "noted: prompt $sent, details $full"; if (-not ($sent -and $full)) { throw 'The chat answer was not picked up' }
Get-Process msedge, chrome, firefox -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep 2
Away; Start-Sleep 3; [void][W]::SetCursorPos($wx, $wy); Start-Sleep 1
Click; Start-Sleep 5; Shot screen5.png   # клик: карточка
[void][W]::SetCursorPos($wx, $top - 330); Start-Sleep -Milliseconds 200; [W]::mouse_event(0x800, 0, 0, -120, [IntPtr]::Zero); Start-Sleep 5; Shot screen6.png
# правая кнопка по карточке: темы. Заводим свою (эта карточка попадает в неё) и включаем её
[void][W]::SetCursorPos($wx, $top - 300); Start-Sleep -Milliseconds 200; RClick; Start-Sleep 2; Shot topic1.png
[void][W]::SetCursorPos($wx, $top - 444); Start-Sleep -Milliseconds 200; Click; Start-Sleep -Milliseconds 400; [Windows.Forms.SendKeys]::SendWait('Exam{ENTER}')
$made = Until { Has my-topics.txt Exam } 6; Start-Sleep 1; Shot topic2.png
[void][W]::SetCursorPos($wx - 150, $top - 454); Start-Sleep -Milliseconds 200; Click; $on = Until { Has settings.txt 'topics=m' } 6; Start-Sleep 1; Shot topic3.png
"noted: topic made $made, chosen $on"; if (-not ($made -and $on)) { throw 'Topics do not work' }
Get-Content "$env:APPDATA\SlovaWidget\my-topics.txt" -Encoding utf8
[void][W]::SetCursorPos(300, 900); Start-Sleep -Milliseconds 200; Click; Start-Sleep 3
[void][W]::SetCursorPos($wx, $wy); Start-Sleep -Milliseconds 300; [W]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero)
for ($x = $wx; $x -gt 380; $x -= 40) { [void][W]::SetCursorPos($x, $wy); Start-Sleep -Milliseconds 15 }
[W]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Start-Sleep 1; [void][W]::SetCursorPos(900, 500); Start-Sleep 2; Shot screen7.png
$w = Word; "after drag: $($w -join ',')"; if ($w[1] -gt 760) { throw 'Word did not move left of Start' }
if ($p.HasExited) { throw "Slova.exe exited with $($p.ExitCode)" }
# колёсико: большое окно вырастает из слова, закрываясь, стекает обратно
[void][W]::SetCursorPos(($w[0] + $w[1]) / 2, $w[2] + 20); Start-Sleep 3; [W]::mouse_event(0x20,0,0,0,[IntPtr]::Zero); Start-Sleep -Milliseconds 60; [W]::mouse_event(0x40,0,0,0,[IntPtr]::Zero)
1..5 | ForEach-Object { Shot "grow$_.png" }; Start-Sleep 5; Shot grow6.png
$big = Big
if ($big -eq [IntPtr]::Zero) { throw 'The big window did not open' }
[void][W]::GetWindowRect($big, [ref]$r); [void][W]::SetCursorPos($r.Rt - 24, $r.T + 18); Start-Sleep 1; Shot grow7.png; Click
1..4 | ForEach-Object { Shot "sink$_.png" }; Start-Sleep 3; Shot sink5.png
if ((Big) -ne [IntPtr]::Zero) { throw 'The big window did not close' }
Start-Process ./Slova.exe; Start-Sleep 7; Shot screen8.png; Start-Sleep 3; Shot screen9.png                 # второй запуск открывает большое окно
Get-Content "$env:APPDATA\SlovaWidget\settings.txt"
Get-Content "$env:APPDATA\SlovaWidget\fps.log" -ErrorAction SilentlyContinue | ForEach-Object { "fps: $_" }
Get-ChildItem "$env:APPDATA\SlovaWidget" | Format-Table Name, Length
Fine $p
Stop-Process $p
