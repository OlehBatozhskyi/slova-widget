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
$opt = @('/nologo','/noconfig','/nostdlib+','/codepage:65001','/optimize+','/platform:x64','/resource:index.html,index.html','/resource:glass.html,glass.html','/resource:info.txt,info.txt','/resource:ex.txt,ex.txt','/resource:sent.txt,sent.txt','/r:wv/lib/net462/Microsoft.Web.WebView2.Core.dll','/r:wv/lib/net462/Microsoft.Web.WebView2.WinForms.dll','/resource:wv/lib/net462/Microsoft.Web.WebView2.Core.dll,Microsoft.Web.WebView2.Core.dll','/resource:wv/lib/net462/Microsoft.Web.WebView2.WinForms.dll,Microsoft.Web.WebView2.WinForms.dll','/resource:wv/runtimes/win-x64/native/WebView2Loader.dll,WebView2Loader.dll','/resource:words.txt,words.txt','/resource:app.ico,app.ico','/win32icon:app.ico') + $refs
& $csc @opt /target:winexe /out:Slova.exe Slova.cs; if ($LASTEXITCODE) { exit 1 }
& $csc @opt /define:TEST /target:exe /out:test.exe Slova.cs Tests.cs; if ($LASTEXITCODE) { exit 1 }
