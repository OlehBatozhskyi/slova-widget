# Старая версия сама находит новый выпуск, скачивает и перезапускается
param($tag)
$want = $tag.TrimStart('v') + '.0'
(Get-Content src/AssemblyInfo.cs -Raw) -replace 'AssemblyVersion\("[^"]+"\)', 'AssemblyVersion("1.0.1.0")' | Set-Content src/AssemblyInfo.cs -Encoding utf8
./build.ps1
New-Item -ItemType Directory old | Out-Null; Move-Item Slova.exe old/Slova.exe
"before: $((Get-Item old/Slova.exe).VersionInfo.FileVersion)"
# GitHub не сразу показывает новый файл: программа берёт выпуск только с контрольной суммой
$end = (Get-Date).AddMinutes(4)
do { $r = gh api repos/$env:GITHUB_REPOSITORY/releases/latest | ConvertFrom-Json; $ok = $r.tag_name -eq $tag -and ($r.assets | Where-Object { $_.name -eq 'Slova.exe' -and $_.digest }); if (-not $ok) { Start-Sleep 5 } } until ($ok -or (Get-Date) -gt $end)
Start-Process (Resolve-Path old/Slova.exe); $end = (Get-Date).AddSeconds(100)
do { Start-Sleep 3; $got = try { (Get-Item old/Slova.exe).VersionInfo.FileVersion } catch { '' } } until ($got -eq $want -or (Get-Date) -gt $end)
Start-Sleep 8; $run = @(Get-Process Slova -ErrorAction SilentlyContinue).Count
Get-Content "$env:APPDATA\SlovaWidget\update.log" -ErrorAction SilentlyContinue -Encoding utf8
"after: $got, running: $run"
if ($got -ne $want -or $run -ne 1) {
  try { $q = Invoke-WebRequest https://api.github.com/repos/$env:GITHUB_REPOSITORY/releases/latest -UseBasicParsing; "rate: left $($q.Headers['X-RateLimit-Remaining'])" } catch { "rate: $($_.Exception.Message)" }
  Get-ChildItem old | Format-Table Name, Length; exit 1
}
