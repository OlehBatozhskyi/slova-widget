using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;

struct Seg
{
    public string T;
    public Color C;
    public bool B;

    public Seg(string t, Color c, bool b)
    {
        T = t;
        C = c;
        B = b;
    }
}

static class Paint_
{
    static readonly StringFormat SF = new StringFormat(StringFormat.GenericTypographic)
    {
        FormatFlags = StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap,
    };
    static readonly Bitmap probe = new Bitmap(1, 1);
    static readonly Graphics PG = Graphics.FromImage(probe);
    static readonly string Reg = Have("Segoe UI Variable Text", "Segoe UI"),
        Semi = Have("Segoe UI Variable Text Semibold", "Segoe UI Semibold");

    static string Have(string a, string b)
    {
        try
        {
            using (new FontFamily(a))
                return a;
        }
        catch (ArgumentException)
        {
            return b;
        }
    }

    static Font F(float px, bool b)
    {
        return new Font(b ? Semi : Reg, px, FontStyle.Regular, GraphicsUnit.Pixel);
    }

    public static float Width(string s, float px, bool b)
    {
        using (var f = F(px, b))
            return PG.MeasureString(s, f, 100000, SF).Width;
    }

    public static float Width(List<Seg> l, float px)
    {
        return l.Sum(s => Width(s.T, px, s.B));
    }

    public static void Draw(Graphics g, List<Seg> l, float x, float y, float px)
    {
        foreach (var s in l)
            using (var f = F(px, s.B))
            using (var br = new SolidBrush(s.C))
            {
                g.DrawString(s.T, f, br, x, y, SF);
                x += Width(s.T, px, s.B);
            }
    }

    public static List<Seg> Fit(List<Seg> l, float px, float max)
    {
        if (Width(l, px) <= max)
            return l;
        var o = new List<Seg>();
        float used = 0;
        foreach (var s in l)
        {
            float w = Width(s.T, px, s.B);
            if (used + w + Width("…", px, s.B) <= max)
            {
                o.Add(s);
                used += w;
                continue;
            }
            var t = s.T;
            while (t.Length > 0 && used + Width(t + "…", px, s.B) > max)
                t = t.Substring(0, t.Length - 1);
            o.Add(new Seg(t.TrimEnd() + "…", s.C, s.B));
            break;
        }
        return o;
    }

    public static List<string> Wrap(string s, float px, bool b, float max)
    {
        var r = new List<string>();
        var cur = "";
        foreach (var w in s.Split(' '))
        {
            var t = cur == "" ? w : cur + " " + w;
            if (cur != "" && Width(t, px, b) > max)
            {
                r.Add(cur);
                cur = w;
            }
            else
                cur = t;
        }
        if (cur != "")
            r.Add(cur);
        return r;
    }

    public static Graphics On(Bitmap b)
    {
        var g = Graphics.FromImage(b);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        return g;
    }

    public static GraphicsPath Round(RectangleF r, float d)
    {
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
