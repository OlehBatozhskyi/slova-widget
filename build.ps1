# Сборка на Windows: нужны Visual Studio (Roslyn) и интернет для справочных сборок .NET Framework 4.8
$ErrorActionPreference = 'Stop'
if (-not (Test-Path ref)) {
  Invoke-WebRequest https://www.nuget.org/api/v2/package/Microsoft.NETFramework.ReferenceAssemblies.net48/1.0.3 -OutFile ref.zip
  Expand-Archive ref.zip ref; Remove-Item ref.zip
}
if (-not (Test-Path wv)) {
  Invoke-WebRequest https://www.nuget.org/api/v2/package/Microsoft.Web.WebView2/1.0.2792.45 -OutFile wv.zip
  Expand-Archive wv.zip wv; Remove-Item wv.zip
}
$R = (Resolve-Path 'ref/build/.NETFramework/v4.8').Path
$vs = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -property installationPath
$csc = "$vs\MSBuild\Current\Bin\Roslyn\csc.exe"
$refs = 'mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','UIAutomationClient','UIAutomationTypes','WindowsBase','System.Web.Extensions' | ForEach-Object { "/r:$R\$_.dll" }
# Страницы, наборы слов и библиотеки окна лежат внутри exe
$res = Get-ChildItem web, data -File | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }
$wv = 'wv/lib/net462/Microsoft.Web.WebView2.Core.dll','wv/lib/net462/Microsoft.Web.WebView2.WinForms.dll'
$res += $wv + 'wv/runtimes/win-x64/native/WebView2Loader.dll' | ForEach-Object { "/resource:$_,$(Split-Path $_ -Leaf)" }
$opt = @('/nologo','/noconfig','/nostdlib+','/codepage:65001','/optimize+','/platform:x64','/nowarn:1690','/win32icon:web/app.ico') + $res + $refs + ($wv | ForEach-Object { "/r:$_" })
& $csc @opt /target:winexe /out:Slova.exe src/*.cs; if ($LASTEXITCODE) { exit 1 }
& $csc @opt /define:TEST /target:exe /out:test.exe src/*.cs tests/*.cs; if ($LASTEXITCODE) { exit 1 }
