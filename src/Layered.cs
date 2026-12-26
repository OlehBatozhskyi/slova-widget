using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Окно с прозрачностью по пикселям, которое не забирает фокус.
class Layered : Form
{
    public Action<MouseEventArgs> Clicked;
    public Action<int> Wheel;
    public Action<int, bool> Dragged;
    int downX = int.MinValue;
    bool moved;
    Bitmap bmp;
    public Rectangle Box;
    public bool Shown_;

    public Layered()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Text = "SlovaWidget";
    }

    protected override bool ShowWithoutActivation
    {
        get { return true; }
    }
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.Style = unchecked((int)0x80000000);
            p.ExStyle = 0x80000 | 0x80 | 0x08000000 | 0x8;
            return p;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21)
        {
            m.Result = (IntPtr)3;
            return;
        }
        if (m.Msg == 0x20A)
        {
            if (Wheel != null)
                Wheel((short)((long)m.WParam >> 16));
            return;
        }
        base.WndProc(ref m);
    }

    static int CurX()
    {
        Native.PT p;
        Native.GetCursorPos(out p);
        return p.X;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            downX = CurX();
            moved = false;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || downX == int.MinValue || Dragged == null)
            return;
        int d = CurX() - downX;
        if (!moved && Math.Abs(d) < 8)
            return;
        moved = true;
        Dragged(d, false);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            bool m = moved;
            int d = CurX() - downX;
            downX = int.MinValue;
            moved = false;
            if (m)
            {
                Dragged(d, true);
                return;
            }
        }
        if (Clicked != null)
            Clicked(e);
    }

    public void Put(Bitmap b, int x, int y, byte alpha)
    {
        if (bmp != null && bmp != b)
            bmp.Dispose();
        bmp = b;
        Box = new Rectangle(x, y, b.Width, b.Height);
#if TEST
        if (Tests.Draw)
            return;
#endif
        Push(alpha);
        if (!Shown_)
        {
            Native.ShowWindow(Handle, 8);
            Shown_ = true;
            Raise();
        }
    }

    public void Push(byte alpha)
    {
        if (bmp != null)
            PushAt(bmp, Box, alpha);
    }

    Bitmap fore;
    Pulse roll;
    Action rollEnd;

    void EndRoll()
    {
        if (roll == null)
            return;
        roll.Stop();
        roll = null;
        rollEnd();
    }

    static void Blend(Graphics g, Bitmap b, float x, float y, float a)
    {
        if (a <= 0.01f)
            return;
        using (var at = new System.Drawing.Imaging.ImageAttributes())
        {
            at.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = Math.Min(1, a) });
            g.DrawImage(
                b,
                new[] { new PointF(x, y), new PointF(x + b.Width, y), new PointF(x, y + b.Height) },
                new RectangleF(0, 0, b.Width, b.Height),
                GraphicsUnit.Pixel,
                at
            );
        }
    }

    // Кадр прокрутки: старое слово уезжает, новое въезжает, подсветка под ними стоит на месте
    public static Bitmap Frame(Bitmap back, Bitmap was, Bitmap now, int wasX, int nowX, int w, double t, int dir)
    {
        var f = new Bitmap(w, now.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        int H = now.Height;
        double e = 1 - Math.Pow(1 - t, 3),
            inn = e + 0.07 * Math.Sin(Math.PI * t) * t;
        using (var g = Graphics.FromImage(f))
        {
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.Clear(Color.FromArgb(1, 0, 0, 0));
            if (back != null)
                g.DrawImageUnscaled(back, nowX, 0);
            Blend(g, was, wasX, (float)(-dir * e * H * 0.8), (float)(1 - 1.7 * t));
            Blend(g, now, nowX, (float)(dir * (1 - inn) * H * 0.8), (float)((t - 0.12) * 1.7));
        }
        return f;
    }

    public void Roll(Bitmap back, Bitmap text, int x, int y, byte alpha, int dir)
    {
        EndRoll();
        var all = new Bitmap(text.Width, text.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(all))
        {
            g.DrawImageUnscaled(back, 0, 0);
            g.DrawImageUnscaled(text, 0, 0);
        }
        var was = fore;
        var from = Box;
        fore = text;
        if (!Shown_ || dir == 0 || was == null || was.Height != text.Height)
        {
            if (was != null)
                was.Dispose();
            back.Dispose();
            Put(all, x, y, alpha);
            return;
        }
        if (bmp != null)
            bmp.Dispose();
        bmp = all;
        Box = new Rectangle(x, y, all.Width, all.Height);
        var area = Rectangle.Union(from, Box);
        var to = Box;
        var sw = Stopwatch.StartNew();
        Action<double> step = t =>
        {
            using (var f = Frame(back, was, text, from.X - area.X, to.X - area.X, area.Width, t, dir))
                PushAt(f, new Rectangle(area.X, y, area.Width, to.Height), 255);
        };
        step(0);
        rollEnd = () =>
        {
            was.Dispose();
            back.Dispose();
        };
        sw.Restart();
        roll = new Pulse(
            this,
            area,
            () =>
            {
                double t = sw.Elapsed.TotalMilliseconds / 380;
                if (t < 1 && Shown_)
                {
                    step(t);
                    return true;
                }
                EndRoll();
                if (Shown_)
                    Push(255);
                return false;
            }
        );
    }

    void PushAt(Bitmap bmp, Rectangle Box, byte alpha)
    {
        IntPtr sdc = Native.GetDC(IntPtr.Zero),
            mdc = Native.CreateCompatibleDC(sdc),
            hb = bmp.GetHbitmap(Color.FromArgb(0)),
            old = Native.SelectObject(mdc, hb);
        var pos = new Native.PT(Box.X, Box.Y);
        var size = new Native.PT(Box.Width, Box.Height);
        var zero = new Native.PT(0, 0);
        var bl = new Native.BLEND { Alpha = alpha, Format = 1 };
        Native.UpdateLayeredWindow(Handle, sdc, ref pos, ref size, mdc, ref zero, 0, ref bl, 2);
        Native.SelectObject(mdc, old);
        Native.DeleteObject(hb);
        Native.DeleteDC(mdc);
        Native.ReleaseDC(IntPtr.Zero, sdc);
    }

    public void Raise()
    {
        Native.SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x200);
    }

    // Сквозь подсказку можно щёлкать: мышь её не замечает
    public void Ghost()
    {
        Native.SetWindowLong(Handle, -20, Native.GetWindowLong(Handle, -20) | 0x20);
    }

    public void Vanish()
    {
        EndRoll();
        if (Shown_)
        {
            Native.ShowWindow(Handle, 0);
            Shown_ = false;
        }
    }
}
