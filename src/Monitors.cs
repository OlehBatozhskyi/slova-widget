using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

class Mon
{
    public string Id,
        Dev;
    public Rectangle R;
    public bool Primary;
    public float S;
    public IntPtr Bar;
    public Rectangle BarR;

    public static List<Mon> All()
    {
        var l = new List<Mon>();
        Native.EnumDisplayMonitors(
            IntPtr.Zero,
            IntPtr.Zero,
            (h, dc, rc, d) =>
            {
                var mi = new Native.MONITORINFOEX();
                mi.cb = Marshal.SizeOf(mi);
                if (!Native.GetMonitorInfo(h, ref mi))
                    return true;
                int dx = 96,
                    dy;
                try
                {
                    if (Native.GetDpiForMonitor(h, 0, out dx, out dy) != 0)
                        dx = 96;
                }
                catch
                {
                    dx = 96;
                }
                var dd = new Native.DISPLAY_DEVICE();
                dd.cb = Marshal.SizeOf(dd);
                string id = Native.EnumDisplayDevices(mi.dev, 0, ref dd, 1) && !string.IsNullOrEmpty(dd.id) ? dd.id : mi.dev;
                l.Add(
                    new Mon
                    {
                        Id = id.Replace("=", ""),
                        Dev = mi.dev,
                        R = mi.mon.ToRect(),
                        Primary = (mi.flags & 1) != 0,
                        S = dx / 96f,
                    }
                );
                return true;
            },
            IntPtr.Zero
        );
        foreach (var cls in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
        {
            IntPtr h = IntPtr.Zero;
            while ((h = Native.FindWindowEx(IntPtr.Zero, h, cls, null)) != IntPtr.Zero)
            {
                Native.RECT r;
                if (!Native.GetWindowRect(h, out r))
                    continue;
                var b = r.ToRect();
                var mid = new Point(b.X + b.Width / 2, b.Y + b.Height / 2);
                // Спрятанная панель уезжает за край, поэтому ищем монитор по середине и с запасом
                var m = l.FirstOrDefault(q =>
                    mid.X >= q.R.X
                    && mid.X < q.R.Right
                    && mid.Y >= q.R.Y - b.Height
                    && mid.Y < q.R.Bottom + b.Height
                    && q.Bar == IntPtr.Zero
                );
                if (m != null)
                {
                    m.Bar = h;
                    m.BarR = b;
                }
            }
        }
        return l;
    }

    // Масштаб экрана, на котором сейчас мышь: у 4K и QHD он обычно разный
    public static float ScaleAtCursor()
    {
        Native.PT p;
        Native.GetCursorPos(out p);
        var m = All().FirstOrDefault(q => q.R.Contains(p.X, p.Y));
        return m == null ? 1 : m.S;
    }

    // Есть ли над панелью окно на весь экран (игра, видео)
    public bool Covered()
    {
        if (Bar == IntPtr.Zero)
        {
            var f = Native.GetForegroundWindow();
            return f != IntPtr.Zero && Covers(f);
        }
        int n = 0;
        for (var h = Native.GetWindow(Bar, 3); h != IntPtr.Zero && n++ < 1000; h = Native.GetWindow(h, 3))
            if (Covers(h))
                return true;
        return false;
    }

    bool Covers(IntPtr h)
    {
        if (!Native.IsWindowVisible(h) || Native.IsIconic(h))
            return false;
        Native.RECT r;
        if (!Native.GetWindowRect(h, out r))
            return false;
        if (r.L > R.Left || r.T > R.Top || r.R < R.Right || r.B < R.Bottom)
            return false;
        if ((Native.GetWindowLong(h, -20) & (0x20 | 0x80 | 0x08000000)) != 0)
            return false; // оверлеи вроде NVIDIA
        var c = Native.ClassOf(h);
        if (c == "Progman" || c == "WorkerW" || c == "#32769")
            return false;
        return !Native.Cloaked(h);
    }
}

// Свободное место на панели: самый широкий промежуток правее кнопки «Пуск».
static class Gaps
{
    static readonly Dictionary<IntPtr, Rectangle[]> found = new Dictionary<IntPtr, Rectangle[]>();
    static volatile IntPtr[] want = new IntPtr[0];

    public static void Start()
    {
        var t = new Thread(() =>
        {
            while (true)
            {
                foreach (var h in want)
                {
                    Rectangle[] r;
                    try
                    {
                        r = Measure(h);
                    }
                    catch (Exception)
                    {
                        r = null;
                    }
                    lock (found)
                    {
                        if (r == null || r[1].IsEmpty)
                            found.Remove(h);
                        else
                            found[h] = r;
                    }
                }
                Thread.Sleep(2500);
            }
        });
        t.IsBackground = true;
        t.SetApartmentState(ApartmentState.MTA);
        t.Start();
    }

    public static void Watch(IntPtr[] hs)
    {
        want = hs;
    }

    static Rectangle[] Measure(IntPtr h)
    {
        Native.RECT nr;
        if (!Native.GetWindowRect(h, out nr))
            return null;
        var bar = nr.ToRect();
        var cr = new CacheRequest();
        cr.Add(AutomationElement.BoundingRectangleProperty);
        cr.Add(AutomationElement.AutomationIdProperty);
        AutomationElementCollection els;
        using (cr.Activate())
            els = AutomationElement
                .FromHandle(h)
                .FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
        var iv = new List<int[]>();
        int start = int.MinValue,
            left = 0;
        foreach (AutomationElement e in els)
        {
            var b = e.Cached.BoundingRectangle;
            if (b.IsEmpty || b.Width < 1 || b.Width > bar.Width / 2 || b.Bottom <= bar.Top || b.Top >= bar.Bottom)
                continue;
            iv.Add(new[] { (int)b.Left, (int)b.Right });
            if (e.Cached.AutomationId == "StartButton")
            {
                start = (int)b.Right;
                left = (int)b.Left;
            }
        }
        return new[] { start == int.MinValue ? Rectangle.Empty : PickLeft(bar, iv, left), Pick(bar, iv, start) };
    }

    public static Rectangle Pick(Rectangle bar, List<int[]> iv, int start)
    {
        if (start == int.MinValue || iv.Count < 2)
            return Rectangle.Empty;
        int cur = start,
            bl = 0,
            bw = 0;
        foreach (var i in iv.OrderBy(q => q[0]))
        {
            if (i[0] > cur && i[0] - cur > bw)
            {
                bl = cur;
                bw = i[0] - cur;
            }
            cur = Math.Max(cur, i[1]);
        }
        if (bar.Right - cur > bw)
        {
            bl = cur;
            bw = bar.Right - cur;
        }
        return new Rectangle(bl, bar.Top, bw, bar.Height);
    }

    // То же слева от «Пуска»: между погодой и кнопкой
    public static Rectangle PickLeft(Rectangle bar, List<int[]> iv, int startLeft)
    {
        int cur = bar.X,
            bl = 0,
            bw = 0;
        foreach (var i in iv.Where(q => q[1] <= startLeft).Concat(new[] { new[] { startLeft, startLeft } }).OrderBy(q => q[0]))
        {
            if (i[0] - cur > bw)
            {
                bl = cur;
                bw = i[0] - cur;
            }
            cur = Math.Max(cur, i[1]);
        }
        return bw == 0 ? Rectangle.Empty : new Rectangle(bl, bar.Top, bw, bar.Height);
    }

    public static Rectangle For(Mon m, bool leftSide)
    {
        Rectangle[] f;
        lock (found)
            found.TryGetValue(m.Bar, out f);
        if (f != null)
            return f[leftSide ? 0 : 1];
        return leftSide
            ? new Rectangle(m.BarR.X + (int)(190 * m.S), m.BarR.Y, (int)(m.BarR.Width * 0.18), m.BarR.Height)
            : Guess(m);
    }

    static Rectangle Guess(Mon m)
    {
        // Запасной вариант, если панель не отдала расположение кнопок
        int right = m.BarR.Right - (int)(160 * m.S);
        var tray = Native.FindWindowEx(m.Bar, IntPtr.Zero, "TrayNotifyWnd", null);
        Native.RECT t;
        if (tray != IntPtr.Zero && Native.GetWindowRect(tray, out t) && t.R > t.L && t.L > m.BarR.X + m.BarR.Width / 2)
            right = Math.Min(right, t.L);
        int w = (int)Math.Min(560 * m.S, m.BarR.Width * 0.25);
        return new Rectangle(right - w, m.BarR.Y, w, m.BarR.Height);
    }
}
