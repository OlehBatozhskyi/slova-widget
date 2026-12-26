using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

// Карточка с графиками над датчиками: у каждого свой, нагрузка с заливкой, температура второй линией
static class Charts
{
    public static Bitmap Card(Dictionary<string, object> d, string set, float S, bool light)
    {
        var on = set.Split(',');
        var l = new List<string[]>();
        if (on.Contains("ct") || on.Contains("cl"))
            l.Add(new[] { "cpu", "ЦП" });
        if ((on.Contains("gt") || on.Contains("gl") || on.Contains("vr")) && d.ContainsKey("gpu"))
            l.Add(new[] { "gpu", "ГПУ" });
        if (on.Contains("rm"))
            l.Add(new[] { "ram", "ОЗУ" });
        if (l.Count == 0)
            return null;
        Color c1 = light ? Color.FromArgb(235, 0, 0, 0) : Color.FromArgb(245, 255, 255, 255),
            c2 = light ? Color.FromArgb(165, 0, 0, 0) : Color.FromArgb(185, 255, 255, 255),
            hot = light ? Color.FromArgb(184, 90, 0) : Color.FromArgb(255, 178, 92);
        float pad = 22 * S,
            w = (l.Count == 1 ? 260 : 190) * S,
            gap = 26 * S,
            ch = 62 * S,
            head = 28 * S,
            foot = 26 * S;
        bool warm = l.Any(q => Hw.Num(d, q[0], "temp") != null);
        var b = new Bitmap(
            (int)(2 * pad + l.Count * w + (l.Count - 1) * gap),
            (int)(2 * pad * 0.82f + head + ch + foot),
            System.Drawing.Imaging.PixelFormat.Format32bppArgb
        );
        using (var g = Paint_.On(b))
        {
            float x = pad,
                y = pad * 0.82f;
            foreach (var q in l)
            {
                var t = Hw.Num(d, q[0], "temp");
                var ld = Hw.Num(d, q[0], "load");
                Paint_.Draw(g, new List<Seg> { new Seg(q[1], c1, true) }, x, y, 15 * S);
                var v = new List<Seg>();
                if (t != null)
                    v.Add(new Seg(Math.Round(t.Value) + "°  ", hot, true));
                v.Add(new Seg((ld == null ? "–" : Math.Round(ld.Value).ToString()) + " %", c1, true));
                Paint_.Draw(g, v, x + w - Paint_.Width(v, 15 * S), y, 15 * S);
                float y0 = y + head,
                    y1 = y0 + ch;
                object o;
                var h = ((Dictionary<string, object>)d[q[0]]).TryGetValue("hist", out o)
                    ? ((object[])o).Select(p => ((object[])p).Select(z => Convert.ToDouble(z)).ToArray()).ToList()
                    : new List<double[]>();
                using (var pen = new Pen(Color.FromArgb(light ? 30 : 44, light ? Color.Black : Color.White), Math.Max(1, S)))
                {
                    g.DrawLine(pen, x, y1, x + w, y1);
                    g.DrawLine(pen, x, y0 + ch / 2, x + w, y0 + ch / 2);
                }
                Func<double[], int, PointF> pt = (p, i) =>
                    new PointF(x + w * (float)(1 - Math.Min(120, p[0]) / 120), y1 - ch * (float)(Math.Min(100, p[i]) / 100));
                if (h.Count > 1)
                {
                    var a = h.Select(p => pt(p, 1)).ToList();
                    var area = a.Concat(new[] { new PointF(a.Last().X, y1), new PointF(a[0].X, y1) }).ToArray();
                    using (var br = new SolidBrush(Color.FromArgb(light ? 28 : 40, light ? Color.Black : Color.White)))
                        g.FillPolygon(br, area);
                    using (var pen = new Pen(c1, 1.6f * S) { LineJoin = LineJoin.Round })
                        g.DrawLines(pen, a.ToArray());
                    var m = h.Where(p => p[2] > 0).Select(p => pt(p, 2)).ToArray();
                    if (m.Length > 1)
                        using (var pen = new Pen(hot, 1.6f * S) { LineJoin = LineJoin.Round })
                            g.DrawLines(pen, m);
                }
                x += w + gap;
            }
            float fy = y + head + ch + 9 * S;
            var f = new List<Seg>();
            if (warm)
            {
                f.Add(new Seg("температура", hot, false));
                f.Add(new Seg("  и нагрузка", c2, false));
            }
            else
                f.Add(new Seg("Нагрузка", c2, false));
            f.Add(new Seg(" за 2 минуты", c2, false));
            Paint_.Draw(g, f, pad, fy, 12.5f * S);
            var k = new List<Seg> { new Seg("клик: подробнее", c2, false) };
            float kw = Paint_.Width(k, 12.5f * S);
            if (l.Count > 1)
                Paint_.Draw(g, k, b.Width - pad - kw, fy, 12.5f * S);
        }
        return b;
    }
}
