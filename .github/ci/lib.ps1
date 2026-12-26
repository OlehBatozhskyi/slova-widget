# Общее для проверок на рабочем столе: мышь, снимки экрана, поиск окон
$ErrorActionPreference = 'Stop'
try { Set-DisplayResolution -Width 1920 -Height 1080 -Force } catch { "$_" }
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type 'using System; using System.Runtime.InteropServices; public static class W { public struct R { public int L, T, Rt, B; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r); [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y); [DllImport("user32.dll")] public static extern void mouse_event(int f, int x, int y, int d, IntPtr e); }'
function Click { [W]::mouse_event(2,0,0,0,[IntPtr]::Zero); Start-Sleep -Milliseconds 60; [W]::mouse_event(4,0,0,0,[IntPtr]::Zero) }
function RClick { [W]::mouse_event(8,0,0,0,[IntPtr]::Zero); Start-Sleep -Milliseconds 60; [W]::mouse_event(16,0,0,0,[IntPtr]::Zero) }
function Shot($n) { $b = [Windows.Forms.SystemInformation]::VirtualScreen; $i = New-Object Drawing.Bitmap $b.Width, $b.Height; $g = [Drawing.Graphics]::FromImage($i); $g.CopyFromScreen($b.Location, [Drawing.Point]::Empty, $b.Size); $i.Save("$PWD\$n") }
$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = '--enable-unsafe-swiftshader'
function Bar { $q = New-Object W+R; $k = [IntPtr]::Zero; $o = $null; while (($k = [W]::FindWindowEx([IntPtr]::Zero, $k, [NullString]::Value, 'SlovaWidget')) -ne [IntPtr]::Zero) { if ([W]::IsWindowVisible($k)) { [void][W]::GetWindowRect($k, [ref]$q); if (($q.B - $q.T) -lt 60 -and $q.T -gt 900) { $o = @((($q.L + $q.Rt) / 2), (($q.T + $q.B) / 2)) } } }; if (-not $o) { throw 'No word' }; $o }
function Word { $q = New-Object W+R; $k = [IntPtr]::Zero; $best = $null; while (($k = [W]::FindWindowEx([IntPtr]::Zero, $k, [NullString]::Value, 'SlovaWidget')) -ne [IntPtr]::Zero) { if ([W]::IsWindowVisible($k)) { [void][W]::GetWindowRect($k, [ref]$q); if (($q.B - $q.T) -lt 60) { $best = @($q.L, $q.Rt, $q.T) } } }; $best }
$title = [string]::new([char[]](0x421,0x43B,0x43E,0x432,0x430))
function Big { [W]::FindWindowEx([IntPtr]::Zero, [IntPtr]::Zero, [NullString]::Value, $title) }
# Настройки не первого запуска: без знакомства
function Known($lines) { $d = "$env:APPDATA\SlovaWidget"; New-Item -ItemType Directory $d -Force | Out-Null; [IO.File]::WriteAllLines("$d\settings.txt", @('layout=2') + $lines) }
# Ждать события, а не времени: сразу дальше, как только условие выполнилось
function Until($cond, $sec) { $e = (Get-Date).AddSeconds($sec); while (-not (& $cond)) { if ((Get-Date) -gt $e) { return $false }; Start-Sleep -Milliseconds 250 }; $true }
function Has($file, $text) { [bool](Get-Content "$env:APPDATA\SlovaWidget\$file" -Encoding utf8 -ErrorAction SilentlyContinue | Where-Object { $_ -like "*$text*" }) }
# Карточка (или растущее стекло) сейчас на экране: спрятанное окно стоит далеко за краем
$cards = [string]::new([char[]](0x41A,0x430,0x440,0x442,0x43E,0x447,0x43A,0x438))
function Card { $k = [W]::FindWindowEx([IntPtr]::Zero, [IntPtr]::Zero, [NullString]::Value, $cards); if ($k -eq [IntPtr]::Zero -or -not [W]::IsWindowVisible($k)) { return $false }; $q = New-Object W+R; [void][W]::GetWindowRect($k, [ref]$q); $q.L -gt -20000 }
function Must($cond, $sec, $what) { if (-not (Until $cond $sec)) { Shot failed.png; throw $what } }
function Away { [void][W]::SetCursorPos(300, 900); Start-Sleep -Milliseconds 200; Click }
function OnWord { $c = Bar; [void][W]::SetCursorPos($c[0], $c[1]); Start-Sleep -Milliseconds 100 }
function Middle { [W]::mouse_event(0x20,0,0,0,[IntPtr]::Zero); Start-Sleep -Milliseconds 60; [W]::mouse_event(0x40,0,0,0,[IntPtr]::Zero) }
# Программа жива и ни разу не ошиблась
function Fine($p) { $e = "$env:APPDATA\SlovaWidget\errors.log"; if (Test-Path $e) { Get-Content $e -Encoding utf8; throw 'errors.log is not empty' }; if ($p.HasExited) { throw "Slova.exe exited with $($p.ExitCode)" } }
