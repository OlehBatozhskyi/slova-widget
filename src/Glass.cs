using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

// Стеклянные карточки над панелью задач. Окно прозрачное, стекло рисует страница card.html по снимку того, что под ним.
class Glass : Form
{
    readonly App app;
    readonly Microsoft.Web.WebView2.WinForms.WebView2 web = new Microsoft.Web.WebView2.WinForms.WebView2();
    bool ready,
        dead;
    Dictionary<string, object> wait;
    DateTime born;
    public bool Open,
        Growing;
    double scale = 1;
    public bool Ready
    {
        get { return ready && !dead; }
    }
    bool grown;
    Study target;
    Action covered;
    Timer guard;
    int no; // номер показа: ответы страницы на прошлые показы не считаются

    public Glass(App a)
    {
        app = a;
        Text = "Карточки";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        TopMost = true;
        BackColor = Color.Black;
        Bounds = new Rectangle(-32000, -32000, 480, 640);
        web.Dock = DockStyle.Fill;
        web.DefaultBackgroundColor = Color.Transparent;
        Controls.Add(web);
        // Alt+F4 и подобное: карточка сворачивается, окно остаётся для следующего раза
        FormClosing += (s, e) =>
        {
            if (e.CloseReason != CloseReason.UserClosing)
                return;
            e.Cancel = true;
            Shut();
        };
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
            p.ExStyle |= 0x80;
            return p;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x2E0)
        {
            m.Result = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        var r = Native.CreateRectRgn(0, 0, -1, -1);
        var b = new Native.BLUR
        {
            flags = 3,
            on = 1,
            rgn = r,
        };
        Native.DwmEnableBlurBehindWindow(Handle, ref b);
        Native.DeleteObject(r);
        int off = 1;
        Native.DwmSetWindowAttribute(Handle, 33, ref off, 4); // без скругления и рамки от Windows
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Color.Black);
    }

    public async void Prepare()
    {
        Show();
        try
        {
            await web.EnsureCoreWebView2Async(await Web.Env());
            if (IsDisposed)
                return;
            var c = web.CoreWebView2;
            Web.Lock(c);
            c.Settings.IsZoomControlEnabled = false;
            c.WebMessageReceived += (s, e) =>
            {
                try
                {
                    Got((Dictionary<string, object>)Study.J.DeserializeObject(e.WebMessageAsJson));
                }
                catch (Exception) { }
            };
            Web.Open(c, Web.CardPage());
        }
        catch (Exception)
        {
            dead = true;
            if (Open)
            {
                Open = false;
                Hide();
                app.OpenStudy();
            }
        }
    }

    public bool HwMode;

    public void Live(object d)
    {
        if (ready && Open)
            Post(d);
    }

    public void Pop(Mon m, Rectangle word, Card card, string ex, object hw = null, bool note = false)
    {
        HwMode = hw != null;
        if (dead)
        {
            app.OpenStudy();
            return;
        }
        Unguard();
        float S = m.S;
        scale = S;
        // Широкое окно, чтобы карточку можно было тянуть в стороны и она не обрезалась
        int w = Math.Min((int)((hw == null && !note ? 1100 : 560) * S), m.R.Width),
            h = (int)(740 * S) + word.Height,
            x = word.X + word.Width / 2 - w / 2,
            y = word.Bottom - h;
        x = Math.Max(m.R.X, Math.Min(x, m.R.Right - w));
        if (y < m.R.Y)
        {
            y = m.R.Y;
            h = word.Bottom - y;
        }
        string shot = null;
        try
        {
            Native.DwmFlush();
            Native.DwmFlush(); // подсказка успевает исчезнуть до снимка
            using (var b = new Bitmap(w, h))
            {
                using (var g = Graphics.FromImage(b))
                    g.CopyFromScreen(x, y, 0, 0, b.Size);
                using (var ms = new MemoryStream())
                {
                    b.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg);
                    shot = "data:image/jpeg;base64," + Convert.ToBase64String(ms.ToArray());
                }
            }
        }
        catch (Exception) { }
        Native.SetWindowPos(Handle, (IntPtr)(-1), x, y, w, h, 0x10);
        if (!Visible)
            Show();
        Open = true;
        born = DateTime.UtcNow;
        Activate();
        Native.SetForegroundWindow(Handle);
        web.Focus();
        var o = Study.Build(app, null);
        o["t"] = "open";
        o["no"] = ++no;
        o["s"] = S;
        o["shot"] = shot;
        o["w"] = w;
        o["h"] = h;
        o["ax"] = word.X + word.Width / 2 - x;
        o["ay"] = word.Y + word.Height / 2 - y;
        o["aw"] = word.Width;
        o["ah"] = word.Height - 8 * S;
        o["key"] = card.Key;
        o["edge"] = new[] { x <= m.R.X, x + w >= m.R.Right };
        o["ex"] = ex;
        o["coach"] = app.Coach;
        if (note)
            o["note"] = true;
        if (hw != null)
        {
            o["hw"] = hw;
            o["cards"] = new object[0];
        }
        if (ready)
            Post(o);
        else
            wait = o;
    }

    // Снимок под стеклом: область от окна до слова
    static Rectangle Span(Mon m, Rectangle word, Rectangle win)
    {
        var r = Rectangle.Union(word, win);
        r.Inflate((int)(36 * m.S), (int)(36 * m.S));
        return Rectangle.Intersect(r, m.R);
    }

    static string Under(Rectangle r)
    {
        try
        {
            using (var b = new Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(b))
                    g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                using (var ms = new MemoryStream())
                {
                    b.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg);
                    return "data:image/jpeg;base64," + Convert.ToBase64String(ms.ToArray());
                }
            }
        }
        catch (Exception)
        {
            return null;
        }
    }

    void Stretch(Mon m, Rectangle word, Rectangle win, bool back)
    {
        float S = m.S;
        scale = S;
        var r = Span(m, word, win);
        var shot = Under(r);
        Growing = true;
        grown = false;
        Native.SetWindowPos(Handle, (IntPtr)(-1), r.X, r.Y, r.Width, r.Height, 0x10);
        if (!Visible)
            Show();
        object study;
        try
        {
            study = Study.J.DeserializeObject(Store.ReadStudy());
        }
        catch (ArgumentException)
        {
            study = new Dictionary<string, object>();
        }
        var o = new Dictionary<string, object>
        {
            { "t", "grow" },
            { "no", ++no },
            { "back", back },
            { "light", app.Light },
            { "set", Store.Options },
            { "study", study },
            { "s", S },
            { "shot", shot },
            { "w", r.Width },
            { "ax", word.X + word.Width / 2 - r.X },
            { "ay", word.Y + word.Height / 2 - r.Y },
            { "aw", word.Width },
            { "ah", word.Height - 8 * S },
            { "tx", win.X + win.Width / 2.0 - r.X },
            { "ty", win.Y + win.Height / 2.0 - r.Y },
            { "tw", win.Width },
            { "th", win.Height },
        };
        if (ready)
            Post(o);
        else
            wait = o;
    }

    void Unguard()
    {
        if (guard != null)
            guard.Dispose();
        guard = null;
    }

    // Если страница не ответила вовремя, окно всё равно откроется или закроется
    void Guard(int ms, Action f)
    {
        Unguard();
        guard = new Timer { Interval = ms };
        guard.Tick += (s, e) =>
        {
            Unguard();
            f();
        };
        guard.Start();
    }

    static Rectangle Seen(Form f)
    {
        try
        {
            Native.RECT r;
            if (Native.DwmGetWindowAttribute(f.Handle, 9, out r, 16) == 0)
                return r.ToRect();
        }
        catch (Exception) { }
        return f.Bounds;
    }

    public bool Grow(Mon m, Rectangle word, Study s)
    {
        if (dead)
            return false;
        target = s;
        s.Cloak(true);
        s.Show();
        s.Painted = Meet;
        Stretch(m, word, Seen(s), false);
        Guard(
            4000,
            () =>
            {
                if (target != null)
                {
                    var t = target;
                    target = null;
                    t.Cloak(false);
                    t.Activate();
                }
                Gone();
            }
        );
        return true;
    }

    // Стекло доросло и окно нарисовано: окно проступает, стекло тает
    void Meet()
    {
        if (target == null || !grown || !target.Painted_)
            return;
        var t = target;
        target = null;
        if (t.IsDisposed)
        {
            Gone();
            return;
        }
        t.Cloak(false);
        t.Activate();
        Native.SetForegroundWindow(t.Handle);
        Post(new Dictionary<string, object> { { "t", "melt" } });
        Guard(1500, Gone);
    }

    public bool Sink(Mon m, Rectangle word, Study s, Action gone)
    {
        var win = Seen(s);
        bool hid = Native.SetWindowDisplayAffinity(s.Handle, 0x11);
        if (!hid)
            return false;
        Native.DwmFlush();
        Native.DwmFlush();
        covered = gone;
        Stretch(m, word, win, true);
        Native.SetWindowDisplayAffinity(s.Handle, 0);
        Guard(
            1800,
            () =>
            {
                if (covered != null)
                {
                    var f = covered;
                    covered = null;
                    f();
                }
                Gone();
            }
        );
        return true;
    }

    void Post(object o)
    {
        if (!IsDisposed && web.CoreWebView2 != null)
            web.CoreWebView2.PostWebMessageAsJson(Study.J.Serialize(o));
    }

    public void Shut()
    {
        if (Growing || !Open || guard != null)
            return;
        wait = null;
        if (!ready)
        {
            Gone();
            return;
        }
        Post(new Dictionary<string, object> { { "t", "close" } });
        Guard(1500, Gone);
    }

    void Gone()
    {
        Unguard();
        Growing = false;
        Open = false;
        HwMode = false;
        Location = new Point(-32000, -32000);
        app.GlassClosed();
    }

    // Щёлкнули мимо: сворачиваемся
    public void Watch()
    {
        if (!Open || DateTime.UtcNow - born < TimeSpan.FromMilliseconds(900))
            return;
        if (Native.GetForegroundWindow() != Handle)
        {
            born = DateTime.UtcNow.AddSeconds(1);
            Shut();
        }
    }

    void Got(Dictionary<string, object> m)
    {
        object n;
        if (m.TryGetValue("no", out n) && !no.Equals(n))
            return;
        switch ((string)m["cmd"])
        {
            case "ready":
                ready = true;
                if (wait != null)
                {
                    Post(wait);
                    wait = null;
                }
                break;
            case "hide":
                if (Open || Growing)
                    Gone();
                break;
            case "fps":
                Pulse.Cards = Convert.ToDouble(m["v"]);
                if (Pulse.Trace)
                    try
                    {
                        File.AppendAllText(Path.Combine(Store.Dir, "fps.log"), "cards " + Pulse.Cards + "\r\n");
                    }
                    catch (IOException) { }
                break;
            case "dpr":
                web.ZoomFactor *= scale / Convert.ToDouble(m["v"]);
                break;
            case "openwin":
                app.AskOpen();
                break;
            case "set":
                if ((string)m["key"] == "topics")
                    app.SetOpt("topics", m["val"] as string ?? "");
                break;
            case "topic":
                Study.TopicDo(m);
                break;
            case "note":
                app.Note(m["text"] as string);
                break;
            case "chat":
                app.AskChat(m["text"] as string);
                break;
            case "unnote":
                app.Unnote(m["key"] as string);
                break;
            case "wiki":
                Web.Wiki(m, this, Post);
                break;
            case "trex":
                Web.Example(m, this, Post);
                break;
            case "grown":
                grown = true;
                Meet();
                break;
            case "covered":
                if (covered != null)
                {
                    var f = covered;
                    covered = null;
                    f();
                }
                break;
            default:
                Study.Learned(m);
                break;
        }
    }
}
