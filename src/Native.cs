using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int L,
            T,
            R,
            B;

        public Rectangle ToRect()
        {
            return Rectangle.FromLTRB(L, T, R, B);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PT
    {
        public int X,
            Y;

        public PT(int x, int y)
        {
            X = x;
            Y = y;
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct BLEND
    {
        public byte Op,
            Flags,
            Alpha,
            Format;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MONITORINFOEX
    {
        public int cb;
        public RECT mon,
            work;
        public int flags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dev;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DISPLAY_DEVICE
    {
        public int cb;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string name;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string desc;
        public int state;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string id;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string key;
    }

    public delegate bool MonProc(IntPtr mon, IntPtr dc, IntPtr rc, IntPtr data);

    [DllImport("user32.dll")]
    public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonProc p, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFOEX mi);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool EnumDisplayDevices(string dev, int i, ref DISPLAY_DEVICE dd, int flags);

    [DllImport("shcore.dll")]
    public static extern int GetDpiForMonitor(IntPtr m, int type, out int x, out int y);

    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr c);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr h, out RECT r);

    [DllImport("user32.dll")]
    public static extern IntPtr GetWindow(IntPtr h, int cmd);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr h);

    [DllImport("user32.dll")]
    public static extern bool IsZoomed(IntPtr h);

    [DllImport("user32.dll")]
    public static extern int GetSystemMetricsForDpi(int i, uint dpi);

    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(IntPtr h);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr h);

    [DllImport("user32.dll")]
    public static extern int GetWindowLong(IntPtr h, int i);

    [DllImport("user32.dll")]
    public static extern int SetWindowLong(IntPtr h, int i, int v);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr h, StringBuilder sb, int n);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr h, int cmd);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern uint GetClipboardSequenceNumber();

    [StructLayout(LayoutKind.Sequential)]
    public struct BLUR
    {
        public int flags,
            on;
        public IntPtr rgn;
        public int trans;
    }

    [DllImport("dwmapi.dll")]
    public static extern int DwmEnableBlurBehindWindow(IntPtr h, ref BLUR b);

    [DllImport("dwmapi.dll")]
    public static extern int DwmFlush();

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateRectRgn(int l, int t, int r, int b);

    [DllImport("user32.dll")]
    public static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr h);

    [DllImport("dwmapi.dll")]
    public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out PT p);

    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);

    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT v, int size);

    [DllImport("user32.dll")]
    public static extern IntPtr GetDC(IntPtr h);

    [DllImport("user32.dll")]
    public static extern int ReleaseDC(IntPtr h, IntPtr dc);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteObject(IntPtr o);

    [DllImport("user32.dll")]
    public static extern bool DestroyIcon(IntPtr h);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UpdateLayeredWindow(
        IntPtr h,
        IntPtr dst,
        ref PT pos,
        ref PT size,
        IntPtr src,
        ref PT srcPos,
        int key,
        ref BLEND b,
        int flags
    );

    public static string ClassOf(IntPtr h)
    {
        var sb = new StringBuilder(128);
        GetClassName(h, sb, 128);
        return sb.ToString();
    }

    public static bool Cloaked(IntPtr h)
    {
        try
        {
            int v;
            return DwmGetWindowAttribute(h, 14, out v, 4) == 0 && v != 0;
        }
        catch
        {
            return false;
        }
    }
}
