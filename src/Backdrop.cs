using System;
using System.Drawing;
using System.Runtime.InteropServices;

// Снимок того, что под подсказкой, и стекло, которое его преломляет. Считается на процессоре: картинка маленькая.
class Backdrop
{
    public readonly Rectangle R;
    readonly int[] px;
    readonly int w,
        h,
        bw,
        bh;
    readonly float[] bl;
    const int K = 6;

    public Backdrop(Rectangle r)
        : this(r, Shot(r)) { }

    static Bitmap Shot(Rectangle r)
    {
        var b = new Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        try
        {
            using (var g = Graphics.FromImage(b))
                g.CopyFromScreen(r.Location, Point.Empty, r.Size);
        }
        catch (Exception) { }
        return b;
    }

    public Backdrop(Rectangle r, Bitmap src)
    {
        R = r;
        w = r.Width;
        h = r.Height;
        px = new int[w * h];
        var d = src.LockBits(
            new Rectangle(0, 0, w, h),
            System.Drawing.Imaging.ImageLockMode.ReadOnly,
            System.Drawing.Imaging.PixelFormat.Format32bppRgb
        );
        Marshal.Copy(d.Scan0, px, 0, px.Length);
        src.UnlockBits(d);
        src.Dispose();
        bw = w / K + 1;
        bh = h / K + 1;
        bl = new float[bw * bh * 3];
        var n = new int[bw * bh];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = y / K * bw + x / K,
                c = px[y * w + x];
            bl[i * 3] += c >> 16 & 255;
            bl[i * 3 + 1] += c >> 8 & 255;
            bl[i * 3 + 2] += c & 255;
            n[i]++;
        }
        for (int i = 0; i < n.Length; i++)
            if (n[i] > 0)
                for (int c = 0; c < 3; c++)
                    bl[i * 3 + c] /= n[i];
        for (int y = 0; y < bh; y++)
        for (int x = 0; x < bw; x++)
            if (n[y * bw + x] == 0)
                for (int c = 0; c < 3; c++)
                    bl[(y * bw + x) * 3 + c] = bl[(Math.Min(y, bh - 2) * bw + Math.Min(x, bw - 2)) * 3 + c];
        for (int p = 0; p < 3; p++)
        {
            Box(true);
            Box(false);
        }
    }

    void Box(bool hor)
    {
        var o = new float[bl.Length];
        const int q = 2;
        for (int y = 0; y < bh; y++)
        for (int x = 0; x < bw; x++)
        for (int c = 0; c < 3; c++)
        {
            float s = 0;
            for (int k = -q; k <= q; k++)
            {
                int xx = hor ? Math.Max(0, Math.Min(bw - 1, x + k)) : x,
                    yy = hor ? y : Math.Max(0, Math.Min(bh - 1, y + k));
                s += bl[(yy * bw + xx) * 3 + c];
            }
            o[(y * bw + x) * 3 + c] = s / (2 * q + 1);
        }
        Array.Copy(o, bl, o.Length);
    }

    float Soft(float x, float y, int c)
    {
        x = Math.Max(0, Math.Min(bw - 1.001f, x / K - 0.5f));
        y = Math.Max(0, Math.Min(bh - 1.001f, y / K - 0.5f));
        int a = (int)x,
            b = (int)y;
        x -= a;
        y -= b;
        int i = (b * bw + a) * 3 + c,
            j = Math.Min(b + 1, bh - 1) * bw * 3 + a * 3 + c,
            e = a + 1 < bw ? 3 : 0;
        return (bl[i] * (1 - x) + bl[i + e] * x) * (1 - y) + (bl[j] * (1 - x) + bl[j + e] * x) * y;
    }

    float Hard(float x, float y, int c)
    {
        x = Math.Max(0, Math.Min(w - 1.001f, x));
        y = Math.Max(0, Math.Min(h - 1.001f, y));
        int a = (int)x,
            b = (int)y,
            s = 16 - 8 * c;
        x -= a;
        y -= b;
        int i = b * w + a,
            e = a + 1 < w ? 1 : 0,
            f = b + 1 < h ? w : 0;
        return ((px[i] >> s & 255) * (1 - x) + (px[i + e] >> s & 255) * x) * (1 - y)
            + ((px[i + f] >> s & 255) * (1 - x) + (px[i + f + e] >> s & 255) * x) * y;
    }

    static float Sd(float x, float y, float hw, float hh, float r)
    {
        float dx = Math.Abs(x) - hw + r,
            dy = Math.Abs(y) - hh + r,
            mx = Math.Max(dx, 0),
            my = Math.Max(dy, 0);
        return Math.Min(Math.Max(dx, dy), 0)
            + (mx > 0 && my > 0 ? (float)Math.Pow(Math.Pow(mx, 2.4) + Math.Pow(my, 2.4), 1 / 2.4) : mx + my)
            - r;
    }

    static float Sm(float a, float b, float x)
    {
        x = Math.Max(0, Math.Min(1, (x - a) / (b - a)));
        return x * x * (3 - 2 * x);
    }

    // Степени и экспонента заранее в таблицах: на экране 240 Гц на весь кадр есть 4 мс
    const int LT = 1024;
    static readonly float[] Len = Tab(r => Math.Pow(1 + Math.Pow(r, 2.4), 1 / 2.4)),
        Dir = Tab(r => Math.Pow(r, 1.4)),
        Rim = Tab(r => Math.Pow(r, 2.4)),
        Fade = Tab(r => Math.Exp(-r * 8)),
        Lens = Tab(r => 1 - Math.Sqrt(Math.Max(0, 1 - r * r)));

    static float[] Tab(Func<double, double> f)
    {
        var t = new float[LT + 2];
        for (int i = 0; i < t.Length; i++)
            t[i] = (float)f(Math.Min(1, i / (double)LT));
        return t;
    }

    static float At(float[] t, float r)
    {
        r *= LT;
        if (r >= LT)
            return t[LT];
        int i = (int)r;
        return t[i] + (t[i + 1] - t[i]) * (r - i);
    }

    static float Dist(float dx, float dy, float r)
    {
        if (dx > 0 && dy > 0)
            return (dx > dy ? dx * At(Len, dy / dx) : dy * At(Len, dx / dy)) - r;
        return (dx > dy ? dx : dy) - r;
    }

    void Soft3(float x, float y, float[] o)
    {
        x = Math.Max(0, Math.Min(bw - 1.001f, x / K - 0.5f));
        y = Math.Max(0, Math.Min(bh - 1.001f, y / K - 0.5f));
        int a = (int)x,
            b = (int)y;
        x -= a;
        y -= b;
        int i = (b * bw + a) * 3,
            j = Math.Min(b + 1, bh - 1) * bw * 3 + a * 3,
            e = a + 1 < bw ? 3 : 0;
        float p = (1 - x) * (1 - y),
            q = x * (1 - y),
            r = (1 - x) * y,
            s = x * y;
        var l = bl;
        o[0] = l[i] * p + l[i + e] * q + l[j] * r + l[j + e] * s;
        o[1] = l[i + 1] * p + l[i + e + 1] * q + l[j + 1] * r + l[j + e + 1] * s;
        o[2] = l[i + 2] * p + l[i + e + 2] * q + l[j + 2] * r + l[j + e + 2] * s;
    }

    // Оттенок стекла, те же числа, что в window-glass.js
    static float TR,
        TG,
        TB,
        TA;

    public static void Tone(string k)
    {
        float[] t =
            k == "sky" ? new[] { .25f, .62f, 1, .5f }
            : k == "violet" ? new[] { .56f, .40f, 1, .5f }
            : k == "rose" ? new[] { 1, .40f, .62f, .46f }
            : k == "amber" ? new[] { 1, .66f, .24f, .46f }
            : k == "mint" ? new[] { .20f, .84f, .62f, .46f }
            : k == "graphite" ? new[] { .62f, .65f, .70f, .8f }
            : new float[4];
        TR = t[0];
        TG = t[1];
        TB = t[2];
        TA = t[3];
    }

    static float Toned(float q, float g, int c, bool light)
    {
        float t = c == 0 ? TR
            : c == 1 ? TG
            : TB,
            k = Math.Max(TR * .3f + TG * .59f + TB * .11f, .05f),
            r = light ? (1 + (t - 1) * .42f) * (g * .9f + .12f) : t / k * g * .9f + t * .045f;
        return q + (Math.Min(1, r) - q) * TA;
    }

    public Bitmap Glass(Rectangle at, RectangleF box, float rad, bool light, float S)
    {
        int W = at.Width,
            H = at.Height,
            ox = at.X - R.X,
            oy = at.Y - R.Y;
        var o = new int[W * H];
        float hw = box.Width / 2,
            hh = box.Height / 2,
            cx = box.X + hw,
            cy = box.Y + hh,
            lw = 26 * S,
            cut = 26 * S,
            shK = 1 / (7 * S * 8),
            shA = light ? 0.16f : 0.34f;
        System.Threading.Tasks.Parallel.For(
            0,
            H,
            () => new float[3],
            (y, loop, col) =>
            {
                float py = y + 0.5f - cy,
                    dy = Math.Abs(py) - hh + rad,
                    dys = Math.Abs(py - 6 * S) - hh + rad,
                    top = 0.045f * Sm(0.2f, -0.9f, py / hh);
                int edgeY = Math.Min(y, H - y),
                    row = y * W;
                for (int x = 0; x < W; x++)
                {
                    float px_ = x + 0.5f - cx,
                        dx = Math.Abs(px_) - hw + rad,
                        d = Dist(dx, dy, rad),
                        g,
                        q;
                    if (d < -lw)
                    {
                        Soft3(x + ox, y + oy, col);
                        float r0 = col[0] / 255,
                            g0 = col[1] / 255,
                            b0 = col[2] / 255;
                        g = r0 * 0.3f + g0 * 0.59f + b0 * 0.11f;
                        float lim0 = light || g <= 0.3f ? 1 : 0.3f / g;
                        int v = 255 << 24;
                        for (int c = 0; c < 3; c++)
                        {
                            q =
                                (
                                    g
                                    + (
                                        (
                                            c == 0 ? r0
                                            : c == 1 ? g0
                                            : b0
                                        ) - g
                                    ) * 1.35f
                                ) * lim0;
                            q = light
                                ? q + (0.985f - q) * 0.72f
                                : q * 0.513f
                                    + (
                                        c == 0 ? 0.0368f
                                        : c == 1 ? 0.0414f
                                        : 0.0529f
                                    )
                                    + 0.03f;
                            if (TA > 0)
                                q = Toned(q, light ? g * lim0 * 0.28f + 0.709f : g * lim0 * 0.513f + 0.071f, c, light);
                            q += top;
                            v |=
                                (int)(
                                    (
                                        q < 0 ? 0
                                        : q > 1 ? 1
                                        : q
                                    ) * 255
                                    + 0.5f
                                ) << (16 - 8 * c);
                        }
                        o[row + x] = v;
                        continue;
                    }
                    float sh = 0,
                        a = d >= 0.7f ? 0
                        : d <= -0.7f ? 1
                        : Sm(0.7f, -0.7f, d);
                    if (a < 1 && d <= cut)
                    {
                        int m = Math.Min(Math.Min(x, W - x), edgeY);
                        float ds = Dist(dx, dys, rad);
                        sh = shA * (ds <= 0 ? 1 : At(Fade, ds * shK)) * (m >= 9 * S ? 1 : Sm(0, 9 * S, m));
                    }
                    if (a <= 0)
                    {
                        o[row + x] = (int)(sh * 255) << 24;
                        continue;
                    }
                    float nx,
                        ny;
                    if (dx > 0 && dy > 0)
                    {
                        if (dx > dy)
                        {
                            nx = 1;
                            ny = At(Dir, dy / dx);
                        }
                        else
                        {
                            ny = 1;
                            nx = At(Dir, dx / dy);
                        }
                        float nl = 1 / (float)Math.Sqrt(nx * nx + ny * ny);
                        nx *= nl;
                        ny *= nl;
                    }
                    else if (dx > dy)
                    {
                        nx = 1;
                        ny = 0;
                    }
                    else
                    {
                        nx = 0;
                        ny = 1;
                    }
                    if (px_ < 0)
                        nx = -nx;
                    if (py < 0)
                        ny = -ny;
                    float t = Math.Max(0, Math.Min(1, 1 + d / lw)),
                        lens = At(Lens, t) * lw * 2.2f,
                        ca = t * t * 4 * S,
                        mixS = t <= 0.1f ? 0 : Sm(0.1f, 0.75f, t) * 0.88f,
                        bx = x + ox,
                        by = y + oy;
                    if (ca < 0.35f)
                    {
                        Soft3(bx - nx * lens, by - ny * lens, col);
                        for (int c = 0; c < 3; c++)
                        {
                            if (mixS > 0)
                                col[c] = col[c] * (1 - mixS) + Hard(bx - nx * lens, by - ny * lens, c) * mixS;
                            col[c] /= 255;
                        }
                    }
                    else
                        for (int c = 0; c < 3; c++)
                        {
                            float k = lens + (1 - c) * ca,
                                qx = bx - nx * k,
                                qy = by - ny * k;
                            col[c] = (Soft(qx, qy, c) * (1 - mixS) + Hard(qx, qy, c) * mixS) / 255;
                        }
                    g = col[0] * 0.3f + col[1] * 0.59f + col[2] * 0.11f;
                    float lim = light ? 1 : Math.Min(1, (0.30f + 0.32f * t * t) / Math.Max(g, 0.001f)),
                        body = 1 - 0.7f * t * t * (3 - 2 * t);
                    float nd = nx * -0.45f + ny * -0.9f,
                        rim = -d > 1.9f * S
                            ? 0
                            : Sm(1.9f * S, 0.2f * S, -d) * (0.16f + 0.8f * At(Rim, Math.Abs(nd))) * (nd > 0 ? 0.85f : 0.55f),
                        glow = t * t * t * t * t * (0.08f + 0.16f * Math.Max(nd, 0));
                    int argb = 0;
                    float A = a + sh * (1 - a),
                        add = rim + glow + top,
                        un = a / A;
                    for (int c = 0; c < 3; c++)
                    {
                        q = (g + (col[c] - g) * 1.35f) * lim;
                        float tint =
                            c == 0 ? 0.08f
                            : c == 1 ? 0.09f
                            : 0.115f;
                        q = light
                            ? q + (0.985f - q) * (0.42f + 0.3f * body)
                            : q * 0.95f + (tint - q * 0.95f) * 0.46f * body + 0.03f;
                        if (TA > 0)
                        {
                            float kb = light ? 0.42f + 0.3f * body : 0;
                            q = Toned(
                                q,
                                light
                                    ? g * lim * (1 - kb) + 0.985f * kb
                                    : g * lim * 0.95f * (1 - 0.46f * body) + 0.09f * 0.46f * body + 0.03f,
                                c,
                                light
                            );
                        }
                        q += add;
                        argb |=
                            (int)(
                                (
                                    q < 0 ? 0
                                    : q > 1 ? 1
                                    : q
                                )
                                    * un
                                    * 255
                                + 0.5f
                            ) << (16 - 8 * c);
                    }
                    o[row + x] = (int)(A * 255 + 0.5f) << 24 | argb;
                }
                return col;
            },
            col => { }
        );
        var bmp = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        var bd = bmp.LockBits(new Rectangle(0, 0, W, H), System.Drawing.Imaging.ImageLockMode.WriteOnly, bmp.PixelFormat);
        Marshal.Copy(o, 0, bd.Scan0, o.Length);
        bmp.UnlockBits(bd);
        return bmp;
    }
}
