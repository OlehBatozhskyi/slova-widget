using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;

// Подсказка как капля: вытекает из слова на панели, отрывается и застывает стеклом. Обратно стекает в то же место.
class TipFx
{
    public readonly Layered Win;
    public Backdrop Back;
    public bool Closing;
    public Rectangle Word;
    float S = 1;
    bool light;
    readonly double[] x = new double[4],
        v = new double[4],
        to = new double[4];
    double ta,
        tv,
        age;
    Bitmap text,
        prev;
    double mixT = 1;
    Pulse pulse;
    readonly Stopwatch sw = new Stopwatch();

    public TipFx(Layered w)
    {
        Win = w;
    }

    // Прогрев при запуске: иначе первая анимация ждёт компиляции
    static TipFx()
    {
        System.Threading.ThreadPool.QueueUserWorkItem(o =>
        {
            try
            {
                var r = new Rectangle(0, 0, 240, 120);
                var b = new Backdrop(r, new Bitmap(240, 120, System.Drawing.Imaging.PixelFormat.Format32bppRgb));
                for (int i = 0; i < 6; i++)
                    using (var g = b.Glass(r, new RectangleF(20, 20, 200, 80), 24, i % 2 == 0, 1))
                    using (var f = Layered.Frame(g, g, g, 0, 0, 240, 0.5, 1)) { }
            }
            catch (Exception) { }
        });
    }

    public bool Shown
    {
        get { return Win.Shown_; }
    }

    public void Open(Rectangle card, Bitmap t, Rectangle word, bool lightTheme, float scale)
    {
        light = lightTheme;
        S = scale;
        Word = word;
        Closing = false;
        if (!Win.Shown_)
        {
            x[0] = word.Left;
            x[1] = word.Top;
            x[2] = word.Right;
            x[3] = word.Bottom;
            Array.Clear(v, 0, 4);
            ta = tv = age = 0;
            if (text != null)
                text.Dispose();
            text = t;
            mixT = 1;
        }
        else
        {
            if (prev != null)
                prev.Dispose();
            prev = text;
            text = t;
            mixT = 0;
        }
        to[0] = card.Left;
        to[1] = card.Top;
        to[2] = card.Right;
        to[3] = card.Bottom;
        Run();
    }

    public void Close()
    {
        if (!Win.Shown_ || Closing)
            return;
        Closing = true;
        Win.Tag = null;
        to[0] = Word.Left;
        to[1] = Word.Top;
        to[2] = Word.Right;
        to[3] = Word.Bottom;
        Run();
    }

    public void Kill()
    {
        if (pulse != null)
            pulse.Stop();
        Closing = false;
        Win.Tag = null;
        Win.Vanish();
    }

    // Новые цифры на той же капле: без повторного появления
    public bool Live(Bitmap t)
    {
        if (!Win.Shown_ || Closing || Math.Abs(to[2] - to[0] - t.Width) > 1 || Math.Abs(to[3] - to[1] - t.Height) > 1)
            return false;
        if (text != null)
            text.Dispose();
        text = t;
        if (pulse != null && pulse.Live)
            return true;
        Rectangle at;
        var b = Draw(out at);
        Win.Put(b, at.X, at.Y, 255);
        return true;
    }

    void Run()
    {
        if (pulse != null && pulse.Live)
            return;
        sw.Restart();
        if (!Tick())
            return;
        pulse = new Pulse(Win, Word, Tick);
    }

    bool Tick()
    {
        double dt = Math.Min(0.034, Math.Max(0.0005, sw.Elapsed.TotalSeconds));
        sw.Restart();
        bool busy = Step(dt);
        if (Closing && !busy)
        {
            Kill();
            return false;
        }
        Rectangle at;
        var b = Draw(out at);
        byte a = (byte)(255 * Alpha);
        Win.Put(b, at.X, at.Y, a);
        return busy;
    }

    double Alpha
    {
        get
        {
            double far = Math.Max(Math.Abs(x[1] - Word.Top), Math.Abs(x[3] - Word.Bottom));
            return Closing ? Math.Max(0, Math.Min(1, (far - 2 * S) / (16 * S))) : Math.Min(1, age / 0.07);
        }
    }

    // Верх тянется первым, низ отрывается чуть позже: отсюда ощущение жидкости. Назад всё идёт ровно, без отскока
    public bool Step(double dt)
    {
        age += dt;
        bool busy = false;
        for (int n = 0; n < 4; n++)
        {
            double h = dt / 4;
            for (int i = 0; i < 4; i++)
            {
                double k = Closing ? 430
                    : i == 1 ? 330
                    : i == 3 ? 210
                    : 260,
                    c = Closing ? 41.5
                    : i == 1 ? 25
                    : i == 3 ? 23
                    : 23.5;
                v[i] += (-k * (x[i] - to[i]) - c * v[i]) * h;
                x[i] += v[i] * h;
            }
            double tt =
                Closing ? 0
                : Math.Abs(x[1] - to[1]) < Math.Abs(to[1] - Word.Top) * 0.42 ? 1
                : 0;
            tv += ((Closing ? -1400 : -300) * (ta - tt) - (Closing ? 75 : 34) * tv) * h;
            ta += tv * h;
        }
        mixT = Math.Min(1, mixT + dt / 0.26);
        for (int i = 0; i < 4; i++)
            if (Math.Abs(x[i] - to[i]) > 0.35 || Math.Abs(v[i]) > 6)
                busy = true;
        if (!Closing && ta < 0.995 || mixT < 1)
            busy = true;
        if (Closing && Alpha <= 0.01)
            busy = false;
        return busy;
    }

    static void Text(Graphics g, Bitmap b, float cx, float top, float k, float a)
    {
        if (a <= 0.01f || b == null)
            return;
        using (var at = new System.Drawing.Imaging.ImageAttributes())
        {
            at.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = Math.Min(1, a) });
            float w = b.Width * k,
                h = b.Height * k;
            g.DrawImage(
                b,
                new[] { new PointF(cx - w / 2, top), new PointF(cx + w / 2, top), new PointF(cx - w / 2, top + h) },
                new RectangleF(0, 0, b.Width, b.Height),
                GraphicsUnit.Pixel,
                at
            );
        }
    }

    public Bitmap Draw(out Rectangle at)
    {
        int m = (int)(22 * S);
        bool rest = Math.Abs(v[0]) + Math.Abs(v[1]) + Math.Abs(v[2]) + Math.Abs(v[3]) < 24 && Math.Abs(x[1] - to[1]) < 0.5;
        double l = rest ? to[0] : x[0],
            t = rest ? to[1] : x[1],
            r = rest ? to[2] : x[2],
            bt = rest ? to[3] : x[3];
        if (bt - t < 8)
            bt = t + 8;
        if (r - l < 8)
            r = l + 8;
        at = Rectangle.FromLTRB(
            (int)Math.Floor(l) - m,
            (int)Math.Floor(t) - m,
            (int)Math.Ceiling(r) + m,
            (int)Math.Ceiling(bt) + m
        );
        float h = (float)(bt - t),
            open = (float)Math.Max(0, Math.Min(1, ta));
        var b = Back.Glass(
            at,
            new RectangleF((float)l - at.X, (float)t - at.Y, (float)(r - l), h),
            Math.Min(24 * S, h / 2),
            light,
            S
        );
        using (var g = Graphics.FromImage(b))
        {
            float cx = (float)((l + r) / 2 - at.X),
                top = (float)(t - at.Y);
            if (rest && open > 0.99f && mixT >= 1)
            {
                if (text != null)
                    g.DrawImageUnscaled(text, (int)Math.Round(cx - text.Width / 2f), (int)Math.Round(top));
            }
            else
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.SetClip(new RectangleF((float)l - at.X, top, (float)(r - l), h));
                float k = 0.9f + 0.1f * open;
                if (mixT < 1)
                    Text(g, prev, cx, top - (float)mixT * 10 * S, k, open * (1 - (float)mixT * 2.6f));
                float inn = mixT >= 1 ? 1 : Math.Max(0, ((float)mixT - 0.42f) / 0.58f);
                Text(g, text, cx, top + (1 - inn) * 8 * S, k, open * inn);
            }
        }
        return b;
    }
}
