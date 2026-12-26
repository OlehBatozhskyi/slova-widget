using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

// Ярлык на рабочем столе: открывает большое окно
static class Shortcut
{
    public static bool Make()
    {
        try
        {
            var dir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string tmp = Path.Combine(dir, "Slova.lnk"),
                end = Path.Combine(dir, "Слова.lnk");
            var t = Type.GetTypeFromProgID("WScript.Shell");
            var sh = Activator.CreateInstance(t);
            var l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { tmp });
            Action<string, object> set = (n, v) => l.GetType().InvokeMember(n, BindingFlags.SetProperty, null, l, new[] { v });
            set("TargetPath", Updater.Exe);
            set("Arguments", "--open");
            set("WorkingDirectory", Path.GetDirectoryName(Updater.Exe));
            set("IconLocation", Updater.Exe + ",0");
            set("Description", "Slova");
            l.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
            if (File.Exists(end))
                File.Delete(end);
            File.Move(tmp, end);
            SHChangeNotify(0x8000000, 0, IntPtr.Zero, IntPtr.Zero);
            return true; // имя кириллицей ставим отдельно: сам WScript её портит
        }
        catch (Exception)
        {
            return false;
        }
    }

    [DllImport("shell32.dll")]
    static extern void SHChangeNotify(int e, int f, IntPtr a, IntPtr b);
}
