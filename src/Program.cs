using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

// Библиотеки окна лежат внутри exe и распаковываются рядом с данными при первом запуске
static class Libs
{
    static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SlovaWidget",
        "lib-1.0.2792.45"
    );

    static byte[] Res(string n)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(n))
        {
            if (s == null)
                return null;
            var m = new MemoryStream();
            s.CopyTo(m);
            return m.ToArray();
        }
    }

    public static void Hook()
    {
        AppDomain.CurrentDomain.AssemblyResolve += (o, e) =>
        {
            var b = Res(new AssemblyName(e.Name).Name + ".dll");
            return b == null ? null : Assembly.Load(b);
        };
    }

    public static void Loader()
    {
        Directory.CreateDirectory(Dir);
        var f = Path.Combine(Dir, "WebView2Loader.dll");
        var b = Res("WebView2Loader.dll");
        if (!File.Exists(f) || Updater.Sha(File.ReadAllBytes(f)) != Updater.Sha(b))
            File.WriteAllBytes(f, b);
        Microsoft.Web.WebView2.Core.CoreWebView2Environment.SetLoaderDllFolderPath(Dir);
    }
}

static class Program
{
    // Неожиданная ошибка: записываем в errors.log рядом с данными и работаем дальше, без окна Windows
    static void Oops(Exception e)
    {
        try
        {
            var f = new FileInfo(Path.Combine(Store.Dir, "errors.log"));
            if (!f.Exists || f.Length < 200000)
                File.AppendAllText(f.FullName, DateTime.Now.ToString("s") + " " + e + "\r\n\r\n");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    [STAThread]
    static void Main(string[] a)
    {
        Libs.Hook();
        Run(a); // Run отдельно: библиотеки окна должны искаться уже после Hook
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Run(string[] a)
    {
        try
        {
            Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
        }
        catch (EntryPointNotFoundException) { }
        catch (DllNotFoundException) { }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
#if TEST
        if (Tests.Run(a))
            return;
#endif
        bool again = false;
        using (var open = new EventWaitHandle(false, EventResetMode.AutoReset, "SlovaWidget.open"))
        using (var mx = new Mutex(false, "SlovaWidget.single"))
        {
            bool mine;
            try
            {
                mine = mx.WaitOne(a.Contains("--updated") ? 10000 : 0);
            }
            catch (AbandonedMutexException)
            {
                mine = true;
            }
            if (!mine)
            {
                open.Set();
                return;
            } // уже запущен: просим его открыть окно
            Application.ThreadException += (o, t) => Oops(t.Exception);
            var app = new App();
            if (a.Contains("--open"))
                app.AskOpen();
            var w = ThreadPool.RegisterWaitForSingleObject(open, (o, t) => app.AskOpen(), null, -1, false);
            Application.Run(app);
            w.Unregister(null);
            again = app.Relaunch;
            mx.ReleaseMutex();
        }
        if (again)
            Process.Start(Updater.Exe, "--updated");
    }
}
