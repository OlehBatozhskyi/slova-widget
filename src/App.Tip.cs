using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

// Подсказка над словом
partial class App
{
    // Подсказка над словом: то же жидкое стекло, что у карточек
    void ShowTip(View v)
    {
        bool bar = light;
        light = Light;
        try
        {
            Tip_(v, null, null, null);
        }
        finally
        {
            light = bar;
        } // у подсказки своя тема, у слова тема панели задач
    }

    void Tip_(View v, string title, string sub, string foot)
    {
        var sig =
            title != null
                ? title + light + v.Bar.Box + Store.Get("tint", "")
                : card.Key + note + light + card.Known + Store.Get("tint", "");
        if (v.Tip.Shown_ && (string)v.Tip.Tag == sig)
            return;
        v.Tip.Tag = sig;
        float S = v.M.S,
            pad = 22 * S,
            sh = 22 * S,
            sep = 16 * S,
            big = 21 * S,
            colMax = (title != null ? 340 : 250) * S;
        if (title != null)
            big = 18 * S;
        string De = title ?? card.De,
            En = title != null ? "" : card.En;
        var W1 = Paint_.Wrap(De, big, true, colMax);
        var W2 = Paint_.Wrap(En, big, true, colMax);
        if (De == "")
            W1.Clear();
        if (En == "")
            W2.Clear();
        float w1 = W1.Count == 0 ? 0 : W1.Max(t => Paint_.Width(t, big, true)),
            w2 = W2.Count == 0 ? 0 : W2.Max(t => Paint_.Width(t, big, true));
        bool both = w1 > 0 && w2 > 0;
        float head = w1 + w2 + (both ? 2 * sep + S : 0),
            headH = Math.Max(W1.Count, W2.Count) * big * 1.32f;
        int seen;
        int.TryParse(Store.Get("hints2", "0"), out seen);
        string last =
            note != "" ? note
            : card.Known ? "Уже знаю"
            : FormsOf(card);
        if (title != null)
            last = foot;
        else if (note == "" && seen < 6)
        {
            last = "Клик: карточка, правая кнопка: записать слово";
            if (!v.Tip.Shown_)
                Store.Set("hints2", (seen + 1).ToString());
        }
        string ex = Store.Get("lang", "both") != "en" && exD != "" ? exD : exE;
        if (title != null)
            ex = "";
        // Примеры стоят под своими словами: немецкий слева, английский справа
        var X1 = new List<string>();
        var X2 = new List<string>();
        if (title == null && both && !string.IsNullOrEmpty(exD) && !string.IsNullOrEmpty(exE))
        {
            X1 = Paint_.Wrap(exD, 14 * S, false, Math.Max(w1, 235 * S));
            X2 = Paint_.Wrap(exE, 14 * S, false, Math.Max(w2, 235 * S));
            w1 = Math.Max(w1, X1.Max(t => Paint_.Width(t, 14 * S, false)));
            w2 = Math.Max(w2, X2.Max(t => Paint_.Width(t, 14 * S, false)));
            head = w1 + w2 + 2 * sep + S;
            ex = "";
        }
        float max = Math.Max(head, 330 * S);
        var rows = new List<Tuple<string, float, bool, Color, float>>();
        Action<string, float, bool, Color, float> add = (t, px, b, c, top) =>
        {
            if (string.IsNullOrEmpty(t))
                return;
            bool f = true;
            foreach (var q in Paint_.Wrap(t, px * S, b, max))
            {
                rows.Add(Tuple.Create(q, px * S, b, c, f ? top * S : 0f));
                f = false;
            }
        };
        if (title != null)
            add(sub, 14.5f, false, C1, 4);
        else
            add(card.Ru, 16, false, C1, 3);
        int line = title != null ? -1 : rows.Count;
        int exAt = rows.Count;
        if (X1.Count > 0)
            for (int i = 0; i < Math.Max(X1.Count, X2.Count); i++)
                rows.Add(Tuple.Create(i < X1.Count ? X1[i] : "", 14 * S, false, C1, i == 0 ? 23 * S : 0f));
        else
            add(ex, 14, false, C1, 23);
        add(last, 12.5f, false, C2, title != null ? 10 : 5);
        float inner = Math.Max(head, rows.Count == 0 ? 0 : rows.Max(q => Paint_.Width(q.Item1, q.Item2, q.Item3)));
        int cW = (int)(inner + 2 * pad) + 1,
            cH = (int)(headH + rows.Sum(q => q.Item2 * 1.36f + q.Item5) + 2 * pad * 0.86f),
            W = cW + (int)(2 * sh),
            H = cH + (int)(2 * sh);
        var bx = v.Bar.Box;
        int x = Math.Max(v.M.R.X, Math.Min(bx.X + bx.Width / 2 - W / 2, v.M.R.Right - W)),
            y = bx.Y - H + (int)(12 * S);
        if (y < v.M.R.Y)
            y = bx.Bottom;
        if (!v.Tip.Shown_)
        { // снимок того, что под каплей на всём её пути, вместе со словом на панели
            int aw = Math.Max(W, (int)(700 * S)),
                ah = Math.Max(H, (int)(340 * S));
            var area = Rectangle.Intersect(Rectangle.Union(new Rectangle(x + W / 2 - aw / 2, y + H - ah, aw, ah), bx), v.M.R);
            v.Fx.Back = new Backdrop(area);
        }
        var bmp = new Bitmap(cW, cH, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Paint_.On(bmp))
        {
            float x0 = pad,
                yy = pad * 0.86f,
                yh = yy;
            foreach (var t in W1)
            {
                Paint_.Draw(g, new List<Seg> { new Seg(t, C1, true) }, x0, yh, big);
                yh += big * 1.32f;
            }
            if (both)
                using (var br = new SolidBrush(Rule))
                    g.FillRectangle(
                        br,
                        (int)(x0 + w1 + sep),
                        (int)(yy + 4 * S),
                        Math.Max(1, (int)Math.Round(S)),
                        (int)(headH - 6 * S)
                    );
            yh = yy;
            foreach (var t in W2)
            {
                Paint_.Draw(g, new List<Seg> { new Seg(t, C1, true) }, x0 + (both ? w1 + 2 * sep + S : 0), yh, big);
                yh += big * 1.32f;
            }
            yy += headH;
            for (int k = 0; k < rows.Count; k++)
            {
                var q = rows[k];
                if (k == line && k > 0)
                    using (var br = new SolidBrush(Text(light ? 26 : 40)))
                        g.FillRectangle(br, x0, (int)(yy + 12 * S), inner, Math.Max(1, (int)Math.Round(S)));
                yy += q.Item5;
                Paint_.Draw(g, new List<Seg> { new Seg(q.Item1, q.Item4, q.Item3) }, x0, yy, q.Item2);
                if (X1.Count > 0 && k - exAt >= 0 && k - exAt < X2.Count)
                    Paint_.Draw(g, new List<Seg> { new Seg(X2[k - exAt], C1, false) }, x0 + w1 + 2 * sep + S, yy, q.Item2);
                yy += q.Item2 * 1.36f;
            }
        }
        int gapY = (int)(3 * S);
        var pill = Rectangle.Inflate(bx, 0, -gapY);
        v.Fx.Open(new Rectangle(x + (int)sh, y + (int)sh, cW, cH), bmp, pill, light, S);
    }
}
