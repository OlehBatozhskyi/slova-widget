using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

// Рисунок слова на панели
partial class App
{
    class Block
    {
        public List<Seg> A,
            B;
        public float PA,
            PB,
            W;
    }

    static Block Blk(string a, Color ca, float pa, bool bold, string b, Color cb, float pb, float cap)
    {
        var k = new Block
        {
            PA = pa,
            PB = pb,
            A = new List<Seg> { new Seg(a, ca, bold) },
        };
        k.W = Paint_.Width(k.A, pa);
        if (!string.IsNullOrEmpty(b))
        {
            k.B = Paint_.Fit(new List<Seg> { new Seg(b, cb, false) }, pb, Math.Max(k.W, cap));
            k.W = Math.Max(k.W, Paint_.Width(k.B, pb));
        }
        return k;
    }

    // Виды: words = слова в ряд, two = слово и строка под ним, full = под каждым словом свой пример
    float exCap = 300;

    List<Block> Compose(string style, string de, string en, string ru, float S)
    {
        float big = 14.5f * S,
            small = 12 * S;
        var l = new List<Block>();
        bool ex = style != "words" && Store.On("example", true);
        if (style == "two" && de != "" && en != "")
        {
            bool g = ex && exD != "";
            l.Add(Blk(de, C1, big, true, g ? exD : ru, C2, small, exCap * S));
            l.Add(Blk(en, C1, big, true, g ? ru : "", C2, small, 230 * S));
            return l;
        }
        if (de != "")
            l.Add(Blk(de, C1, big, true, ex ? exD : "", C2, small, 230 * S));
        if (en != "")
            l.Add(Blk(en, C1, big, true, ex ? exE : "", C2, small, 230 * S));
        if (ru != "")
            l.Add(Blk(ru, C2, 14 * S, false, "", C2, small, 0));
        return l;
    }

    void Render(View v, Rectangle gap, bool own)
    {
        float S = v.M.S,
            pad = 12 * S,
            sep = 12 * S,
            max = gap.Width - 2 * pad - 8 * S;
        string lang = Store.Get("lang", "both"),
            de = lang == "en" ? "" : card.De,
            en = lang == "de" ? "" : card.En,
            ru = Store.Get("mode", "now") == "hover" ? "" : card.Ru;
        if (de == "" && en == "")
        {
            de = card.De;
            en = card.En;
        }
        List<Block> bl = null;
        Func<List<Block>, float> width = q => q.Sum(k => k.W) + (q.Count - 1) * (2 * sep + S);
        var order = new[] { "full", "two", "words" };
        int from = Array.IndexOf(order, Store.Get("style", DefStyle));
        for (int i = Math.Max(0, from); i < 3 && bl == null; i++)
            foreach (var cap in new[] { 300f, 210f, 150f })
            {
                exCap = cap;
                var q = Compose(order[i], de, en, ru, S);
                if (width(q) <= max)
                {
                    bl = q;
                    break;
                }
            }
        if (bl == null)
        { // тесно: слово сверху, остальное под ним
            bool two = de != "" && en != "";
            var low = new List<Seg>();
            if (two)
                low.Add(new Seg(en, C1, true));
            if (ru != "")
            {
                if (two)
                    low.Add(new Seg("  |  ", Rule, false));
                low.Add(new Seg(ru, C2, false));
            }
            var k = new Block { PA = 14.5f * S, PB = 12.5f * S };
            k.A = Paint_.Fit(new List<Seg> { new Seg(de != "" ? de : en, C1, true) }, k.PA, max);
            k.W = Paint_.Width(k.A, k.PA);
            if (low.Count > 0)
            {
                k.B = Paint_.Fit(low, k.PB, max);
                k.W = Math.Max(k.W, Paint_.Width(k.B, k.PB));
            }
            bl = new List<Block> { k };
        }
        int W = (int)Math.Ceiling(width(bl) + 2 * pad),
            H = gap.Height;
        float shift = 0;
        // Пока мышь на слове, оно не сужается: второй клик не промахнётся мимо
        if (hover == v && v.Bar.Shown_ && !own)
        {
            int keep = Math.Min(Math.Max(W, v.Bar.Box.Width), gap.Width);
            shift = (keep - W) / 2f;
            W = keep;
        }
        Bitmap back = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppArgb),
            bmp = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Paint_.On(back))
        {
            if (!own)
                g.Clear(Color.FromArgb(1, 0, 0, 0)); // почти невидимый фон, чтобы ловить мышь
            float m = own ? 0.5f : 4 * S;
            if (own || hover == v)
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
        }
        using (var g = Paint_.On(bmp))
        {
            float dy = Store.On("drift", false) && !own ? v.Dy * S * 0.7f : 0,
                x0 = pad + shift;
            for (int i = 0; i < bl.Count; i++)
            {
                var k = bl[i];
                if (i > 0)
                {
                    float hh = (bl.Any(q => q.B != null) ? 28 : 18) * S;
                    int lx = (int)(x0 + sep),
                        lw = Math.Max(1, (int)Math.Round(S));
                    using (var br = new SolidBrush(Rule))
                        g.FillRectangle(br, lx, (int)((H - hh) / 2 + dy), lw, (int)hh);
                    x0 += 2 * sep + S;
                }
                float la = k.PA * 1.36f,
                    lb = k.PB * 1.34f,
                    y = (H - la - (k.B == null ? 0 : lb)) / 2 + dy;
                Paint_.Draw(g, k.A, x0, y, k.PA);
                if (k.B != null)
                    Paint_.Draw(g, k.B, x0, y + la, k.PB);
                x0 += k.W;
            }
        }
        int x = own
            ? gap.Right - W - (Store.On("drift", false) ? (int)(v.Off * 30 * S) : 0)
            : gap.X + (int)(4 * S) + Middle(v, gap, W, S) - gap.X - (int)(4 * S) + Nudge(v, S);
        var gk = gap.ToString();
        bool same = v.Key == card.Key && v.GapKey == gk && v.Bar.Shown_;
        if (same)
            x = v.Bar.Box.X + (v.Bar.Box.Width - W) / 2; // та же карточка: надпись не прыгает
        else if (hover == v && v.Bar.Shown_ && Store.On("drift", false))
        { // пока листаешь мышью, надпись остаётся под курсором
            Native.PT p;
            Native.GetCursorPos(out p);
            x = v.Bar.Box.X;
            if (p.X < x + 4 || p.X > x + W - 4)
                x = p.X - W / 2;
        }
        if (!own)
            x = Math.Max(gap.X, Math.Min(x, gap.Right - W));
        v.Key = card.Key;
        v.GapKey = gk;
        int dir = v.Dir;
        v.Dir = 0;
        v.Bar.Roll(back, bmp, x, gap.Y, (byte)v.Fade, dir);
    }

    public const string DefStyle = "two";

    // Середина свободного места. Мелкие изменения (мигнул значок, сменился язык) надпись не двигают.
    // Защита OLED: на несколько точек в сторону от своего места при каждом новом слове
    static int Nudge(View v, float S)
    {
        return Store.On("drift", false) ? (int)((v.Off - 0.5) * 28 * S) : 0;
    }

    static int Middle(View v, Rectangle gap, int W, float S)
    {
        int c = gap.X + gap.Width / 2;
        double fr;
        if (
            v.Pos.StartsWith("F:")
            && double.TryParse(v.Pos.Substring(4), NumberStyles.Float, CultureInfo.InvariantCulture, out fr)
        )
            return Math.Max(gap.X, Math.Min(gap.Right - W, gap.X + (int)(gap.Width * fr) - W / 2));
        if (
            v.Mid == 0
            || Math.Abs(c - v.Mid) > 24 * S
            || v.Key != v.MidKey
            || v.Mid - W / 2 < gap.X
            || v.Mid - W / 2 + W > gap.Right
        )
        {
            v.Mid = c;
            v.MidKey = v.Key;
        }
        return v.Mid - W / 2;
    }

    static Dictionary<string, string> forms;

    static string FormsOf(Card c)
    {
        if (forms == null)
            forms = Web.Text("info.txt")
                .Replace("\r", "")
                .Split('\n')
                .Select(l => l.Split('|'))
                .Where(p => p.Length == 8)
                .GroupBy(p => p[0])
                .ToDictionary(g => g.Key, g => g.First()[1]);
        string f;
        return forms.TryGetValue(c.De, out f) ? f : "";
    }
}
