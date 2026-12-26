using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

// Датчики на панели задач
partial class App
{
    // ---- датчики на панели: по другую сторону от слова, у каждого экрана свой набор ----
    static string Sens(Mon m)
    {
        return Store.Get("sens:" + m.Id, Store.Get("sens:*", ""));
    }

    bool SenLayout(View v)
    {
        var m = v.M;
        var set = Sens(m);
        bool own = m.Bar == IntPtr.Zero,
            gone = set == "" || v.Drag || m.Covered();
        Rectangle gap = Rectangle.Empty;
        float S = m.S;
        int right = 0;
        if (!gone && own)
            gap = new Rectangle(
                m.R.X + (int)(16 * S),
                m.R.Bottom - (int)(56 * S),
                (int)Math.Min(560 * S, m.R.Width * 0.4),
                (int)(48 * S)
            );
        else if (!gone)
        {
            if (Rectangle.Intersect(m.BarR, m.R).Height < m.BarR.Height / 2)
                gone = true;
            string pos = Store.Get("pos:" + m.Id, "R");
            bool wordLeft = v.Bar.Shown_ && v.Bar.Box.X + v.Bar.Box.Width / 2 < Gaps.For(m, false).X;
            gap = Gaps.For(m, !wordLeft);
            if (gap.Width < 110 * S)
            {
                gap = Gaps.For(m, wordLeft);
                if (v.Bar.Shown_)
                    right = v.Bar.Box.X;
            } // «Пуск» у края: встаём рядом со словом
        }
        if (gone)
        {
            if (v.Sen.Shown_)
                v.Sen.Vanish();
            v.SenSig = "";
            v.SenHover = false;
            v.SenFx.Kill();
            return false;
        }
        var sig = gap + "|" + right + "|" + light + "|" + S + "|" + set + "|" + Hw.Stamp + "|" + v.SenHover;
        if (sig == v.SenSig)
            return true;
        if (!v.SenSig.Contains("|" + set + "|"))
            v.SenW = 0;
        v.SenSig = sig;
        SenRender(v, gap, right, set, own);
        return true;
    }

    static string N(double? x, string u)
    {
        return x == null ? "–" + u : Math.Round(x.Value) + u;
    }

    List<Block> SenBlocks(string set, float S, bool names)
    {
        var on = set.Split(',');
        var d = Hw.Now;
        var l = new List<Block>();
        float big = 14.5f * S,
            small = 12 * S;
        Color hot = light ? Color.FromArgb(255, 176, 62, 0) : Color.FromArgb(255, 255, 178, 92);
        Func<double, string> gb = x => x.ToString("0.0", CultureInfo.GetCultureInfo("ru")) + " ГБ";
        Action<string, string, string, string, double> dev = (key, kt, kl, name, lim) =>
        {
            var a = new List<Seg>();
            var t = Hw.Num(d, key, "temp");
            if (on.Contains(kt) && (t != null || !on.Contains(kl) && !(key == "gpu" && on.Contains("vr"))))
                a.Add(new Seg(N(t, "°"), t >= lim ? hot : C1, true));
            if (on.Contains(kl))
                a.Add(new Seg((a.Count > 0 ? "  " : "") + N(Hw.Num(d, key, "load"), " %"), C1, true));
            if (key == "gpu" && on.Contains("vr"))
            {
                var m = Hw.Num(d, key, "mem");
                a.Add(new Seg((a.Count > 0 ? "  " : "") + (m == null ? "– ГБ" : gb(m.Value)), C1, true));
            }
            if (a.Count == 0)
                return;
            var b = new Block
            {
                PA = big,
                PB = small,
                A = a,
            };
            b.W = Paint_.Width(a, big);
            if (names)
            {
                b.B = new List<Seg> { new Seg(name, C2, false) };
                b.W = Math.Max(b.W, Paint_.Width(b.B, small));
            }
            l.Add(b);
        };
        dev("cpu", "ct", "cl", "ЦП", 90);
        dev("gpu", "gt", "gl", "ГПУ", 85);
        if (on.Contains("rm"))
        {
            var u = Hw.Num(d, "ram", "used");
            var b = new Block
            {
                PA = big,
                PB = small,
                A = new List<Seg> { new Seg(u == null ? "– ГБ" : gb(u.Value), C1, true) },
            };
            b.W = Paint_.Width(b.A, big);
            if (names)
            {
                b.B = new List<Seg> { new Seg("ОЗУ", C2, false) };
                b.W = Math.Max(b.W, Paint_.Width(b.B, small));
            }
            l.Add(b);
        }
        return l;
    }

    void SenRender(View v, Rectangle gap, int right, string set, bool own)
    {
        float S = v.M.S,
            pad = 12 * S,
            sep = 12 * S;
        var bl = SenBlocks(set, S, true);
        int max = (right > 0 ? right - gap.X - (int)(8 * S) : gap.Width) - (int)(8 * S);
        Func<int> width = () => (int)Math.Ceiling(bl.Sum(k => k.W) + (bl.Count - 1) * (2 * sep + S) + 2 * pad);
        int W = width();
        while (W > max && bl.Count > 1)
        {
            bl.RemoveAt(bl.Count - 1);
            W = width();
        }
        if (W > max || bl.Count == 0)
        {
            if (v.Sen.Shown_)
                v.Sen.Vanish();
            return;
        }
        W = v.SenW = Math.Min(max, Math.Max(W, v.SenW));
        int H = gap.Height; // ширина не дёргается, когда меняются цифры
        var bmp = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Paint_.On(bmp))
        {
            if (!own)
                g.Clear(Color.FromArgb(1, 0, 0, 0));
            float m = own ? 0.5f : 4 * S;
            if (own || v.SenHover)
                using (
                    var p = Paint_.Round(
                        new RectangleF(0.5f, m, W - 2, H - 2 * m - 1),
                        own ? 16 * S : Math.Min(22 * S, H - 2 * m - 2)
                    )
                )
                using (
                    var br = new SolidBrush(
                        own ? (light ? Color.FromArgb(240, 243, 243, 243) : Color.FromArgb(240, 32, 32, 32))
                        : light ? Color.FromArgb(150, 255, 255, 255)
                        : Color.FromArgb(18, 255, 255, 255)
                    )
                )
                using (var pen = new Pen(Text(light ? 18 : 20)))
                {
                    g.FillPath(br, p);
                    g.DrawPath(pen, p);
                }
            float x0 = pad;
            for (int i = 0; i < bl.Count; i++)
            {
                var k = bl[i];
                if (i > 0)
                {
                    float hh = 28 * S;
                    using (var br = new SolidBrush(Rule))
                        g.FillRectangle(br, (int)(x0 + sep), (int)((H - hh) / 2), Math.Max(1, (int)Math.Round(S)), (int)hh);
                    x0 += 2 * sep + S;
                }
                float la = k.PA * 1.36f,
                    lb = k.PB * 1.34f,
                    y = (H - la - lb) / 2;
                Paint_.Draw(g, k.A, x0, y, k.PA);
                if (k.B != null)
                    Paint_.Draw(g, k.B, x0, y + la, k.PB);
                x0 += k.W;
            }
        }
        int x = own || right > 0 ? gap.X + (int)(4 * S) : gap.X + (gap.Width - W) / 2 + Nudge(v, S);
        x = Math.Max(gap.X, Math.Min(gap.Right - W, x));
        if (v.Sen.Shown_ && v.Sen.Box.Width == W && Math.Abs(v.Sen.Box.X - x) < 24 * S && right == 0 && v.SenOff == v.Off)
            x = Math.Max(gap.X, Math.Min(gap.Right - W, v.Sen.Box.X));
        v.SenOff = v.Off;
        v.Sen.Put(bmp, x, gap.Y, 255);
    }

    async void OpenHw(View v)
    {
        if (GlassOpen)
        {
            glass.Shut();
            return;
        }
        v.Fx.Kill();
        v.SenFx.Kill();
        v.SenTicks = -30;
        hoverTicks = -30;
        glassUsed = DateTime.UtcNow;
        Hw.Want(true, true);
        if (study != null)
        {
            study.Quick = true;
            study.Close();
            await System.Threading.Tasks.Task.Delay(350);
        }
        MakeGlass();
        Hw.Want(true, true);
        hwSent = Hw.Stamp;
        glass.Pop(v.M, v.Sen.Box, card, "", Hw.Now ?? new Dictionary<string, object>());
    }

    int hwSent;

    // При наведении: графики за две минуты, раз в секунду обновляются
    void ShowCharts(View v)
    {
        var d = Hw.Now;
        if (d == null)
            return;
        bool bar = light;
        light = Light;
        float S = v.M.S;
        try
        {
            var sig = Hw.Stamp + "|" + light + Sens(v.M);
            if ((string)v.SenTip.Tag == sig)
                return;
            var t = Charts.Card(d, Sens(v.M), S, light);
            if (t == null)
                return;
            v.SenTip.Tag = sig;
            int sh = (int)(22 * S),
                W = t.Width + 2 * sh,
                H = t.Height + 2 * sh;
            var bx = v.Sen.Box;
            if (v.SenTip.Shown_ && !v.SenFx.Closing && v.SenFx.Live(t))
                return;
            int x = Math.Max(v.M.R.X, Math.Min(bx.X + bx.Width / 2 - W / 2, v.M.R.Right - W)),
                y = bx.Y - H + (int)(12 * S);
            if (y < v.M.R.Y)
                y = bx.Bottom;
            if (!v.SenTip.Shown_)
            {
                int aw = Math.Max(W, (int)(700 * S)),
                    ah = Math.Max(H, (int)(340 * S));
                v.SenFx.Back = new Backdrop(
                    Rectangle.Intersect(Rectangle.Union(new Rectangle(x + W / 2 - aw / 2, y + H - ah, aw, ah), bx), v.M.R)
                );
            }
            v.SenFx.Open(new Rectangle(x + sh, y + sh, t.Width, t.Height), t, Rectangle.Inflate(bx, 0, -(int)(3 * S)), light, S);
        }
        finally
        {
            light = bar;
        }
    }
}
