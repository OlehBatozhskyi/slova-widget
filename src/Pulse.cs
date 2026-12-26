using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Такт монитора: кадр анимации на каждое обновление того экрана, где она идёт (таймеры Windows дают не больше 64 в секунду)
class Pulse
{
    [StructLayout(LayoutKind.Sequential)]
    struct OPEN
    {
        public IntPtr dc;
        public uint adapter,
            luidLow;
        public int luidHigh;
        public uint source;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct WAIT
    {
        public uint adapter,
            device,
            source;
    }

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr CreateDC(string driver, string dev, string port, IntPtr mode);

    [DllImport("gdi32.dll")]
    static extern int D3DKMTOpenAdapterFromHdc(ref OPEN o);

    [DllImport("gdi32.dll")]
    static extern int D3DKMTWaitForVerticalBlankEvent(ref WAIT w);

    [DllImport("gdi32.dll")]
    static extern int D3DKMTCloseAdapter(ref uint a);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplaySettings(string dev, int mode, byte[] dm);

    [DllImport("winmm.dll")]
    static extern int timeBeginPeriod(int ms);

    [DllImport("winmm.dll")]
    static extern int timeEndPeriod(int ms);

    public static double Fps,
        Cards;
    static int running;
    public static int Running
    {
        get { return running; }
    }
    public static readonly bool Trace = Environment.GetEnvironmentVariable("SLOVA_FPS") != null;

    public static int Hz(string dev)
    {
        try
        {
            var b = new byte[220];
            b[68] = 220;
            return EnumDisplaySettings(dev, -1, b) ? BitConverter.ToInt32(b, 184) : 0;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    volatile bool live = true;
    int pending;
    readonly Control ui;
    readonly Func<bool> tick;
    readonly string dev;
    readonly List<double> gaps = new List<double>();
    double work;
    readonly Stopwatch sw = Stopwatch.StartNew();
    double last = -1;
    string how = "";
    public bool Live
    {
        get { return live; }
    }

    public Pulse(Control c, Rectangle at, Func<bool> f)
    {
        ui = c;
        tick = f;
        System.Threading.Interlocked.Increment(ref running);
        dev = Screen.FromRectangle(at).DeviceName;
        var h = c.Handle;
        new System.Threading.Thread(Loop) { IsBackground = true, Priority = System.Threading.ThreadPriority.AboveNormal }.Start();
    }

    public void Stop()
    {
        live = false;
    }

    void Loop()
    {
        var o = new OPEN();
        bool open = false;
        int hz = Hz(dev);
        if (hz < 30)
            hz = 60;
        try
        {
            timeBeginPeriod(1);
        }
        catch (Exception) { }
        try
        {
            o.dc = CreateDC(dev, dev, null, IntPtr.Zero);
            open = o.dc != IntPtr.Zero && D3DKMTOpenAdapterFromHdc(ref o) == 0;
        }
        catch (Exception) { }
        how = open ? "vblank" : "sleep";
        var t = Stopwatch.StartNew();
        double due = 0;
        int quick = 0;
        while (live)
        {
            double was = t.Elapsed.TotalMilliseconds;
            if (open)
            {
                var w = new WAIT { adapter = o.adapter, source = o.source };
                if (D3DKMTWaitForVerticalBlankEvent(ref w) != 0)
                    open = false;
                else
                {
                    quick = t.Elapsed.TotalMilliseconds - was < 0.3 ? quick + 1 : 0;
                    if (quick > 4)
                        open = false;
                }
                if (!open)
                    how = "sleep";
            }
            if (!open)
            {
                due = Math.Max(due + 1000.0 / hz, was);
                while (live && t.Elapsed.TotalMilliseconds < due)
                    System.Threading.Thread.Sleep(1);
            }
            // Не успели нарисовать прошлый кадр: этот пропускаем, очередь не копим
            if (!live || System.Threading.Interlocked.Exchange(ref pending, 1) == 1)
                continue;
            try
            {
                ui.BeginInvoke((Action)Beat);
            }
            catch (InvalidOperationException)
            {
                live = false;
            }
        }
        try
        {
            if (o.adapter != 0)
                D3DKMTCloseAdapter(ref o.adapter);
            if (o.dc != IntPtr.Zero)
                Native.DeleteDC(o.dc);
        }
        catch (Exception) { }
        try
        {
            timeEndPeriod(1);
        }
        catch (Exception) { }
        System.Threading.Interlocked.Decrement(ref running);
    }

    void Beat()
    {
        System.Threading.Interlocked.Exchange(ref pending, 0);
        if (!live)
            return;
        double n = sw.Elapsed.TotalMilliseconds;
        if (last >= 0)
            gaps.Add(n - last);
        last = n;
        bool more;
        try
        {
            more = tick();
        }
        catch
        {
            live = false;
            throw;
        }
        work += sw.Elapsed.TotalMilliseconds - n;
        if (more)
            return;
        live = false;
        if (gaps.Count < 5)
            return;
        double sum = gaps.Sum();
        Fps = gaps.Count * 1000 / sum;
        if (Trace)
            try
            {
                File.AppendAllText(
                    Path.Combine(Store.Dir, "fps.log"),
                    string.Format(
                        System.Globalization.CultureInfo.InvariantCulture,
                        "{0} {1} Hz: {2:0} fps, longest {3:0.0} ms, drawing {4:0.00} ms\r\n",
                        how,
                        Hz(dev),
                        Fps,
                        gaps.Max(),
                        work / (gaps.Count + 1)
                    )
                );
            }
            catch (IOException) { }
    }
}
